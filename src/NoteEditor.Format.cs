using System.Text.RegularExpressions;
using System.Windows.Controls;
using System.Windows.Input;
using ICSharpCode.AvalonEdit.Document;
using static PlainLeaf.Markdown;

namespace PlainLeaf;

/// <summary>The commands that format the text, and Enter and Tab in lists and quotes.</summary>
public sealed partial class NoteEditor
{
    bool _raw;
    /// <summary>Shows the plain Markdown: no grids, pictures, checkboxes or hidden markers.</summary>
    public bool Raw
    {
        get => _raw;
        set
        {
            if (_raw == value) return;
            if (InTableCell) TextArea.Focus();
            _raw = value;
            Rescan();
            SkipHeadSign();
            TextArea.TextView.Redraw();
            StateChanged?.Invoke();
        }
    }

    /// <summary>Something the toolbar shows may have changed.</summary>
    public event Action? StateChanged;

    NoteEditor? FocusedCell => _tables.Select(t => t.View.FocusedCell).FirstOrDefault(c => c != null);
    public bool InTableCell => FocusedCell != null;
    /// <summary>The cell one is writing in, or the note itself.</summary>
    public NoteEditor Focused => FocusedCell ?? this;

    public HashSet<string> MarksAtCaret()
    {
        if (FocusedCell is { } cell) return cell.MarksAtCaret();
        if (_next?.Offset == CaretOffset) return [.. _next.Formats.Select(f => f.Kind)];
        var line = Document.GetLineByOffset(CaretOffset);
        if (IsCode(line.LineNumber)) return [];
        int at = CaretOffset - line.Offset;
        return Rich.Spans(Document.GetText(line)).Where(x => x.Start < at && at < x.End || x.InnerStart == at && x.Start < at).Select(x => x.Mark).ToHashSet();
    }

    /// <summary>The highlighter in one of the colours of Markers, which stays the one of Ctrl+H.</summary>
    public void UseMarker(string dot)
    {
        if (App.Settings is { } s) { s.Marker = dot; s.Save(); }
        Wrap("==", repaint: true);
        StateChanged?.Invoke();
    }

    /// <summary>Takes the highlighter away from the selection, or from the piece with the caret.</summary>
    public void ClearHighlight()
    {
        if (FocusedCell is { } cell) { cell.ClearHighlight(); return; }
        if (Table?.Share(c => c.ClearHighlight()) == true) return;
        var pieces = Chosen();
        if (pieces.Count == 0 && PieceAtCaret("==") is { } piece) pieces.Add(piece);
        Change(pieces, x => x.Without("=="));
        TextArea.Focus();
    }

    /// <summary>The colours of the highlighter, as commands of a menu.</summary>
    public void AddMarkers(ItemsControl menu)
    {
        string[] names = [L.T("Giallo"), L.T("Verde"), L.T("Azzurro"), L.T("Rosa"), L.T("Viola")];
        foreach (var ((dot, key), name) in Markers.Zip(names))
        {
            var spot = new System.Windows.Shapes.Ellipse { Width = 14, Height = 14, Fill = Theme.Get(key), Stroke = Theme.Get("Line") };
            menu.Add(name, "", () => { TextArea.Focus(); UseMarker(dot); }).Icon = spot;
        }
        menu.Items.Add(new Separator());
        menu.Add(L.T("Togli evidenziazione"), "", () => { TextArea.Focus(); ClearHighlight(); });
    }

