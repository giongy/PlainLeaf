using System.IO;

namespace PlainLeaf;

/// <summary>
/// Notes that go to another notes file. They are written there before anyone takes them away from here:
/// whatever goes wrong in between leaves a copy too many, never a note less.
/// </summary>
public sealed class Transfer
{
    /// <summary>A folder and the notes it brings. Parent: the folder that contains it.</summary>
    public readonly record struct Load(string? Parent, string Name, List<Note> Notes);

    readonly string _to, _backup;
    readonly List<(string Folder, Note Note)> _sent = [];
    readonly List<string> _made = []; // folders that were not there

    Transfer(string to, string backup) => (_to, _backup) = (to, backup);

    /// <summary>Where the first note is now, to open it there.</summary>
    public (string Folder, string Title)? First => _sent.Count == 0 ? null : (_sent[0].Folder, _sent[0].Note.Title);

    /// <summary>Writes copies of the notes at the top of the folders with the same names, made if missing, and their pictures. Throws IOException, having changed no note, when it cannot.
    /// picture: the full path of a linked picture in the folder of a notes file, or null.</summary>
    public static Transfer Send(string from, string to, string backup, IEnumerable<Load> loads, Func<string, string, string?> picture)
    {
        var t = new Transfer(to, backup);
        string here = Path.GetDirectoryName(Path.GetFullPath(from))!, there = Path.GetDirectoryName(Path.GetFullPath(to))!;
        t.Change(book =>
        {
            foreach (var load in loads)
            {
                var folder = t.Need(book, load.Parent, load.Name);
                var copies = load.Notes.Select(n => new Note { Title = n.Title, Favorite = n.Favorite, Locked = n.Locked, Body = CopyPictures(n.Body, here, there, picture) }).ToList();
                folder.Notes.InsertRange(0, copies);
                t._sent.AddRange(copies.Select(n => (folder.Name, n)));
            }
        });
        return t;
    }

    /// <summary>Takes the copies away again. Those changed there in the meantime stay: returns how many.</summary>
    public int Undo()
    {
        int stay = 0;
        Change(book =>
        {
            foreach (var (name, note) in _sent)
            {
                var folder = book.Folders.Find(f => f.Name == name);
                if (folder?.Notes.Find(n => n.Title == Notebook.OneLine(note.Title) && n.Favorite == note.Favorite && n.Locked == note.Locked && Notebook.ToFile(n.Body) == Notebook.ToFile(note.Body)) is { } copy) folder.Notes.Remove(copy);
                else stay++;
            }
            book.Folders.RemoveAll(f => f.Notes.Count == 0 && _made.Contains(f.Name) && book.Subfolders(f).All(s => s.Notes.Count == 0 && _made.Contains(s.Name)));
        });
        return stay;
    }

    void Change(Action<Notebook> change)
    {
        using var store = new Store(_to, _backup);
        store.Open(false);
        if (!store.Available) throw new FileNotFoundException(L.T("Non trovo più questo file:") + "\n" + _to);
        change(store.Book);
        store.MarkDirty();
        store.Save(out _); // merges what another device wrote in the meantime
    }

    Folder Need(Notebook book, string? parent, string name)
    {
        if (parent != null) parent = Need(book, null, parent).Name;
        string full = parent == null ? name : parent + "/" + name;
        if (book.FindFolder(full) is { } known) return known;
        var made = book.Need(full);
        _made.Add(full);
        if (parent != null && book.Folders.Find(f => f.Name == parent) is { } home) // in the file too it follows its parent
        {
            book.Folders.Remove(made);
            var last = book.Subfolders(home).LastOrDefault() ?? home;
            book.Folders.Insert(book.Folders.IndexOf(last) + 1, made);
        }
        return made;
    }

    /// <summary>Copies the pictures of a note next to the other file. One with the same name but different gets another name, also in the text.</summary>
    static string CopyPictures(string body, string here, string there, Func<string, string, string?> picture)
    {
        if (here.Equals(there, StringComparison.OrdinalIgnoreCase)) return body;
        return Markdown.ImageRx().Replace(body, m =>
        {
            string link = m.Groups["img"].Value;
            if (picture(link, here) is not { } source || !File.Exists(source) || picture(link, there) is not { } target) return m.Value;
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            if (!File.Exists(target)) { File.Copy(source, target); return m.Value; }
            if (File.ReadAllBytes(source).AsSpan().SequenceEqual(File.ReadAllBytes(target))) return m.Value;
            string other = "-" + Guid.NewGuid().ToString("N")[..4], ext = Path.GetExtension(target);
            File.Copy(source, target[..^ext.Length] + other + ext);
            int at = m.Groups["img"].Index - m.Index, dot = link.Length - ext.Length;
            return m.Value[..(at + dot)] + other + m.Value[(at + dot)..];
        });
    }
}
