using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace PlainLeaf;

/// <summary>The list on the left: folders and notes, views, tags, drag and drop.</summary>
public partial class MainWindow
{
    // ---------- tree ----------

    static readonly Thickness Tight = new(4, 3, 4, 3); // rows of 24 pixels: those of Windows, 30, show too few folders

    static string OrElse(string s, string fallback) => s == "" ? fallback : s;

    static FrameworkElement Header(string glyph, string text, bool bold, int depth, string extra = "")
    {
        var p = new DockPanel { Margin = new Thickness(0, 1, 0, 1), HorizontalAlignment = HorizontalAlignment.Left };
        // The items of a tree may grow without limit: hold them to its width, less their indent and the scroll bar.
        p.SetBinding(MaxWidthProperty, new Binding("ActualWidth") { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(TreeView), 1), Converter = new Less((bold ? 47 : 67) + 20 * depth) });
        var icon = new TextBlock { Text = glyph, FontFamily = Ui.Icons, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center }.Ink(bold ? "Accent" : "Dim");
        var label = new TextBlock { Text = text, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis }.Ink("Fg");
        var count = new TextBlock { Text = extra, Margin = new Thickness(8, 0, 0, 0), FontSize = 12, VerticalAlignment = VerticalAlignment.Center }.Ink("Dim");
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
            var icon = new TextBlock { Text = glyph, FontFamily = Ui.Icons, FontSize = 14, VerticalAlignment = VerticalAlignment.Center }.Ink("Accent");
            var name = new TextBlock { Text = text, Margin = new Thickness(9, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis }.Ink("Fg");
            var count = new TextBlock { FontSize = 12, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }.Ink("Dim");
            DockPanel.SetDock(count, Dock.Right);
            var row = new Border { Child = new DockPanel { Children = { icon, count, name } }, CornerRadius = Ui.Corner, Padding = new Thickness(10, 4, 10, 5), Cursor = Cursors.Hand, AllowDrop = true };
            row.Named(text);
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
        if (_tags.Count > 0 && !Notebook.Tags(n.Body).Any(_tags.Contains)) return false;
        return terms.All(t => n.Title.Contains(t, StringComparison.CurrentCultureIgnoreCase) || n.Body.Contains(t, StringComparison.CurrentCultureIgnoreCase) || f.Name.Contains(t, StringComparison.CurrentCultureIgnoreCase));
    }

    /// <summary>"Casa › Bollette".</summary>
    static string FolderPath(Folder f) => Book.Parent(f) is { } p ? p.Name + " › " + Book.ShortName(f) : OrElse(f.Name, L.T("Senza cartella"));

    static void Expand(Folder f)
    {
        f.Expanded = true;
        if (Book.Parent(f) is { } p) p.Expanded = true;
    }

    /// <summary>Opens or closes all the folders of the view.</summary>
    void ExpandAll(bool open)
    {
        if (Filtering) // only what is in sight: without the filter the folders are as before
        {
            foreach (var i in Under(Tree).Where(i => i.Tag is Folder).ToList()) i.IsExpanded = open;
            return;
        }
        foreach (var f in Book.In(ZoneOf(_view))) f.Expanded = open;
        var select = Selected as Folder;
        if (!open && _view == View.All && select != null) select = Book.Parent(select) ?? select; // a subfolder is no longer in sight
        RefreshTree(select);
    }

    /// <summary>Some folder in sight is open: the button closes them all, otherwise it opens them.</summary>
    bool AnyOpen => Tree.Items.Cast<TreeViewItem>().Any(i => i.Tag is Folder && i.HasItems && i.IsExpanded);

    void FoldClick(object sender, RoutedEventArgs e) => ExpandAll(!AnyOpen);

    static readonly Geometry FoldAll = Geometry.Parse("M0,0 L4.5,4 L9,0 M0,14 L4.5,10 L9,14"), UnfoldAll = Geometry.Parse("M0,4.5 L4.5,0 L9,4.5 M0,8.5 L4.5,13 L9,8.5");

