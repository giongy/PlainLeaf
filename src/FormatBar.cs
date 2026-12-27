using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace PlainLeaf;

/// <summary>Formatting toolbar for a note. Its buttons never take the focus away from the text.</summary>
public sealed class FormatBar : WrapPanel
{
    NoteEditor _ed = null!;
    readonly TextBlock _heading = new() { Text = L.T("Testo"), FontSize = 13, FontWeight = FontWeights.SemiBold, MinWidth = 36, TextAlignment = TextAlignment.Center };
    readonly Dictionary<string, Border> _marks = [];
    /// <summary>What does not exist inside a table cell, with its usual tip.</summary>
    readonly List<(Border Button, string Tip)> _blocks = [];
    /// <summary>Under the highlighter, its colour.</summary>
    readonly Border _marker = new() { Width = 17, Height = 3, CornerRadius = new CornerRadius(1.5), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 3) };

    public void Attach(NoteEditor editor)
    {
        _ed = editor;
        ViewSwitch();
        Gap();
        var heading = Button(L.T("Titolo"), _heading, L.T("Titolo o testo normale"), b => Menu(b, Enumerable.Range(0, 5).Select(i =>
            (i == 0 ? L.T("Testo normale") : L.T("Titolo {0}", i), "Ctrl+" + i, _ed.HeadingLevel == i, (Action)(() => _ed.SetHeading(i)))).ToArray()), true);
        var list = Button(L.T("Elenco"), Icon("\uE8FD"), L.T("Elenco"), b => Menu(b,
            (L.T("Elenco puntato"), "", false, () => _ed.ToggleList("- ")), (L.T("Elenco numerato"), "", false, () => _ed.ToggleList("1. ")),
            (L.T("Cose da fare"), "", false, () => _ed.ToggleList("- [ ] ")), (L.T("Citazione"), "", false, () => _ed.ToggleList("> "))), true);
        Gap();
        _marks["**"] = Button(L.T("Grassetto"), Icon("\uE8DD"), L.T("Grassetto (Ctrl+B)"), _ => _ed.Wrap("**"));
        _marks["*"] = Button(L.T("Corsivo"), Icon("\uE8DB"), L.T("Corsivo (Ctrl+I)"), _ => _ed.Wrap("*"));
        _marks["~~"] = Button(L.T("Barrato"), Icon("\uEDE0"), L.T("Barrato"), _ => _ed.Wrap("~~"));
        _marks["=="] = Button(L.T("Evidenzia"), Icon("\uE7E6"), L.T("Evidenzia (Ctrl+H)"), _ => _ed.Wrap("=="));
        var pen = _marks["=="];
        var icon = pen.Child;
        pen.Child = null;
        pen.Child = new Grid { Children = { icon, _marker } };
        _colours = Button(L.T("Colore dell'evidenziatore"), new TextBlock { Text = "\uE70D", FontFamily = Ui.Icons, FontSize = 9 }, L.T("Colore dell'evidenziatore"), b =>
        {
            var menu = new ContextMenu { PlacementTarget = b, Placement = PlacementMode.Bottom };
            _ed.Focused.AddMarkers(menu); // the menu takes the focus: the cell must be known before
            menu.IsOpen = true;
        });
        _colours.MinWidth = 18;
        _marks["`"] = Button(L.T("Codice"), Icon("\uE943"), L.T("Codice (Ctrl+E); con più righe selezionate, un blocco"), _ => _ed.Code());
        Gap();
        Button(L.T("Link"), Icon("\uE71B"), L.T("Link (Ctrl+K)"), _ => _ed.InsertLink());
        Button(L.T("Link a una nota"), Icon("\uE8A5"), L.T("Link a una nota (Ctrl+Shift+K)"), _ => _ed.InsertNoteLink());
        var table = Button(L.T("Tabella"), Icon("\uE80A"), L.T("Inserisci tabella"), PickTable, true);
        var rule = Button(L.T("Linea divisoria"), Icon("\uE738"), L.T("Linea divisoria"), _ => _ed.InsertRule());
        Button(L.T("Pulisci formattazione"), Icon("\uE75C"), L.T("Pulisci formattazione"), _ => _ed.ClearFormatting());
        foreach (var b in new[] { heading, list, table, rule }) _blocks.Add((b, (string)b.ToolTip));
        _ed.TextArea.Caret.PositionChanged += (_, _) => Update();
        _ed.TextChanged += (_, _) => Update();
        _ed.StateChanged += Update;
        Update();
        _full = Natural(tight: false);
        Smallest = Natural(tight: true);
        Pack(false);
        SizeChanged += (_, _) => Pack(ActualWidth < _full);
    }

    double _full;
    bool _tight;
    readonly TextBlock _view = new() { Text = "Markdown", FontSize = 13 };

    /// <summary>The room all the buttons need to stay on one row, once they are packed.</summary>
    public double Smallest { get; private set; }

    double Natural(bool tight)
    {
        Pack(tight);
        double width = 2; // for the rounding of each button to whole pixels
        foreach (UIElement child in Children)
        {
            child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            width += Math.Ceiling(child.DesiredSize.Width);
        }
        return width;
    }

    /// <summary>In a narrow window the buttons come closer, or the last ones would go on a second row.</summary>
    void Pack(bool tight)
    {
        if (_tight == tight) return;
        _tight = tight;
        _view.Text = tight ? "MD" : "Markdown";
        foreach (Border b in Children)
            if (b.Child == null) b.Width = tight ? 2 : GapWidth;
            else
            {
                b.Padding = new Thickness(tight ? 4 : ButtonPadding, 0, tight ? 4 : ButtonPadding, 0);
                b.MinWidth = b == _colours ? 18 : tight ? 26 : ButtonWidth;
            }
    }

    const double GapWidth = 10, ButtonPadding = 8, ButtonWidth = 34;
    /// <summary>The arrow with the colours of the highlighter, narrower than the others.</summary>
    Border? _colours;
    /// <summary>It changes nothing in the note: it works on a locked one too.</summary>
    Border? _switch;

    /// <summary>On shows the plain Markdown, off the formatted text.</summary>
    void ViewSwitch()
    {
        var knob = new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(6), Margin = new Thickness(3) };
        var track = new Border { Child = knob, Width = 36, Height = 20, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Margin = new Thickness(8, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        var b = _switch = Button("Markdown", _view, L.T("Mostra il testo Markdown, con tutti i suoi segni"), _ =>
        {
            _ed.Raw = !_ed.Raw;
            _ed.TextArea.Focus();
        });
        ((StackPanel)b.Child).Children.Add(track);
        void Show()
        {
            knob.HorizontalAlignment = _ed.Raw ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            knob.SetResourceReference(Border.BackgroundProperty, _ed.Raw ? "Bg" : "Dim");
            track.SetResourceReference(Border.BorderBrushProperty, _ed.Raw ? "Accent" : "Dim");
            if (_ed.Raw) track.SetResourceReference(Border.BackgroundProperty, "Accent"); else track.Background = Brushes.Transparent;
        }
        _ed.StateChanged += Show;
        Show();
    }

    static TextBlock Icon(string glyph) => new() { Text = glyph, FontFamily = Ui.Icons, FontSize = 15 };

    void Gap() => Children.Add(new Border { Width = GapWidth });

    Border Button(string name, TextBlock content, string tip, Action<Border> act, bool arrow = false)
    {
        content.Ink("Fg");
        content.VerticalAlignment = VerticalAlignment.Center;
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Children = { content } };
        if (arrow)
        {
            var a = new TextBlock { Text = "\uE70D", FontFamily = Ui.Icons, FontSize = 9, Margin = new Thickness(7, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center }.Ink("Dim");
            row.Children.Add(a);
        }
        var b = new Border { Child = row, Height = 32, MinWidth = ButtonWidth, Padding = new Thickness(ButtonPadding, 0, ButtonPadding, 0), Margin = new Thickness(1, 0, 1, 0), CornerRadius = Ui.Corner, Background = Brushes.Transparent, ToolTip = tip };
        b.Named(name);
        b.MouseEnter += (_, _) => b.SetResourceReference(Border.BackgroundProperty, "Hover");
        b.MouseLeave += (_, _) => Paint(b);
        // Act on release: a popup opened while the button is still down closes at once.
        bool down = false;
        b.MouseLeftButtonDown += (_, e) => { e.Handled = true; down = true; };
        b.MouseLeave += (_, _) => down = false;
        b.MouseLeftButtonUp += (_, e) => { e.Handled = true; if (down) { down = false; if (b == _switch || !_ed.Refuse()) act(b); } };
        Children.Add(b);
        return b;
    }

    static void Paint(Border b)
    {
        if (b.Tag is true) b.SetResourceReference(Border.BackgroundProperty, "Hover");
        else b.Background = Brushes.Transparent;
    }

    void Update()
    {
        int level = _ed.HeadingLevel;
        _heading.Text = level == 0 ? L.T("Testo") : "H" + level;
        _marker.SetResourceReference(Border.BackgroundProperty, Markdown.MarkKey(App.Settings?.Marker ?? ""));
        bool cell = _ed.InTableCell;
        foreach (var (button, tip) in _blocks)
        {
            button.Opacity = cell || _ed.Locked ? .35 : 1;
            button.ToolTip = cell ? L.T("In una tabella non si può: Markdown ammette solo grassetto, colori e simili") : tip;
        }
        foreach (Border b in Children) if (b != _switch && !_blocks.Exists(x => x.Button == b)) b.Opacity = _ed.Locked ? .35 : 1;
        var on = _ed.MarksAtCaret();
        foreach (var (mark, b) in _marks)
        {
            b.Tag = on.Contains(mark);
            if (!b.IsMouseOver) Paint(b);
        }
    }

    void Menu(Border under, params (string Text, string Key, bool On, Action Act)[] items)
    {
        if (_ed.InTableCell) return; // titles, lists and tables do not exist inside a cell
        var menu = new ContextMenu { PlacementTarget = under, Placement = PlacementMode.Bottom };
        foreach (var (text, key, on, act) in items)
            menu.Add(text, key, () => { act(); _ed.TextArea.Focus(); }).IsChecked = on;
        menu.IsOpen = true;
    }

    /// <summary>Choose the size by moving over a small grid.</summary>
    void PickTable(Border under)
    {
        if (_ed.InTableCell) return;
        const int cols = 8, rows = 7;
        var popup = new Popup { PlacementTarget = under, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true };
        var grid = new UniformGrid { Columns = cols, Rows = rows, Background = Brushes.Transparent };
        var label = new TextBlock { Text = L.T("Scegli la dimensione"), FontSize = 12, Margin = new Thickness(2, 6, 0, 0) }.Ink("Dim");
        for (int i = 0; i < cols * rows; i++)
        {
            int r = i / cols + 1, c = i % cols + 1;
            var cell = new Border { Width = 20, Height = 20, BorderThickness = new Thickness(1), Margin = new Thickness(1), CornerRadius = new CornerRadius(2), Background = Brushes.Transparent, Tag = (r, c) };
            cell.SetResourceReference(Border.BorderBrushProperty, "Dim");
            cell.MouseEnter += (_, _) =>
            {
                label.Text = L.T("{0} colonne × {1} righe", c, r);
                foreach (Border x in grid.Children)
                {
                    var (xr, xc) = ((int, int))x.Tag;
                    if (xr <= r && xc <= c) x.SetResourceReference(Border.BackgroundProperty, "Accent");
                    else x.Background = Brushes.Transparent;
                }
            };
            cell.MouseLeftButtonUp += (_, _) => { popup.IsOpen = false; _ed.InsertTable(r, c); };
            grid.Children.Add(cell);
        }
        var box = new Border { Padding = new Thickness(8), CornerRadius = Ui.PopupCorner, BorderThickness = new Thickness(1), Child = new StackPanel { Children = { grid, label } } };
        box.SetResourceReference(Border.BackgroundProperty, "Popup");
        box.SetResourceReference(Border.BorderBrushProperty, "Line");
        popup.Child = box;
        popup.IsOpen = true;
    }
}
