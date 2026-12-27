using System.Globalization;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using static PlainLeaf.Markdown;

namespace PlainLeaf;

/// <summary>
/// Writing as in a word processor. Whatever the change is (typing, deleting, pasting, joining lines...), the letters that
/// stay keep their formats: when the change has broken some signs, the line is written again.
/// </summary>
public sealed partial class NoteEditor
{
    /// <summary>What is typed next, at this place, gets these formats and not those around it. Blanks: the spaces before it that wait for them too.</summary>
    sealed record Next(int Offset, Format[] Formats, int Blanks);
    Next? _next;

    string? _was; // the text before the change; null when there is nothing to look after
    readonly List<int> _origins = []; // for every character of the text, where it was; -1 when it is new
    readonly List<(int From, int To)> _wasPlain = []; // code and tables
    int _wasDraft, _first, _last;
    Next? _given;
    /// <summary>The change is something typed: signs may be on purpose. Trusted: it is a command that has written the right signs by itself.</summary>
    bool _typed, _trusted, _mending;
    /// <summary>A place at the end of a link where one is still writing its words.</summary>
    int _stay = -1;

    TextDocument? _followed;
    void Follow()
    {
        if (_followed == Document) return;
        if (_followed != null) _followed.Changing -= Changing;
        _followed = Document;
        (_was, _next, _stay, _draft) = (null, null, -1, -1);
        if (_followed != null) _followed.Changing += Changing;
    }

    void Changing(object? sender, DocumentChangeEventArgs e)
    {
        if (_mending) return;
        if (_was == null)
        {
            if (_raw || _loading || _fromTable || _linking || !Document.UndoStack.AcceptChanges) return;
            _was = Document.Text;
            _origins.Clear();
            _origins.AddRange(Enumerable.Range(0, _was.Length));
            _wasPlain.Clear();
            foreach (var t in _tables) if (!t.Start.IsDeleted) _wasPlain.Add((t.Start.Offset, t.End));
            for (int i = 1; i <= Math.Min(_code.Length, Document.LineCount); i++) if (_code[i - 1]) _wasPlain.Add((Document.GetLineByNumber(i).Offset, Document.GetLineByNumber(i).EndOffset));
            _wasDraft = _draft > 0 && _draft <= Document.LineCount ? Document.GetLineByNumber(_draft).Offset : -1;
            _given = _typed && _next?.Offset == e.Offset ? _next : null;
            (_first, _last) = (e.Offset, e.Offset);
            KeepBlocks(e.Offset, e.Offset + e.RemovalLength);
        }
        _cut |= e.RemovalLength > 0 && e.RemovedText.IndexOf('\n', 0, e.RemovalLength) >= 0 || _wasCode.Exists(b => Touches(b.Opens) || Touches(b.Closes)) || _wasRules.Exists(Touches);
        bool Touches(Solid x) => e.RemovalLength > 0 && _origins.FindIndex(e.Offset, e.RemovalLength, o => x.From <= o && o < x.To) >= 0;
        _origins.RemoveRange(e.Offset, e.RemovalLength);
        _origins.InsertRange(e.Offset, Enumerable.Repeat(-1, e.InsertionLength));
        _first = Math.Min(_first, e.Offset);
        _last = Math.Max(_last > e.Offset + e.RemovalLength ? _last + e.InsertionLength - e.RemovalLength : 0, e.Offset + e.InsertionLength);
    }

    /// <summary>A line as it was: its letters, and what each character was.</summary>
    sealed class Before(string text, List<Letter> letters, int prefix, bool plain)
    {
        public readonly bool Plain = plain;
        public readonly string Text = text;
        /// <summary>The letter each character belongs to; null for a hidden sign.</summary>
        public readonly Letter?[] Letters = Map(text.Length + 1, letters); // the end of the line may be of two characters
        public readonly int Prefix = prefix;
        static Letter?[] Map(int length, List<Letter> letters)
        {
            var map = new Letter?[length];
            foreach (var l in letters) map.AsSpan(l.At, l.Raw.Length).Fill(l);
            return map;
        }
    }

