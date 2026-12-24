using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace SimpleNotes;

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
        // The X keeps the program ready next to the clock; "Esci" in its menu really quits.
        e.Cancel = true;
        App.Current.SaveNow();
        RememberState();
        App.Settings.Save();
        if (System.Diagnostics.Debugger.IsAttached) Dispatcher.BeginInvoke(App.Current.Quit); // from VS Code: end the session
        else Hide();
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
        ClearFilter();
        BookChanged();
    }

    void FileMenu(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = FileButton, Placement = System.Windows.Controls.Primitives.PlacementMode.Top };
        void Add(string text, string key, Action act, string? tip = null, bool on = false)
        {
            var i = new MenuItem { Header = text.Replace("_", "__"), InputGestureText = key, ToolTip = tip, IsChecked = on };
            i.Click += (_, _) => act();
            menu.Items.Add(i);
        }
        Add(L.T("Nuovo file…"), "", () => Files.New(this));
        Add(L.T("Apri file…"), "Ctrl+O", () => Files.Open(this));
        Add(L.T("Copia altrove…"), "", () => Files.CopyTo(this), L.T("Copia note e immagini in un altro posto e continua da lì"));
        Add(L.T("Mostra nella cartella"), "", Files.ShowInFolder);
        menu.Items.Add(new Separator());
        foreach (var f in App.Settings.Recent.ToList())
        {
            bool same = App.Settings.Recent.Count(x => Path.GetFileName(x) == Path.GetFileName(f)) > 1; // same name: tell them apart by folder
            Add(Path.GetFileNameWithoutExtension(f) + (same ? "  (" + Path.GetFileName(Path.GetDirectoryName(f)) + ")" : ""), "", () => { if (f != App.Settings.File) Files.Switch(f); }, f, f == App.Settings.File);
        }
        menu.IsOpen = true;
    }

    /// <summary>The notebook changed outside the editor (load, sync, merge).</summary>
    public void BookChanged()
    {
        bool ok = App.Store.Available;
        FileButton.Content = Path.GetFileNameWithoutExtension(App.Store.FilePath);
        FileButton.ToolTip = App.Store.FilePath;
        if (!ok)
            ShowBar(L.T("Non trovo il file delle note: {0}. Se è su OneDrive, forse non è ancora sincronizzato.", App.Store.FilePath),
                (L.T("Scegli file…"), () => Files.Open(this)), (L.T("Crealo"), () => { HideBar(); App.Current.OpenStore(App.Store.FilePath, true); }));
        if (_note != null && Book.FolderOf(_note) != null)
        {
            if (Editor.Text != _note.Body && Notebook.ToFile(Editor.Text) != Notebook.ToFile(_note.Body)) Editor.UpdateText(_note.Body);
        }
        else
        {
            var all = Book.Folders.SelectMany(f => f.Notes.Select(n => (f, n))).ToList();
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
        _note.Title = Notebook.OneLine(TitleBox.Text);
        App.Current.Touch();
        if (Find(_note) is { } item) item.Header = NoteHeader(_note);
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
        if (Book.Folders.SelectMany(f => f.Notes).Any(n => n.Title.Equals(r.Old, StringComparison.CurrentCultureIgnoreCase))) return; // the old title is still in use
        var rx = new System.Text.RegularExpressions.Regex(@"(?<=\[\[(?:[^\]\[|/]+/)?)" + System.Text.RegularExpressions.Regex.Escape(r.Old) + @"(?=\]\]|\|[^\]\[]+\]\])", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        string oldSlug = "](#" + Notebook.Slug(r.Old) + ")", newSlug = "](#" + Notebook.Slug(now) + ")";
        bool any = false;
        foreach (var n in Book.Folders.SelectMany(f => f.Notes))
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
        var all = Book.Folders.SelectMany(f => f.Notes.Select(n => (F: f, N: n))).ToList();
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
            if (_tag != null || Search.Text != "") ClearFilter();
            if (Book.FolderOf(n) is { } f) f.Expanded = true;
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

    static FrameworkElement Header(string glyph, string text, bool bold, string extra = "")
    {
        var p = new DockPanel { Margin = new Thickness(0, 1, 0, 1), HorizontalAlignment = HorizontalAlignment.Left };
        // The items of a tree may grow without limit: hold them to its width, less their indent and the scroll bar.
        p.SetBinding(MaxWidthProperty, new Binding("ActualWidth") { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(TreeView), 1), Converter = new Less(bold ? 47 : 67) });
        var icon = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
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

    static FrameworkElement NoteHeader(Note n) => Header("\uE8A5", OrElse(n.Title, L.T("Senza titolo")), false);

    string[] Terms => Search.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    bool Matches(Folder f, Note n, string[] terms)
    {
        if (_tag != null && !Notebook.Tags(n.Body).Contains(_tag)) return false;
        return terms.All(t => n.Title.Contains(t, StringComparison.CurrentCultureIgnoreCase) || n.Body.Contains(t, StringComparison.CurrentCultureIgnoreCase) || f.Name.Contains(t, StringComparison.CurrentCultureIgnoreCase));
    }

    public void RefreshTree(object? select = null)
    {
        select ??= _note;
        var terms = Terms;
        bool filtering = terms.Length > 0 || _tag != null;
        _loading = true;
        Tree.Items.Clear();
        foreach (var f in Book.Folders)
        {
            var notes = f.Notes.Where(n => !filtering || Matches(f, n, terms)).ToList();
            if (filtering && notes.Count == 0) continue;
            var fi = new TreeViewItem { Tag = f, IsExpanded = filtering || f.Expanded, Header = Header("\uE8B7", OrElse(f.Name, L.T("Senza cartella")), true, notes.Count.ToString()) };
            System.Windows.Automation.AutomationProperties.SetName(fi, OrElse(f.Name, L.T("Senza cartella")));
            fi.Expanded += (_, e) => { if (e.Source == fi && !filtering) f.Expanded = true; };
            fi.Collapsed += (_, e) => { if (e.Source == fi && !filtering) f.Expanded = false; };
            foreach (var n in notes)
            {
                var ni = new TreeViewItem { Tag = n, Header = NoteHeader(n) };
                System.Windows.Automation.AutomationProperties.SetName(ni, OrElse(n.Title, L.T("Senza titolo")));
                fi.Items.Add(ni);
            }
            Tree.Items.Add(fi);
        }
        Tree.UpdateLayout(); // items selected before they are laid out are ignored
        if (select != null && Find(select) is { } item) { item.IsSelected = true; item.BringIntoView(); }
        _loading = false;
    }

    TreeViewItem? Find(object tag) => Tree.Items.Cast<TreeViewItem>().SelectMany(f => f.Items.Cast<TreeViewItem>().Prepend(f)).FirstOrDefault(i => i.Tag == tag);

    object? Selected => (Tree.SelectedItem as TreeViewItem)?.Tag;
    Folder? SelectedFolder => Selected as Folder ?? (_note != null ? Book.FolderOf(_note) : null) ?? Book.Folders.FirstOrDefault();

    void TreeSelected(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (!_loading && Selected is Note n && n != _note) Open(n);
    }

    void RefreshTags()
    {
        var tags = Book.Folders.SelectMany(f => f.Notes).SelectMany(n => Notebook.Tags(n.Body)).GroupBy(t => t).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => g.Key).ToList();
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
        else if (e.Key is Key.Enter or Key.Down && Tree.Items.Count > 0 && ((TreeViewItem)Tree.Items[0]!).Items.Count > 0)
        {
            var first = (TreeViewItem)((TreeViewItem)Tree.Items[0]!).Items[0]!;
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
        Search.Text = "";
        RefreshTags();
    }

    public void NewNote(Folder? folder, string? title = null)
    {
        if (!App.Store.Available) return;
        ClearFilter();
        if (folder == null) Book.Folders.Add(folder = new Folder { Name = L.T("Appunti") });
        var note = new Note { Title = title ?? L.T("Nuova nota") };
        folder.Notes.Insert(0, note);
        folder.Expanded = true;
        App.Current.Touch();
        Open(note);
        RefreshTree();
        TitleBox.Focus();
        TitleBox.SelectAll();
    }

    void NewFolder()
    {
        if (!App.Store.Available || Prompt.Ask(this, L.T("Nuova cartella"), "") is not { Length: > 0 } name) return;
        ClearFilter();
        var f = new Folder { Name = name };
        Book.Folders.Add(f);
        App.Current.Touch();
        RefreshTree(f);
    }

    void Rename(object? target)
    {
        if (target is Note n) { Open(n); TitleBox.Focus(); TitleBox.SelectAll(); }
        else if (target is Folder f && Prompt.Ask(this, L.T("Rinomina cartella"), f.Name) is { Length: > 0 } name)
        {
            f.Name = name;
            App.Current.Touch();
            RefreshTree(f);
        }
    }

    public void Delete(object? target)
    {
        if (target is Note n && Book.FolderOf(n) is { } folder)
        {
            int at = folder.Notes.IndexOf(n);
            folder.Notes.Remove(n);
            AfterDelete(n);
            ShowBar(L.T("Nota “{0}” eliminata.", OrElse(n.Title, L.T("Senza titolo"))), (L.T("Annulla"), () =>
            {
                // The folder object may be gone after a sync: look it up again.
                var back = Book.Folders.Contains(folder) ? folder : Book.Folders.Find(x => x.Name == folder.Name);
                if (back == null) Book.Folders.Add(back = new Folder { Name = folder.Name });
                back.Notes.Insert(Math.Min(at, back.Notes.Count), n);
                Restored(n);
            }));
        }
        else if (target is Folder f)
        {
            int at = Book.Folders.IndexOf(f);
            Book.Folders.Remove(f);
            AfterDelete(f.Notes.Contains(_note!) ? _note : null);
            ShowBar(L.T("Cartella “{0}” eliminata ({1} note).", OrElse(f.Name, L.T("Senza cartella")), f.Notes.Count), (L.T("Annulla"), () =>
            {
                Book.Folders.Insert(Math.Min(at, Book.Folders.Count), f);
                Restored(f.Notes.FirstOrDefault());
            }));
        }
    }

    void AfterDelete(Note? gone)
    {
        App.Current.Touch();
        if (gone != null && gone == _note) Open(Book.Folders.SelectMany(x => x.Notes).FirstOrDefault());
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
        from.Notes.RemoveAt(old);
        if (from == target && old < index) index--;
        target.Notes.Insert(Math.Clamp(index, 0, target.Notes.Count), n);
        target.Expanded = true;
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
        void Add(string text, string key, Action act, ItemsControl? to = null)
        {
            var i = new MenuItem { Header = text.Replace("_", "__"), InputGestureText = key };
            i.Click += (_, _) => act();
            (to ?? menu).Items.Add(i);
        }
        if (item != null) { item.IsSelected = true; item.Focus(); }
        switch (item?.Tag)
        {
            case Folder f:
                Add(L.T("Nuova nota"), "Ctrl+N", () => NewNote(f));
                Add(L.T("Rinomina"), "Ctrl+R", () => Rename(f));
                Add(L.T("Elimina"), L.T("Canc"), () => Delete(f));
                break;
            case Note n:
                Add(L.T("Rinomina"), "Ctrl+R", () => Rename(n));
                var move = new MenuItem { Header = L.T("Sposta in") };
                foreach (var f in Book.Folders.Where(f => !f.Notes.Contains(n))) Add(OrElse(f.Name, L.T("Senza cartella")), "", () => MoveTo(n, f, 0), move);
                if (move.Items.Count > 0) menu.Items.Add(move);
                Add(L.T("Elimina"), L.T("Canc"), () => Delete(n));
                break;
            default:
                Add(L.T("Nuova cartella"), "Ctrl+Shift+N", NewFolder);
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
        DragDrop.DoDragDrop(Tree, new DataObject("SimpleNotes", _dragged), DragDropEffects.Move);
        _dragged = null;
    }

    void TreeDragOver(object sender, DragEventArgs e)
    {
        e.Effects = _dragged != null && ItemAt(e.OriginalSource) != null ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    void TreeDrop(object sender, DragEventArgs e)
    {
        var target = ItemAt(e.OriginalSource)?.Tag;
        if (target == null || target == _dragged) return;
        if (_dragged is Note n)
        {
            if (target is Folder f) MoveTo(n, f, 0);
            else if (target is Note t && Book.FolderOf(t) is { } tf) MoveTo(n, tf, tf.Notes.IndexOf(t));
        }
        else if (_dragged is Folder src)
        {
            var dst = target as Folder ?? Book.FolderOf((Note)target);
            if (dst == null || dst == src) return;
            Book.Folders.Remove(src);
            Book.Folders.Insert(Book.Folders.IndexOf(dst), src);
            App.Current.Touch();
            RefreshTree(src);
        }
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
        if (s.ShowDialog() == true && App.Store.Available) { HideBar(); BookChanged(); }
        if (s.LanguageChanged) App.Current.ChangeLanguage();
    }

    HelpPopup? _help;
    void HelpClick(object sender, RoutedEventArgs e) => (_help ??= new HelpPopup(HelpButton)).Toggle(ActualHeight - 130);
}
