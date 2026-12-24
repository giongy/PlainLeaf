using System.IO;
using System.Text;

namespace SimpleNotes;

/// <summary>Loads, saves and keeps in sync the single Markdown file.</summary>
public sealed class Store(string path, string backupDir) : IDisposable
{
    public string FilePath { get; } = path;
    public Notebook Book { get; } = new();
    public bool Available { get; private set; }
    public bool Dirty { get; private set; }
    /// <summary>Raised (on any thread) when the file may have changed on disk.</summary>
    public event Action? DiskChanged;

    string _diskText = "";      // exact text last seen on disk
    Notebook _base = new();     // the same, parsed: common ancestor for merges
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
        _diskText = Retry(() => File.ReadAllText(FilePath));
        if (_diskText.Contains('\n') && !_diskText.Contains("\r\n")) _newline = "\n";
        Book.Folders = Notebook.Parse(_diskText).Folders;
        _base = Notebook.Parse(_diskText);
        Available = true;
        Backup($"giorno-{DateTime.Now:yyyy-MM-dd}.md", _diskText, overwrite: false);

        _watcher = new FileSystemWatcher(Path.GetDirectoryName(FilePath)!, "*.md");
        FileSystemEventHandler h = (_, _) => DiskChanged?.Invoke();
        _watcher.Changed += h; _watcher.Created += h; _watcher.Renamed += (_, _) => DiskChanged?.Invoke();
        _watcher.EnableRaisingEvents = true;
    }

    static T Retry<T>(Func<T> f)
    {
        for (int i = 0; ; i++)
            try { return f(); }
            catch (IOException) when (i < 5) { Thread.Sleep(60); }
    }

    /// <summary>Merges changes made by other devices. Returns true if the notebook changed.</summary>
    public bool Pull(out int conflicts)
    {
        conflicts = 0;
        if (!Available || !File.Exists(FilePath)) return false;
        return MergeText(Retry(() => File.ReadAllText(FilePath)), out conflicts);
    }

    bool MergeText(string text, out int conflicts)
    {
        conflicts = 0;
        if (text == _diskText) return false;
        // An empty file where there were notes is a broken sync or an interrupted write, not a deletion.
        if (string.IsNullOrWhiteSpace(text.Trim('\0')) && _base.Folders.Count > 0) { Dirty = true; return false; }
        var theirs = Notebook.Parse(text);
        Backup("prima-dell-ultima-unione.md", Book.Serialize(), overwrite: true);
        conflicts = Book.Merge(_base, theirs, Label());
        _diskText = text;
        _base = Notebook.Parse(text);
        Dirty = Book.Serialize() != _base.Serialize();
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
        string current = new StreamReader(fs, Utf8, true, 4096, leaveOpen: true).ReadToEnd();
        bool merged = MergeText(current, out conflicts);
        string text = Book.Serialize().Replace("\n", _newline);
        if (text != current)
        {
            Backup("ultimo.md", text, overwrite: true); // survives a crash in the middle of the write below
            var bytes = Utf8.GetBytes(text);
            fs.Position = 0;
            fs.Write(bytes);
            fs.SetLength(bytes.Length);
            fs.Flush(true);
        }
        _diskText = text;
        _base = Notebook.Parse(text);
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
        catch (IOException) { return []; }
    }

    /// <summary>Adds everything that differs in another file; no common ancestor, so nothing is ever deleted.</summary>
    public int Absorb(string otherFile)
    {
        var theirs = Notebook.Parse(Retry(() => File.ReadAllText(otherFile)));
        int c = Book.Folders.Count == 0 ? 0 : Book.Merge(new Notebook(), theirs, Label());
        if (Book.Folders.Count == 0) Book.Folders = theirs.Folders;
        Dirty = true;
        return c;
    }

    void Backup(string name, string text, bool overwrite)
    {
        try
        {
            Directory.CreateDirectory(backupDir);
            string p = Path.Combine(backupDir, name);
            if (!overwrite && File.Exists(p)) return;
            File.WriteAllText(p, text, Utf8);
            if (!overwrite)
                foreach (var old in Directory.GetFiles(backupDir, "giorno-*.md").OrderDescending().Skip(30)) File.Delete(old);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* a failed backup must not block saving */ }
    }

    public void Dispose() => _watcher?.Dispose();
}