    readonly Dictionary<int, Before> _lines = [];
    (Before Line, int At) Origin(int at)
    {
        int start = at == 0 ? 0 : _was!.LastIndexOf('\n', at - 1) + 1, end = _was!.IndexOf('\n', at);
        if (!_lines.TryGetValue(start, out var line))
        {
            string s = _was[start..(end < 0 ? _was.Length : end)].TrimEnd('\r');
            bool plain = _wasPlain.Exists(p => p.From <= start && start <= p.To);
            int prefix = plain ? 0 : Prefix(s, start == _wasDraft);
            _lines[start] = line = new Before(s, plain ? [.. s.Select((c, i) => new Letter(c.ToString(), c.ToString(), [], i))] : Rich.Read(s, prefix), prefix, plain);
        }
        return (line, at - start);
    }

    /// <summary>After a change: puts in order the lines it has touched.</summary>
    void Mend()
    {
        if (_was == null) { _typed = _trusted = false; return; }
        _mending = true;
        try
        {
            if (!_trusted)
            {
                if (MendBlocks()) Rescan();
                int last = Document.GetLineByOffset(Math.Min(_last, Document.TextLength)).LineNumber;
                for (var l = Document.GetLineByOffset(Math.Min(_first, Document.TextLength)); l != null && l.LineNumber <= last; l = l.NextLine) MendLine(l);
            }
        }
        finally
        {
            _lines.Clear();
            _was = null;
            _given = null;
            _mending = _typed = _trusted = false;
        }
    }

