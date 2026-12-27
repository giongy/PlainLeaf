using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace PlainLeaf;

/// <summary>The colours of files and sections: one after the other, so that neighbours differ.</summary>
static class Tint
{
    static readonly string[] Base = ["#7A4FB5", "#C2297A", "#1C86D1", "#00958C", "#5A9E1F", "#0F7A43", "#B07400", "#DB5A12", "#CC2B36", "#A3195B"];
    static Color Of(int i)
    {
        var c = (Color)ColorConverter.ConvertFromString(Base[i % Base.Length]);
        return Theme.Dark ? c * .9f + Colors.White * .1f : c; // lighter, to be seen on a dark panel
    }
    static SolidColorBrush Brush(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    public static Brush Solid(int i) => Brush(Of(i));
    public static Brush Soft(int i) { var c = Of(i); return Brush(Color.FromArgb(Theme.Dark ? (byte)70 : (byte)48, c.R, c.G, c.B)); }
    /// <summary>The panel with just a breath of the colour: behind the notes of a section.</summary>
    public static Brush Wash(int i)
    {
        Color side = ((SolidColorBrush)Theme.Get("Side")).Color, c = Of(i);
        byte Mix(byte a, byte b) => (byte)(a + (b - a) * .08); // on the bytes: the sums of Color are on light, and on a dark panel they weigh much more
        return Brush(Color.FromRgb(Mix(side.R, c.R), Mix(side.G, c.G), Mix(side.B, c.B)));
    }
    /// <summary>The ink of what is written on the full colour.</summary>
    public static Brush On => Brush(Theme.Dark ? Color.FromRgb(25, 23, 21) : Colors.White);
}

/// <summary>What a row of the notes shows. Sub: the folder, where notes of several ones are together. File: the one it is in, which while searching can be another than the open one.</summary>
public record NoteItem(Note Note, string Sub, int Colour, string File)
{
    public Brush Soft => Tint.Soft(Colour);
    public Brush Solid => Tint.Solid(Colour);

    /// <summary>On the first note of a file, how many were found there: its name goes above.</summary>
    public int Found { get; init; }

    /// <summary>What a screen reader says, and what typing in the list looks for.</summary>
    public override string ToString() => Note.Title == "" ? L.T("Senza titolo") : Note.Title;
}

/// <summary>A row of the notes, made when it comes into sight.</summary>
class NoteRow : Border
{
    public NoteRow() { DataContextChanged += (_, _) => Build(); Background = Brushes.Transparent; }

    public void Build()
    {
        if (DataContext is not NoteItem i) { Child = null; return; }
        var p = new DockPanel();
        if (i.Note.Favorite) { var star = new TextBlock { Text = "★", FontSize = 12, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }.Ink("Dim"); DockPanel.SetDock(star, Dock.Right); p.Children.Add(star); }
        if (i.Note.Locked) { var padlock = Ui.Sign("\uE72E"); (padlock.FontSize, padlock.Margin, padlock.VerticalAlignment) = (11, new Thickness(6, 0, 0, 0), VerticalAlignment.Center); DockPanel.SetDock(padlock, Dock.Right); p.Children.Add(padlock.Ink("Dim")); }
        var lines = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        lines.Children.Add(new TextBlock { Text = i.ToString(), TextTrimming = TextTrimming.CharacterEllipsis }.Ink("Fg"));
        if (i.Sub != "")
        {
            var sub = new DockPanel { Margin = new Thickness(0, 1, 0, 0) };
            sub.Children.Add(new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(2), Background = Tint.Solid(i.Colour), Margin = new Thickness(0, 1, 5, 0), VerticalAlignment = VerticalAlignment.Center });
            sub.Children.Add(new TextBlock { Text = i.Sub, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis }.Ink("Dim"));
            lines.Children.Add(sub);
        }
        p.Children.Add(lines);
        Child = p;
    }
}

