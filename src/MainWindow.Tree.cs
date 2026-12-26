using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace PlainLeaf;

/// <summary>What the lists on the left show and do: views, tags, search, drag and drop. How they look: MainWindow.Columns.cs.</summary>
public partial class MainWindow
{
    // ---------- tree ----------

    static readonly Thickness Tight = new(4, 3, 4, 3); // rows of 24 pixels: those of Windows, 30, show too few folders

    static string OrElse(string s, string fallback) => s == "" ? fallback : s;

    sealed class Less(double by) : IValueConverter
    {
        public object Convert(object v, Type t, object p, System.Globalization.CultureInfo c) => Math.Max(0, (double)v - by);
        public object ConvertBack(object v, Type t, object p, System.Globalization.CultureInfo c) => throw new NotSupportedException();
    }

    // ---------- views: what the list shows ----------

    enum View { All, Favorites, Loose, Archive, Trash }
    View _view;
    readonly Dictionary<View, (Border Row, TextBlock Icon, TextBlock Name, TextBlock Count)> _views = [];

    void MakeViews()
    {
        void Make(View view, string glyph, string text, Panel to, string? brief = null)
        {
            var icon = new TextBlock { Text = glyph, FontFamily = Ui.Icons, FontSize = 14, VerticalAlignment = VerticalAlignment.Center }.Ink("Accent");
            var name = new TextBlock { Text = brief ?? text, Margin = new Thickness(9, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis }.Ink("Fg");
            var count = new TextBlock { FontSize = 12, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }.Ink("Dim");
            DockPanel.SetDock(count, Dock.Right);
            var row = new Border { Child = new DockPanel { Children = { icon, count, name } }, CornerRadius = Ui.Corner, Padding = new Thickness(10, 4, 10, 5), Cursor = Cursors.Hand, AllowDrop = true };
            row.Named(text);
            row.MouseEnter += (_, _) => { if (_view != view || _folder != null) row.SetResourceReference(Border.BackgroundProperty, row.Parent == ViewsSwitch && !Narrow ? "Sel" : "Hover"); };
            row.MouseLeave += (_, _) => PaintViews();
            row.MouseLeftButtonUp += (_, _) => Show(view);
            row.DragOver += (_, e) => { e.Effects = CanDrop(view) ? DragDropEffects.Move : DragDropEffects.None; e.Handled = true; if (CanDrop(view)) row.SetResourceReference(Border.BackgroundProperty, "Sel"); };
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
            _views[view] = (row, icon, name, count);
            row.ToolTip = text;
        }
        Make(View.All, "\uE8A9", L.T("Tutte le note"), ViewsSwitch, L.T("Tutte"));
        Make(View.Favorites, "\uE734", L.T("Preferiti"), ViewsSwitch);
        Make(View.Loose, "\uE7C3", L.T("Senza cartella"), ViewsTop);
        Make(View.Archive, "\uE7B8", L.T("Archivio"), ViewsBottom);
        Make(View.Trash, "\uE74D", L.T("Cestino"), ViewsBottom);
    }

    void PaintViews()
    {
        foreach (var (view, (row, icon, name, count)) in _views)
        {
            bool shown = view == _view && _folder == null, half = !Narrow && row.Parent == ViewsSwitch;
            if (shown) row.SetResourceReference(Border.BackgroundProperty, half ? "Bg" : "Sel"); else row.Background = Brushes.Transparent;
            name.Visibility = count.Visibility = Narrow ? Visibility.Collapsed : Visibility.Visible;
            icon.Visibility = half ? Visibility.Collapsed : Visibility.Visible;
            row.Padding = half ? new Thickness(8, 3, 8, 4) : new Thickness(Narrow ? 12 : 10, 4, 10, 5);
            if (row.Parent == ViewsSwitch) (name.Margin, name.FontWeight, count.Margin) = (default, shown ? FontWeights.SemiBold : FontWeights.Normal, new Thickness(5, 0, 0, 0));
        }
        // The two halves of a switch; one above the other where there is only room for the icons.
        var second = _views[View.Favorites].Row;
        Grid.SetRow(second, Narrow ? 1 : 0);
        Grid.SetColumn(second, Narrow ? 0 : 1);
        ViewsSecond.Width = Narrow ? new GridLength(0) : new GridLength(1.25, GridUnitType.Star); // the longer name
        (ViewsTrack.Margin, ViewsTrack.Padding) = Narrow ? (default, default) : (new Thickness(4, 0, 4, 2), new Thickness(2));
        if (Narrow) ViewsTrack.Background = Brushes.Transparent; else ViewsTrack.SetResourceReference(Border.BackgroundProperty, "Hover");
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
        _folder = null;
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
    static string FolderPath(Folder f, Notebook? book = null) => (book ??= Book).Parent(f) is { } p ? p.Name + " › " + book.ShortName(f) : OrElse(f.Name, L.T("Senza cartella"));

    static void Expand(Folder f)
    {
        f.Expanded = true;
        if (Book.Parent(f) is { } p) p.Expanded = true;
    }

    Store? _foldersOf; // the store whose folders are as they were left

    void RestoreFolders()
    {
        if (_foldersOf == App.Store || !App.Store.Available) return;
        _foldersOf = App.Store;
        _folder = _note == null ? null : Book.FolderOf(_note);
        if (App.Settings.Closed.TryGetValue(App.Store.FilePath.ToLowerInvariant(), out var closed))
            foreach (var f in Book.Folders) f.Expanded = !closed.Contains(f.Name);
    }

    void RememberFolders()
    {
        if (_foldersOf != App.Store) return; // never read: nothing to say about it
        var closed = App.Settings.Closed;
        closed[App.Store.FilePath.ToLowerInvariant()] = Book.Folders.Where(f => !f.Expanded).Select(f => f.Name).ToList();
        foreach (var gone in closed.Keys.Union(App.Settings.Left.Keys).Except(App.Settings.Recent.Select(r => r.ToLowerInvariant())).ToList()) { closed.Remove(gone); App.Settings.Left.Remove(gone); }
    }

    bool Filtering => Terms.Length > 0 || _tags.Count > 0;

    /// <summary>Where a new note goes.</summary>
    Folder? SelectedFolder => _view == View.Loose ? Book.Need("")
        : (_folder ?? (_note != null ? Book.FolderOf(_note) : null)) is { } f && Notebook.ZoneOf(f.Name) == Zone.Active ? f : Book.In(Zone.Active).FirstOrDefault();

    void RefreshTags()
    {
        var tags = Book.NotesIn(ZoneOf(_view)).SelectMany(n => Notebook.Tags(n.Body)).GroupBy(t => t).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => g.Key).ToList();
        tags.AddRange(_tags.Where(t => !tags.Contains(t) && _others.Values.Any(o => o.Tags.Contains(t))).Order().ToList()); // chosen in another file
        bool dropped = _tags.RemoveWhere(t => !tags.Contains(t)) > 0;
        string line = string.Join(" ", tags) + "|" + string.Join(" ", tags.Where(_tags.Contains));
        if (line == _tagLine) return;
        _tagLine = line;
        TagPanel.Children.Clear();
        foreach (var t in tags)
        {
            var text = new TextBlock { Text = "#" + t, FontSize = 12 }.Ink(_tags.Contains(t) ? "Bg" : "Accent");
            var chip = new Border { Child = text, CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 2, 8, 3), Margin = new Thickness(0, 2, 5, 2), Cursor = Cursors.Hand };
            chip.SetResourceReference(Border.BackgroundProperty, _tags.Contains(t) ? "Accent" : "Bg");
            chip.MouseLeftButtonUp += (_, _) => FilterTag(t);
            TagPanel.Children.Add(chip);
        }
        if (dropped) RefreshNotes();
    }