    /// <summary>Code: inside the line, or a block when several lines are selected. In a block it takes the block away.</summary>
    public void Code()
    {
        if (_cell || InTableCell) { Wrap("`"); return; }
        DocumentLine first = Document.GetLineByOffset(SelectionStart), last = Document.GetLineByOffset(SelectionStart + SelectionLength);
        if (last != first && last.Offset == SelectionStart + SelectionLength) last = last.PreviousLine; // only its start is selected
        if (_fenced.Find(b => b.First <= first.LineNumber && last.LineNumber <= b.Last) is { } block)
        {
            Unfence([block]);
            TextArea.Focus();
            return;
        }
        bool some = Enumerable.Range(first.LineNumber, last.LineNumber - first.LineNumber + 1).Any(IsCode);
        if (first == last || some) { Wrap("`"); return; }
        int at = first.Offset, length = last.EndOffset - at;
        string text = string.Join("\n", Lines(Document.GetText(at, length)).Select(BareCode)), fenced = InFences(text);
        _trusted = true;
        Document.Replace(at, length, fenced);
        Select(at + fenced.IndexOf('\n') + 1, text.Length);
    }

    /// <summary>Code blocks become plain text: only their first and last line go.</summary>
    void Unfence(List<Fenced> blocks)
    {
        _trusted = true;
        using (Document.RunUpdate())
            foreach (int i in blocks.SelectMany(b => b.Closed ? new[] { b.First, b.Last } : [b.First]).OrderDescending())
            {
                var l = Document.GetLineByNumber(i);
                if (l.NextLine == null && l.PreviousLine is { } above) Document.Remove(above.EndOffset, l.EndOffset - above.EndOffset);
                else Document.Remove(l.Offset, l.TotalLength);
            }
    }

    /// <summary>Every line has this mark from its first letter to the last.</summary>
    public bool IsAll(string mark) => Lines(Text).All(l => l.Trim() == "" || Rich.Spans(l).Exists(x => x.Mark == mark && x.Start <= l.Length - l.TrimStart().Length && l.TrimEnd().Length <= x.End));

    /// <summary>Some letters of a line, those from A up to B.</summary>
    readonly record struct Piece(int Line, int A, int B);

    /// <summary>The letters selected, line by line, without the spaces at the ends; no code and no tables.</summary>
    List<Piece> Chosen()
    {
        int from = SelectionStart, to = from + SelectionLength;
        var list = new List<Piece>();
        for (var l = Document.GetLineByOffset(from); from < to && l != null && l.Offset < to; l = l.NextLine)
        {
            if (IsPlain(l)) continue;
            string s = Document.GetText(l);
            var letters = Rich.Read(s, Prefix(s));
            int a = letters.FindIndex(x => l.Offset + x.At >= from && !x.Blank), b = letters.FindLastIndex(x => l.Offset + x.End <= to && !x.Blank) + 1;
            if (a >= 0 && b > a) list.Add(new(l.LineNumber, a, b));
        }
        return list;
    }

    /// <summary>The whole piece with this format around the caret.</summary>
    Piece? PieceAtCaret(string kind)
    {
        var line = Document.GetLineByOffset(CaretOffset);
        if (IsPlain(line)) return null;
        var (_, _, letters, at) = Around(line);
        if (at == letters.Count || at > 0 && letters[at - 1].Has(kind)) at--;
        if (at < 0 || Array.Find(letters[at].Formats, f => f.Kind == kind) is not { } format) return null;
        int a = at, b = at + 1;
        while (a > 0 && letters[a - 1].Formats.Contains(format)) a--;
        while (b < letters.Count && letters[b].Formats.Contains(format)) b++;
        return new(line.LineNumber, a, b);
    }

    /// <summary>Changes the letters of some pieces, and writes their lines again. The selection, or the caret, stays on the same letters.</summary>
    void Change(List<Piece> pieces, Func<Letter, Letter> change)
    {
        if (pieces.Count == 0) return;
        int first = Document.GetLineByOffset(SelectionStart).LineNumber, last = Document.GetLineByOffset(SelectionStart + SelectionLength).LineNumber;
        bool caret = SelectionLength == 0;
        int before = caret ? Around(Document.GetLineByOffset(CaretOffset)).Before : 0;
        using (Document.RunUpdate())
            foreach (var (number, a, b) in pieces)
            {
                var l = Document.GetLineByNumber(number);
                string s = Document.GetText(l);
                int prefix = Prefix(s);
                var letters = Rich.Read(s, prefix);
                for (int i = a; i < b; i++) letters[i] = change(letters[i]);
                Rewrite(l, Rich.Write(letters, s[..prefix], StartOf));
            }
        var line = Document.GetLineByNumber(pieces[0].Line);
        string text = Document.GetText(line);
        if (caret) CaretOffset = line.Offset + Place(text, Prefix(text), before);
        else if (first != last) SelectLines(first, last);
        else
        {
            var letters = Rich.Read(text, Prefix(text));
            Select(line.Offset + letters[pieces[0].A].At, letters[pieces[0].B - 1].End - letters[pieces[0].A].At);
        }
    }

