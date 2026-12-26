using System.IO;

namespace PlainLeaf;

/// <summary>Searching in all the files of the tabs, not only in the open one.</summary>
public partial class MainWindow
{
    /// <summary>A file that is not open, as it was when last read.</summary>
    sealed class Other
    {
        public readonly (DateTime, long) Stamp;
        public readonly Notebook Book;
        public readonly Dictionary<Folder, int> Colours = [];
        public readonly HashSet<string> Tags;

        public Other(Notebook book, (DateTime, long) stamp)
        {
            (Book, Stamp) = (book, stamp);
            Colour(book, Colours);
            Tags = [.. book.Folders.SelectMany(f => f.Notes).SelectMany(n => Notebook.Tags(n.Body))];
        }
    }

    readonly Dictionary<string, Other> _others = [];
    bool _reading, _again, _visiting;

    /// <summary>Where to look, in the order of the tabs.</summary>
    IEnumerable<(string, Notebook, Dictionary<Folder, int>)> Searched()
    {
        foreach (var file in App.Settings.Tabs)
            if (file == App.Settings.File) yield return (file, Book, _colours);
            else if (_others.TryGetValue(file, out var o)) yield return (file, o.Book, o.Colours);
    }

    /// <summary>Reads the files that are new or have changed, away from the window: OneDrive may have to download them. Then the list is made again.</summary>
    async void ReadOthers()
    {
        if (_reading) { _again = true; return; }
        _reading = true;
        var files = OtherFiles.Select(f => (File: f, Known: _others.GetValueOrDefault(f))).ToList();
        var read = await Task.Run(() => files.Select(f => (f.File, f.Known, Now: Read(f.File, f.Known))).ToList());
        _reading = false;
        bool changed = false;
        foreach (var (file, known, now) in read)
        {
            if (known == now || _others.GetValueOrDefault(file) != known) continue; // the second: left just now, and known better
            changed = true;
            if (now == null) _others.Remove(file); else _others[file] = now;
        }
        bool again = _again;
        _again = false;
        if (_discarded || !Filtering) return;
        if (changed) RefreshNotes(); // which looks again
        else if (again) ReadOthers();

        static Other? Read(string file, Other? known)
        {
            try
            {
                var info = new FileInfo(file);
                if (!info.Exists) return null;
                var stamp = (info.LastWriteTimeUtc, info.Length);
                return known?.Stamp == stamp ? known : new Other(Store.Peek(file), stamp);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return known; }
        }
    }

    /// <summary>Opens a note found in another file; the search stays. Null when it is no longer there.</summary>
    Note? Visit(NoteItem item)
    {
        if (!_others.TryGetValue(item.File, out var other) || other.Book.FolderOf(item.Note)?.Name is not { } folder || !App.Current.SaveNow()) { RefreshNotes(); return null; }
        _others[App.Settings.File] = new Other(Book, default); // what was found in the file being left stays in the list
        App.Settings.Left[item.File.ToLowerInvariant()] = [folder, item.Note.Title];
        _visiting = true;
        try { if (!Files.Switch(item.File)) { RefreshNotes(); return null; } }
        finally { _visiting = false; }
        var same = Book.FindFolder(folder)?.Notes.FindAll(n => n.Title == item.Note.Title) ?? [];
        var note = same.Find(n => n.Body == item.Note.Body) ?? same.FirstOrDefault();
        if (note != null && note != _note) { Open(note); RefreshTree(); }
        return note;
    }
}