    void MendLine(DocumentLine l)
    {
        string s = Document.GetText(l);
        var from = _origins.GetRange(l.Offset, s.Length);
        if (!_typed && from.TrueForAll(o => o < 0)) return; // all new
        // Two signs left side by side, "~~~~", are not the start of a block of code.
        bool broken = !_typed && _fenced.Exists(b => b.First == l.LineNumber) && from.Find(o => o >= 0) is var some && !Origin(some).Line.Plain;
        if (IsPlain(l) && !broken)
        {
            string kept = string.Concat(s.Where((_, i) => from[i] < 0 || Origin(from[i]) is var (line, at) && line.Letters[at] is { } x && (x.Shown == Rich.Picture || at == x.End - 1)));
            if (kept.Length < s.Length) Rewrite(l, kept);
            return;
        }

        int caret = CaretOffset - l.Offset, before = 0, prefix = Prefix(s), head = 0;
        while (head < prefix && (from[head] < 0 || Origin(from[head]) is var (line, at) && (at < line.Prefix || _typed && line.Letters[at] != null))) head++;
        while (head > 0 && head < prefix && Prefix(s[..head]) != head) head--;
        var want = new List<Letter>();
        bool fine = head == prefix, asTyped = _typed && _given == null;
        var actual = Rich.Read(s, prefix);
        var here = new Letter?[s.Length];
        foreach (var x in actual) here.AsSpan(x.At, x.Raw.Length).Fill(x);
        var made = asTyped ? Finished(s, from) : null;
        for (int i = head; i < s.Length;)
        {
            int start = i;
            if (from[i] < 0)
            {
                while (i < s.Length && from[i] < 0) i++;
                Added(start, i);
            }
            else
            {
                var (line, at) = Origin(from[i]);
                i++;
                if (line.Letters[at] is not { } x) { fine &= here[start] == null && at >= line.Prefix; continue; }
                if (x.Shown == Rich.Picture) // whole, or not at all
                {
                    if (at != x.At) continue;
                    int n = Enumerable.Range(0, x.Raw.Length).TakeWhile(k => start + k < s.Length && from[start + k] == from[start] + k).Count();
                    if (n < x.Raw.Length) { fine = false; continue; }
                    i = start + n;
                }
                else if (at != x.End - 1) // the "\" before a letter: together, or not at all
                {
                    fine &= i < s.Length && from[i] == from[start] + 1;
                    continue;
                }
                want.Add(x with { At = x.Shown == Rich.Picture ? start : start + 1 - x.Raw.Length });
                fine &= here[start] is { } now ? Array.TrueForAll(x.Formats, now.Formats.Contains) : made is { } m && Array.Exists(m.Signs, g => g.At <= start && start < g.To);
            }
        }
        before = want.Count(x => x.End <= caret);
        if (!asTyped) fine = head == prefix && Rich.Same(actual, want) && !Rich.Tangled(s);
        else if (fine) (want, before) = (actual, actual.Count(x => x.End <= caret));
        bool mine = 0 <= caret && caret <= s.Length;
        var trimmed = Rich.Trim(want);
        if (!fine || actual.Zip(trimmed).Any(x => x.First.Blank && x.First.Formats.Length != x.Second.Formats.Length))
        {
            s = Rich.Write(want, s[..head], StartOf);
            Rewrite(l, s);
            if (mine) CaretOffset = l.Offset + Place(s, head, before);
        }
        if (!mine) return;
        // The spaces just written, or left at the end, wait for the next letter to have the format of the piece.
        var after = Rich.Read(s, head);
        int blanks = 0;
        while (blanks < before && after.Count == want.Count && want[before - 1 - blanks] is { Blank: true } b && b.Formats.Any(f => !f.Link && !after[before - 1 - blanks].Formats.Contains(f))) blanks++;
        _next = blanks > 0 ? new Next(CaretOffset, [.. want[before - 1].Formats.Where(f => !f.Link)], blanks) : null;

        void Added(int a, int b)
        {
            int left = l.Offset + a > 0 ? _origins[l.Offset + a - 1] : -1, right = l.Offset + b < _origins.Count ? _origins[l.Offset + b] : -1;
            Format[] around = [];
            if (_given is { } given)
            {
                var link = left >= 0 && _was![left] != '\n' && Origin(left) is var (y, m) ? Formats(y, m + 1).Where(f => f.Link) : [];
                around = [.. link, .. given.Formats.Where(f => !f.Link && !(f.Plain && link.Any(x => x.Plain)))];
                for (int n = 1; n <= given.Blanks && n <= want.Count && want[^n].Blank; n++) want[^n] = given.Formats.Aggregate(want[^n], (x, f) => x.With(f));
            }
            else if (_typed || a > prefix || b < s.Length)
            {
                // In place of something: the formats of its first letter. Otherwise those of where it is.
                Letter? old = null;
                if (left >= 0 || l.Offset + a == 0)
                    for (int o = left + 1; old == null && o < (right < 0 ? _was!.Length : right); o++) if (_was![o] != '\n') old = Origin(o) is var (x, n) ? x.Letters[n] : null;
                if (old != null) // a link chosen with its signs is gone with them
                {
                    around = [.. old.Formats.Where(f => !f.Link || here[a]?.Formats.Contains(f) == true)];
                    fine &= Array.TrueForAll(around, f => here[a] is not { Blank: false } now || now.Formats.Contains(f));
                }
                else if (left >= 0 && _was![left] != '\n' && Origin(left) is var (w, p)) around = Formats(w, p + 1);
                else if (right >= 0 && Origin(right) is var (z, k)) around = Formats(z, k);
            }
            var words = _typed ? s[a..b].Select((c, i) => new Letter(c.ToString(), c.ToString(), [], i)) : Rich.Read(s[a..b]);
            foreach (var x in words) want.Add(x with { At = a + x.At, Formats = [.. around.Where(f => !x.Has(f.Kind) && !(f.Plain && x.Formats.Any(own => own.Plain))), .. x.Formats] });
        }
        static Format[] Formats(Before line, int at) => line.Text.Length > 0 && at >= line.Prefix ? Rich.FormatsAt(line.Text, at) : [];
    }

    /// <summary>The piece that the sign just typed closes: "**so**" written by hand becomes bold. A "*" inside a word, or in a sum, is only a "*".</summary>
    static Span? Finished(string s, List<int> from)
    {
        int at = from.IndexOf(-1);
        if (at < 0 || from.LastIndexOf(-1) != at) return null;
        foreach (var x in Rich.Spans(s))
            if (x.End == at + 1 && x.Mark != "\\" && (x.Mark == "link" || x.Start == 0 || !char.IsLetterOrDigit(s[x.Start - 1]))) return x;
        return null;
    }

