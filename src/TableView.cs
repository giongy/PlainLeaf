using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SimpleNotes;

/// <summary>A Markdown table shown as an editable grid.</summary>
public sealed partial class TableView : StackPanel
{
    readonly List<List<string>> _rows = [];
    readonly List<string> _aligns = [];
    readonly List<List<NoteEditor>> _boxes = [];
    readonly Grid _grid = new();
    bool _loading;
    int _row, _col;

    public string Markdown { get; private set; } = "";
    public event Action<TableView>? Edited;
    public event Action<TableView>? Deleted;
    /// <summary>Keyboard focus wants to go back to the text after the table.</summary>
    public event Action<TableView>? Leave;
    /// <summary>The same, towards the text before the table.</summary>
    public event Action<TableView>? LeaveUp;
    /// <summary>Ctrl+click on a [[link]] inside a cell.</summary>
    public event Action<string>? NoteLink;
    /// <summary>The caret moved in a cell, or the focus came or went.</summary>
    public event Action? CellStateChanged;

    public NoteEditor? FocusedCell => _boxes.SelectMany(r => r).FirstOrDefault(b => b.TextArea.IsKeyboardFocused);

    string[] _highlight = [];
    public string[] Highlight { get => _highlight; set { _highlight = value; foreach (var b in _boxes.SelectMany(r => r)) b.Highlight = value; } }

    double _available = 600;
    /// <summary>Width the grid may take; wider content wraps inside the cells.</summary>
    public double Available
    {
        get => _available;
        set { if (Math.Abs(_available - value) > .5) { _available = value; Fit(); } }
    }

    [GeneratedRegex(@"^\s*\|?\s*:?-+:?\s*(\|\s*:?-+:?\s*)*\|?\s*$")]
    private static partial Regex DelimiterRx();

    public static bool IsStart(string header, string delimiter) =>
        header.TrimStart().StartsWith('|') && delimiter.TrimStart().StartsWith('|') && DelimiterRx().IsMatch(delimiter)
        && Split(header).Count == Split(delimiter).Count;

    static List<string> Split(string line)
    {
        line = line.Trim();
        if (line.StartsWith('|')) line = line[1..];
        var cells = new List<string>();
        var sb = new StringBuilder();
        bool closed = false;
        for (int i = 0; i < line.Length; i++)
        {
            closed = false;
            if (line[i] == '\\' && i + 1 < line.Length && line[i + 1] == '|') { sb.Append('|'); i++; }
            else if (line[i] == '|') { cells.Add(sb.ToString().Trim()); sb.Clear(); closed = true; }
            else sb.Append(line[i]);
        }
        if (!closed) cells.Add(sb.ToString().Trim());
        return cells;
    }