    void PaintFold()
    {
        bool open = AnyOpen;
        FoldButton.Visibility = Tree.Items.Cast<TreeViewItem>().Any(i => i.Tag is Folder) ? Visibility.Visible : Visibility.Hidden;
        FoldSign.Data = open ? FoldAll : UnfoldAll;
        string text = open ? L.T("Chiudi tutte le cartelle") : L.T("Apri tutte le cartelle");
        FoldButton.ToolTip = text;
        FoldButton.Named(text);
    }

    /// <summary>With more notes than this, a file never seen before opens with only the folder of the current note open.</summary>
    const int Many = 50;
    Store? _foldersOf; // the store whose folders are as they were left

    void RestoreFolders()
    {
        if (_foldersOf == App.Store || !App.Store.Available) return;
        _foldersOf = App.Store;
        if (App.Settings.Closed.TryGetValue(App.Store.FilePath.ToLowerInvariant(), out var closed))
            foreach (var f in Book.Folders) f.Expanded = !closed.Contains(f.Name);
        else if (Book.Notes.Count() > Many)
        {
            foreach (var f in Book.Folders) f.Expanded = false;
            if (_note != null && Book.FolderOf(_note) is { } home) Expand(home);
        }
    }

    void RememberFolders()
    {
        if (_foldersOf != App.Store) return; // never read: nothing to say about it
        var closed = App.Settings.Closed;
        closed[App.Store.FilePath.ToLowerInvariant()] = Book.Folders.Where(f => !f.Expanded).Select(f => f.Name).ToList();
        foreach (var gone in closed.Keys.Except(App.Settings.Recent.Select(r => r.ToLowerInvariant())).ToList()) closed.Remove(gone);
    }

    bool Filtering => Terms.Length > 0 || _tags.Count > 0;

    public void RefreshTree(object? select = null)
    {
        select ??= _note;
        var terms = Terms;
        bool filtering = Filtering;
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
                if (FolderItem(f, 0) is { } row) Tree.Items.Add(row.Item);
        foreach (var (view, (_, _, count)) in _views) count.Text = NotesOf(view).Count() is > 0 and var c ? c.ToString() : "";
        PaintViews();
        PaintFold();
        Tree.UpdateLayout(); // items selected before they are laid out are ignored
        if (select != null && Find(select) is { } found) { found.IsSelected = true; found.BringIntoView(); }
        _loading = false;

        // Subfolders come before the notes. Null when nothing inside matches the search.
        (TreeViewItem Item, int Count)? FolderItem(Folder f, int depth)
        {
            var subs = depth > 0 || _view != View.All ? [] : Book.Subfolders(f).Select(s => FolderItem(s, 1)).OfType<(TreeViewItem Item, int Count)>().ToList();
            var notes = f.Notes.Where(n => !filtering || Matches(f, n, terms)).ToList();
            if (filtering && notes.Count == 0 && subs.Count == 0) return null;
            string name = OrElse(_view == View.All ? Book.ShortName(f) : Notebook.Origin(f.Name), L.T("Senza cartella"));
            int count = notes.Count + subs.Sum(s => s.Count);
            var fi = new TreeViewItem { Padding = Tight, Margin = default, Tag = f, IsExpanded = filtering || f.Expanded, Header = Header("\uE8B7", name, true, depth, count.ToString()) };
            fi.Named(name);
            fi.Expanded += (_, e) => { if (e.Source != fi) return; Fill(fi); if (!filtering) f.Expanded = true; PaintFold(); };
            fi.Collapsed += (_, e) => { if (e.Source != fi) return; if (!filtering) f.Expanded = false; PaintFold(); };
            foreach (var s in subs) fi.Items.Add(s.Item);
            // A closed folder gets its notes when it is opened: with hundreds of them the list would be slow to make.
            if (fi.IsExpanded) AddNotes();
            else if (notes.Count > 0) fi.Items.Add(new TreeViewItem { Tag = (Action)AddNotes });
            return (fi, count);

            void AddNotes() { foreach (var n in notes) fi.Items.Add(NoteItem(n, depth)); }
        }

        static TreeViewItem NoteItem(Note n, int depth)
        {
            var ni = new TreeViewItem { Padding = Tight, Margin = default, Tag = n, Header = NoteHeader(n, depth) };
            ni.Named(OrElse(n.Title, L.T("Senza titolo")));
            return ni;
        }
    }