    /// <summary>A line that is all code by itself, without its signs: in a block they would be letters.</summary>
    static string BareCode(string s)
    {
        foreach (var x in Rich.Spans(s))
            if (x.Mark == "`" && s[..x.Start].Trim() == "" && s[x.End..].Trim() == "") return s[..x.Start] + s[x.InnerStart..x.InnerEnd];
        return s;
    }

    /// <summary>Bold, italic and the like, on or off. With repaint, a highlighted text takes the colour in use.</summary>
    public void Wrap(string mark, bool repaint = false)
    {
        if (FocusedCell is { } cell) { cell.Wrap(mark, repaint); return; }
        if (Table?.Share(c => c.Wrap(mark, repaint), repaint ? null : mark) == true) return;
        var format = mark == "==" ? new Format("==", "==" + (App.Settings?.Marker ?? ""), "==") : new Format(mark, mark, mark);
        TrimHeadSign();
        var pieces = Chosen();
        var line = Document.GetLineByOffset(CaretOffset);
        if (SelectionLength == 0 && !IsPlain(line))
        {
            var (s, _, letters, at) = Around(line);
            bool Letter(int i) => char.IsLetterOrDigit(letters[i].Shown[0]);
            if (repaint && PieceAtCaret(mark) is { } piece) pieces.Add(piece);
            else if (at > 0 && at < letters.Count && Letter(at - 1) && Letter(at)) // in the middle of a word: all of it
            {
                int a = at, b = at;
                while (a > 0 && Letter(a - 1)) a--;
                while (b < letters.Count && Letter(b)) b++;
                pieces.Add(new(line.LineNumber, a, b));
            }
            else // from here on
            {
                var now = _next?.Offset == CaretOffset ? _next : new Next(CaretOffset, Rich.FormatsAt(s, CaretOffset - line.Offset), 0);
                var others = now.Formats.Where(f => f.Kind != mark);
                _next = now with { Formats = now.Formats.Any(f => f.Kind == mark) && !repaint ? [.. others] : [.. others, format], Blanks = 0 };
                TextArea.Focus();
                StateChanged?.Invoke();
                return;
            }
        }
        bool all = !repaint && pieces.TrueForAll(p => Document.GetText(Document.GetLineByNumber(p.Line)) is var s && Rich.Read(s, Prefix(s))[p.A..p.B].TrueForAll(x => x.Blank || x.Has(mark)));
        Change(pieces, x => all ? x.Without(mark) : x.With(format));
        TextArea.Focus();
    }

    bool InTable(DocumentLine l) => _tables.Exists(t => t.Start.Offset <= l.Offset && l.Offset <= t.End);

    void SelectLines(int first, int last)
    {
        int at = Document.GetLineByNumber(first).Offset;
        Select(at, Document.GetLineByNumber(last).EndOffset - at);
    }

    public int HeadingLevel => Document is { } d && d.GetLineByOffset(CaretOffset) is var l && !IsCode(l.LineNumber) && d.GetText(l) is var s && HeadRx().Match(s[QuoteLength(s)..]) is { Success: true } m ? m.Groups[1].Length : 0;

    /// <summary>Changes a line and leaves the signs of its quote where they are.</summary>
    static string InQuote(string s, Func<string, string> change) => s[..QuoteLength(s)] + change(s[QuoteLength(s)..]);