    /// <summary>Adds a tag to the ones chosen, or takes it away.</summary>
    void FilterTag(string tag)
    {
        if (!_tags.Remove(tag)) _tags.Add(tag);
        RefreshTags();
        RefreshNotes();
    }

    void SearchChanged(object sender, TextChangedEventArgs e)
    {
        SearchHint.Visibility = Search.Text == "" ? Visibility.Visible : Visibility.Collapsed;
        SearchClear.Visibility = Search.Text == "" ? Visibility.Collapsed : Visibility.Visible;
        Editor.Highlight = Terms;
        RefreshNotes();
    }

    /// <summary>The words and the tags: back to the notes of the section of the open one.</summary>
    void NotesCloseClick(object sender, RoutedEventArgs e)
    {
        ClearSearch();
        RefreshNotes();
    }

    void SearchClearClick(object sender, RoutedEventArgs e)
    {
        Search.Text = "";
        Search.Focus();
    }

    void SearchKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Search.Text = ""; Editor.TextArea.Focus(); e.Handled = true; }
        else if (e.Key is Key.Enter or Key.Down && NoteList.Items.Count > 0)
        {
            NoteList.SelectedIndex = 0;
            NoteList.UpdateLayout();
            (NoteList.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem)?.Focus();
            e.Handled = true;
        }
    }

    // ---------- drag & drop ----------

    Point _down;
    object? _pressed, _dragged; // dragged: only while it is, or something else dropped here, such as a tab, would move it

    void TreeMouseDown(object sender, MouseButtonEventArgs e)
    {
        _down = e.GetPosition(this);
        _pressed = TagAt(e.OriginalSource) is var tag && tag is Note n && Book.FolderOf(n) == null ? null : tag; // one of another file is not dragged: the click opens it
    }

    void TreeMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _pressed == null) return;
        var d = e.GetPosition(this) - _down;
        if (Math.Abs(d.X) < 6 && Math.Abs(d.Y) < 6) return;
        (_dragged, _pressed) = (_pressed, null);
        try { DragDrop.DoDragDrop((DependencyObject)sender, new DataObject("PlainLeaf", _dragged), DragDropEffects.Move); }
        finally { Mark(null); _dragged = null; }
    }

    /// <summary>Where a drop would go: inside a folder, or before a note or folder. Folder: the one that receives it (null: first level).</summary>
    readonly record struct Place(Folder? Folder, object? Before, object? Mark, bool Into);

    Place? PlaceAt(object sender, DragEventArgs e)
    {
        var item = Box(e.OriginalSource) as TreeViewItem;
        var target = TagAt(e.OriginalSource);
        if (ZoneOf(_view) != Zone.Active || _dragged == null || target == _dragged) return null;
        if (_dragged is Note)
            return target switch
            {
                Folder f => new Place(f, null, f, true),
                Note t when _folder != null && !Filtering && Book.FolderOf(t) is { } tf => new Place(tf, t, t, false),
                _ => null
            };
        if (sender != Tree) return null;
        var src = (Folder)_dragged;
        if (target == null) return new Place(null, null, null, false); // the empty space below: last, at the first level
        var dst = (Folder)target;
        if (dst == src || Book.Parent(dst) == src) return null;
        // The upper part of a folder means "before it", the rest "inside it".
        var header = (FrameworkElement)item!.Header;
        bool upper = e.GetPosition(header).Y < header.ActualHeight * .35;
        if (!upper && Book.CanMove(src, dst)) return new Place(dst, null, dst, true);
        var parent = Book.Parent(dst);
        return Book.CanMove(src, parent) ? new Place(parent, dst, dst, false) : null;
    }

    DropMark? _mark;

    void Mark(Place? place)
    {
        if (_mark is { } old) { if (place != null && old.Target == place.Value.Mark && old.Into == place.Value.Into) return; old.Remove(); _mark = null; }
        if (place?.Mark is { } tag && (tag is Note n ? RowOf(n) : Find(tag)?.Header as FrameworkElement) is { } header) _mark = DropMark.On(header, tag, place.Value.Into);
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
        var place = PlaceAt(sender, e);
        Mark(place);
        e.Effects = place != null ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    void TreeDragLeave(object sender, DragEventArgs e) => Mark(null);

    void TreeDrop(object sender, DragEventArgs e)
    {
        var place = PlaceAt(sender, e);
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
        RefreshTree();
    }
}
