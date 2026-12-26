using System.IO;
using System.Text;

namespace PlainLeaf;

/// <summary>Loads, saves and keeps in sync the single Markdown file.</summary>
public sealed class Store(string path, string backupDir) : IDisposable
{
    public string FilePath { get; private set; } = path;
    public Notebook Book { get; } = new();
    public bool Available { get; private set; }
    public bool Dirty { get; private set; }
    /// <summary>Raised (on any thread) when the file may have changed on disk.</summary>
    public event Action? DiskChanged;

    string _diskText = ""; // last seen on disk: common ancestor for merges
    string _newline = "\r\n";
    FileSystemWatcher? _watcher;

    static readonly UTF8Encoding Utf8 = new(false);

    public void MarkDirty() => Dirty = true;

    /// <summary>Opens the file. A missing file is created only when asked, so an offline OneDrive never gets an empty rival copy.</summary>
    public void Open(bool createIfMissing, string initialText = "")
    {
        if (!File.Exists(FilePath))
        {
            if (!createIfMissing) return;
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, initialText.ReplaceLineEndings("\r\n"), Utf8);
        }
        _diskText = Read(FilePath);
        if (_diskText.Contains('\n') && !_diskText.Contains("\r\n")) _newline = "\n";
        Book.Folders = Notebook.Parse(_diskText).Folders;
        Available = true;
        BackupToday();

        _watcher = new FileSystemWatcher(Path.GetDirectoryName(FilePath)!, "*.md");
        FileSystemEventHandler h = (_, _) => DiskChanged?.Invoke();
        _watcher.Changed += h; _watcher.Created += h; _watcher.Renamed += (_, _) => DiskChanged?.Invoke();
        _watcher.EnableRaisingEvents = true;
    }

    /// <summary>Gives the file another name in its folder, and goes on from there.</summary>
    public void Rename(string to)
    {
        File.Move(FilePath, to);
        FilePath = to;
    }

    /// <summary>What is in a notes file, without opening it.</summary>
    public static Notebook Peek(string file) => Notebook.Parse(Read(file));

    static T Retry<T>(Func<T> f)
    {
        for (int i = 0; ; i++)
            try { return f(); }
            catch (IOException) when (i < 5) { Thread.Sleep(60); }
    }

    static string Read(string file) => Retry(() => { using var fs = File.OpenRead(file); return Read(fs); });

    /// <summary>UTF-8, or the Western European code of old programs: there every accent, read as UTF-8, is an error, and no other sign is left above ASCII.</summary>
    static string Read(Stream s)
    {
        using var reader = new StreamReader(s, Utf8, true, 4096, leaveOpen: true);
        string text = reader.ReadToEnd();
        if (!text.Contains('\uFFFD') || text.Any(c => c > 127 && c != '\uFFFD')) return text;
        s.Position = 0;
        using var old = new StreamReader(s, CodePagesEncodingProvider.Instance.GetEncoding(1252)!, false, 4096, leaveOpen: true);
        return old.ReadToEnd();
    }

    /// <summary>Merges changes made by other devices. Returns true if the notebook changed.</summary>
    public bool Pull(out int conflicts)
    {
        conflicts = 0;
        if (!Available || !File.Exists(FilePath)) return false;
        return MergeText(Read(FilePath), out conflicts);
    }

    bool MergeText(string text, out int conflicts)
    {
        conflicts = 0;
        if (text == _diskText) return false;
        // An empty file where there were notes is a broken sync or an interrupted write, not a deletion.
        if (string.IsNullOrWhiteSpace(text.Trim('\0')) && !string.IsNullOrWhiteSpace(_diskText)) { Dirty = true; return false; }
        var theirs = Notebook.Parse(text);
        string theirText = theirs.Serialize(); // before the merge, which takes notes from it
        Backup("prima-dell-ultima-unione", Book.Serialize());
        conflicts = Book.Merge(Notebook.Parse(_diskText), theirs, Label());
        _diskText = text;
        Dirty = Book.Serialize() != theirText;
        return true;
    }

    /// <summary>Word added to the title of the second version of a note.</summary>
    public static string ConflictLabel = "conflitto";
    static string Label() => $"{ConflictLabel} {DateTime.Now:yyyy-MM-dd HH.mm.ss}";

    /// <summary>Saves; changes found on disk are merged first, under the same file lock. Throws IOException if the file is busy.</summary>
    public bool Save(out int conflicts)
    {
        conflicts = 0;
        if (!Available || !Dirty) return false;
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        using var fs = Retry(() => new FileStream(FilePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read));
        string current = Read(fs);
        bool merged = MergeText(current, out conflicts);
        string text = Book.Serialize().Replace("\n", _newline);
        if (text != current)
        {
            BackupToday(); // the program may stay open for days
            Backup("ultimo", text); // survives a crash in the middle of the write below
            var bytes = Utf8.GetBytes(text);
            fs.Position = 0;
            fs.Write(bytes);
            fs.SetLength(bytes.Length);
            fs.Flush(true);
        }
        _diskText = text;
        Dirty = false;
        return merged;
    }

    /// <summary>Copies such as "Note-MYPC.md" that OneDrive leaves when it cannot reconcile two versions.</summary>
    public string[] ConflictCopies()
    {
        try
        {
            return Directory.GetFiles(Path.GetDirectoryName(FilePath)!, Path.GetFileNameWithoutExtension(FilePath) + "-*.md");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    /// <summary>Adds everything that differs in another file; no common ancestor, so nothing is ever deleted.</summary>
    public int Absorb(string otherFile)
    {
        var theirs = Notebook.Parse(Read(otherFile));
        int c = Book.Folders.Count == 0 ? 0 : Book.Merge(new Notebook(), theirs, Label());
        if (Book.Folders.Count == 0) Book.Folders = theirs.Folders;
        Dirty = true;
        return c;
    }

    /// <summary>The newest of the daily copies of this file, or null.</summary>
    public string? LastCopy => Directory.Exists(backupDir) ? Directory.GetFiles(backupDir, "giorno-*" + CopyName).Max(StringComparer.Ordinal) : null;

    string CopyName => $" - {Path.GetFileNameWithoutExtension(FilePath)} ({Path.GetFileName(Path.GetDirectoryName(FilePath))}).md";

    /// <summary>The notes as they were before the first change of the day.</summary>
    void BackupToday() => Backup($"giorno-{DateTime.Now:yyyy-MM-dd}", _diskText, daily: true);

    /// <summary>Every notes file has its own copies, told apart by its name and folder: "ultimo - Note (PlainLeaf).md".</summary>
    void Backup(string name, string text, bool daily = false)
    {
        string which = CopyName;
        try
        {
            Directory.CreateDirectory(backupDir);
            string p = Path.Combine(backupDir, name + which);
            if (daily && File.Exists(p)) return;
            File.WriteAllText(p, text, Utf8);
            if (daily)
                foreach (var old in Directory.GetFiles(backupDir, "giorno-*" + which).OrderDescending().Skip(30)) File.Delete(old);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* a failed backup must not block saving */ }
    }

    public void Dispose() => _watcher?.Dispose();
}
