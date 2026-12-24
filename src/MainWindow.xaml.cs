using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace PlainLeaf;

public partial class MainWindow : Window
{
    static Notebook Book => App.Store.Book;
    Note? _note;
    bool _loading;
    string? _tag;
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
            _note.Body = Editor.Text;
            App.Current.Touch();
            _tagTimer.Stop();
            _tagTimer.Start();
        };
        Editor.TextChanged += (_, _) => EditorHint.Visibility = Editor.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Format.Attach(Editor);
        Editor.NoteLink += FollowLink;
        TitleBox.GotKeyboardFocus += (_, _) => _renaming = _note == null ? null : (_note, _note.Title);
        TitleBox.LostKeyboardFocus += (_, _) => UpdateLinks();
        _tagTimer.Tick += (_, _) => { _tagTimer.Stop(); RefreshTags(); };
        PreviewKeyDown += Shortcuts;
        MakeViews();
        Activated += (_, _) => App.Current.PullNow();
        Deactivated += (_, _) => App.Current.SaveNow();
        BookChanged();
    }

    bool _discarded;
    /// <summary>Really closes the window, to make it again in another language.</summary>
    public void Discard() { _discarded = true; Close(); }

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
        if (!r.IsEmpty) App.Settings.Window = [r.X, r.Y, r.Width, r.Height, SideCol.ActualWidth];
        if (_note != null) { App.Settings.LastNote = _note.Title; App.Settings.LastFolder = Book.FolderOf(_note)?.Name ?? ""; }
    }

    // ---------- content ----------

    /// <summary>Another notes file has been opened.</summary>
    public void FileChanged()
    {
        HideBar(); // its buttons, such as "Annulla", belong to the previous file
        _note = null; // before anything looks for it in the new file
        ClearFilter();
        BookChanged();
    }

    void FileMenu(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = FileButton, Placement = System.Windows.Controls.Primitives.PlacementMode.Top };
        menu.Add(L.T("Nuovo file…"), "", () => Files.New(this));
        menu.Add(L.T("Apri file…"), "Ctrl+O", () => Files.Open(this));
        menu.Add(L.T("Copia altrove…"), "", () => Files.CopyTo(this)).ToolTip = L.T("Copia note e immagini in un altro posto e continua da lì");
        menu.Add(L.T("Mostra nella cartella"), "", Files.ShowInFolder);
        menu.Items.Add(new Separator());
        foreach (var f in App.Settings.Recent.ToList())
        {
            bool same = App.Settings.Recent.Count(x => Path.GetFileName(x) == Path.GetFileName(f)) > 1; // same name: tell them apart by folder
            var i = menu.Add(Path.GetFileNameWithoutExtension(f) + (same ? "  (" + Path.GetFileName(Path.GetDirectoryName(f)) + ")" : ""), "", () => { if (f != App.Settings.File) Files.Switch(f); });
            (i.ToolTip, i.IsChecked) = (f, f == App.Settings.File);
        }
        menu.IsOpen = true;
    }

    /// <summary>The notebook changed outside the editor (load, sync, merge).</summary>
    public void BookChanged()
    {
        FileButton.Content = Path.GetFileNameWithoutExtension(App.Store.FilePath);
        FileButton.ToolTip = App.Store.FilePath;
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
        RefreshTags();
        RefreshTree();
        CheckCopies();
    }

    public void Open(Note? note)
    {
        _loading = true;
        _note = note;
        TitleBox.Text = note?.Title ?? "";
        Editor.SetText(note?.Body ?? "");
        EditorHint.Visibility = Editor.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        NotePanel.Visibility = note != null ? Visibility.Visible : Visibility.Collapsed;
        Empty.Visibility = note == null && App.Store.Available ? Visibility.Visible : Visibility.Collapsed;
        _loading = false;
    }

    void TitleChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading || _note == null) return;
        _note.Title = Notebook.OneLine(TitleBox.Text).TrimEnd(Notebook.Star, ' '); // at the end it would mark a favourite
        App.Current.Touch();
        if (Find(_note) is { } item) item.Header = NoteHeader(_note, item.Parent is not TreeViewItem folder ? -1 : folder.Parent is TreeViewItem ? 1 : 0);
    }

    // ---------- links between notes ----------

    (Note Note, string Old)? _renaming;

    /// <summary>After a rename, the [[links]] that pointed to the note follow it.</summary>
    void UpdateLinks()
    {
        if (_renaming is not { } r) return;
        _renaming = null;
        string now = r.Note.Title;
        if (now == r.Old || now == "" || r.Old == "" || now.IndexOfAny(['[', ']', '|']) >= 0 || Book.FolderOf(r.Note) == null) return;
        if (Book.Notes.Any(n => n.Title.Equals(r.Old, StringComparison.CurrentCultureIgnoreCase))) return; // the old title is still in use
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

    public static Note? FindNote(string link)
    {
        var all = Book.In(Zone.Active).Concat(Book.In(Zone.Archive)).SelectMany(f => f.Notes.Select(n => (F: f, N: n))).ToList();
        bool Is(string a, string b) => a.Equals(b, StringComparison.CurrentCultureIgnoreCase);
        if (link.StartsWith('#')) return all.Find(p => Notebook.Slug(p.N.Title) == link[1..].ToLowerInvariant()).N; // standard anchor
        return all.Find(p => Is(p.N.Title, link)).N
            ?? all.Find(p => Is(p.F.Name + "/" + p.N.Title, link)).N
            ?? all.Find(p => link.Contains('/') && Is(p.N.Title, link[(link.LastIndexOf('/') + 1)..])).N;
    }

    public void FollowLink(string link)
    {
        if (FindNote(link) is { } n)
        {
            ClearFilter();
            if (Book.FolderOf(n) is { } f)
            {
                if (Notebook.ZoneOf(f.Name) == Zone.Archive) _view = View.Archive;
                Expand(f);
            }
            Open(n);
            RefreshTree();
            return;
        }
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

    // ---------- tree ----------

    static string OrElse(string s, string fallback) => s == "" ? fallback : s;

    static FrameworkElement Header(string glyph, string text, bool bold, int depth, string extra = "")
    {
        var p = new DockPanel { Margin = new Thickness(0, 1, 0, 1), HorizontalAlignment = HorizontalAlignment.Left };
        // The items of a tree may grow without limit: hold them to its width, less their indent and the scroll bar.
        p.SetBinding(MaxWidthProperty, new Binding("ActualWidth") { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(TreeView), 1), Converter = new Less((bold ? 47 : 67) + 20 * depth) });
        var icon = new TextBlock { Text = glyph, FontFamily = Ui.Icons, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        icon.SetResourceReference(TextBlock.ForegroundProperty, bold ? "Accent" : "Dim");
        var label = new TextBlock { Text = text, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis };
        label.SetResourceReference(TextBlock.ForegroundProperty, "Fg");
        var count = new TextBlock { Text = extra, Margin = new Thickness(8, 0, 0, 0), FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        count.SetResourceReference(TextBlock.ForegroundProperty, "Dim");
        p.Children.Add(icon);
        DockPanel.SetDock(count, Dock.Right); // measured before the name: a long name is cut, the number stays
        p.Children.Add(count);
        p.Children.Add(label);
        return p;
    }

    sealed class Less(double by) : IValueConverter
    {
        public object Convert(object v, Type t, object p, System.Globalization.CultureInfo c) => Math.Max(0, (double)v - by);
        public object ConvertBack(object v, Type t, object p, System.Globalization.CultureInfo c) => throw new NotSupportedException();
    }

    static FrameworkElement NoteHeader(Note n, int depth) => Header("\uE8A5", OrElse(n.Title, L.T("Senza titolo")), false, depth, n.Favorite ? "★" : "");

    // ---------- views: what the list shows ----------

    enum View { All, Favorites, Loose, Archive, Trash }
    View _view;
    readonly Dictionary<View, (Border Row, TextBlock Name, TextBlock Count)> _views = [];

    void MakeViews()
    {
        void Make(View view, string glyph, string text, Panel to)
        {
            var icon = new TextBlock { Text = glyph, FontFamily = Ui.Icons, FontSize = 14, VerticalAlignment = VerticalAlignment.Center };
            icon.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
            var name = new TextBlock { Text = text, Margin = new Thickness(9, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            name.SetResourceReference(TextBlock.ForegroundProperty, "Fg");
            var count = new TextBlock { FontSize = 12, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            count.SetResourceReference(TextBlock.ForegroundProperty, "Dim");
            DockPanel.SetDock(count, Dock.Right);
            var row = new Border { Child = new DockPanel { Children = { icon, count, name } }, CornerRadius = new CornerRadius(5), Padding = new Thickness(10, 4, 10, 5), Cursor = Cursors.Hand, AllowDrop = true };
            System.Windows.Automation.AutomationProperties.SetName(row, text);
            row.MouseEnter += (_, _) => { if (_view != view) row.SetResourceReference(Border.BackgroundProperty, "Hover"); };
            row.MouseLeave += (_, _) => PaintViews();
            row.MouseLeftButtonUp += (_, _) => Show(view);
            row.DragOver += (_, e) => { e.Effects = CanDrop(view) ? DragDropEffects.Move : DragDropEffects.None; e.Handled = true; if (CanDrop(view)) row.SetResourceReference(Border.BackgroundProperty, "Hover"); };
            row.DragLeave += (_, _) => PaintViews();
            row.Drop += (_, e) => { e.Handled = true; if (CanDrop(view)) DropOn(view); PaintViews(); };
            if (view == View.Trash) row.MouseRightButtonUp += (_, e) =>
            {
                e.Handled = true;
                var menu = new ContextMenu { PlacementTarget = row };
                menu.Add(L.T("Svuota il cestino"), "", EmptyTrash).IsEnabled = Book.In(Zone.Trash).Any();
                menu.IsOpen = true;
            };
            to.Children.Add(row);
            _views[view] = (row, name, count);
            if (to == ViewsTop) row.ToolTip = text; // only an icon while it is not the one shown
        }
        Make(View.All, "\uE8A9", L.T("Tutte le note"), ViewsTop);
        Make(View.Favorites, "\uE734", L.T("Preferiti"), ViewsTop);
        Make(View.Loose, "\uE7C3", L.T("Senza cartella"), ViewsTop);
        Make(View.Archive, "\uE7B8", L.T("Archivio"), ViewsBottom);
        Make(View.Trash, "\uE74D", L.T("Cestino"), ViewsBottom);
    }

    void PaintViews()
    {
        foreach (var (view, (row, name, count)) in _views)
        {
            if (view == _view) row.SetResourceReference(Border.BackgroundProperty, "Sel"); else row.Background = Brushes.Transparent;
            if (row.Parent == ViewsTop) name.Visibility = count.Visibility = view == _view ? Visibility.Visible : Visibility.Collapsed;
        }
        _views[View.Loose].Row.Visibility = _view == View.Loose || NotesOf(View.Loose).Any() ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>The notes of a view. For all, archive and trash the list shows them inside their folders.</summary>
    static IEnumerable<Note> NotesOf(View view) => view switch
    {
        View.Favorites => Book.NotesIn(Zone.Active).Where(n => n.Favorite),
        View.Loose => Book.Folders.Where(f => f.Name == "").SelectMany(f => f.Notes),
        View.Archive => Book.NotesIn(Zone.Archive),
        View.Trash => Book.NotesIn(Zone.Trash),
        _ => Book.NotesIn(Zone.Active)
    };

    void Show(View view)
    {
        _view = view;
        RefreshTags();
        RefreshTree();
    }

    bool CanDrop(View view) => _dragged switch
    {
        Note n => view switch
        {
            View.Favorites => !n.Favorite,
            View.Loose => Book.FolderOf(n)?.Name != "",
            View.Archive or View.Trash => Book.FolderOf(n) is { } f && Notebook.ZoneOf(f.Name) != ZoneOf(view),
            _ => false
        },
        Folder f => view is View.Archive or View.Trash && Notebook.ZoneOf(f.Name) != ZoneOf(view),
        _ => false
    };

    static Zone ZoneOf(View view) => view switch { View.Archive => Zone.Archive, View.Trash => Zone.Trash, _ => Zone.Active };

    void DropOn(View view)
    {
        if (view == View.Trash) Delete(_dragged);
        else if (view == View.Archive) Send(_dragged, Zone.Archive);
        else if (_dragged is Note n) { if (view == View.Favorites) Star(n); else MoveTo(n, Book.Need(""), 0); }
    }

    void Star(Note n)
    {
        n.Favorite = !n.Favorite;
        App.Current.Touch();
        RefreshTree();
    }

    /// <summary>To the archive, or back where it was.</summary>
    void Send(object? target, Zone zone)
    {
        if (target is Note n) Book.Send(n, zone);
        else if (target is Folder f) Book.Send(f, zone);
        else return;
        App.Current.Touch();
        RefreshTags();
        RefreshTree();
    }

    void EmptyTrash()
    {
        int count = Book.NotesIn(Zone.Trash).Count();
        if (MessageBox.Show(this, L.T("Eliminare per sempre le note nel cestino ({0})?", count), "PlainLeaf", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        HideBar(); // its "Annulla" could be about one of these notes
        bool open = _note != null && Book.NotesIn(Zone.Trash).Contains(_note);
        Book.Folders.RemoveAll(f => Notebook.ZoneOf(f.Name) == Zone.Trash);
        AfterDelete(open ? _note : null);
    }

    string[] Terms => Search.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    bool Matches(Folder f, Note n, string[] terms)
    {
        if (_tag != null && !Notebook.Tags(n.Body).Contains(_tag)) return false;
        return terms.All(t => n.Title.Contains(t, StringComparison.CurrentCultureIgnoreCase) || n.Body.Contains(t, StringComparison.CurrentCultureIgnoreCase) || f.Name.Contains(t, StringComparison.CurrentCultureIgnoreCase));
    }

    /// <summary>"Casa › Bollette".</summary>
    static string FolderPath(Folder f) => Book.Parent(f) is { } p ? p.Name + " › " + Book.ShortName(f) : OrElse(f.Name, L.T("Senza cartella"));

    static void Expand(Folder f)
    {
        f.Expanded = true;
        if (Book.Parent(f) is { } p) p.Expanded = true;
    }

    public void RefreshTree(object? select = null)
    {
        select ??= _note;
        var terms = Terms;
        bool filtering = terms.Length > 0 || _tag != null;
        _loading = true;
        Tree.Items.Clear();
        if (_view is View.Favorites or View.Loose)
        {
            foreach (var n in NotesOf(_view))
                if (Book.FolderOf(n) is { } f && (!filtering || Matches(f, n, terms)))
                {
                    var item = NoteItem(n, -1);
                    item.ToolTip = FolderPath(f);
                    Tree.Items.Add(item);
                }
        }
        else
            foreach (var f in Book.In(ZoneOf(_view)).Where(f => _view != View.All || Book.Parent(f) == null))
                if (FolderItem(f, 0) is { } item) Tree.Items.Add(item);
        foreach (var (view, (_, _, count)) in _views) count.Text = NotesOf(view).Count() is > 0 and var c ? c.ToString() : "";
        PaintViews();
        Tree.UpdateLayout(); // items selected before they are laid out are ignored
        if (select != null && Find(select) is { } found) { found.IsSelected = true; found.BringIntoView(); }
        _loading = false;

        // Subfolders come before the notes. Null when nothing inside matches the search.
        TreeViewItem? FolderItem(Folder f, int depth)
        {
            var subs = depth > 0 || _view != View.All ? [] : Book.Subfolders(f).Select(s => FolderItem(s, 1)).OfType<TreeViewItem>().ToList();
            var notes = f.Notes.Where(n => !filtering || Matches(f, n, terms)).ToList();
            if (filtering && notes.Count == 0 && subs.Count == 0) return null;
            string name = OrElse(_view == View.All ? Book.ShortName(f) : Notebook.Origin(f.Name), L.T("Senza cartella"));
            int count = notes.Count + subs.Sum(s => s.Items.Count);
            var fi = new TreeViewItem { Tag = f, IsExpanded = filtering || f.Expanded, Header = Header("\uE8B7", name, true, depth, count.ToString()) };
            System.Windows.Automation.AutomationProperties.SetName(fi, name);
            fi.Expanded += (_, e) => { if (e.Source == fi && !filtering) f.Expanded = true; };
            fi.Collapsed += (_, e) => { if (e.Source == fi && !filtering) f.Expanded = false; };
            foreach (var s in subs) fi.Items.Add(s);
            foreach (var n in notes) fi.Items.Add(NoteItem(n, depth));
            return fi;
        }

        static TreeViewItem NoteItem(Note n, int depth)
        {
            var ni = new TreeViewItem { Tag = n, Header = NoteHeader(n, depth) };
            System.Windows.Automation.AutomationProperties.SetName(ni, OrElse(n.Title, L.T("Senza titolo")));
            return ni;
        }
    }

    TreeViewItem? Find(object tag) => Under(Tree).FirstOrDefault(i => i.Tag == tag);
    static IEnumerable<TreeViewItem> Under(ItemsControl c) => c.Items.Cast<TreeViewItem>().SelectMany(i => Under(i).Prepend(i));

    object? Selected => (Tree.SelectedItem as TreeViewItem)?.Tag;
    /// <summary>Where a new note goes.</summary>
    Folder? SelectedFolder => _view == View.Loose ? Book.Need("")
        : (Selected as Folder ?? (_note != null ? Book.FolderOf(_note) : null)) is { } f && Notebook.ZoneOf(f.Name) == Zone.Active ? f : Book.In(Zone.Active).FirstOrDefault();

    void TreeSelected(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (!_loading && Selected is Note n && n != _note) Open(n);
    }

    void RefreshTags()
    {
        var tags = Book.NotesIn(ZoneOf(_view)).SelectMany(n => Notebook.Tags(n.Body)).GroupBy(t => t).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => g.Key).ToList();
        bool dropped = _tag != null && !tags.Contains(_tag);
        if (dropped) _tag = null;
        string line = string.Join(" ", tags) + "|" + _tag;
        if (line == _tagLine) return;
        _tagLine = line;
        TagPanel.Children.Clear();
        foreach (var t in tags)
        {
            var text = new TextBlock { Text = "#" + t, FontSize = 12 };
            text.SetResourceReference(TextBlock.ForegroundProperty, t == _tag ? "Bg" : "Accent");
            var chip = new Border { Child = text, CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 2, 8, 3), Margin = new Thickness(0, 2, 5, 2), Cursor = Cursors.Hand };
            chip.SetResourceReference(Border.BackgroundProperty, t == _tag ? "Accent" : "Hover");
            chip.MouseLeftButtonUp += (_, _) => FilterTag(_tag == t ? null : t);
            TagPanel.Children.Add(chip);
        }
        if (dropped) RefreshTree();
    }

    public void FilterTag(string? tag)
    {
        _tag = tag;
        RefreshTags();
        RefreshTree();
    }

    void SearchChanged(object sender, TextChangedEventArgs e)
    {
        SearchHint.Visibility = Search.Text == "" ? Visibility.Visible : Visibility.Collapsed;
        Editor.Highlight = Terms;
        RefreshTree();
    }

    void SearchKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Search.Text = ""; Editor.TextArea.Focus(); e.Handled = true; }
        else if (e.Key is Key.Enter or Key.Down && Under(Tree).FirstOrDefault(i => i.Tag is Note) is { } first)
        {
            for (var up = first.Parent as TreeViewItem; up != null; up = up.Parent as TreeViewItem) up.IsExpanded = true;
            Tree.UpdateLayout();
            first.IsSelected = true;
            first.Focus();
            e.Handled = true;
        }
    }

    // ---------- commands ----------

    void Shortcuts(object sender, KeyEventArgs e)
    {
        var mod = Keyboard.Modifiers;
        if (e.Key == Key.Escape && _help is { IsOpen: true }) { _help.IsOpen = false; e.Handled = true; return; }
        if (mod == ModifierKeys.Control && e.Key == Key.N) NewNote(SelectedFolder);
        else if (mod == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.N) NewFolder();
        else if (mod == ModifierKeys.Control && e.Key == Key.O) Files.Open(this);
        else if (mod == ModifierKeys.Control && e.Key == Key.F) { Search.Focus(); Search.SelectAll(); }
        else if (mod == ModifierKeys.Control && e.Key == Key.R) Rename(Selected ?? _note);
        else if (mod == ModifierKeys.Control && e.Key == Key.S) App.Current.SaveNow();
        else return;
        e.Handled = true;
    }

    void NewNoteClick(object sender, RoutedEventArgs e) => NewNote(SelectedFolder);
    void NewFolderClick(object sender, RoutedEventArgs e) => NewFolder();

    void ClearFilter()
    {
        _tag = null;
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
        if (!App.Store.Available || Prompt.Ask(this, parent == null ? L.T("Nuova cartella") : L.T("Nuova sottocartella"), "") is not { Length: > 0 } name) return;
        ClearFilter();
        if (Book.Folders.Find(x => x.Name == (parent == null ? name : parent.Name + "/" + name)) is { } known) { Expand(known); RefreshTree(known); return; }
        var f = parent == null ? Book.Need(name) : new Folder { Name = name };
        if (parent != null) { Book.Folders.Add(f); MoveFolder(f, parent); return; }
        App.Current.Touch();
        RefreshTree(f);
    }

    void Rename(object? target)
    {
        if (target is Note n) { Open(n); TitleBox.Focus(); TitleBox.SelectAll(); }
        else if (target is Folder f && _view == View.All && Prompt.Ask(this, L.T("Rinomina cartella"), Book.ShortName(f)) is { Length: > 0 } name)
        {
            KeepQuickFolder(() => Book.RenameFolder(f, name));
            App.Current.Touch();
            RefreshTree(f);
        }
    }

    /// <summary>The folder of quick notes stays the chosen one when its name or its parent's changes.</summary>
    static void KeepQuickFolder(Action change)
    {
        var quick = App.Settings.QuickFolder == "" ? null : Book.FindFolder(App.Settings.QuickFolder);
        change();
        if (quick == null || quick.Name == App.Settings.QuickFolder) return;
        App.Settings.QuickFolder = quick.Name;
        App.Settings.Save();
    }

    public void Delete(object? target)
    {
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
        if (gone != null && gone == _note) Open(Book.NotesIn(Zone.Active).FirstOrDefault());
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
        if (e.Key == Key.Delete) Delete(Selected);
        else if (e.Key == Key.Enter && Selected is Note) Editor.TextArea.Focus();
        else return;
        e.Handled = true;
    }

    static TreeViewItem? ItemAt(object source)
    {
        var d = source as DependencyObject;
        while (d != null && d is not TreeViewItem) d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        return d as TreeViewItem;
    }

    void TreeRightClick(object sender, MouseButtonEventArgs e)
    {
        var item = ItemAt(e.OriginalSource);
        var menu = new ContextMenu();
        if (item != null) { item.IsSelected = true; item.Focus(); }
        switch (item?.Tag)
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
                if (into.Items.Count > 0) menu.Items.Add(into);
                if (f.Notes.Count > 0 || Book.Subfolders(f).Count > 0) menu.Add(L.T("Archivia"), "", () => Send(f, Zone.Archive));
                menu.Add(L.T("Elimina"), L.T("Canc"), () => Delete(f));
                break;
            case Note n:
                menu.Add(L.T("Rinomina"), "Ctrl+R", () => Rename(n));
                var move = new MenuItem { Header = L.T("Sposta in") };
                foreach (var f in Book.In(Zone.Active).Where(f => !f.Notes.Contains(n))) move.Add(FolderPath(f), "", () => MoveTo(n, f, 0));
                if (!Book.Folders.Exists(f => f.Name == "")) move.Add(L.T("Senza cartella"), "", () => MoveTo(n, Book.Need(""), 0));
                if (move.Items.Count > 0) menu.Items.Add(move);
                var zone = Book.FolderOf(n) is { } home ? Notebook.ZoneOf(home.Name) : Zone.Active;
                if (zone == Zone.Active)
                {
                    menu.Add(n.Favorite ? L.T("Togli dai preferiti") : L.T("Aggiungi ai preferiti"), "", () => Star(n));
                    menu.Add(L.T("Archivia"), "", () => Send(n, Zone.Archive));
                }
                else menu.Add(L.T("Ripristina"), "", () => Send(n, Zone.Active));
                menu.Add(zone == Zone.Trash ? L.T("Elimina per sempre") : L.T("Elimina"), L.T("Canc"), () => Delete(n));
                break;
            default:
                menu.Add(L.T("Nuova cartella"), "Ctrl+Shift+N", NewFolder);
                break;
        }
        menu.PlacementTarget = Tree;
        menu.IsOpen = true;
        e.Handled = true;
    }

    // ---------- drag & drop ----------

    Point _down;
    object? _dragged;

    void TreeMouseDown(object sender, MouseButtonEventArgs e)
    {
        _down = e.GetPosition(Tree);
        _dragged = ItemAt(e.OriginalSource)?.Tag;
    }

    void TreeMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _dragged == null) return;
        var d = e.GetPosition(Tree) - _down;
        if (Math.Abs(d.X) < 6 && Math.Abs(d.Y) < 6) return;
        DragDrop.DoDragDrop(Tree, new DataObject("PlainLeaf", _dragged), DragDropEffects.Move);
        Mark(null);
        _dragged = null;
    }

    /// <summary>Where a drop would go: inside a folder, or before a note or folder. Folder: the one that receives it (null: first level).</summary>
    readonly record struct Place(Folder? Folder, object? Before, object? Mark, bool Into);

    Place? PlaceAt(DragEventArgs e)
    {
        var item = ItemAt(e.OriginalSource);
        var target = item?.Tag;
        if (_view != View.All || _dragged == null || target == _dragged) return null;
        if (_dragged is Note)
            return target switch
            {
                Folder f => new Place(f, null, f, true),
                Note t when Book.FolderOf(t) is { } tf => new Place(tf, t, t, false),
                _ => null
            };
        var src = (Folder)_dragged;
        if (target == null) return new Place(null, null, null, false); // the empty space below: last, at the first level
        bool onNote = target is Note;
        var dst = target as Folder ?? Book.FolderOf((Note)target)!;
        if (dst == src || Book.Parent(dst) == src) return null;
        // The upper part of a folder means "before it", the rest "inside it".
        var header = (FrameworkElement)item!.Header;
        bool upper = !onNote && e.GetPosition(header).Y < header.ActualHeight * .35;
        if (!upper && Book.CanMove(src, dst)) return new Place(dst, null, dst, true);
        var parent = Book.Parent(dst);
        return Book.CanMove(src, parent) ? new Place(parent, dst, dst, false) : null;
    }

    DropMark? _mark;

    void Mark(Place? place)
    {
        if (_mark is { } old) { if (place != null && old.Target == place.Value.Mark && old.Into == place.Value.Into) return; old.Remove(); _mark = null; }
        if (place?.Mark is { } tag && Find(tag)?.Header is FrameworkElement header) _mark = DropMark.On(header, tag, place.Value.Into);
    }

    /// <summary>Line above an item, or frame around the folder that will receive what is being dragged.</summary>
    sealed class DropMark : System.Windows.Documents.Adorner
    {
        public object Target;
        public bool Into;
        System.Windows.Documents.AdornerLayer? _layer;

        DropMark(UIElement on, object tag, bool into) : base(on) { Target = tag; Into = into; IsHitTestVisible = false; }

        public static DropMark On(FrameworkElement header, object tag, bool into)
        {
            var mark = new DropMark(header, tag, into) { _layer = System.Windows.Documents.AdornerLayer.GetAdornerLayer(header) };
            mark._layer?.Add(mark);
            return mark;
        }

        public void Remove() => _layer?.Remove(this);

        protected override void OnRender(DrawingContext dc)
        {
            var pen = new Pen(Theme.Get("Accent"), 2);
            var size = AdornedElement.RenderSize;
            if (Into) dc.DrawRoundedRectangle(null, pen, new Rect(-5, -3, size.Width + 12, size.Height + 6), 5, 5);
            else dc.DrawLine(pen, new Point(-4, -4), new Point(Math.Max(size.Width, 120), -4));
        }
    }

    void TreeDragOver(object sender, DragEventArgs e)
    {
        var place = PlaceAt(e);
        Mark(place);
        e.Effects = place != null ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    void TreeDragLeave(object sender, DragEventArgs e) => Mark(null);

    void TreeDrop(object sender, DragEventArgs e)
    {
        var place = PlaceAt(e);
        Mark(null);
        if (place is not { } p) return;
        e.Handled = true;
        if (_dragged is Note n) MoveTo(n, p.Folder!, p.Before is Note t ? p.Folder!.Notes.IndexOf(t) : 0);
        else if (_dragged is Folder f) MoveFolder(f, p.Folder, p.Before as Folder);
    }

    void MoveFolder(Folder f, Folder? parent, Folder? before = null)
    {
        bool moved = false;
        KeepQuickFolder(() => moved = Book.MoveFolder(f, parent, before));
        if (!moved) return;
        if (parent != null) parent.Expanded = true;
        App.Current.Touch();
        RefreshTree(f);
    }

    // ---------- message bar ----------

    public void ShowBar(string text, params (string Label, Action Act)[] buttons)
    {
        BarText.Text = text;
        BarButtons.Children.Clear();
        foreach (var (label, act) in buttons)
        {
            var b = new Button { Content = label, Margin = new Thickness(8, 0, 0, 0) };
            b.Click += (_, _) => act();
            BarButtons.Children.Add(b);
        }
        Bar.Visibility = Visibility.Visible;
    }

    public void HideBar() => Bar.Visibility = Visibility.Collapsed;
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

    HelpPopup? _help;
    void HelpClick(object sender, RoutedEventArgs e) => (_help ??= new HelpPopup(HelpButton)).Toggle(ActualHeight - 130);
}
