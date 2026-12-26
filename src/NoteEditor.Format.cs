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

    readonly record struct Span(string Mark, int Start, int End, int InnerStart, int InnerEnd)
    {
        /// <summary>What is hidden: the signs before the words and those after.</summary>
        public (int At, int To)[] Signs => [(Start, InnerStart), (InnerEnd, End)];
    }

    /// <summary>Formatted pieces of a line, nested ones included.</summary>
    static List<Span> Spans(string s)
    {
        var list = new List<Span>();
        void Scan(int from, int length)
        {
            foreach (Match m in InlineRx().Matches(s.Substring(from, length)))
            {
                var (mark, g) = m.Groups["e"].Success ? ("\\", m.Groups["e"]) : m.Groups["al"].Success ? ("link", m.Groups["al"]) : m.Groups["c"].Success ? ("`", m.Groups["ct"]) : m.Groups["u"].Success ? ("link", m.Groups["lt"])
                    : m.Groups["w"].Success ? ("link", m.Groups["wt"].Success ? m.Groups["wt"] : m.Groups["w"])
                    : m.Groups["b"].Success ? ("**", m.Groups["bt"]) : m.Groups["s"].Success ? ("~~", m.Groups["st"]) : m.Groups["h"].Success ? ("==", m.Groups["ht"])
                    : m.Groups["i"].Success ? ("*", m.Groups["it"]) : ("", m.Groups[0]);
                if (mark == "") continue;
                int at = from + g.Index;
                list.Add(new Span(mark, from + m.Index, from + m.Index + m.Length, at, at + g.Length));
                if (mark is not ("`" or "\\") && !m.Groups["w"].Success && !m.Groups["al"].Success) Scan(at, g.Length);
            }
        }
        Scan(0, s.Length);
        return list;
    }

    public HashSet<string> MarksAtCaret()
    {
        if (FocusedCell is { } cell) return cell.MarksAtCaret();
        var line = Document.GetLineByOffset(CaretOffset);
        if (IsCode(line.LineNumber)) return [];
        int at = CaretOffset - line.Offset;
        return Spans(Document.GetText(line)).Where(x => x.Start < at && at < x.End || x.InnerStart == at && x.Start < at).Select(x => x.Mark).ToHashSet();
    }

    /// <summary>
    /// Adds or removes a mark on part of a line. Without a selection it works on the word, or opens an empty pair.
    /// The dot is the colour of a highlight; with repaint, what is highlighted already changes colour instead of going back to plain text.
    /// </summary>
    static (string Text, int Start, int Length) Toggle(string s, int start, int length, string mark, string dot = "", bool repaint = false)
    {
        string open = mark + dot;
        while (length > 0 && char.IsWhiteSpace(s[start])) { start++; length--; }
        while (length > 0 && char.IsWhiteSpace(s[start + length - 1])) length--;
        int end = start + length;
        var spans = Spans(s);
        var inside = spans.Where(x => x.Mark == mark && x.Start <= start && end <= x.End).ToList();
        if (repaint && inside.Count > 0) return Repaint(s, inside[^1], start, length, open, mark, spans);
        // At the end of the piece the command means "from here on, plain text".
        if (length == 0 && inside.Count > 0 && start == inside[^1].InnerEnd) return (s, inside[^1].End, 0);
        if (inside.Count > 0 && (length > 0 || inside[^1].Start < start && start < inside[^1].End))
        {
            var x = inside[^1];
            string inner = s[x.InnerStart..x.InnerEnd];
            int from = Math.Clamp(start, x.InnerStart, x.InnerEnd), to = Math.Clamp(end, x.InnerStart, x.InnerEnd);
            return (s[..x.Start] + inner + s[x.End..], x.Start + from - x.InnerStart, to - from);
        }
        int caret = -1;
        if (length == 0)
        {
            caret = start;
            while (start > 0 && char.IsLetterOrDigit(s[start - 1])) start--;
            while (end < s.Length && char.IsLetterOrDigit(s[end])) end++;
        }
        else // pieces with the same mark, also those only touched, become one with the new one
        {
            var same = spans.Where(x => x.Mark == mark && x.Start < end && start < x.End).ToList();
            if (same.Count > 0) (start, end) = (Math.Min(start, same[0].Start), Math.Max(end, same[^1].End));
            foreach (var (at, to) in same.SelectMany(x => x.Signs).OrderByDescending(c => c.At))
            {
                s = s.Remove(at, to - at);
                end -= to - at;
            }
        }
        string text = s[..start] + open + s[start..end] + mark + s[end..];
        return caret >= 0 ? (text, caret + open.Length, 0) : (text, start + open.Length, end - start);
    }

    /// <summary>Another colour for a highlighted piece, or only for the words selected in it: then the piece is cut around them.</summary>
    static (string Text, int Start, int Length) Repaint(string s, Span x, int start, int length, string open, string mark, List<Span> spans)
    {
        int from = Math.Clamp(start, x.InnerStart, x.InnerEnd), to = Math.Clamp(start + length, x.InnerStart, x.InnerEnd);
        bool Cuts(int at) => spans.Exists(y => y != x && x.InnerStart <= y.Start && y.Start < at && at < y.End);
        string before = s[x.InnerStart..from], after = s[to..x.InnerEnd], old = s[x.Start..x.InnerStart];
        if (from == to || Cuts(from) || Cuts(to)) return (s[..x.Start] + open + s[x.InnerStart..], from + open.Length - old.Length, to - from);
        // A mark next to a space would not count.
        string Piece(string t) => t.Trim() is var w && w == "" ? t : t[..^t.TrimStart().Length] + old + w + mark + t[t.TrimEnd().Length..];
        string head = s[..x.Start] + Piece(before) + open;
        return (head + s[from..to] + mark + Piece(after) + s[x.End..], head.Length, to - from);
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
        int from = SelectionStart, to = from + SelectionLength, reach = from == to ? 1 : 0;
        using (Document.RunUpdate())
            for (var l = Document.GetLineByOffset(to); l != null && l.EndOffset >= from; l = l.PreviousLine)
            {
                if (IsCode(l.LineNumber) || InTable(l)) continue;
                foreach (var (at, end) in Spans(Document.GetText(l)).Where(x => x.Mark == "==" && l.Offset + x.Start < to + reach && from - reach < l.Offset + x.End).SelectMany(x => x.Signs).OrderByDescending(c => c.At))
                    Document.Remove(l.Offset + at, end - at);
            }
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

    /// <summary>
    /// Backspace and Delete near hidden signs: act on the letters one sees, and drop the signs once nothing is left between them.
    /// Returns false when the normal behaviour is fine.
    /// </summary>
    public bool DeleteVisible(bool back)
    {
        if (_raw) return false;
        if (DeleteAtCodeEnd(back)) return true;
        int from = SelectionStart, to = from + SelectionLength;
        var line = Document.GetLineByOffset(from);
        if (to > line.EndOffset || IsCode(line.LineNumber) || InTable(line)) return false;
        string s = Document.GetText(line);
        var spans = Spans(s).Where(x => x.Mark != "link").ToList();
        int head = HeadSign(line), a = from - line.Offset, b = to - line.Offset;
        if (a != b && a < head && head < b && b < s.Length) a = head;
        else if (spans.Count == 0 && (a != b || (back ? a > head : head <= a && a < s.Length))) return false;
        var sign = new bool[s.Length];
        foreach (var (at, end) in spans.SelectMany(x => x.Signs)) sign.AsSpan(at..end).Fill(true);
        if (a == b)
        {
            if (back)
            {
                while (a > head && sign[a - 1]) a--;
                if (head > 0 && a <= head) { JoinHeadingUp(line, head); return true; }
                if (a == 0) { CaretOffset = line.Offset; return false; } // join with the line above
                b = a--;
                if (a > 0 && char.IsLowSurrogate(s[a])) a--;
            }
            else
            {
                b = Math.Max(b, head);
                while (b < s.Length && sign[b]) b++;
                if (b == s.Length && line.NextLine is { } below && HeadSign(below) is > 0 and var sign2)
                {
                    if (s == "") Document.Remove(line.Offset, line.TotalLength);
                    else Document.Remove(line.EndOffset, line.DelimiterLength + sign2);
                    SkipHeadSign();
                    return true;
                }
                if (b == s.Length) { CaretOffset = line.EndOffset; return false; }
                a = b++;
                if (b < s.Length && char.IsLowSurrogate(s[b])) b++;
            }
        }
        var gone = new bool[s.Length];
        for (int i = a; i < b; i++) gone[i] = !sign[i];
        foreach (var x in spans)
            if (Enumerable.Range(x.InnerStart, x.InnerEnd - x.InnerStart).All(i => sign[i] || gone[i]))
            {
                foreach (var (at, end) in x.Signs) gone.AsSpan(at..end).Fill(true);
            }
        TextArea.ClearSelection();
        using (Document.RunUpdate())
            for (int i = s.Length - 1; i >= 0; i--)
                if (gone[i]) Document.Remove(line.Offset + i, 1);
        TextArea.Caret.BringCaretToView();
        return true;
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
        Document.Replace(at, length, fenced);
        Select(at + fenced.IndexOf('\n') + 1, text.Length);
    }

    /// <summary>A line that is all code by itself, without its signs: in a block they would be letters.</summary>
    static string BareCode(string s)
    {
        foreach (var x in Spans(s))
            if (x.Mark == "`" && s[..x.Start].Trim() == "" && s[x.End..].Trim() == "") return s[..x.Start] + s[x.InnerStart..x.InnerEnd];
        return s;
    }

    /// <summary>Code blocks become plain text: only their first and last line go.</summary>
    void Unfence(List<Fenced> blocks)
    {
        using (Document.RunUpdate())
            foreach (int i in blocks.SelectMany(b => b.Closed ? new[] { b.First, b.Last } : [b.First]).OrderDescending())
            {
                var l = Document.GetLineByNumber(i);
                if (l.NextLine == null && l.PreviousLine is { } above) Document.Remove(above.EndOffset, l.EndOffset - above.EndOffset);
                else Document.Remove(l.Offset, l.TotalLength);
            }
    }

    /// <summary>Every line has this mark from its first letter to the last.</summary>
    public bool IsAll(string mark) => Lines(Text).All(l => l.Trim() == "" || Spans(l).Exists(x => x.Mark == mark && x.Start <= l.Length - l.TrimStart().Length && l.TrimEnd().Length <= x.End));

    /// <summary>Bold, italic and the like, on or off. With repaint, a highlighted text takes the colour in use.</summary>
    public void Wrap(string mark, bool repaint = false)
    {
        if (FocusedCell is { } cell) { cell.Wrap(mark, repaint); return; }
        if (Table?.Share(c => c.Wrap(mark, repaint), repaint ? null : mark) == true) return;
        string dot = mark == "==" ? App.Settings?.Marker ?? "" : "";
        TrimHeadSign();
        int start = SelectionStart, end = start + SelectionLength;
        DocumentLine first = Document.GetLineByOffset(start), last = Document.GetLineByOffset(end);
        if (first == last)
        {
            if (IsCode(first.LineNumber)) return;
            var r = Toggle(Document.GetText(first), start - first.Offset, end - start, mark, dot, repaint);
            Document.Replace(first.Offset, first.Length, r.Text);
            Select(Document.GetLineByNumber(first.LineNumber).Offset + r.Start, r.Length);
        }
        else
        {
            // Marks cannot span lines: each line gets its own, after the bullet or heading sign.
            var parts = new List<(int Line, int From, int To)>();
            for (var l = first; l != null && l.LineNumber <= last.LineNumber; l = l.NextLine)
            {
                if (IsCode(l.LineNumber) || InTable(l)) continue;
                string s = Document.GetText(l);
                int from = Math.Max(_cell ? 0 : PrefixRx().Match(s).Length, start - l.Offset), to = Math.Min(s.TrimEnd().Length, end - l.Offset);
                if (to > from) parts.Add((l.LineNumber, from, to));
            }
            bool Has((int Line, int From, int To) p) => Spans(Document.GetText(Document.GetLineByNumber(p.Line))).Exists(x => x.Mark == mark && x.Start <= p.From && p.To <= x.End);
            bool all = parts.All(Has);
            using (Document.RunUpdate())
                foreach (var p in parts)
                {
                    if (!all && !repaint && Has(p)) continue;
                    var l = Document.GetLineByNumber(p.Line);
                    Document.Replace(l.Offset, l.Length, Toggle(Document.GetText(l), p.From, p.To - p.From, mark, dot, repaint).Text);
                }
            SelectLines(first.LineNumber, last.LineNumber);
        }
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
        bool part = start != end && first == last && end - start < first.Length;
        int a = start - first.Offset, b = end - first.Offset;
        var blocks = _fenced.Where(x => x.First <= last.LineNumber && first.LineNumber <= x.Last).ToList();
        // Remove just the signs: caret and selection stay on the same letters.
        using (Document.RunUpdate())
        {
            for (int i = first.LineNumber, to = last.LineNumber; i <= to; i++)
            {
                var l = Document.GetLineByNumber(i);
                if (IsCode(i) || InTable(l)) continue;
                string s = Document.GetText(l);
                var cuts = Spans(s).Where(x => x.Mark != "\\" && (!part || x.Start < b && a < x.End)).SelectMany(x => x.Signs).ToList();
                if (!part && !_cell) cuts.Add((0, PrefixRx().Match(s).Length));
                foreach (var (at, stop) in cuts.OrderByDescending(c => c.At)) Document.Remove(l.Offset + at, stop - at);
            }
            Unfence(blocks); // the code itself stays as it is
        }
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
    /// Before a new line: marks cannot span lines. At the edge of a formatted piece the caret steps out of its hidden signs;
    /// in the middle the piece is closed here and opened again after the caret. Links are never cut.
    /// Returns true when the text has changed.
    /// </summary>
    public bool SplitMarks()
    {
        if (_raw) return false;
        bool changed = SelectionLength > 0 && DeleteVisible(true);
        var line = Document.GetLineByOffset(CaretOffset);
        if (SelectionLength > 0 || IsCode(line.LineNumber) || InTable(line)) return changed;
        string s = Document.GetText(line);
        var spans = Spans(s);
        int at = CaretOffset - line.Offset;
        // A space left at the end of a piece would make its marks invalid in the file.
        while (at > 0 && char.IsWhiteSpace(s[at - 1]) && spans.Exists(x => x.Mark != "link" && x.InnerEnd == at && x.InnerStart < at - 1))
        {
            Document.Remove(line.Offset + --at, 1);
            s = s.Remove(at, 1);
            spans = Spans(s);
            changed = true;
        }
        for (int before = -1; before != at;)
        {
            before = at;
            foreach (var x in spans)
                if (x.Start < at && at <= x.InnerStart) at = x.Start;
                else if (at < x.End && (at >= x.InnerEnd || x.Mark == "link" && at > x.Start)) at = x.End;
        }
        CaretOffset = line.Offset + at;
        var cut = spans.Where(x => x.Start < at && at < x.End).OrderBy(x => x.Start).ToList();
        if (cut.Count == 0) return changed;
        int from = at, to = at; // a mark next to a space would not count
        while (char.IsWhiteSpace(s[from - 1])) from--;
        while (char.IsWhiteSpace(s[to])) to++;
        string close = string.Concat(Enumerable.Reverse(cut).Select(x => s[x.InnerEnd..x.End])), open = string.Concat(cut.Select(x => s[x.Start..x.InnerStart]));
        Document.Replace(line.Offset + from, to - from, close + open);
        CaretOffset = line.Offset + from + close.Length;
        return true;
    }

    bool NewLine()
    {
        using (Document.RunUpdate()) // one step for Ctrl+Z
        {
            bool split = SplitMarks();
            var line = Document.GetLineByOffset(CaretOffset);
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
            if (Keyboard.Modifiers == ModifierKeys.None && (ContinueList() || CloseCode())) return true;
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

    public bool ContinueList()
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
        if (string.IsNullOrWhiteSpace(s[prefix..])) Document.Replace(line.Offset, line.Length, prefix > q ? s[..q] : ""); // Enter on an empty item ends the list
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