    TreeViewItem? Find(object tag) => Under(Tree).FirstOrDefault(i => i.Tag == tag);
    static IEnumerable<TreeViewItem> Under(ItemsControl c) => c.Items.Cast<TreeViewItem>().SelectMany(i => Under(i).Prepend(i));

    /// <summary>Puts the notes of a folder in place of the item that stood for them while it was closed.</summary>
    void Fill(TreeViewItem folder)
    {
        int last = folder.Items.Count - 1;
        if (last < 0 || folder.Items[last] is not TreeViewItem { Tag: Action addNotes }) return;
        folder.Items.RemoveAt(last);
        addNotes();
        if (Tree.SelectedItem != null || _note == null || folder.Items.Cast<TreeViewItem>().FirstOrDefault(i => i.Tag == _note) is not { } open) return;
        bool loading = _loading;
        _loading = true;
        open.IsSelected = true;
        _loading = loading;
    }

    /// <summary>The first note of the list, also inside a closed folder.</summary>
    TreeViewItem? FirstNote(ItemsControl c)
    {
        foreach (var i in c.Items.Cast<TreeViewItem>().ToList())
        {
            if (i.Tag is Note) return i;
            Fill(i);
            if (FirstNote(i) is { } found) return found;
        }
        return null;
    }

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
        bool dropped = _tags.RemoveWhere(t => !tags.Contains(t)) > 0;
        string line = string.Join(" ", tags) + "|" + string.Join(" ", tags.Where(_tags.Contains));
        if (line == _tagLine) return;
        _tagLine = line;
        TagPanel.Children.Clear();
        foreach (var t in tags)
        {
            var text = new TextBlock { Text = "#" + t, FontSize = 12 }.Ink(_tags.Contains(t) ? "Bg" : "Accent");
            var chip = new Border { Child = text, CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 2, 8, 3), Margin = new Thickness(0, 2, 5, 2), Cursor = Cursors.Hand };
            chip.SetResourceReference(Border.BackgroundProperty, _tags.Contains(t) ? "Accent" : "Hover");
            chip.MouseLeftButtonUp += (_, _) => FilterTag(t);
            TagPanel.Children.Add(chip);
        }
        if (dropped) RefreshTree();
    }

    /// <summary>Adds a tag to the ones chosen, or takes it away.</summary>
    void FilterTag(string tag)
    {
        if (!_tags.Remove(tag)) _tags.Add(tag);
        RefreshTags();
        RefreshTree();
    }

    void SearchChanged(object sender, TextChangedEventArgs e)
    {
        SearchHint.Visibility = Search.Text == "" ? Visibility.Visible : Visibility.Collapsed;
        SearchClear.Visibility = Search.Text == "" ? Visibility.Collapsed : Visibility.Visible;
        Editor.Highlight = Terms;
        RefreshTree();
    }

    void SearchClearClick(object sender, RoutedEventArgs e)
    {
        Search.Text = "";
        Search.Focus();
    }

    void SearchKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Search.Text = ""; Editor.TextArea.Focus(); e.Handled = true; }
        else if (e.Key is Key.Enter or Key.Down && FirstNote(Tree) is { } first)
        {
            for (var up = first.Parent as TreeViewItem; up != null; up = up.Parent as TreeViewItem) up.IsExpanded = true;
            Tree.UpdateLayout();
            first.IsSelected = true;
            first.Focus();
            e.Handled = true;
        }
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
}
