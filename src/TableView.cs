using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Md = PlainLeaf.Markdown;

namespace PlainLeaf;

/// <summary>A Markdown table shown as an editable grid.</summary>
public sealed partial class TableView : StackPanel
{
    readonly List<List<string>> _rows = [];
    readonly List<string> _aligns = [];
    readonly List<List<Cell>> _cells = [];
    readonly Grid _grid = new();
    readonly WrapPanel _bar;
    int _row, _col;

    public string Markdown { get; private set; } = "";
    public event Action<TableView>? Edited;
    public event Action<TableView>? Deleted;
    /// <summary>Keyboard focus wants to go back to the text after the table.</summary>
    public event Action<TableView>? Leave;
    /// <summary>The same, towards the text before the table.</summary>
    public event Action<TableView>? LeaveUp;
    /// <summary>Click on a [[link]] inside a cell.</summary>
    public event Action<string>? NoteLink;
    /// <summary>The caret moved in a cell, or the focus came or went.</summary>
    public event Action? CellStateChanged;

    public NoteEditor? FocusedCell => _cells.SelectMany(r => r).Select(c => c.Box).FirstOrDefault(b => b.TextArea.IsKeyboardFocused);

    string[] _highlight = [];
    public string[] Highlight { get => _highlight; set { _highlight = value; foreach (var c in _cells.SelectMany(r => r)) c.Box.Highlight = value; } }

    bool _locked;
    /// <summary>The note has the padlock: the cells can only be read and copied.</summary>
    public bool Locked
    {
        get => _locked;
        set
        {
            _locked = value;
            foreach (var c in _cells.SelectMany(r => r)) c.Box.Locked = value;
            _bar.Visibility = value ? Visibility.Hidden : Visibility.Visible;
        }
    }
    /// <summary>Something would have written in a locked table.</summary>
    public event Action? Refused;

    double _available = 600;
    /// <summary>Width the grid may take; wider content wraps inside the cells.</summary>
    public double Available
    {
        get => _available;
        set { if (Math.Abs(_available - value) > .5) { _available = _bar.MaxWidth = value; Fit(); } }
    }

    public TableView(string markdown)
    {
        Margin = new Thickness(0, 6, 0, 2);
        HorizontalAlignment = HorizontalAlignment.Left;
        Cursor = Cursors.Arrow;
        _bar = new WrapPanel { MaxWidth = _available, Opacity = 0, Margin = new Thickness(0, 3, 0, 0) };
        void Button(string text, string tip, Action act)
        {
            var b = new TextBlock { Text = text, ToolTip = tip, FontSize = 12, Padding = new Thickness(6, 2, 6, 2), Cursor = Cursors.Hand, Background = Brushes.Transparent }.Ink("Dim");
            b.MouseEnter += (_, _) => b.Ink("Accent");
            b.MouseLeave += (_, _) => b.Ink("Dim");
            b.MouseLeftButtonDown += (_, e) => { e.Handled = true; act(); };
            _bar.Children.Add(b);
        }
        void Align(string glyph, string tip, string align)
        {
            Button(glyph, tip, () => SetAlign(align));
            var b = (TextBlock)_bar.Children[^1];
            (b.FontFamily, b.FontSize, b.VerticalAlignment) = (Ui.Icons, 13, VerticalAlignment.Center);
            b.Named(tip);
        }
        Button(L.T("+ riga"), L.T("Aggiunge una riga sotto quella attiva"), () => InsertRow(_row + 1));
        Button(L.T("+ colonna"), L.T("Aggiunge una colonna a destra di quella attiva"), InsertColumn);
        Button(L.T("− riga"), L.T("Elimina la riga attiva"), RemoveRow);
        Button(L.T("− colonna"), L.T("Elimina la colonna attiva"), RemoveColumn);
        Align("\uE8E4", L.T("Allinea la colonna a sinistra"), "---");
        Align("\uE8E3", L.T("Centra la colonna"), ":-:");
        Align("\uE8E2", L.T("Allinea la colonna a destra"), "--:");
        Button(L.T("Seleziona tutto"), L.T("Tutte le celle (Ctrl+A due volte). Per alcune, trascina il mouse"), PickAll);
        Button(L.T("Elimina tabella"), L.T("Ctrl+Z nel testo per annullare"), () => Deleted?.Invoke(this));
        void ShowBar() => _bar.Opacity = IsMouseOver || IsKeyboardFocusWithin ? 1 : 0;
        MouseEnter += (_, _) => ShowBar();
        MouseLeave += (_, _) => ShowBar();
        IsKeyboardFocusWithinChanged += (_, _) => ShowBar();
        // Whatever a cell does not use must not reach the text editor around the table.
        MouseLeftButtonDown += (_, e) => e.Handled = true;
        MouseRightButtonDown += (_, e) => e.Handled = true; // it would take the focus, and the cell its selection with it
        KeyDown += (_, e) => e.Handled |= IsCommand(e.Key);
        TextInput += (_, e) => e.Handled = true;
        WatchPicking();
        Children.Add(_grid);
        Children.Add(_bar);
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
        _rows.Add(Md.SplitRow(lines[0]));
        _aligns.AddRange(Md.SplitRow(lines[1]));
        foreach (var l in lines.Skip(2)) _rows.Add(Md.SplitRow(l));
        int cols = _rows.Max(r => r.Count);
        while (_aligns.Count < cols) _aligns.Add("---");
        foreach (var r in _rows) while (r.Count < cols) r.Add("");
        Sync();
    }