    /// <summary>Rewrites every selected line that is plain text (no code, no tables).</summary>
    void EditLines(Func<string, string> change)
    {
        int first = Document.GetLineByOffset(SelectionStart).LineNumber, last = Document.GetLineByOffset(SelectionStart + SelectionLength).LineNumber;
        bool many = first != last;
        int fromEnd = Document.GetLineByOffset(CaretOffset).EndOffset - CaretOffset;
        using (Document.RunUpdate())
            for (int i = first; i <= last; i++)
            {
                var l = Document.GetLineByNumber(i);
                if (IsCode(i) || InTable(l)) continue;
                string s = Document.GetText(l);
                if (many && string.IsNullOrWhiteSpace(s)) continue;
                string t = change(s);
                if (t != s) Document.Replace(l.Offset, l.Length, t);
            }
        if (many) SelectLines(first, last);
        else
        {
            var l = Document.GetLineByNumber(first);
            Select(Math.Max(l.Offset, l.EndOffset - fromEnd), 0);
        }
        TextArea.Focus();
    }

    public void SetHeading(int level) => EditLines(line => InQuote(line, s => (level == 0 ? "" : new string('#', level) + " ") + (level == 0 && !HeadRx().IsMatch(s) ? s : s[PrefixRx().Match(s).Length..])));

    /// <summary>prefix: "- ", "1. ", "- [ ] " or "> ". Lines that already have it lose it.</summary>
    public void ToggleList(string prefix)
    {
        static string Kind(string p) => p.TrimStart() is var t && t.StartsWith('>') ? ">" : t.Contains('[') ? "[" : t.Length > 0 && char.IsDigit(t[0]) ? "1" : t.StartsWith('#') || t == "" ? "" : "-";
        string kind = Kind(prefix);
        int first = Document.GetLineByOffset(SelectionStart).LineNumber, last = Document.GetLineByOffset(SelectionStart + SelectionLength).LineNumber, n = 0;
        var texts = Enumerable.Range(first, last - first + 1).Select(i => Document.GetText(Document.GetLineByNumber(i))).Where(s => s.Trim() != "").ToList();
        if (kind == ">")
        {
            bool quoted = texts.Count > 0 && texts.All(s => QuoteLength(s) > 0);
            EditLines(s => !quoted ? "> " + s : s[..QuoteLength(s)].LastIndexOf('>') is >= 0 and var last ? s[..last] + s[QuoteLength(s)..] : s);
            return;
        }
        bool remove = texts.Count > 0 && texts.All(s => Kind(PrefixRx().Match(s[QuoteLength(s)..]).Value) == kind);
        EditLines(line => InQuote(line, s =>
        {
            string old = PrefixRx().Match(s).Value, indent = old[..(old.Length - old.TrimStart().Length)], rest = s[old.Length..];
            return indent + (remove ? "" : kind == "1" ? ++n + ". " : prefix) + rest;
        }));
    }

    public void ClearFormatting()
    {
        if (FocusedCell is { } cell) { cell.ClearFormatting(); return; }
        if (Table?.Share(c => c.ClearFormatting()) == true) return;
        int start = SelectionStart, end = start + SelectionLength;
        DocumentLine first = Document.GetLineByOffset(start), last = Document.GetLineByOffset(end);
        if (start != end && first == last && end - start < first.Length && !IsPlain(first)) Change(Chosen(), x => x with { Formats = [] });
        else
        {
            var blocks = _fenced.Where(x => x.First <= last.LineNumber && first.LineNumber <= x.Last).ToList();
            using (Document.RunUpdate())
            {
                for (int i = first.LineNumber, to = last.LineNumber; i <= to; i++)
                {
                    var l = Document.GetLineByNumber(i);
                    if (IsPlain(l) || IsRule(l)) continue;
                    string s = Document.GetText(l);
                    Rewrite(l, Rich.Write(Rich.Read(s, Prefix(s)).Select(x => x with { Formats = [] }), "", StartOf));
                }
                Unfence(blocks); // the code itself stays as it is
            }
        }
        _next = null;
        TextArea.Focus();
    }