/// <summary>The name of a file above what was found in it.</summary>
public class FileHead : Border
{
    public FileHead()
    {
        DataContextChanged += (_, _) => Build();
        MouseLeftButtonDown += (_, e) => e.Handled = true; // it is not the note below
        (Margin, Padding, Background) = (new Thickness(0, 6, 6, 2), new Thickness(2, 0, 8, 2), Brushes.Transparent);
    }

    void Build()
    {
        Visibility = DataContext is NoteItem { Found: > 0 } ? Visibility.Visible : Visibility.Collapsed;
        if (DataContext is not NoteItem { Found: > 0 and var found, File: var file }) { Child = null; return; }
        var icon = new TextBlock { Text = "\uE82D", FontFamily = Ui.Icons, FontSize = 13, Foreground = Tint.Solid(Math.Max(0, App.Settings.Tabs.IndexOf(file))), Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
        var count = new TextBlock { Text = found.ToString(), FontSize = 12, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }.Ink("Dim");
        DockPanel.SetDock(count, Dock.Right);
        Child = new DockPanel { Children = { icon, count, new TextBlock { Text = MainWindow.RecentName(file), FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis }.Ink("Fg") } };
        ToolTip = file;
    }
}

/// <summary>Three columns, as in OneNote: files, sections, notes.</summary>
public partial class MainWindow
{
    Folder? _folder; // the section whose notes are listed; null: all those of the view
    bool _tight;     // the window has no room for the wide sections
    readonly Dictionary<Folder, Note> _lastNote = [];
    readonly Dictionary<Folder, int> _colours = [];
    const double NarrowSections = 48, NarrowFiles = 40, WideFiles = 160, SmallestSections = 140, SmallestNotes = 116, BesideWide = 150; // the notes beside the narrow sections and the wide ones
    double _room = double.PositiveInfinity; // for the three columns together, once the toolbar has its own

    bool Narrow => App.Settings.SectionsNarrow || _tight;

    /// <summary>The files as wide as chosen when there is room, otherwise narrow, and in the smallest window hidden: they are also in the menu of the +.</summary>
    double FilesWidth
    {
        get
        {
            double free = _room - NarrowSections - SmallestNotes;
            return App.Settings.FilesWide && free >= WideFiles ? WideFiles : free >= NarrowFiles ? NarrowFiles : 0;
        }
    }

    // ---------- files ----------

    void Recolour()
    {
        RefreshFiles();
        RefreshTree();
    }

    void RefreshFiles()
    {
        var s = App.Settings;
        s.Tabs = s.Tabs.Select(t => s.Recent.Find(r => r.Equals(t, StringComparison.OrdinalIgnoreCase))).OfType<string>().Concat(s.Recent).Distinct().ToList(); // the order stays, whichever is opened
        double width = FilesWidth;
        bool wide = width == WideFiles;
        FilesCol.Width = new GridLength(width);
        RecentButton.Visibility = width == 0 ? Visibility.Visible : Visibility.Collapsed;
        var home = width == 0 ? SectionsFoot : FilesFoot;
        if (FileButtons.Parent != home) { ((Panel)FileButtons.Parent).Children.Remove(FileButtons); home.Children.Add(FileButtons); }
        FilesToggle.ToolTip = wide ? L.T("Restringi i file") : L.T("Allarga i file");
        FilesToggle.Named((string)FilesToggle.ToolTip);
        FilesPanel.Children.Clear();
        for (int i = 0; i < s.Tabs.Count; i++) FilesPanel.Children.Add(FileTab(s.Tabs[i], i, wide));
    }