    public TableView(string markdown)
    {
        Margin = new Thickness(0, 6, 0, 2);
        HorizontalAlignment = HorizontalAlignment.Left;
        Cursor = Cursors.Arrow;
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Opacity = 0, Margin = new Thickness(0, 3, 0, 0) };
        void Button(string text, string tip, Action act)
        {
            var b = new TextBlock { Text = text, ToolTip = tip, FontSize = 12, Padding = new Thickness(6, 2, 6, 2), Cursor = Cursors.Hand, Background = Brushes.Transparent };
            b.SetResourceReference(TextBlock.ForegroundProperty, "Dim");
            b.MouseEnter += (_, _) => b.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
            b.MouseLeave += (_, _) => b.SetResourceReference(TextBlock.ForegroundProperty, "Dim");
            b.MouseLeftButtonDown += (_, e) => { e.Handled = true; act(); };
            bar.Children.Add(b);
        }
        Button(L.T("+ riga"), L.T("Aggiunge una riga sotto quella attiva"), () => InsertRow(_row + 1));
        Button(L.T("+ colonna"), L.T("Aggiunge una colonna a destra di quella attiva"), InsertColumn);
        Button(L.T("− riga"), L.T("Elimina la riga attiva"), RemoveRow);
        Button(L.T("− colonna"), L.T("Elimina la colonna attiva"), RemoveColumn);
        Button(L.T("Elimina tabella"), L.T("Ctrl+Z nel testo per annullare"), () => Deleted?.Invoke(this));
        void ShowBar() => bar.Opacity = IsMouseOver || IsKeyboardFocusWithin ? 1 : 0;
        MouseEnter += (_, _) => ShowBar();
        MouseLeave += (_, _) => ShowBar();
        IsKeyboardFocusWithinChanged += (_, _) => ShowBar();
        // Whatever a cell does not use must not reach the text editor around the table.
        MouseLeftButtonDown += (_, e) => e.Handled = true;
        KeyDown += (_, e) => e.Handled |= IsCommand(e.Key);
        TextInput += (_, e) => e.Handled = true;
        Children.Add(_grid);
        Children.Add(bar);
        Load(markdown);
    }

    /// <summary>
    /// Keys the text editor would act on. Keys that write something must pass: a handled KeyDown never becomes text.
    /// </summary>
    static bool IsCommand(Key key) =>
        key is Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End or Key.PageUp or Key.PageDown or Key.Back or Key.Delete or Key.Insert or Key.Enter or Key.Tab
        || Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && !Keyboard.Modifiers.HasFlag(ModifierKeys.Alt); // Ctrl+Alt is AltGr: @ # [ ] €

    public void Load(string markdown)
    {
        Markdown = markdown;
        _rows.Clear();
        _aligns.Clear();
        var lines = markdown.Split('\n');
        _rows.Add(Split(lines[0]));
        _aligns.AddRange(Split(lines[1]));
        foreach (var l in lines.Skip(2)) _rows.Add(Split(l));
        int cols = _rows.Max(r => r.Count);
        while (_aligns.Count < cols) _aligns.Add("---");
        foreach (var r in _rows) while (r.Count < cols) r.Add("");
        Build();
    }

    void Build()
    {
        _loading = true;
        _grid.Children.Clear();
        _grid.RowDefinitions.Clear();
        _grid.ColumnDefinitions.Clear();
        _boxes.Clear();
        foreach (var _ in _aligns) _grid.ColumnDefinitions.Add(new ColumnDefinition());
        for (int r = 0; r < _rows.Count; r++)
        {
            _grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var boxes = new List<NoteEditor>();
            for (int c = 0; c < _aligns.Count; c++)
            {
                var align = (_aligns[c].StartsWith(':'), _aligns[c].EndsWith(':')) switch { (true, true) => HorizontalAlignment.Center, (false, true) => HorizontalAlignment.Right, _ => HorizontalAlignment.Stretch };
                var box = new NoteEditor(cell: true) { FontWeight = r == 0 ? FontWeights.SemiBold : FontWeights.Normal, HorizontalAlignment = align, Margin = new Thickness(7, 5, 4, 5), Highlight = _highlight };
                box.SetText(_rows[r][c].Replace("<br>", "\n"));
                int row = r, col = c;
                box.UserEdited += () => { if (!_loading) { _rows[row][col] = box.Text; Fit(); Commit(); } };
                box.TextArea.GotKeyboardFocus += (_, _) => { (_row, _col) = (row, col); CellStateChanged?.Invoke(); };
                box.TextArea.LostKeyboardFocus += (_, e) =>
                {
                    if (e.NewFocus is not null && e.NewFocus is not MenuItem && e.NewFocus is not System.Windows.Controls.ContextMenu) box.TextArea.ClearSelection();
                    CellStateChanged?.Invoke();
                };
                box.TextArea.Caret.PositionChanged += (_, _) => CellStateChanged?.Invoke();
                box.NoteLink += l => NoteLink?.Invoke(l);
                box.PreviewKeyDown += CellKey;
                var border = new Border { BorderThickness = new Thickness(c == 0 ? 1 : 0, r == 0 ? 1 : 0, 1, 1), Background = Brushes.Transparent, Cursor = Cursors.IBeam, Child = box };
                border.MouseLeftButtonDown += (_, e) => // the margins of the cell, or the empty side of an aligned one
                {
                    e.Handled = true;
                    box.TextArea.ClearSelection();
                    box.CaretOffset = e.GetPosition(box).X <= 0 ? 0 : box.Document.TextLength;
                    box.TextArea.Focus();
                };
                border.SetResourceReference(Border.BorderBrushProperty, "Line");
                if (r == 0) border.SetResourceReference(Border.BackgroundProperty, "CodeBg");
                Grid.SetRow(border, r);
                Grid.SetColumn(border, c);
                _grid.Children.Add(border);
                boxes.Add(box);
            }
            _boxes.Add(boxes);
        }
        _row = Math.Min(_row, _rows.Count - 1);
        _col = Math.Min(_col, _aligns.Count - 1);
        _loading = false;
        Fit();
    }

    /// <summary>Columns take their natural width; when they do not fit, only the wide ones shrink.</summary>
    void Fit()
    {
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var want = _aligns.Select((_, c) => _boxes.Max(r =>
        {
            var b = r[c];
            var text = new FormattedText(NoteEditor.VisibleText(b.Text), System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(b.FontFamily, b.FontStyle, FontWeights.SemiBold, b.FontStretch), b.FontSize, Brushes.Black, dpi);
            return Math.Max(90, text.WidthIncludingTrailingWhitespace + 26);
        })).ToArray();
        double left = Math.Max(_available, 40 * want.Length);
        int n = want.Length;
        foreach (int c in Enumerable.Range(0, want.Length).OrderBy(i => want[i]))
        {
            want[c] = Math.Min(want[c], left / n--);
            left -= want[c];
            _grid.ColumnDefinitions[c].Width = new GridLength(want[c]);
        }
    }

    void CellKey(object sender, KeyEventArgs e)
    {
        if (e.Handled) return; // used by the cell, e.g. its list of notes
        var box = (NoteEditor)sender;
        bool shift = Keyboard.Modifiers == ModifierKeys.Shift, none = Keyboard.Modifiers == ModifierKeys.None;
        switch (e.Key)
        {
            case Key.Tab when shift:
                if (_col > 0) FocusCell(_row, _col - 1);
                else if (_row > 0) FocusCell(_row - 1, _aligns.Count - 1);
                break;
            case Key.Tab when none:
                if (_col < _aligns.Count - 1) FocusCell(_row, _col + 1);
                else if (_row < _rows.Count - 1) FocusCell(_row + 1, 0);
                else { InsertRow(_rows.Count); FocusCell(_rows.Count - 1, 0); }
                break;
            case Key.Enter when shift: // line break inside the cell, stored as <br>
                using (box.Document.RunUpdate())
                {
                    box.SplitMarks();
                    box.TextArea.Selection.ReplaceSelectionWithText("\n");
                }
                break;
            case Key.Enter when none:
            case Key.Down when none && box.CaretOnEdge(last: true):
                if (_row < _rows.Count - 1) FocusCell(_row + 1, _col); else Leave?.Invoke(this);
                break;
            case Key.Up when none && box.CaretOnEdge(last: false):
                if (_row > 0) FocusCell(_row - 1, _col); else LeaveUp?.Invoke(this);
                break;
            case Key.Escape:
                Leave?.Invoke(this);
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    public void FocusCell(int row, int col)
    {
        var b = _boxes[row][col];
        if (!b.TextArea.Focus()) Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () => b.TextArea.Focus());
        b.SelectAll();
        b.BringIntoView();
    }

    public int RowCount => _rows.Count;

    public void SetCell(int row, int col, string text) => _boxes[row][col].Document.Text = text;

    public void InsertRow(int at)
    {
        at = Math.Max(at, 1);
        _rows.Insert(at, _aligns.Select(_ => "").ToList());
        Build();
        Commit();
        FocusCell(at, _col);
    }

    public void InsertColumn()
    {
        int at = _col + 1;
        _aligns.Insert(at, "---");
        foreach (var r in _rows) r.Insert(at, "");
        Build();
        Commit();
        FocusCell(0, at); // a new column starts from its header
    }

    void RemoveRow()
    {
        if (_row == 0) return; // Markdown tables always have a header
        _rows.RemoveAt(_row);
        Build();
        Commit();
        FocusCell(_row, _col);
    }

    void RemoveColumn()
    {
        if (_aligns.Count == 1) { Deleted?.Invoke(this); return; }
        _aligns.RemoveAt(_col);
        foreach (var r in _rows) r.RemoveAt(_col);
        Build();
        Commit();
        FocusCell(_row, _col);
    }

    void Commit()
    {
        var cells = _rows.Select(r => r.Select(c => c.Trim().ReplaceLineEndings("<br>").Replace("|", "\\|")).ToList()).ToList();
        var width = _aligns.Select((_, c) => Math.Max(3, cells.Max(r => r[c].Length))).ToList();
        string Row(IEnumerable<string> r) => "| " + string.Join(" | ", r) + " |";
        var lines = cells.Select(r => Row(r.Select((c, i) => c.PadRight(width[i])))).ToList();
        lines.Insert(1, Row(_aligns.Select((a, i) => (a.StartsWith(':') ? ":" : "-") + new string('-', width[i] - 2) + (a.EndsWith(':') ? ":" : "-"))));
        Markdown = string.Join("\n", lines);
        Edited?.Invoke(this);
    }
}
