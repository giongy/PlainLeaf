using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace PlainLeaf;

/// <summary>Moving notes and folders to another notes file: see Transfer.</summary>
public partial class MainWindow
{
    static IEnumerable<string> OtherFiles => App.Settings.Recent.Where(f => f != App.Settings.File);

    bool CanSendTo(string file) => file != App.Settings.File && _dragged switch
    {
        Note n => Book.FolderOf(n) is { } f && Notebook.ZoneOf(f.Name) == Zone.Active,
        Folder f => Notebook.ZoneOf(f.Name) == Zone.Active,
        _ => false
    };

    /// <summary>Adds the other files to "Sposta in": a folder goes there as it is, for a note one chooses the folder.</summary>
    void AddFiles(MenuItem move, object target)
    {
        if (!OtherFiles.Any()) return;
        if (move.Items.Count > 0) move.Items.Add(new Separator());
        var files = new MenuItem { Header = L.T("Altro file") };
        move.Items.Add(files);
        foreach (var file in OtherFiles)
        {
            if (target is not Note n) { files.Add(RecentName(file), "", () => SendTo(file, target)).ToolTip = file; continue; }
            var i = new MenuItem { Header = RecentName(file).Replace("_", "__"), ToolTip = file };
            i.Items.Add(new MenuItem()); // there is something to open; the file is read only then
            bool read = false;
            i.SubmenuOpened += (_, _) =>
            {
                if (read) return;
                read = true;
                i.Items.Clear();
                try
                {
                    var book = Store.Peek(file);
                    if (Book.FolderOf(n) is { } home && book.FindFolder(home.Name) == null) i.Add(L.T("{0} (nuova cartella)", FolderPath(home)), "", () => SendTo(file, n));
                    foreach (var f in book.In(Zone.Active)) i.Add(book.Parent(f) is { } p ? p.Name + " › " + book.ShortName(f) : OrElse(f.Name, L.T("Senza cartella")), "", () => SendTo(file, n, f.Name));
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { i.Items.Add(new MenuItem { Header = L.T("Non trovo più questo file:") + " " + Path.GetFileName(file), IsEnabled = false }); }
            };
            files.Items.Add(i);
        }
    }

    /// <summary>Moves a note, or a folder with its subfolders, to another file. folder: where a note goes; otherwise to the folder with the same name.</summary>
    void SendTo(string file, object target, string? folder = null)
    {
        if (!App.Current.SaveNow()) return; // it has said why
        var home = target is Note one ? Book.FolderOf(one) : target as Folder;
        if (home == null || !Book.Folders.Contains(home)) return; // deleted by another device just now
        string? Above(Folder f) => Book.Parent(f)?.Name;
        var block = target is Folder ? Book.WithSubfolders(home).Select(x => (Folder: x, At: Book.Folders.IndexOf(x))).OrderBy(x => x.At).ToList() : [];
        var notes = target is Note note ? [note] : block.SelectMany(b => b.Folder.Notes).ToList();
        Transfer.Load[] loads = target is Note ? [folder != null ? new(null, folder, notes) : new(Above(home), Book.ShortName(home), notes)]
            : [.. block.Select(b => new Transfer.Load(Above(b.Folder), Book.ShortName(b.Folder), b.Folder.Notes))];
        int broken = Book.LinksAcross(notes);
        string name = target is Note t ? OrElse(t.Title, L.T("Senza titolo")) : FolderPath(home);
        int index = target is Note ? home.Notes.IndexOf(notes[0]) : 0;

        Transfer sent;
        try { sent = Transfer.Send(App.Store.FilePath, file, Path.Combine(Settings.Home, "backup"), loads, Images.Resolve); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Ui.Say(e.Message, this); return; }

        // Written there: now it can leave.
        if (target is Note gone) Book.Take(gone); else Book.Folders.RemoveAll(f => block.Exists(b => b.Folder == f));
        AfterDelete(_note != null && notes.Contains(_note) ? _note : null);
        App.Current.SaveNow();
        string text = target is Note ? L.T("Nota “{0}” spostata in {1}.", name, RecentName(file)) : L.T("Cartella “{0}” spostata in {1}.", name, RecentName(file));
        if (broken > 0) text += " " + L.T("Collegamenti tra note interrotti: {0}.", broken);
        ShowBar(text, (L.T("Annulla"), Back), (L.T("Apri"), () =>
        {
            if (sent.First is { } first) App.Settings.Left[file.ToLowerInvariant()] = [first.Folder, first.Title];
            Files.Switch(file);
        }));

        void Back()
        {
            if (target is Note n)
            {
                var back = Book.Folders.Contains(home) ? home : Book.Need(home.Name);
                back.Notes.Insert(Math.Min(index, back.Notes.Count), n);
            }
            else foreach (var (f, at) in block) Book.Folders.Insert(Math.Min(at, Book.Folders.Count), f);
            Restored(notes.FirstOrDefault());
            if (!App.Current.SaveNow()) return; // the copy there stays until this one is safe
            try { if (sent.Undo() > 0) Ui.Say(L.T("Nell'altro file è rimasta una copia, perché lì era già stata modificata."), this); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Ui.Say(e.Message, this); }
        }
    }
}