    /// <summary>Changes only the part of the line that is different, so that the caret and what follows the text stay in place.</summary>
    void Rewrite(DocumentLine l, string text)
    {
        string s = Document.GetText(l);
        int a = 0, b = 0, room = Math.Min(s.Length, text.Length);
        while (a < room && s[a] == text[a]) a++;
        while (b < room - a && s[^(b + 1)] == text[^(b + 1)]) b++;
        if (a == s.Length && a == text.Length) return;
        if (!_mending) _trusted = true;
        Document.Replace(l.Offset + a, s.Length - a - b, text[a..^b]);
    }

    /// <summary>Where the caret goes in a line to have this many letters before it: right after the last, inside its formats.</summary>
    static int Place(string s, int prefix, int before)
    {
        var letters = Rich.Read(s, prefix);
        return before > 0 && before <= letters.Count ? letters[before - 1].End : letters.Count > 0 ? letters[0].At : s.Length;
    }

    /// <summary>The line of the caret as letters, how long its first signs are, and how many letters are before the caret.</summary>
    (string Text, int Prefix, List<Letter> Letters, int Before) Around(DocumentLine line)
    {
        string s = Document.GetText(line);
        int prefix = Prefix(s, line.LineNumber == _draft), at = CaretOffset - line.Offset;
        var letters = Rich.Read(s, prefix);
        return (s, prefix, letters, letters.Count(x => x.End <= at));
    }

    bool IsPlain(DocumentLine line) => IsCode(line.LineNumber) || InTable(line);

    // ---------- signs at the start of a line ----------

    /// <summary>A line of "---" just typed, which still shows its signs; -1 when there is none.</summary>
    int _draft = -1;

    [System.Text.RegularExpressions.GeneratedRegex(@"^\s*(?:[-*+]|\d+[.)])\s(?:\[[ xX]\](?:\s|$))?")] private static partial System.Text.RegularExpressions.Regex BulletRx();

    /// <summary>Length of the signs that start a line: quote, title, bullet or number, checkbox. A divider is all signs.</summary>
    int Prefix(string s, bool draft = false)
    {
        if (_cell) return 0;
        if (RuleRx().IsMatch(s)) return draft ? 0 : s.Length;
        int q = QuoteLength(s);
        string rest = s[q..];
        return q + (HeadRx().Match(rest) is { Success: true } h && h.Groups[2].Length > 0 ? h.Groups[1].Length + 1 : BulletRx().Match(rest).Length);
    }

    /// <summary>The same for a line about to be written, which must not start a block of code either.</summary>
    int StartOf(string s) => !_cell && s.TrimStart() is var t && (t.StartsWith("```", StringComparison.Ordinal) || t.StartsWith("~~~", StringComparison.Ordinal)) ? -1 : Prefix(s);

    bool IsRule(DocumentLine line) => !_raw && !_cell && line.LineNumber != _draft && line.Length > 2 && !IsCode(line.LineNumber) && RuleRx().IsMatch(Document.GetText(line));

    // ---------- deleting and moving ----------

    /// <summary>
    /// Backspace and Delete: act on the letters one sees, or on the bullet, the line above or below, never on signs.
    /// Returns false when the normal behaviour is fine.
    /// </summary>
    public bool DeleteVisible(bool back, bool word = false)
    {
        if (_raw) return false;
        if (DeleteAtCodeEnd(back)) return true;
        if (!TextArea.Selection.IsEmpty) return false;
        var line = Document.GetLineByOffset(CaretOffset);
        if (IsPlain(line)) return false;
        if (IsRule(line)) { Document.Remove(line.Offset, line.Length); return true; }
        var (_, prefix, letters, at) = Around(line);
        if (back ? at > 0 : at < letters.Count)
        {
            int a = at, b = at;
            if (back) a = word ? Word(letters, at, -1) : Step(letters, at, -1); else b = word ? Word(letters, at, 1) : Step(letters, at, 1);
            if (back) CaretOffset = line.Offset + letters[at - 1].End;
            bool link = letters[a].Has("link");
            Document.Remove(line.Offset + letters[a].At, letters[b - 1].End - letters[a].At);
            if (link) _stay = CaretOffset;
        }
        else if (back)
        {
            var above = line.PreviousLine;
            if (prefix > 0)
            {
                string s = Document.GetText(line);
                int quote = QuoteLength(s);
                if (HeadSign(line) == prefix) JoinHeadingUp(line, prefix);
                else if (s[quote] == ' ') IndentList(true);
                else Document.Remove(line.Offset + quote, prefix - quote);
            }
            else if (above == null) return !_cell;
            else if (IsRule(above)) Document.Remove(above.Offset, above.TotalLength);
            else if (!InTable(above) || line.Length == 0) { CaretOffset = line.Offset; Document.Remove(above.EndOffset, above.DelimiterLength); }
        }
        else
        {
            if (line.NextLine is not { } below) return !_cell;
            if (line.Length == 0) Document.Remove(line.Offset, line.TotalLength);
            else if (IsRule(below)) Document.Remove(line.EndOffset, line.DelimiterLength + below.Length);
            else if (!InTable(below) && !OpensCode(below)) { CaretOffset = line.EndOffset; Document.Remove(line.EndOffset, line.DelimiterLength); }
        }
        SkipHeadSign();
        TextArea.Caret.BringCaretToView();
        return true;
    }

