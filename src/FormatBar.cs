using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace SimpleNotes;

/// <summary>Formatting toolbar for a note. Its buttons never take the focus away from the text.</summary>
public sealed class FormatBar : WrapPanel
{
    NoteEditor _ed = null!;
    readonly TextBlock _heading = new() { Text = L.T("Testo"), FontSize = 13, FontWeight = FontWeights.SemiBold, MinWidth = 36, TextAlignment = TextAlignment.Center };
    readonly Dictionary<string, Border> _marks = [];
    static readonly FontFamily Icons = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    public void Attach(NoteEditor editor)
    {
        _ed = editor;
        Button(L.T("Vista"), new TextBlock { Text = L.T("Vista"), FontSize = 13 }, L.T("Formattata o Markdown"), b => Menu(b,
            (L.T("Formattata"), "", !_ed.Raw, () => _ed.Raw = false), ("Markdown", "", _ed.Raw, () => _ed.Raw = true)), true);
        Gap();
        Button(L.T("Titolo"), _heading, L.T("Titolo o testo normale"), b => Menu(b, Enumerable.Range(0, 5).Select(i =>
            (i == 0 ? L.T("Testo normale") : L.T("Titolo {0}", i), "Ctrl+" + i, _ed.HeadingLevel == i, (Action)(() => _ed.SetHeading(i)))).ToArray()), true);
        Button(L.T("Elenco"), Icon("\uE8FD"), L.T("Elenco"), b => Menu(b,
            (L.T("Elenco puntato"), "", false, () => _ed.ToggleList("- ")), (L.T("Elenco numerato"), "", false, () => _ed.ToggleList("1. ")),
            (L.T("Cose da fare"), "", false, () => _ed.ToggleList("- [ ] ")), (L.T("Citazione"), "", false, () => _ed.ToggleList("> "))), true);
        Gap();
        _marks["**"] = Button(L.T("Grassetto"), Icon("\uE8DD"), L.T("Grassetto (Ctrl+B)"), _ => _ed.Wrap("**"));
        _marks["*"] = Button(L.T("Corsivo"), Icon("\uE8DB"), L.T("Corsivo (Ctrl+I)"), _ => _ed.Wrap("*"));
        _marks["~~"] = Button(L.T("Barrato"), Icon("\uEDE0"), L.T("Barrato"), _ => _ed.Wrap("~~"));
        _marks["=="] = Button(L.T("Evidenzia"), Icon("\uE7E6"), L.T("Evidenzia (Ctrl+H)"), _ => _ed.Wrap("=="));
        _marks["`"] = Button(L.T("Codice"), Icon("\uE943"), L.T("Codice (Ctrl+E); con più righe selezionate, un blocco"), _ => _ed.Code());
        Gap();
        Button(L.T("Link"), Icon("\uE71B"), L.T("Link (Ctrl+K)"), _ => _ed.InsertLink());
        Button(L.T("Tabella"), Icon("\uE80A"), L.T("Inserisci tabella"), PickTable, true);
        Button(L.T("Pulisci formattazione"), Icon("\uE75C"), L.T("Pulisci formattazione"), _ => _ed.ClearFormatting());
        _ed.TextArea.Caret.PositionChanged += (_, _) => Update();
        _ed.TextChanged += (_, _) => Update();
        _ed.StateChanged += Update;
        Update();
    }

    static TextBlock Icon(string glyph) => new() { Text = glyph, FontFamily = Icons, FontSize = 15 };

    void Gap() => Children.Add(new Border { Width = 10 });

    Border Button(string name, TextBlock content, string tip, Action<Border> act, bool arrow = false)
    {
        content.SetResourceReference(TextBlock.ForegroundProperty, "Fg");
        content.VerticalAlignment = VerticalAlignment.Center;
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Children = { content } };
        if (arrow)
        {
            var a = new TextBlock { Text = "\uE70D", FontFamily = Icons, FontSize = 9, Margin = new Thickness(7, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            a.SetResourceReference(TextBlock.ForegroundProperty, "Dim");
            row.Children.Add(a);
        }
        var b = new Border { Child = row, Height = 32, MinWidth = 34, Padding = new Thickness(8, 0, 8, 0), Margin = new Thickness(1, 0, 1, 0), CornerRadius = new CornerRadius(5), Background = Brushes.Transparent, ToolTip = tip };
        System.Windows.Automation.AutomationProperties.SetName(b, name);
        b.MouseEnter += (_, _) => b.SetResourceReference(Border.BackgroundProperty, "Hover");
        b.MouseLeave += (_, _) => Paint(b);
        // Act on release: a popup opened while the button is still down closes at once.
        bool down = false;
        b.MouseLeftButtonDown += (_, e) => { e.Handled = true; down = true; };
        b.MouseLeave += (_, _) => down = false;
        b.MouseLeftButtonUp += (_, e) => { e.Handled = true; if (down) { down = false; act(b); } };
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
        {
            var i = new MenuItem { Header = text, InputGestureText = key, IsChecked = on };
            i.Click += (_, _) => { act(); _ed.TextArea.Focus(); };
            menu.Items.Add(i);
        }
        menu.IsOpen = true;
    }

    /// <summary>Choose the size by moving over a small grid.</summary>
    void PickTable(Border under)
    {
        if (_ed.InTableCell) return;
        const int cols = 8, rows = 7;
        var popup = new Popup { PlacementTarget = under, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true };
        var grid = new UniformGrid { Columns = cols, Rows = rows, Background = Brushes.Transparent };
        var label = new TextBlock { Text = L.T("Scegli la dimensione"), FontSize = 12, Margin = new Thickness(2, 6, 0, 0) };
        label.SetResourceReference(TextBlock.ForegroundProperty, "Dim");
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
        var box = new Border { Padding = new Thickness(8), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Child = new StackPanel { Children = { grid, label } } };
        box.SetResourceReference(Border.BackgroundProperty, "Popup");
        box.SetResourceReference(Border.BorderBrushProperty, "Line");
        popup.Child = box;
        popup.IsOpen = true;
    }
}