    Border FileTab(string file, int colour, bool wide)
    {
        bool open = file == App.Settings.File;
        var text = new TextBlock { Text = RecentName(file), TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = open ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center };
        var tab = new Border { Cursor = Cursors.Hand, AllowDrop = true, ToolTip = file, Background = open && !wide ? Tint.Solid(colour) : open || !wide ? Tint.Soft(colour) : Brushes.Transparent };
        if (wide)
        {
            text.Ink("Fg");
            var icon = new TextBlock { Text = "\uE82D", FontFamily = Ui.Icons, FontSize = 15, Foreground = Tint.Solid(colour), Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
            tab.Child = new DockPanel { Children = { icon, text } };
            (tab.CornerRadius, tab.Padding, tab.Margin) = (Ui.Corner, new Thickness(8, 6, 8, 7), new Thickness(6, 0, 6, 2));
        }
        else
        {
            if (open) text.Foreground = Tint.On; else text.Ink("Fg");
            (text.FontFamily, text.FontSize, text.HorizontalAlignment) = (FontFamily, 12, HorizontalAlignment.Center);
            text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); // before it is turned: afterwards it would be cut to the shortest tab
            (text.Width, text.LayoutTransform) = (Math.Min(120, Math.Ceiling(text.DesiredSize.Width) + 1), new RotateTransform(-90));
            tab.Child = text;
            // The open one reaches the sections beside it, as the tab of a folder does.
            (tab.CornerRadius, tab.Padding, tab.Margin, tab.MinHeight) = (new CornerRadius(7, 0, 0, 7), new Thickness(0, 11, 0, 11), new Thickness(open ? 5 : 9, 0, 0, 4), 54);
        }
        tab.Named(RecentName(file));
        Point? down = null; // null: the button was not pressed here
        tab.MouseLeftButtonDown += (_, e) => down = e.GetPosition(this);
        tab.MouseLeftButtonUp += (_, _) => { bool click = down != null; down = null; if (click && file != App.Settings.File) Files.Switch(file); };
        tab.MouseMove += (_, e) => Drag(e);
        tab.MouseLeave += (_, e) => { Drag(e); down = null; };
        void Drag(MouseEventArgs e)
        {
            if (down is not { } from || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(this) - from).Length < 8) return;
            down = null;
            DragDrop.DoDragDrop(tab, new DataObject("PlainLeafTab", file), DragDropEffects.Move);
        }
        tab.DragOver += (_, e) =>
        {
            e.Handled = true;
            bool send = CanSendTo(file);
            e.Effects = send || e.Data.GetDataPresent("PlainLeafTab") ? DragDropEffects.Move : DragDropEffects.None;
            if (!send || _mark?.Target as string == file) return;
            Mark(null);
            _mark = DropMark.On(tab, file, true);
        };
        tab.DragLeave += (_, _) => Mark(null);
        tab.Drop += (_, e) =>
        {
            Mark(null);
            if (CanSendTo(file) && _dragged is { } sent) { e.Handled = true; Dispatcher.BeginInvoke(() => SendTo(file, sent)); return; } // once the drag is over: it may show a message
            if (e.Data.GetData("PlainLeafTab") is not string moved || moved == file) return;
            var tabs = App.Settings.Tabs;
            bool after = tabs.IndexOf(moved) < tabs.IndexOf(file);
            tabs.Remove(moved);
            tabs.Insert(tabs.IndexOf(file) + (after ? 1 : 0), moved);
            App.Settings.Save();
            RefreshFiles();
        };
        tab.MouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            var menu = new ContextMenu { PlacementTarget = tab };
            menu.Section(RecentName(file));
            FileCommands(menu, file);
            menu.Items.Add(Ui.Divider());
            menu.Add(L.T("Togli dall'elenco"), "", () => Forget(file), "\uE738").IsEnabled = file != App.Settings.File;
            menu.IsOpen = true;
        };
        return tab;
    }

    void FileCommands(ContextMenu menu, string file)
    {
        bool there = File.Exists(file);
        menu.Add(L.T("Rinomina"), "", () => Files.Rename(this, file), "\uE8AC").IsEnabled = there;
        var copy = menu.Add(L.T("Copia altrove…"), "", () => Files.CopyTo(this, file), "\uE8C8");
        (copy.IsEnabled, copy.ToolTip) = (there, L.T("Copia note e immagini in un altro posto e continua da lì"));
        menu.Add(L.T("Mostra nella cartella"), "", () => Files.Show(file), "\uE838").IsEnabled = there;
    }

    void Forget(string file)
    {
        App.Settings.Recent.Remove(file);
        App.Settings.Closed.Remove(file.ToLowerInvariant());
        App.Settings.Left.Remove(file.ToLowerInvariant());
        RefreshFiles();
        App.Settings.Save();
    }

    void FilesToggleClick(object sender, RoutedEventArgs e)
    {
        App.Settings.FilesWide = !App.Settings.FilesWide;
        RefreshFiles();
        KeepRoom();
    }

    // ---------- sections ----------

    void SectionsToggleClick(object sender, RoutedEventArgs e)
    {
        App.Settings.SectionsNarrow = !App.Settings.SectionsNarrow;
        LayoutSections();
        KeepRoom();
    }

    void SectionsResized(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
    {
        if (!Narrow) App.Settings.SectionsWidth = SecCol.ActualWidth;
        KeepRoom();
    }

    /// <summary>The most the wide sections may take, leaving some to the notes.</summary>
    double WidestSections => Math.Clamp(_room - FilesWidth - BesideWide, SmallestSections, 340);

    void LayoutSections()
    {
        bool narrow = Narrow;
        (SecCol.MinWidth, SecCol.MaxWidth) = narrow ? (NarrowSections, NarrowSections) : (SmallestSections, WidestSections);
        SecCol.Width = new GridLength(narrow ? NarrowSections : App.Settings.SectionsWidth);
        SideCol.MinWidth = narrow ? SmallestNotes : BesideWide;
        SecSplitter.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
        FileName.Visibility = NewFolderButton.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
        SectionsToggle.Content = narrow ? "\uE76C" : "\uE76B";
        SectionsToggle.HorizontalAlignment = narrow ? HorizontalAlignment.Center : HorizontalAlignment.Right;
        SectionsToggle.ToolTip = narrow ? L.T("Allarga le cartelle") : L.T("Restringi le cartelle");
        SectionsToggle.Named((string)SectionsToggle.ToolTip);
        SectionsToggle.Visibility = _tight ? Visibility.Hidden : Visibility.Visible; // it could do nothing
        RefreshTree();
        ShowSection();
    }

    /// <summary>The toolbar always stays on one row: when the window gets narrow the columns give way, then the window stops.</summary>
    void KeepRoom()
    {
        double inside = ((FrameworkElement)Content).ActualWidth, need = Format.Smallest + Format.Margin.Left + Format.Margin.Right;
        if (inside == 0) return;
        _room = inside - need;
        if (FilesCol.Width.Value != FilesWidth) RefreshFiles();
        FilesToggle.Visibility = _room - NarrowSections - SmallestNotes < WideFiles ? Visibility.Hidden : Visibility.Visible;
        bool tight = _room - FilesWidth - BesideWide < SmallestSections;
        if (tight != _tight) { _tight = tight; LayoutSections(); }
        else if (!Narrow) SecCol.MaxWidth = WidestSections;
        if (WindowState == WindowState.Normal) MinWidth = Math.Ceiling(NarrowSections + SmallestNotes + need + ActualWidth - inside);
        SideCol.MaxWidth = Math.Clamp(_room - FilesWidth - Math.Min(SecCol.Width.Value, SecCol.MaxWidth), SmallestNotes, 420);
    }

    static string Initials(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return "–";
        string first = First(words[0]);
        return words.Length > 1 ? first.ToUpper() + First(words[^1]).ToUpper() : first + First(words[0][first.Length..]);

        static string First(string s) => System.Globalization.StringInfo.GetNextTextElement(s); // an emoji is more than one char
    }

    FrameworkElement SectionHeader(Folder f, string name, int depth, bool narrow)
    {
        int colour = _colours.GetValueOrDefault(f);
        if (narrow)
            return new Border
            {
                Width = depth > 0 ? 26 : 32, Height = depth > 0 ? 20 : 24, Margin = new Thickness(depth > 0 ? 6 : 0, 0, 0, 0), CornerRadius = new CornerRadius(5), Background = depth > 0 ? Tint.Soft(colour) : Tint.Solid(colour), ToolTip = FolderPath(f) + "  (" + f.Notes.Count + ")",
                Child = depth > 0 ? Letters().Ink("Fg") : Letters()
            };
        var p = new DockPanel { Margin = new Thickness(0, 1, 0, 1), HorizontalAlignment = HorizontalAlignment.Left };
        p.SetBinding(MaxWidthProperty, new System.Windows.Data.Binding("ActualWidth") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(TreeView), 1), Converter = new Less(47 + 20 * depth) });
        p.Children.Add(new TextBlock { Text = "\uE8D5", FontFamily = Ui.Icons, FontSize = 15, Margin = new Thickness(0, 0, 8, 0), Foreground = Tint.Solid(colour), VerticalAlignment = VerticalAlignment.Center });
        var count = new TextBlock { Text = f.Notes.Count.ToString(), Margin = new Thickness(8, 0, 0, 0), FontSize = 12, VerticalAlignment = VerticalAlignment.Center }.Ink("Dim");
        DockPanel.SetDock(count, Dock.Right);
        p.Children.Add(count);
        p.Children.Add(new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis }.Ink("Fg"));
        return p;

        TextBlock Letters() => new() { Text = Initials(name), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Tint.On, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    }

    public void RefreshTree(object? select = null)
    {
        if (select is Folder chosen) _folder = chosen;
        if (_folder != null && (!Book.Folders.Contains(_folder) || Notebook.ZoneOf(_folder.Name) != ZoneOf(_view) || _folder.Name == "" || _view is View.Favorites or View.Loose)) _folder = null;
        if (select is Folder && _folder != null && (_note == null || !_folder.Notes.Contains(_note))) Open(LastOf(_folder));
        ShowMarks();

        Colour(Book, _colours);
        _loading = true;
        bool narrow = Narrow, zone = _view is View.Archive or View.Trash;
        double offset = Offset(Tree);
        Tree.Items.Clear();
        foreach (var f in Book.In(ZoneOf(_view)).Where(f => zone || f.Name != "" && Book.Parent(f) == null))
        {
            var item = Item(f, 0);
            Tree.Items.Add(item);
            if (!zone) foreach (var s in Book.Subfolders(f)) (narrow ? Tree.Items : item.Items).Add(Item(s, 1));
        }
        foreach (var (view, (_, _, _, count)) in _views) count.Text = NotesOf(view).Count() is > 0 and var c ? c.ToString() : "";
        PaintViews();
        Tree.UpdateLayout(); // items selected before they are laid out are ignored
        Scroller(Tree)?.ScrollToVerticalOffset(offset);
        if (_folder != null && Find(_folder) is { } found) { found.IsSelected = true; found.BringIntoView(); }
        _loading = false;
        RefreshNotes();

        TreeViewItem Item(Folder f, int depth)
        {
            string name = OrElse(zone ? Notebook.Origin(f.Name) : Book.ShortName(f), L.T("Senza cartella"));
            var i = new TreeViewItem { Padding = narrow ? new Thickness(0, 2, 0, 2) : Tight, Margin = narrow ? new Thickness(-13.5, 0, 0, 0) : default, Tag = f, IsExpanded = f.Expanded, Header = SectionHeader(f, name, depth, narrow) };
            i.Named(name);
            i.Expanded += (_, e) => { if (e.Source == i) f.Expanded = true; };
            i.Collapsed += (_, e) => { if (e.Source == i) f.Expanded = false; };
            return i;
        }
    }

    static void Colour(Notebook book, Dictionary<Folder, int> colours)
    {
        colours.Clear();
        int next = 0;
        foreach (var f in book.Folders.Where(f => Notebook.ZoneOf(f.Name) != Zone.Active || book.Parent(f) == null))
        {
            int c = colours[f] = Notebook.ZoneOf(f.Name) != Zone.Active && book.FindFolder(Notebook.Origin(f.Name)) is { } home && colours.TryGetValue(home, out int same) ? same : f.Name == "" ? 0 : next++;
            if (Notebook.ZoneOf(f.Name) == Zone.Active) foreach (var s in book.Subfolders(f)) colours[s] = c;
        }
    }

    Note? LastOf(Folder f) => _lastNote.TryGetValue(f, out var n) && f.Notes.Contains(n) ? n : f.Notes.FirstOrDefault();

    TreeViewItem? Find(object tag) => Under(Tree).FirstOrDefault(i => i.Tag == tag);
    static IEnumerable<TreeViewItem> Under(ItemsControl c) => c.Items.Cast<TreeViewItem>().SelectMany(i => Under(i).Prepend(i));

    static ScrollViewer? Scroller(DependencyObject o)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++)
            if (VisualTreeHelper.GetChild(o, i) is var c && (c as ScrollViewer ?? Scroller(c)) is { } s) return s;
        return null;
    }
    static double Offset(DependencyObject o) => Scroller(o)?.VerticalOffset ?? 0;

    void TreeSelected(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (_loading || Tree.SelectedItem is not TreeViewItem { Tag: Folder f }) return;
        if (_view is View.Favorites or View.Loose) _view = View.All; // the section with all its notes
        _folder = f;
        if (Filtering) ClearSearch(); // a section chosen while searching: the search is over
        if (_note == null || !f.Notes.Contains(_note)) Open(LastOf(f));
        PaintViews();
        RefreshNotes();
    }

    /// <summary>The section already chosen ends the search too, when clicked again.</summary>
    void TreeMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (Filtering && TagAt(e.OriginalSource) is Folder f && f == _folder) ClearSearch();
    }

    /// <summary>Marks the section of the open note, when the note was not chosen from there.</summary>
    void ShowSection()
    {
        if (_folder == null || Find(_folder) is not { IsSelected: false } item) return;
        bool loading = _loading;
        _loading = true;
        if (item.Parent is TreeViewItem parent) parent.IsExpanded = true;
        item.IsSelected = true;
        item.BringIntoView();
        _loading = loading;
    }

    void ClearSearch()
    {
        _tags.Clear();
        Search.Text = "";
        RefreshTags();
    }

    // ---------- notes ----------

    (View, Folder?, string, string) _listed; // what the list shows: anything else starts from the top

    void RefreshNotes()
    {
        bool loading = _loading, filtering = Filtering, mixed = filtering || _folder == null;
        var terms = Terms;
        var rows = new List<NoteItem>();
        if (filtering) ReadOthers();
        foreach (var (file, book, colours) in filtering ? Searched() : [(App.Settings.File, Book, _colours)])
        {
            int first = rows.Count;
            foreach (var f in book.In(ZoneOf(_view)))
            {
                if (!mixed && f != _folder || _view == View.Loose && f.Name != "") continue;
                string sub = mixed && _view != View.Loose ? OrElse(_view is View.Archive or View.Trash ? Notebook.Origin(f.Name) : FolderPath(f, book), L.T("Senza cartella")) : "";
                foreach (var n in f.Notes)
                    if ((_view != View.Favorites || n.Favorite) && (!filtering || Matches(f, n, terms))) rows.Add(new NoteItem(n, sub, colours.GetValueOrDefault(f), file));
            }
            if (filtering && App.Settings.Tabs.Count > 1 && rows.Count > first) rows[first] = rows[first] with { Found = rows.Count - first };
        }
        _loading = true;
        var listed = (_view, mixed ? null : _folder, Search.Text, string.Join(' ', _tags));
        double offset = listed == _listed ? Offset(NoteList) : 0;
        _listed = listed;
        bool focused = NoteList.IsKeyboardFocusWithin;
        NoteList.ItemsSource = rows;
        NoteList.SelectedItem = rows.Find(r => r.Note == _note);
        NoteList.UpdateLayout();
        Scroller(NoteList)?.ScrollToVerticalOffset(offset);
        if (NoteList.SelectedItem != null) NoteList.ScrollIntoView(NoteList.SelectedItem);
        if (focused && NoteList.SelectedItem != null) { NoteList.UpdateLayout(); (NoteList.ItemContainerGenerator.ContainerFromItem(NoteList.SelectedItem) as ListBoxItem)?.Focus(); } // the arrows go on from here
        _loading = loading;

        NotesHead.Visibility = filtering ? Visibility.Visible : Visibility.Collapsed;
        AlignNotes();
        bool section = !mixed;
        NotesWords.Text = string.Join("  ", _tags.Order().Select(t => "#" + t).Prepend(Search.Text.Trim()).Where(t => t != ""));
        NotesQuery.ToolTip = NotesWords.Text;
        // Light beside the wide sections, which already show what is chosen; beside their initials it is the only full name.
        NotesName.Text = filtering ? "" : section ? FolderPath(_folder!) : (string)_views[_view].Row.ToolTip;
        NotesName.ToolTip = filtering ? null : NotesName.Text;
        NotesName.Ink(Narrow ? "Fg" : "Dim").FontWeight = Narrow ? FontWeights.SemiBold : FontWeights.Normal;
        NotesCount.Text = rows.Count.ToString();
        if (section) (NotesPane.Background, NotesLine.Background) = (Tint.Wash(_colours.GetValueOrDefault(_folder!)), Tint.Soft(_colours.GetValueOrDefault(_folder!))); // on the wash the usual line cannot be seen
        else { NotesPane.SetResourceReference(Panel.BackgroundProperty, "Side"); NotesLine.SetResourceReference(Border.BackgroundProperty, "Line"); }
    }

    void SectionsHeadSized(object sender, SizeChangedEventArgs e) => AlignNotes();

    /// <summary>The name, the line and the first note are level with the switch, the line and the first of the wide sections; the tags take the room above, and push them down only when they need more.</summary>
    void AlignNotes() => NotesTop.MinHeight = Narrow ? 0 : Math.Max(0, SectionsHead.ActualHeight - NotesTop.Margin.Top - 42.5); // 42.5: the row with the name and the line

    NoteRow? RowOf(Note n)
    {
        return NoteList.Items.Cast<NoteItem>().FirstOrDefault(i => i.Note == n) is { } item && NoteList.ItemContainerGenerator.ContainerFromItem(item) is { } box ? Row(box) : null;

        static NoteRow? Row(DependencyObject o)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++)
                if (VisualTreeHelper.GetChild(o, i) is var c && (c as NoteRow ?? Row(c)) is { } r) return r;
            return null;
        }
    }

    void NoteSelected(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || NoteList.SelectedItem is not NoteItem i || i.Note == _note) return;
        if (i.File == App.Settings.File) Open(i.Note);
        else Dispatcher.BeginInvoke(() => { if (ReferenceEquals(NoteList.SelectedItem, i)) Visit(i); }); // it makes the list again: not from inside it
    }

    /// <summary>What the keyboard acts on.</summary>
    object? Selected => Tree.IsKeyboardFocusWithin && _folder != null ? _folder : _note;

    /// <summary>The section or note under the pointer.</summary>
    static object? TagAt(object source) => Box(source) switch { TreeViewItem t => t.Tag, ListBoxItem { DataContext: NoteItem i } => i.Note, _ => null };

    static Control? Box(object source)
    {
        var d = source as DependencyObject;
        while (d != null && d is not (TreeViewItem or ListBoxItem)) d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        return d as Control;
    }
}