    /// <summary>A line across the note, below the one with the caret; one goes on writing after it.</summary>
    public void InsertRule()
    {
        if (InTableCell) return;
        LeaveCode();
        var line = Document.GetLineByOffset(CaretOffset);
        if (IsCode(line.LineNumber)) return;
        bool blank = string.IsNullOrWhiteSpace(Document.GetText(line));
        int at = blank ? line.Offset : line.EndOffset;
        string text = blank ? "---\n" : "\n---\n";
        Document.Replace(at, blank ? line.Length : 0, text);
        CaretOffset = at + text.Length;
        TextArea.Focus();
        TextArea.Caret.BringCaretToView();
    }

    /// <summary>Inserts an empty table on its own lines and moves into its first cell.</summary>
    public void InsertTable(int rows, int cols)
    {
        LeaveCode();
        var line = Document.GetLineByOffset(CaretOffset);
        if (IsCode(line.LineNumber)) return;
        string Row(string cell) => "|" + string.Concat(Enumerable.Repeat($" {cell} |", cols)) + "\n";
        string table = "|" + string.Concat(Enumerable.Range(1, cols).Select(c => $" {L.T("Colonna {0}", c)} |")) + "\n" + Row("---") + string.Concat(Enumerable.Repeat(Row(""), Math.Max(1, rows - 1)));
        bool blank = string.IsNullOrWhiteSpace(Document.GetText(line));
        // Blank lines around it, or Markdown readers glue it to the nearby text.
        string before = !blank ? "\n\n" : line.PreviousLine is { Length: > 0 } ? "\n" : "";
        int at = blank ? line.Offset : line.EndOffset;
        Document.Replace(at, blank ? line.Length : 0, before + table + "\n");
        CaretOffset = at + before.Length + table.Length + 1;
        TextArea.Focus();
        if (TableAt(at + before.Length) is { } t) Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () => t.FocusCell(0, 0));
    }

    [GeneratedRegex(@"^(\s*)(?:([-*+])|(\d+)([.)]))(\s+)(\[[ xX]\]\s+)?")] private static partial Regex ItemRx();

    /// <summary>
    /// Before a new line: formats cannot span lines. What is before the caret and what is after it are written each by
    /// itself, a link too. Returns true when the text has changed.
    /// </summary>
    public bool SplitMarks()
    {
        if (_raw) return false;
        bool changed = !TextArea.Selection.IsEmpty;
        if (changed)
        {
            TextArea.Selection.ReplaceSelectionWithText("");
            Rescan();
            Mend(); // what is left of the line must be in order before it is cut
            Rescan();
        }
        var line = Document.GetLineByOffset(CaretOffset);
        if (IsPlain(line) || IsRule(line)) return changed;
        var (s, prefix, letters, at) = Around(line);
        if (CaretOffset < line.Offset + prefix) return changed;
        var (left, right) = (letters[..at], letters[at..]);
        if (left.Count > 0 && right.Count > 0 && left[^1].Formats.Intersect(right[0].Formats).Any()) // a format goes on below: not from a space
        {
            while (left.Count > 0 && left[^1].Blank) left.RemoveAt(left.Count - 1);
            while (right.Count > 0 && right[0].Blank) right.RemoveAt(0);
        }
        string next = _cell ? "" : BulletRx().IsMatch(s[QuoteLength(s)..]) ? s[..prefix] : s[..QuoteLength(s)], above = Rich.Write(left, s[..prefix]), below = Rich.Write(right, next, StartOf)[next.Length..];
        if (above + below != s) { Rewrite(line, above + below); changed = true; }
        CaretOffset = line.Offset + above.Length;
        return changed;
    }

    bool NewLine()
    {
        bool chosen = !TextArea.Selection.IsEmpty;
        using (Document.RunUpdate()) // one step for Ctrl+Z
        {
            bool split = SplitMarks();
            var line = Document.GetLineByOffset(CaretOffset);
            if (OpensCode(line)) { CaretOffset = line.NextLine.Offset; return true; }
            int head = HeadSign(line);
            if (SelectionLength == 0 && head > 0 && CaretOffset <= line.Offset + head)
            {
                // At the start of a heading the new line goes above it; an empty heading becomes plain text, an empty quote ends.
                string quote = Document.GetText(line.Offset, QuoteLength(Document.GetText(line)));
                if (line.Length > head) Document.Insert(line.Offset, quote + "\n");
                else if (head > quote.Length) Document.Remove(line.Offset + quote.Length, head - quote.Length);
                else Unquote(line);
                TextArea.Caret.BringCaretToView();
                return true;
            }
            if (Keyboard.Modifiers == ModifierKeys.None && (ContinueList(ends: !chosen) || CloseCode())) return true;
            if (split) TextArea.PerformTextInput("\n");
            return split;
        }
    }

    /// <summary>Enter after "```" that starts a block: writes the end too, or all that follows would become code.</summary>
    bool CloseCode()
    {
        var line = Document.GetLineByOffset(CaretOffset);
        if (_cell || SelectionLength > 0 || CaretOffset != line.EndOffset || _fenced.Find(b => b.First == line.LineNumber && !b.Closed) == null) return false;
        var (indent, fence) = Fence(Document.GetText(line));
        Document.Insert(CaretOffset, "\n" + indent + "\n" + indent + fence);
        CaretOffset = line.EndOffset + 1 + indent.Length;
        TextArea.Caret.BringCaretToView();
        return true;
    }

    /// <summary>Enter in a list or in a quote. Ends: on an empty item it ends the list.</summary>
    bool ContinueList(bool ends)
    {
        if (SelectionLength > 0) return false;
        var line = Document.GetLineByOffset(CaretOffset);
        if (IsCode(line.LineNumber)) return false;
        string s = Document.GetText(line);
        string next;
        int prefix, q = QuoteLength(s);
        if (ItemRx().Match(s[q..]) is { Success: true } m)
        {
            prefix = q + m.Length;
            string marker = m.Groups[2].Success ? m.Groups[2].Value : (long.TryParse(m.Groups[3].Value, out var n) ? n + 1 : 1) + m.Groups[4].Value;
            next = s[..q] + m.Groups[1].Value + marker + m.Groups[5].Value + (m.Groups[6].Success ? "[ ] " : "");
        }
        else if (q > 0) (prefix, next) = (q, s[..q]);
        else return false;
        if (CaretOffset - line.Offset < prefix) return false;
        if (ends && string.IsNullOrWhiteSpace(s[prefix..])) Document.Replace(line.Offset, line.Length, prefix > q ? s[..q] : ""); // Enter on an empty item ends the list
        else Document.Insert(CaretOffset, "\n" + next);
        TextArea.Caret.BringCaretToView();
        return true;
    }

    bool IndentList(bool back)
    {
        var first = Document.GetLineByOffset(SelectionStart);
        var last = Document.GetLineByOffset(SelectionStart + SelectionLength);
        string start = Document.GetText(first);
        int quote = QuoteLength(start);
        bool list = ListRx().IsMatch(start[quote..]);
        if (_cell || !list && quote == 0 || IsCode(first.LineNumber)) return false;
        using (Document.RunUpdate())
            for (int i = first.LineNumber; i <= last.LineNumber; i++)
            {
                var l = Document.GetLineByNumber(i);
                string s = Document.GetText(l);
                int q = QuoteLength(s);
                if (!list) // a quote inside a quote
                {
                    if (!back) Document.Insert(l.Offset, "> ");
                    else if (s[..q].Count(c => c == '>') > 1) Unquote(l);
                }
                else if (!back) Document.Insert(l.Offset + q, "    ");
                else Document.Remove(l.Offset + q, s[q..].TakeWhile(c => c == ' ').Take(4).Count());
            }
        return true;
    }
}
