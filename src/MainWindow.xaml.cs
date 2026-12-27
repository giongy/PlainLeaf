using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace PlainLeaf;

public partial class MainWindow : Window
{
    static Notebook Book => App.Store.Book;
    Note? _note;
    bool _loading;
    readonly HashSet<string> _tags = []; // the tags chosen: a note with any of them is shown
    string _tagLine = "";
    readonly DispatcherTimer _tagTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };

    public Note? CurrentNote => _note;

    public MainWindow()
    {
        InitializeComponent();
        if (App.Settings.Window is [var x, var y, var w, var h, var side])
        {
            Width = w; Height = h;
            SideCol.Width = new GridLength(side);
            var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            if (screen.Contains(new Point(x + 60, y + 20))) { WindowStartupLocation = WindowStartupLocation.Manual; Left = x; Top = y; }
        }
        if (App.Settings.Maximized) WindowState = WindowState.Maximized;
        StateChanged += (_, _) => { if (WindowState != WindowState.Minimized) App.Settings.Maximized = WindowState == WindowState.Maximized; };
        Editor.UserEdited += () =>
        {
            if (_note == null) return;
            if (_note.Locked) // whatever has written there, the note stays as it is
            {
                Dispatcher.BeginInvoke(() => { if (_note is { Locked: true } n && Editor.Text != n.Body) Editor.UpdateText(n.Body); });
                Refused();
                return;
            }
            _note.Body = Editor.Text;
            App.Current.Touch();
            _tagTimer.Stop();
            _tagTimer.Start();
        };
        Editor.TextChanged += (_, _) => EditorHint.Visibility = Editor.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Format.Attach(Editor);
        Paper.Attach(Editor);
        ((FrameworkElement)Content).SizeChanged += (_, _) => KeepRoom();
        Editor.NoteLink += FollowLink;
        Editor.Refused += Refused;
        TitleBox.PreviewTextInput += (_, _) => Refused();
        TitleBox.GotKeyboardFocus += (_, _) => _renaming = _note == null ? null : (_note, _note.Title);
        TitleBox.LostKeyboardFocus += (_, _) => UpdateLinks();
        _tagTimer.Tick += (_, _) => { _tagTimer.Stop(); RefreshTags(); };
        PreviewKeyDown += Shortcuts;
        MakeViews();
        Activated += (_, _) => App.Current.PullNow();
        Deactivated += (_, _) => App.Current.SaveNow();
        BookChanged();
        LayoutSections();
        Theme.Changed += Recolour;
    }

    bool _discarded;
    /// <summary>Really closes the window, to make it again in another language.</summary>
    public void Discard() { _discarded = true; Theme.Changed -= Recolour; Close(); }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_discarded) return;
        e.Cancel = true; // hidden, or closed by Quit once everything is saved
        if (!App.Settings.StayInTray || System.Diagnostics.Debugger.IsAttached) { Dispatcher.BeginInvoke(App.Current.Quit); return; }
        App.Current.SaveNow();
        RememberState();
        App.Settings.Save();
        Hide();
    }

    public void RememberState()
    {
        var r = RestoreBounds;
        if (!r.IsEmpty) App.Settings.Window = [r.X, r.Y, r.Width, r.Height, SideCol.Width.Value]; // the width chosen, also while a narrow window takes some of it
        if (_note != null)
        {
            (App.Settings.LastFolder, App.Settings.LastNote) = (Book.FolderOf(_note)?.Name ?? "", _note.Title);
            App.Settings.Left[App.Store.FilePath.ToLowerInvariant()] = [App.Settings.LastFolder, App.Settings.LastNote];
        }
        RememberFolders();
    }

    // ---------- content ----------

    /// <summary>Another notes file has been opened.</summary>
    public void FileChanged()
    {
        HideBar(); // its buttons, such as "Annulla", belong to the previous file
        _lastNote.Clear();
        _note = null; // before anything looks for it in the new file
        // Never opened: the same note as before, if there is one, as in a copy of the file.
        if (App.Settings.Left.GetValueOrDefault(App.Store.FilePath.ToLowerInvariant()) is [var folder, var title]) (App.Settings.LastFolder, App.Settings.LastNote) = (folder, title);
        if (!_visiting) ClearFilter();
        BookChanged();
    }

    /// <summary>A menu above one of the buttons at the bottom. With its own letters: it would take those of the button, which are icons.</summary>
    ContextMenu MenuOf(object button) => new() { PlacementTarget = (UIElement)button, Placement = System.Windows.Controls.Primitives.PlacementMode.Top, FontFamily = FontFamily, FontSize = FontSize };

    void AddFileMenu(object sender, RoutedEventArgs e)
    {
        var menu = MenuOf(sender);
        menu.Add(L.T("Nuovo file…"), "", () => Files.New(this), "\uE710");
        menu.Add(L.T("Apri file…"), "Ctrl+O", () => Files.Open(this), "\uE8E5");
        menu.IsOpen = true;
    }

    void PdfClick(object sender, RoutedEventArgs e) { if (_note != null) _ = Export.Ask(this, _note); }
    void PrintClick(object sender, RoutedEventArgs e) { if (_note != null) _ = Export.Print(this, _note); }

    void ExportMenu(object sender, RoutedEventArgs e)
    {
        var menu = MenuOf(sender);
        menu.Add(L.T("Esporta tutto in PDF…"), "", () => _ = Export.Ask(this, true), "\uEA90");
        menu.Add(L.T("Esporta tutto in HTML…"), "", () => _ = Export.Ask(this, false), "\uE774").ToolTip = L.T("Una sola pagina con tutte le note e le immagini, da aprire in qualsiasi browser");
        if (App.Settings.Tabs.Count > 1)
        {
            menu.Items.Add(Ui.Divider());
            string tip = L.T("Un solo documento, con un capitolo per ogni linguetta");
            menu.Add(L.T("Esporta tutti i file in PDF…"), "", () => _ = Export.Ask(this, true, true), "\uEA90").ToolTip = tip;
            menu.Add(L.T("Esporta tutti i file in HTML…"), "", () => _ = Export.Ask(this, false, true), "\uE774").ToolTip = tip;
        }
        menu.IsOpen = true;
    }

    /// <summary>What the tabs do, for when the window has no room for them.</summary>
    void RecentMenu(object sender, RoutedEventArgs e)
    {
        var menu = MenuOf(sender);
        menu.Section(L.T("File aperto"));
        FileCommands(menu, App.Settings.File);
        menu.Section(L.T("File recenti"));
        foreach (var f in App.Settings.Recent.ToList())
        {
            bool open = f == App.Settings.File;
            var i = menu.Add(RecentName(f), "", () => { if (!open) Files.Switch(f); }, open ? "\uE73E" : "\uE8A5");
            (i.ToolTip, i.IsChecked) = (f, open);
            if (open) i.FontWeight = FontWeights.SemiBold;
        }
        if (App.Settings.Recent.Count > 1) menu.Items.Add(ForgetMenu());
        menu.IsOpen = true;
    }

    internal static string RecentName(string f)
    {
        bool same = App.Settings.Recent.Count(x => Path.GetFileName(x) == Path.GetFileName(f)) > 1; // same name: tell them apart by folder
        return Path.GetFileNameWithoutExtension(f) + (same ? "  (" + Path.GetFileName(Path.GetDirectoryName(f)) + ")" : "");
    }

    /// <summary>Takes files off the list of the recent ones. The files stay where they are; the open one cannot leave.</summary>
    MenuItem ForgetMenu()
    {
        var forget = new MenuItem { Header = L.T("Togli dall'elenco"), Icon = Ui.Sign("\uE738") };
        foreach (var f in App.Settings.Recent.ToList())
        {
            var i = forget.Add(RecentName(f), "", () => Forget(f));
            bool open = f == App.Settings.File;
            i.IsEnabled = !open;
            i.ToolTip = f + "\n" + (open ? L.T("È il file aperto: per toglierlo aprine prima un altro") : L.T("Il file non viene cancellato"));
            ToolTipService.SetShowOnDisabled(i, true);
        }
        return forget;
    }

    /// <summary>The notebook changed outside the editor (load, sync, merge).</summary>
    public void BookChanged()
    {
        RefreshFiles();
        FileName.Text = Path.GetFileNameWithoutExtension(App.Store.FilePath);
        FileName.ToolTip = App.Store.FilePath;
        if (!App.Store.Available)
            ShowBar(L.T("Non trovo il file delle note: {0}. Se è su OneDrive, forse non è ancora sincronizzato.", App.Store.FilePath),
                (L.T("Scegli file…"), () => Files.Open(this)), (L.T("Crealo"), () => { HideBar(); App.Current.OpenStore(App.Store.FilePath, true); }));
        if (_note != null && Book.FolderOf(_note) != null)
        {
            if (Editor.Text != _note.Body && Notebook.ToFile(Editor.Text) != Notebook.ToFile(_note.Body)) Editor.UpdateText(_note.Body);
        }
        else
        {
            var all = Book.Folders.OrderBy(f => Notebook.ZoneOf(f.Name)).SelectMany(f => f.Notes.Select(n => (f, n))).ToList();
            string title = _note?.Title ?? App.Settings.LastNote;
            Open(all.Find(p => p.n.Title == title && p.f.Name == App.Settings.LastFolder).n ?? all.FirstOrDefault().n);
        }
        RestoreFolders();
        RefreshTags();
        RefreshTree();
        CheckCopies();
    }

    public void Open(Note? note)
    {
        _loading = true;
        _note = note;
        if (note != null && Book.FolderOf(note) is { } home)
        {
            _lastNote[home] = note;
            if (_folder != null) { _folder = home; ShowSection(); }
        }
        TitleBox.Text = note?.Title ?? "";
        Editor.SetText(note?.Body ?? "");
        EditorHint.Visibility = Editor.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        NotePanel.Visibility = note != null ? Visibility.Visible : Visibility.Collapsed;
        Empty.Visibility = note == null && App.Store.Available ? Visibility.Visible : Visibility.Collapsed;
        _loading = false;
        ShowMarks();
    }

    void TitleChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading || _note == null) return;
        _note.Title = Notebook.CleanTitle(TitleBox.Text);
        App.Current.Touch();
        RowOf(_note)?.Build();
    }

    // ---------- links between notes ----------

    (Note Note, string Old)? _renaming;

    /// <summary>After a rename, the [[links]] that pointed to the note follow it.</summary>
    void UpdateLinks()
    {
        if (_renaming is not { } r) return;
        _renaming = null;
        string now = r.Note.Title;
        if (now == r.Old || now == "" || r.Old == "" || now.IndexOfAny(['[', ']', '|']) >= 0 || Book.FolderOf(r.Note) is not { } home || Notebook.ZoneOf(home.Name) == Zone.Trash) return; // links never lead to the trash
        if (Book.NotesIn(Zone.Active).Concat(Book.NotesIn(Zone.Archive)).Any(n => n.Title.Equals(r.Old, StringComparison.CurrentCultureIgnoreCase))) return; // the old title is still in use
        var rx = new System.Text.RegularExpressions.Regex(@"(?<=\[\[(?:[^\]\[|]+/)?)" + System.Text.RegularExpressions.Regex.Escape(r.Old) + @"(?=\]\]|\|[^\]\[]+\]\])", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        string oldSlug = "](#" + Notebook.Slug(r.Old) + ")", newSlug = "](#" + Notebook.Slug(now) + ")";
        bool any = false;
        foreach (var n in Book.Notes)
        {
            string body = rx.Replace(n.Body, _ => now).Replace(oldSlug, newSlug);
            if (body == n.Body) continue;
            any = true;
            n.Body = body;
            if (n == _note) Editor.UpdateText(body);
        }
        if (any) App.Current.Touch();
    }

    /// <summary>Opens a note and makes it visible in the list.</summary>
    void Show(Note n)
    {
        ClearFilter();
        if (Book.FolderOf(n) is { } f)
        {
            if (Notebook.ZoneOf(f.Name) == Zone.Archive) _view = View.Archive;
            Expand(f);
        }
        Open(n);
        RefreshTree();
    }

    public void FollowLink(string link)
    {
        if (Book.Find(link) is { } n) { Show(n); return; }
        if (link.StartsWith('#') && Editor.GoToHeading(link)) return;
        ShowBar(L.T("La nota “{0}” non esiste.", link), (L.T("Creala"), () =>
        {
            HideBar();
            NewNote(_note != null ? Book.FolderOf(_note) : null, link);
        }));
    }

    void TitleKey(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Down)) return;
        e.Handled = true;
        Editor.TextArea.Focus();
        Editor.CaretOffset = 0;
    }

    // ---------- commands ----------

    void Shortcuts(object sender, KeyEventArgs e)
    {
        var mod = Keyboard.Modifiers;
        if (mod == ModifierKeys.Control && e.Key == Key.N) NewNote(SelectedFolder);
        else if (mod == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.N) NewFolder();
        else if (mod == ModifierKeys.Control && e.Key == Key.O) Files.Open(this);
        else if (mod == ModifierKeys.Control && e.Key == Key.F) { Search.Focus(); Search.SelectAll(); }
        else if (mod == ModifierKeys.Control && e.Key == Key.R) Rename(Selected ?? _note);
        else if (mod == ModifierKeys.Control && e.Key == Key.S) App.Current.SaveNow();
        else if (mod == ModifierKeys.Control && e.Key == Key.P) { if (_note != null) _ = Export.Print(this, _note); }
        else return;
        e.Handled = true;
    }

    void NewNoteClick(object sender, RoutedEventArgs e) => NewNote(SelectedFolder);
    void NewFolderClick(object sender, RoutedEventArgs e) => NewFolder();

    void ClearFilter()
    {
        _tags.Clear();
        _view = View.All;
        Search.Text = "";
        RefreshTags();
    }

    public void NewNote(Folder? folder, string? title = null)
    {
        if (!App.Store.Available) return;
        ClearFilter();
        folder ??= Book.Need(L.T("Appunti"));
        var note = new Note { Title = title ?? L.T("Nuova nota") };
        folder.Notes.Insert(0, note);
        Expand(folder);
        App.Current.Touch();
        Open(note);
        RefreshTree();
        TitleBox.Focus();
        TitleBox.SelectAll();
    }

    void NewFolder() => NewFolder(null);

    void NewFolder(Folder? parent)
    {
        if (!App.Store.Available || Notice.Write(this, parent == null ? L.T("Nuova cartella") : L.T("Nuova sottocartella"), "", L.T("Crea"), "\uE8F4") is not { Length: > 0 } name) return;
        ClearFilter();
        if (Book.Folders.Find(x => x.Name == (parent == null ? name : parent.Name + "/" + name)) is { } known) { Expand(known); RefreshTree(known); return; }
        var f = parent == null ? Book.Need(name) : new Folder { Name = name };
        if (parent != null) { Book.Folders.Add(f); MoveFolder(f, parent); RefreshTree(f); return; }
        App.Current.Touch();
        RefreshTree(f);
    }

    void Rename(object? target)
    {
        if (target is Note n) { Open(n); if (!Unlock(n)) return; TitleBox.Focus(); TitleBox.SelectAll(); }
        else if (target is Folder f && _view == View.All && Notice.Write(this, L.T("Rinomina cartella"), Book.ShortName(f), L.T("Rinomina"), "\uE8AC") is { Length: > 0 } name)
        {
            KeepQuickFolder(() => Book.RenameFolder(f, name));
            App.Current.Touch();
            RefreshTree(f);
        }
    }

    /// <summary>The folder of quick notes stays the chosen one when its name or its parent's changes.</summary>
    static void KeepQuickFolder(Action change)
    {
        var quick = App.Settings.QuickFolder == "" || QuickWindow.Target != App.Settings.File ? null : Book.FindFolder(App.Settings.QuickFolder);
        change();
        if (quick == null || quick.Name == App.Settings.QuickFolder) return;
        App.Settings.QuickFolder = quick.Name;
        App.Settings.Save();
    }

    public void Delete(object? target)
    {
        int locked = target is Note one ? one.Locked ? 1 : 0 : target is Folder all ? Book.WithSubfolders(all).Sum(x => x.Notes.Count(n => n.Locked)) : 0;
        if (locked > 0 && !Notice.Ask(this, target is Note ? L.T("Eliminare una nota bloccata?") : L.T("Eliminare anche le note bloccate?"),
            target is Note named ? L.T("“{0}” ha il lucchetto.", OrElse(named.Title, L.T("Senza titolo"))) : L.T("Nella cartella ce ne sono {0}.", locked), L.T("Elimina"), "\uE72E", true)) return;
        if (target is Note n && Book.FolderOf(n) is { } folder)
        {
            int at = folder.Notes.IndexOf(n);
            if (Notebook.ZoneOf(folder.Name) == Zone.Trash) Book.Take(n); else Book.Send(n, Zone.Trash);
            AfterDelete(n);
            ShowBar(L.T("Nota “{0}” eliminata.", OrElse(n.Title, L.T("Senza titolo"))), (L.T("Annulla"), () =>
            {
                Book.Take(n);
                var back = Book.Folders.Contains(folder) ? folder : Book.Need(folder.Name); // the folder object may be gone after a sync
                back.Notes.Insert(Math.Min(at, back.Notes.Count), n);
                Restored(n);
            }));
        }
        else if (target is Folder f)
        {
            string path = FolderPath(f);
            var gone = Book.WithSubfolders(f).Select(x => (Folder: x, At: Book.Folders.IndexOf(x))).OrderBy(x => x.At).ToList();
            if (Notebook.ZoneOf(f.Name) == Zone.Trash) Book.Folders.RemoveAll(x => gone.Exists(g => g.Folder == x)); else Book.Send(f, Zone.Trash);
            AfterDelete(gone.Exists(g => g.Folder.Notes.Contains(_note!)) ? _note : null);
            ShowBar(L.T("Cartella “{0}” eliminata ({1} note).", path, gone.Sum(g => g.Folder.Notes.Count)), (L.T("Annulla"), () =>
            {
                foreach (var n in gone.SelectMany(g => g.Folder.Notes)) Book.Take(n);
                foreach (var (folder, at) in gone) Book.Folders.Insert(Math.Min(at, Book.Folders.Count), folder);
                Restored(gone.SelectMany(g => g.Folder.Notes).FirstOrDefault());
            }));
        }
    }

    void AfterDelete(Note? gone)
    {
        App.Current.Touch();
        if (gone == _note) Open(_folder != null && Book.Folders.Contains(_folder) ? _folder.Notes.FirstOrDefault() : Book.NotesIn(Zone.Active).FirstOrDefault());
        RefreshTags();
        RefreshTree();
    }

    void Restored(Note? n)
    {
        HideBar();
        App.Current.Touch();
        if (n != null) Open(n);
        RefreshTags();
        RefreshTree();
    }

    void MoveTo(Note n, Folder target, int index)
    {
        var from = Book.FolderOf(n);
        if (from == null) return;
        int old = from.Notes.IndexOf(n);
        if (from == target) from.Notes.RemoveAt(old); else Book.Take(n);
        if (from == target && old < index) index--;
        target.Notes.Insert(Math.Clamp(index, 0, target.Notes.Count), n);
        Expand(target);
        App.Current.Touch();
        RefreshTree();
    }

    void TreeKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete) Delete(sender == Tree ? (Tree.SelectedItem as TreeViewItem)?.Tag : (NoteList.SelectedItem as NoteItem)?.Note); // only what is seen
        else if (e.Key == Key.Enter && sender == NoteList) Editor.TextArea.Focus();
        else return;
        e.Handled = true;
    }

    void TreeRightClick(object sender, MouseButtonEventArgs e)
    {
        var item = Box(e.OriginalSource);
        var tag = TagAt(e.OriginalSource);
        var menu = new ContextMenu();
        if (item is ListBoxItem { DataContext: NoteItem found } && found.File != App.Settings.File)
        {
            e.Handled = true;
            if (Visit(found) is not { } there) return;
            (item, tag) = (null, there); // the list has been made again
        }
        if (item is TreeViewItem t) t.IsSelected = true; else if (item is ListBoxItem l) l.IsSelected = true;
        item?.Focus();
        switch (tag)
        {
            case Folder f when _view != View.All:
                menu.Add(L.T("Ripristina"), "", () => Send(f, Zone.Active));
                menu.Add(_view == View.Trash ? L.T("Elimina per sempre") : L.T("Elimina"), L.T("Canc"), () => Delete(f));
                break;
            case Folder f:
                menu.Add(L.T("Nuova nota"), "Ctrl+N", () => NewNote(f));
                var parent = Book.Parent(f);
                if (parent == null && f.Name != "") menu.Add(L.T("Nuova sottocartella"), "", () => NewFolder(f));
                menu.Add(L.T("Rinomina"), "Ctrl+R", () => Rename(f));
                var into = new MenuItem { Header = L.T("Sposta in") };
                if (parent != null) into.Add(L.T("Primo livello"), "", () => MoveFolder(f, null));
                foreach (var x in Book.In(Zone.Active).Where(x => x != parent && Book.CanMove(f, x))) into.Add(x.Name, "", () => MoveFolder(f, x));
                AddFiles(into, f);
                if (into.Items.Count > 0) menu.Items.Add(into);
                if (f.Notes.Count > 0 || Book.Subfolders(f).Count > 0) menu.Add(L.T("Archivia"), "", () => Send(f, Zone.Archive));
                menu.Add(L.T("Elimina"), L.T("Canc"), () => Delete(f));
                break;
            case Note n:
                var move = new MenuItem { Header = L.T("Sposta in") };
                foreach (var f in Book.In(Zone.Active).Where(f => !f.Notes.Contains(n))) move.Add(FolderPath(f), "", () => MoveTo(n, f, 0));
                if (!Book.Folders.Exists(f => f.Name == "")) move.Add(L.T("Senza cartella"), "", () => MoveTo(n, Book.Need(""), 0));
                var zone = Book.FolderOf(n) is { } home ? Notebook.ZoneOf(home.Name) : Zone.Active;
                if (zone == Zone.Active) AddFiles(move, n);
                if (move.Items.Count > 0) menu.Items.Add(move);
                menu.Add(L.T("Rinomina"), "Ctrl+R", () => Rename(n));
                menu.Items.Add(Ui.Divider());
                menu.Add(L.T("Esporta in PDF…"), "", () => _ = Export.Ask(this, n));
                menu.Add(L.T("Stampa…"), "Ctrl+P", () => _ = Export.Print(this, n));
                menu.Items.Add(Ui.Divider());
                if (zone == Zone.Active)
                {
                    menu.Add(n.Favorite ? L.T("Togli dai preferiti") : L.T("Aggiungi ai preferiti"), "", () => Star(n));
                    menu.Add(n.Locked ? L.T("Togli il lucchetto") : L.T("Metti il lucchetto"), "", () => ToggleLock(n));
                    menu.Items.Add(Ui.Divider());
                    menu.Add(L.T("Archivia"), "", () => Send(n, Zone.Archive));
                }
                else menu.Add(L.T("Ripristina"), "", () => Send(n, Zone.Active));
                menu.Add(zone == Zone.Trash ? L.T("Elimina per sempre") : L.T("Elimina"), L.T("Canc"), () => Delete(n));
                break;
            default:
                if (sender == NoteList) menu.Add(L.T("Nuova nota"), "Ctrl+N", () => NewNote(SelectedFolder)); else menu.Add(L.T("Nuova cartella"), "Ctrl+Shift+N", NewFolder);
                break;
        }
        menu.PlacementTarget = (UIElement)sender;
        menu.IsOpen = true;
        e.Handled = true;
    }

    // ---------- message bar ----------

    public void ShowBar(string text, params (string Label, Action Act)[] buttons) => ShowBar(false, text, buttons);

    /// <summary>Locked: about the padlock, in its own colour. The usual one is for what has been done and can be taken back.</summary>
    void ShowBar(bool locked, string text, params (string Label, Action Act)[] buttons)
    {
        _refusing = locked;
        Bar.SetResourceReference(Border.BackgroundProperty, locked ? "BarLock" : "Bar");
        BarLock.Visibility = locked ? Visibility.Visible : Visibility.Collapsed;
        Bar.BeginAnimation(OpacityProperty, null);
        BarText.Text = text;
        BarButtons.Children.Clear();
        foreach (var (label, act) in buttons)
        {
            var b = new Button { Content = label, Margin = new Thickness(8, 0, 0, 0) };
            b.Click += (_, _) => act();
            BarButtons.Children.Add(b);
        }
        Bar.Visibility = Visibility.Visible;
        // It takes room from the bottom of the text, where one may be writing.
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () => { if (Editor.TextArea.IsKeyboardFocused) Editor.TextArea.Caret.BringCaretToView(); });
    }

    public void HideBar()
    {
        _refusing = false;
        Bar.Visibility = Visibility.Collapsed;
    }

    void BarCloseClick(object sender, RoutedEventArgs e) => HideBar();

    readonly HashSet<string> _ignoredCopies = [];

    public void CheckCopies()
    {
        if (!App.Store.Available || Bar.IsVisible) return;
        var copy = App.Store.ConflictCopies().FirstOrDefault(c => !_ignoredCopies.Contains(c) && !App.Settings.Recent.Contains(c, StringComparer.OrdinalIgnoreCase)); // a file opened on purpose is not a copy
        if (copy == null) return;
        _ignoredCopies.Add(copy);
        ShowBar(L.T("C'è un'altra copia delle note, forse creata da OneDrive: {0}. La unisco? Le note diverse vengono tenute entrambe e la copia va nel Cestino.", Path.GetFileName(copy)), (L.T("Unisci"), () =>
        {
            HideBar();
            try { App.Store.Absorb(copy); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ShowBar(e.Message); return; }
            if (App.Current.SaveNow()) Native.Recycle(copy);
            BookChanged();
        }));
    }

    void OpenSettings(object sender, RoutedEventArgs e)
    {
        var s = new SettingsWindow { Owner = this };
        s.ShowDialog();
        if (s.LanguageChanged) App.Current.ChangeLanguage();
    }

    /// <summary>The guide is a note like the others: made again when it has been deleted.</summary>
    void HelpClick(object sender, RoutedEventArgs e)
    {
        if (!App.Store.Available) return;
        var guide = Guide.In(Book, QuickWindow.Target == App.Settings.File ? App.Settings.QuickFolder : "", out bool changed);
        if (changed) App.Current.Touch();
        Show(guide);
    }
}
