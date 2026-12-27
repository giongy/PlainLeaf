using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.Rendering;

namespace PlainLeaf;

/// <summary>The menu opened by "/", and the list of the notes after "[[".</summary>
public sealed partial class NoteEditor
{
    sealed record SlashItem(string Label, string Keywords, string Insert, int Caret = -1);

    static SlashItem[] Items =>
    [
        new(L.T("Titolo {0}", 1), L.T("h1 • titolo • grande"), "# "),
        new(L.T("Titolo {0}", 2), L.T("h2 • titolo • sezione"), "## "),
        new(L.T("Titolo {0}", 3), L.T("h3 • titolo • paragrafo"), "### "),
        new(L.T("Elenco puntato"), L.T("lista • punti • ul"), "- "),
        new(L.T("Elenco numerato"), L.T("lista • numeri • ol"), "1. "),
        new(L.T("Cose da fare"), L.T("todo • attività • casella • spunta"), "- [ ] "),
        new(L.T("Tabella"), L.T("table • griglia • righe • colonne"), "{tab}"),
        new(L.T("Immagine"), L.T("foto • figura • screenshot"), "{img}"),
        new(L.T("Link a una nota"), L.T("collegamento • wikilink"), "[["),
        new(L.T("Citazione"), L.T("quote • nota"), "> "),
        new(L.T("Blocco di codice"), L.T("code • snippet"), "```\n\n```\n", 4),
        new(L.T("Linea divisoria"), L.T("separatore • hr"), "---\n"),
        new(L.T("Data di oggi"), L.T("oggi • giorno • date"), "{data}"),
    ];

    Popup? _popup; // made at the first use: every cell of a table is an editor, and few of them open it
    readonly StackPanel _menu = new();
    List<SlashItem> _shown = [];
    int _active, _dismissed = -1, _from;

    [GeneratedRegex(@"^\s*/([\p{L}\d ]{0,20})$")] private static partial Regex SlashRx();

    public bool SlashOpen => _popup is { IsOpen: true };

    void CloseMenu()
    {
        _linking = false;
        if (_popup != null) _popup.IsOpen = false;
    }

