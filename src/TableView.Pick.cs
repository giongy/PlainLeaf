using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Md = PlainLeaf.Markdown;

namespace PlainLeaf;

/// <summary>Several cells chosen together, with the mouse or Ctrl+A: what formats, copies or deletes acts on all of them.</summary>
public sealed partial class TableView
{
    /// <summary>The corner the choice started from and the opposite one; null when no more than one cell is chosen.</summary>
    ((int Row, int Col) From, (int Row, int Col) To)? _pick;
    (int Row, int Col)? _pressed;
    bool _sharing;

    /// <summary>
    /// Ctrl+Z (true) or Ctrl+Y. It is always the note that goes back, one step at a time: letters typed in a cell, and rows or
    /// columns taken away, in the order they were done. Returns false when the table itself is gone.
    /// </summary>
    public Func<bool, bool>? Undo { get; set; }

    /// <summary>More than one cell is chosen.</summary>
    public bool Many => _pick != null;

    (int Top, int Left, int Bottom, int Right) Area => _pick is var (a, b)
        ? (Math.Min(a.Row, b.Row), Math.Min(a.Col, b.Col), Math.Max(a.Row, b.Row), Math.Max(a.Col, b.Col))
        : (_row, _col, _row, _col);

    bool IsPicked(int row, int col) => Many && Area is var (top, left, bottom, right) && top <= row && row <= bottom && left <= col && col <= right;