    /// <summary>A cell on screen. Its place is the one of its frame in the grid: rows and columns may be added before it.</summary>
    sealed class Cell
    {
        public required NoteEditor Box;
        public required Border Frame;
        /// <summary>The width its text would like; 0 when it must be measured again.</summary>
        public double Width;
        public int Row => Grid.GetRow(Frame);
        public int Col => Grid.GetColumn(Frame);
    }

    Cell NewCell(string text)
    {
        var box = new NoteEditor(cell: true) { Margin = new Thickness(7, 5, 4, 5), Highlight = _highlight, Table = this, Locked = _locked };
        var frame = new Border { Cursor = Cursors.IBeam, Child = box };
        frame.SetResourceReference(Border.BorderBrushProperty, "Line");
        var cell = new Cell { Box = box, Frame = frame };
        box.SetText(text);
        box.UserEdited += () =>
        {
            cell.Width = 0;
            _rows[cell.Row][cell.Col] = box.Text;
            if (_sharing) return;
            Fit();
            Commit();
        };
        box.TextArea.GotKeyboardFocus += (_, _) => { (_row, _col) = (cell.Row, cell.Col); CellStateChanged?.Invoke(); };
        box.TextArea.LostKeyboardFocus += (_, e) =>
        {
            if (e.NewFocus is not (null or MenuItem or System.Windows.Controls.ContextMenu)) box.TextArea.ClearSelection();
            CellStateChanged?.Invoke();
        };
        box.TextArea.Caret.PositionChanged += (_, _) => CellStateChanged?.Invoke();
        box.NoteLink += l => NoteLink?.Invoke(l);
        box.Refused += () => Refused?.Invoke();
        box.GridPasted += rows => PasteRows(cell.Row, cell.Col, rows);
        box.PreviewKeyDown += CellKey;
        frame.MouseLeftButtonDown += (_, e) => // the margins of the cell, or the empty side of an aligned one
        {
            e.Handled = true;
            box.TextArea.ClearSelection();
            box.CaretOffset = e.GetPosition(box).X <= 0 ? 0 : box.Document.TextLength;
            box.TextArea.Focus();
        };
        frame.PreviewMouseRightButtonDown += (_, _) => // there too the menu is the one of the cell
        {
            frame.ContextMenu = box.Menu;
            if (!box.TextArea.IsKeyboardFocused) box.TextArea.Focus();
        };
        return cell;
    }

    /// <summary>Makes the cells on screen match the rows. An editor is slow to create: those already there are used again.</summary>
    void Sync()
    {
        while (_cells.Count > _rows.Count) DropRow(_cells.Count - 1);
        while (_cells.Count > 0 && _cells[0].Count > _aligns.Count) DropColumn(_cells[0].Count - 1);
        for (int r = 0; r < _rows.Count; r++)
        {
            if (r == _cells.Count) _cells.Add([]);
            for (int c = 0; c < _aligns.Count; c++)
            {
                string text = _rows[r][c].Replace("<br>", "\n");
                if (c == _cells[r].Count) _cells[r].Add(NewCell(text));
                else if (_cells[r][c] is var cell && cell.Box.Text != text)
                {
                    cell.Box.UpdateText(text);
                    cell.Width = 0;
                }
            }
        }
        Arrange();
    }

    void DropRow(int row)
    {
        foreach (var cell in _cells[row]) _grid.Children.Remove(cell.Frame);
        _cells.RemoveAt(row);
    }

    void DropColumn(int col)
    {
        foreach (var row in _cells) { _grid.Children.Remove(row[col].Frame); row.RemoveAt(col); }
    }