    Popup NewMenu()
    {
        var scroll = new ScrollViewer { Content = _menu, MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        var border = new Border { Width = 270, CornerRadius = Ui.PopupCorner, BorderThickness = new Thickness(1), Padding = new Thickness(5), Child = scroll };
        border.SetResourceReference(Border.BackgroundProperty, "Popup");
        border.SetResourceReference(Border.BorderBrushProperty, "Line");
        return new Popup { Child = border, PlacementTarget = TextArea.TextView, Placement = PlacementMode.Bottom, AllowsTransparency = true, StaysOpen = true };
    }

    string? SlashQuery()
    {
        var line = Document.GetLineByOffset(CaretOffset);
        if (IsCode(line.LineNumber) || line.Offset == _dismissed) return null;
        if (line.EndOffset != CaretOffset || line.Length > 25) return null;
        var m = SlashRx().Match(Document.GetText(line));
        _from = line.Offset;
        return m.Success ? m.Groups[1].Value.Trim() : null;
    }

    [GeneratedRegex(@"\[\[([^\]\[|]{0,60})$")] private static partial Regex LinkStartRx();

    /// <summary>After "[[": the notes whose title contains what has been typed.</summary>
    List<SlashItem> LinkItems()
    {
        var line = Document.GetLineByOffset(CaretOffset);
        if (IsCode(line.LineNumber) || line.Offset == _dismissed || App.Store == null) return [];
        var m = LinkStartRx().Match(Document.GetText(line.Offset, CaretOffset - line.Offset));
        if (!m.Success || !_linking && Rich.Spans(Document.GetText(line)).Exists(x => x.Mark == "link" && x.Start == m.Index)) return []; // a link already made
        _from = line.Offset + m.Index;
        string q = m.Groups[1].Value.Trim();
        // The link is already whole: there is nothing to suggest, and Enter must go to a new line.
        if (App.Store.Book.Find(q) != null && Document.GetText(CaretOffset, line.EndOffset - CaretOffset).StartsWith("]]", StringComparison.Ordinal)) return [];
        var all = App.Store.Book.In(Zone.Active).SelectMany(f => f.Notes.Select(n => (Folder: f.Name, Title: Notebook.OneLine(n.Title)))).Where(n => n.Title != "" && n.Title.IndexOfAny(['[', ']', '|']) < 0).ToList();
        var twice = all.GroupBy(n => n.Title, StringComparer.CurrentCultureIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        return all.Where(n => n.Title.Contains(q, StringComparison.CurrentCultureIgnoreCase)).OrderBy(n => !n.Title.StartsWith(q, StringComparison.CurrentCultureIgnoreCase)).Take(30)
            .Select(n => new SlashItem(n.Title, n.Folder == "" ? L.T("Senza cartella") : n.Folder, twice.Contains(n.Title) && n.Folder.IndexOfAny(['[', ']', '|']) < 0 && n.Folder != "" ? $"[[{n.Folder}/{n.Title}]]" : $"[[{n.Title}]]")).ToList();
    }

    void UpdateSlash()
    {
        if (_loading || Document == null || Locked) return;
        if (_dismissed >= 0 && (_dismissed > Document.TextLength || Document.GetLineByOffset(CaretOffset) is var l && (l.Offset != _dismissed || l.Length == 0))) _dismissed = -1;
        string? q = TextArea.IsKeyboardFocused && !_cell ? SlashQuery() : null;
        var shown = q == null ? (TextArea.IsKeyboardFocused ? LinkItems() : []) : Items.Where(i => (i.Label + " " + i.Keywords).Contains(q, StringComparison.CurrentCultureIgnoreCase)).ToList();
        if (shown.Count == 0) { CloseMenu(); return; }
        if (!shown.SequenceEqual(_shown) || !SlashOpen) _active = 0;
        _shown = shown;
        DrawMenu();
        var view = TextArea.TextView;
        view.EnsureVisualLines();
        var pos = view.GetVisualPosition(TextArea.Caret.Position, VisualYPosition.LineBottom) - view.ScrollOffset;
        _popup ??= NewMenu();
        _popup.PlacementRectangle = new Rect(pos.X, pos.Y - 24, 1, 26);
        _popup.IsOpen = true;
    }

    void DrawMenu()
    {
        _menu.Children.Clear();
        for (int i = 0; i < _shown.Count; i++)
        {
            var item = _shown[i];
            int index = i;
            var title = new TextBlock { Text = item.Label, FontWeight = FontWeights.SemiBold, FontSize = 13 }.Ink("Fg");
            var sub = new TextBlock { Text = item.Keywords, FontSize = 11, Margin = new Thickness(0, 2, 0, 0) }.Ink("Dim");
            var row = new Border { Padding = new Thickness(9, 6, 9, 7), CornerRadius = Ui.Corner, Cursor = Cursors.Hand, Background = Brushes.Transparent, Child = new StackPanel { Children = { title, sub } } };
            row.MouseMove += (_, _) => { if (_active != index) { _active = index; Mark(); } };
            row.MouseLeftButtonDown += (_, e) => { e.Handled = true; _active = index; RunSlash(); };
            _menu.Children.Add(row);
        }
        Mark();
    }

    void Mark()
    {
        for (int i = 0; i < _menu.Children.Count; i++)
        {
            var row = (Border)_menu.Children[i];
            if (i == _active) { row.SetResourceReference(Border.BackgroundProperty, "Hover"); row.BringIntoView(); }
            else row.Background = Brushes.Transparent;
        }
    }

    public bool SlashKey(Key key)
    {
        switch (key)
        {
            case Key.Down: _active = (_active + 1) % _shown.Count; Mark(); return true;
            case Key.Up: _active = (_active + _shown.Count - 1) % _shown.Count; Mark(); return true;
            case Key.Enter or Key.Tab: RunSlash(); return true;
            case Key.Escape when _linking && LinkLabel() is { Length: > 3 } label: // the words go back as they were
                CloseMenu();
                Document.Replace(_from, CaretOffset - _from + label.Length, label[1..^2]);
                return true;
            case Key.Escape when _opened != null: CloseMenu(); DropLink(true); return true;
            case Key.Escape: _dismissed = Document.GetLineByOffset(CaretOffset).Offset; CloseMenu(); return true;
            default: return false;
        }
    }

    void RunSlash()
    {
        var item = _shown[_active];
        CloseMenu();
        _opened = null;
        var line = Document.GetLineByOffset(CaretOffset);
        int at = _from, length = CaretOffset - at;
        if (item.Insert == "{tab}") { Document.Remove(at, length); InsertTable(3, 3); return; }
        if (item.Insert == "{img}") { Document.Remove(at, length); ChoosePicture(); return; }
        if (item.Insert.EndsWith("]]", StringComparison.Ordinal) && Document.GetText(CaretOffset, Math.Min(2, line.EndOffset - CaretOffset)) == "]]") length += 2;
        string insert = item.Insert;
        if (insert.EndsWith("]]", StringComparison.Ordinal) && LinkLabel() is { Length: > 0 } label)
        {
            length += label.Length;
            if (insert[2..] != label[1..]) insert = insert[..^2] + label;
        }
        string text = insert.Replace("{data}", DateTime.Now.ToString(L.T("dddd d MMMM yyyy"), L.Culture));
        Document.Replace(at, length, text);
        CaretOffset = at + (item.Caret >= 0 ? item.Caret : text.Length);
        TextArea.Focus();
    }
}