    void WatchPicking()
    {
        _grid.PreviewMouseLeftButtonDown += (_, e) =>
        {
            var at = CellAt(e.GetPosition(_grid));
            if (Keyboard.Modifiers == ModifierKeys.Shift && FocusedCell != null && at != (_row, _col))
            {
                Pick((_row, _col), at);
                e.Handled = true;
                return;
            }
            Unpick();
            _pressed = at;
        };
        _grid.PreviewMouseRightButtonDown += (_, e) => { if (CellAt(e.GetPosition(_grid)) is var (r, c) && !IsPicked(r, c)) Unpick(); };
        PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed) _pressed = null;
            if (_pressed is not { } from) return;
            var to = CellAt(e.GetPosition(_grid));
            if (to == from) { Unpick(); return; } // back in the first cell: its letters again
            Pick(from, to);
            e.Handled = true;
        };
        // The cell where the button went down has followed the mouse until now, and selected some of its letters.
        AddHandler(MouseLeftButtonUpEvent, new MouseButtonEventHandler((_, _) =>
        {
            if (_pressed is var (r, c) && Many) _cells[r][c].Box.TextArea.ClearSelection();
            _pressed = null;
        }), true);
        LostKeyboardFocus += (_, e) =>
        {
            if (e.NewFocus is Visual v and not (MenuItem or System.Windows.Controls.ContextMenu) && !IsAncestorOf(v)) Unpick();
        };
        PreviewTextInput += (_, _) => Unpick();
        PreviewKeyDown += PickKey;
    }

    /// <summary>The cell at a point of the grid, or the nearest one.</summary>
    (int Row, int Col) CellAt(Point p)
    {
        int row = 0, col = 0;
        for (double y = _grid.RowDefinitions[0].ActualHeight; y <= p.Y && row < _rows.Count - 1; y += _grid.RowDefinitions[row].ActualHeight) row++;
        for (double x = _grid.ColumnDefinitions[0].ActualWidth; x <= p.X && col < _aligns.Count - 1; x += _grid.ColumnDefinitions[col].ActualWidth) col++;
        return (row, col);
    }

    void Pick((int Row, int Col) from, (int Row, int Col) to)
    {
        if (_pick == (from, to)) return;
        _pick = from == to ? null : (from, to);
        FocusedCell?.TextArea.ClearSelection();
        DressAll();
    }

    void Unpick()
    {
        if (_pick == null) return;
        _pick = null;
        DressAll();
    }

    public void PickAll()
    {
        if (FocusedCell == null) FocusCell(_row, _col);
        Pick((0, 0), (_rows.Count - 1, _aligns.Count - 1));
    }

    void DressAll() { foreach (var cell in _cells.SelectMany(r => r)) Dress(cell); }

    void Dress(Cell cell)
    {
        if (IsPicked(cell.Row, cell.Col)) cell.Frame.SetResourceReference(Border.BackgroundProperty, "Sel");
        else if (cell.Row == 0) cell.Frame.SetResourceReference(Border.BackgroundProperty, "CodeBg");
        else cell.Frame.Background = Brushes.Transparent;
    }

    void PickKey(object sender, KeyEventArgs e)
    {
        if (FocusedCell is not { } box) return;
        if (_locked && NoteEditor.Writes(e.Key, cell: true)) { e.Handled = box.Refuse(); return; }
        bool ctrl = Keyboard.Modifiers == ModifierKeys.Control, shift = Keyboard.Modifiers == ModifierKeys.Shift, none = Keyboard.Modifiers == ModifierKeys.None;
        switch (e.Key)
        {
            case Key.A when ctrl && (Many || box.SelectionLength == box.Document.TextLength): // the first time, only the cell
                PickAll();
                break;
            case Key.Z when ctrl:
                GoBack(true);
                break;
            case Key.Y when ctrl:
                GoBack(false);
                break;
            case Key.Escape when Many:
                Unpick();
                break;
            case Key.Delete or Key.Back when Many && none:
                Empty();
                break;
            case Key.C or Key.Insert when Many && ctrl:
                CopyPicked(cut: false);
                break;
            case Key.X when Many && ctrl:
            case Key.Delete when Many && shift:
                CopyPicked(cut: true);
                break;
            case Key.V when Many && ctrl:
                FocusCell(Area.Top, Area.Left);
                if (!_cells[_row][_col].Box.PasteSmart()) _cells[_row][_col].Box.Paste();
                break;
            case Key.Left or Key.Right or Key.Up or Key.Down when shift && _pick is var (from, to):
                Pick(from, (Math.Clamp(to.Row + (e.Key == Key.Down ? 1 : e.Key == Key.Up ? -1 : 0), 0, _rows.Count - 1), Math.Clamp(to.Col + (e.Key == Key.Right ? 1 : e.Key == Key.Left ? -1 : 0), 0, _aligns.Count - 1)));
                break;
            case Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End or Key.Tab or Key.Enter:
                Unpick();
                return;
            default:
                return;
        }
        e.Handled = true;
    }

    void GoBack(bool undo)
    {
        var box = FocusedCell;
        string old = box?.Text ?? "";
        if (Undo?.Invoke(undo) != true) return;
        if (FocusedCell == null) FocusCell(_row, _col); // its row or column went away
        else if (box != null && box.Text != old) // the caret goes where the text has changed
        {
            int same = 0;
            while (same < Math.Min(old.Length, box.Text.Length) && old[^(same + 1)] == box.Text[^(same + 1)]) same++;
            box.CaretOffset = box.Text.Length - same;
        }
    }

    /// <summary>
    /// Does the same in all the chosen cells, as one change for Ctrl+Z. A mark is taken away only when all of them have it.
    /// Returns false when a single cell is meant.
    /// </summary>
    public bool Share(Action<NoteEditor> act, string? mark = null)
    {
        if (_sharing || !Many) return false;
        var (top, left, bottom, right) = Area;
        var boxes = _cells[top..(bottom + 1)].SelectMany(r => r[left..(right + 1)]).Select(c => c.Box).Where(b => b.Text.Trim() != "").ToList();
        if (mark != null && !boxes.TrueForAll(b => b.IsAll(mark))) boxes.RemoveAll(b => b.IsAll(mark));
        var focused = FocusedCell;
        _sharing = true;
        try
        {
            foreach (var box in boxes)
            {
                box.SelectAll();
                act(box);
                box.TextArea.ClearSelection();
            }
        }
        finally { _sharing = false; }
        focused?.TextArea.Focus();
        Fit();
        Commit();
        return true;
    }

    void Empty() => Share(b => b.Document.Text = "");

    /// <summary>Copies the chosen cells: a grid for Excel and other programs, with its formatting for this one. Returns false when a single cell is meant.</summary>
    public bool CopyPicked(bool cut)
    {
        if (!Many) return false;
        var (top, left, bottom, right) = Area;
        var rows = _rows[top..(bottom + 1)].Select(r => r[left..(right + 1)]).ToList();
        var data = new DataObject();
        data.SetText(string.Join(Environment.NewLine, rows.Select(r => string.Join('\t', r.Select(c => NoteEditor.VisibleText(c.Replace("<br>", " ").ReplaceLineEndings(" ")))))));
        data.SetData(NoteEditor.TableFormat, Md.Table(rows, _aligns[left..(right + 1)]));
        try { Clipboard.SetDataObject(data, true); }
        catch (System.Runtime.InteropServices.ExternalException) { return true; } // another program is using it
        if (cut) Empty();
        return true;
    }
}