    /// <summary>Puts every cell in its place, with the look it has there.</summary>
    void Arrange()
    {
        var (rows, cols) = (_grid.RowDefinitions, _grid.ColumnDefinitions);
        while (rows.Count < _rows.Count) rows.Add(new RowDefinition { Height = GridLength.Auto });
        while (rows.Count > _rows.Count) rows.RemoveAt(rows.Count - 1);
        while (cols.Count < _aligns.Count) cols.Add(new ColumnDefinition());
        while (cols.Count > _aligns.Count) cols.RemoveAt(cols.Count - 1);
        if (Area.Bottom >= _rows.Count || Area.Right >= _aligns.Count) _pick = null;
        int at = 0;
        for (int r = 0; r < _rows.Count; r++)
            for (int c = 0; c < _aligns.Count; c++, at++)
            {
                var (box, frame) = (_cells[r][c].Box, _cells[r][c].Frame);
                Grid.SetRow(frame, r);
                Grid.SetColumn(frame, c);
                if (frame.Parent == null) _grid.Children.Insert(at, frame); // in reading order
                frame.BorderThickness = new Thickness(c == 0 ? 1 : 0, r == 0 ? 1 : 0, 1, 1);
                Dress(_cells[r][c]);
                var (left, right, top, bottom) = (c == 0, c == _aligns.Count - 1, r == 0, r == _rows.Count - 1);
                double Round(bool corner) => corner ? Ui.Corner.TopLeft : 0;
                frame.CornerRadius = new CornerRadius(Round(top && left), Round(top && right), Round(bottom && right), Round(bottom && left));
                box.FontWeight = r == 0 ? FontWeights.SemiBold : FontWeights.Normal;
                box.HorizontalAlignment = (_aligns[c].StartsWith(':'), _aligns[c].EndsWith(':')) switch { (true, true) => HorizontalAlignment.Center, (false, true) => HorizontalAlignment.Right, _ => HorizontalAlignment.Stretch };
            }
        _row = Math.Min(_row, _rows.Count - 1);
        _col = Math.Min(_col, _aligns.Count - 1);
        Fit();
    }

    /// <summary>Columns take their natural width; when they do not fit, only the wide ones shrink.</summary>
    void Fit()
    {
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        double Measure(NoteEditor b) => Math.Max(90, 26 + new FormattedText(NoteEditor.VisibleText(b.Text), System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(b.FontFamily, b.FontStyle, FontWeights.SemiBold, b.FontStretch), b.FontSize, Brushes.Black, dpi).WidthIncludingTrailingWhitespace);
        foreach (var cell in _cells.SelectMany(r => r)) if (cell.Width == 0) cell.Width = Measure(cell.Box);
        var want = _aligns.Select((_, c) => _cells.Max(r => r[c].Width)).ToArray();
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
                else if (!_locked) { InsertRow(_rows.Count); FocusCell(_rows.Count - 1, 0); }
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
        Unpick();
        var b = _cells[row][col].Box;
        if (!b.TextArea.Focus()) Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () => b.TextArea.Focus());
        b.SelectAll();
        b.BringIntoView();
    }

    public int RowCount => _rows.Count;
    /// <summary>The height of the cells, without the commands below them.</summary>
    public double GridHeight => _grid.ActualHeight;

    public void InsertRow(int at)
    {
        at = Math.Max(at, 1);
        _rows.Insert(at, _aligns.Select(_ => "").ToList());
        _cells.Insert(at, _aligns.Select(_ => NewCell("")).ToList());
        Arrange();
        Commit();
        FocusCell(at, _col);
    }

    public void InsertColumn()
    {
        int at = _col + 1;
        _aligns.Insert(at, "---");
        foreach (var r in _rows) r.Insert(at, "");
        foreach (var r in _cells) r.Insert(at, NewCell(""));
        Arrange();
        Commit();
        FocusCell(0, at); // a new column starts from its header
    }

    /// <summary>Fills the cells from this one on, adding the rows and columns that are missing.</summary>
    void PasteRows(int row, int col, List<List<string>> rows)
    {
        int cols = col + rows.Max(r => r.Count);
        if (Math.Max(_rows.Count, row + rows.Count) * Math.Max(_aligns.Count, cols) > Paste.MaxCells) return;
        while (_aligns.Count < cols) { _aligns.Add("---"); foreach (var r in _rows) r.Add(""); }
        while (_rows.Count < row + rows.Count) _rows.Add(_aligns.Select(_ => "").ToList());
        for (int r = 0; r < rows.Count; r++)
            for (int c = 0; c < rows[r].Count; c++) _rows[row + r][col + c] = rows[r][c];
        Sync();
        Commit();
        FocusCell(row + rows.Count - 1, cols - 1);
    }

    /// <summary>Alignment of the column with the active cell, or of the chosen ones.</summary>
    void SetAlign(string align)
    {
        for (int c = Area.Left; c <= Area.Right; c++) _aligns[c] = align;
        Arrange();
        Commit();
        FocusCell(_row, _col);
    }

    void RemoveRow()
    {
        int first = Math.Max(Area.Top, 1), last = Area.Bottom; // Markdown tables always have a header
        if (last < first) return;
        for (int r = last; r >= first; r--)
        {
            _rows.RemoveAt(r);
            DropRow(r);
        }
        Unpick();
        Arrange();
        Commit();
        FocusCell(_row, _col);
    }

    void RemoveColumn()
    {
        var (_, first, _, last) = Area;
        if (last - first + 1 == _aligns.Count) { Deleted?.Invoke(this); return; }
        for (int c = last; c >= first; c--)
        {
            _aligns.RemoveAt(c);
            foreach (var r in _rows) r.RemoveAt(c);
            DropColumn(c);
        }
        Unpick();
        Arrange();
        Commit();
        FocusCell(_row, _col);
    }

    void Commit()
    {
        Markdown = Md.Table(_rows, _aligns);
        Edited?.Invoke(this);
    }
}