    /// <summary>One letter further: the two halves of an emoji, or a letter and its accent, are one.</summary>
    static int Step(List<Letter> letters, int at, int way)
    {
        bool Joined(int i) => i > 0 && i < letters.Count && letters[i].Shown[0] is var c && (char.IsLowSurrogate(c) || CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark);
        do at += way; while (Joined(at));
        return at;
    }

    static int Word(List<Letter> letters, int at, int way)
    {
        bool More() => way < 0 ? at > 0 : at < letters.Count;
        Letter Beside() => letters[way < 0 ? at - 1 : at];
        void Skip(Func<Letter, bool> what) { while (More() && what(Beside())) at += way; }
        if (way < 0) Skip(x => x.Blank);
        if (More() && !Beside().Blank)
        {
            bool letter = char.IsLetterOrDigit(Beside().Shown[0]);
            Skip(x => !x.Blank && char.IsLetterOrDigit(x.Shown[0]) == letter);
        }
        if (way > 0) Skip(x => x.Blank);
        return at;
    }

    /// <summary>Left and Right go from letter to letter: a hidden sign is not a step. Returns false when the normal behaviour is fine.</summary>
    bool MoveVisible(bool left, bool select)
    {
        if (_raw || !select && !TextArea.Selection.IsEmpty) return false;
        var line = Document.GetLineByOffset(CaretOffset);
        if (IsPlain(line) || IsRule(line)) return false;
        var (s, _, letters, at) = Around(line);
        if (letters.Count == s.Length || left && at == 0) { if (left && at == 0 && !select && HeadSign(line) == 0 && Prefix(s) == 0) CaretOffset = line.Offset; return false; }
        int to;
        if (left) to = Step(letters, at, -1) is var i && i > 0 ? letters[i - 1].End : letters[0].At;
        else if (at < letters.Count) to = letters[Step(letters, at, 1) - 1].End;
        else if (CaretOffset < line.EndOffset) to = s.Length; // out of the format that ends the line
        else return false;
        var old = TextArea.Caret.Position;
        CaretOffset = line.Offset + to;
        if (select) TextArea.Selection = TextArea.Selection.StartSelectionOrSetEndpoint(old, TextArea.Caret.Position);
        TextArea.Caret.BringCaretToView();
        return true;
    }

    /// <summary>A piece of the note as Markdown that is whole by itself: half of a bold phrase is bold too.</summary>
    string Fragment(int from, int to)
    {
        var lines = new List<string>();
        for (var l = Document.GetLineByOffset(from); l != null && l.Offset <= to; l = l.NextLine)
        {
            string s = Document.GetText(l);
            int a = Math.Max(from - l.Offset, 0), b = Math.Min(to - l.Offset, s.Length);
            if (a == 0 && b == s.Length || a > b || _raw || IsPlain(l)) { lines.Add(a > b ? "" : s[a..b]); continue; }
            int prefix = Prefix(s);
            lines.Add(Rich.Write(Rich.Read(s, prefix).Where(x => a <= x.At && x.End <= b), a < prefix ? s[a..Math.Min(prefix, b)] : ""));
        }
        return string.Join("\n", lines);
    }
}
