using ICSharpCode.AvalonEdit.Document;

namespace PlainLeaf;

/// <summary>
/// Code blocks, tables and dividers stay whole whatever is deleted, pasted or typed over a selection that goes across their edges:
/// what is left of a block of code has its first and its last line, and what was outside is not taken in.
/// </summary>
public sealed partial class NoteEditor
{
    /// <summary>A hidden line of a code block, a table or a divider, as it was before the change. Keep: its text.</summary>
    readonly record struct Solid(int From, int To, string Keep);
    readonly List<(Solid Opens, Solid Closes)> _wasCode = [];
    readonly List<Solid> _wasTables = [], _wasRules = [];
    /// <summary>The change has joined lines, or cut a block.</summary>
    bool _cut;

    void KeepBlocks(int from, int to)
    {
        _cut = false;
        _wasCode.Clear();
        _wasTables.Clear();
        _wasRules.Clear();
        Solid Of(DocumentLine l) => new(l.Offset, l.EndOffset, Document.GetText(l));
        foreach (var b in _fenced)
            if (b.Closed && b.Last <= Document.LineCount && Document.GetLineByNumber(b.First) is var first && Document.GetLineByNumber(b.Last) is var last && OpensCode(first) && ClosesCode(last)) _wasCode.Add((Of(first), Of(last)));
        foreach (var t in _tables)
            if (!t.Start.IsDeleted && t.End <= Document.TextLength) _wasTables.Add(new(t.Start.Offset, t.End, ""));
        for (var l = Document.GetLineByOffset(from); l != null && l.Offset <= to; l = l.NextLine)
            if (IsRule(l)) _wasRules.Add(Of(l));
    }

    /// <summary>After a change that has joined lines: puts the blocks in order. Returns true when the text has changed.</summary>
    bool MendBlocks()
    {
        if (!_cut || _wasCode.Count == 0 && _wasTables.Count == 0 && _wasRules.Count == 0) return false;
        int caret = CaretOffset;
        bool changed = false;

        // What is all there stays on lines of its own.
        foreach (var x in _wasTables) Alone(x);
        foreach (var x in _wasRules) if (!Alone(x)) Clear(x);
        var state = _wasCode.Select(b => (b.Opens, b.Closes, Open: Alone(b.Opens), Close: Alone(b.Closes))).ToList();
        foreach (var b in state)
        {
            if (!b.Open) Clear(b.Opens);
            if (!b.Close) Clear(b.Closes);
        }
        var noEnd = state.Where(b => b.Open && !b.Close).ToList();
        var noStart = state.Where(b => !b.Open && b.Close).ToList();
        if (noEnd.Count == 1 && noStart.Count == 1) { } // from the code of a block to that of another: they become one
        else if (noEnd.Count == 1)
        {
            // What was after the code, on the line where the two have been joined, is code too.
            var line = Document.GetLineByOffset(_last);
            int old = _last < _origins.Count ? _origins[_last] : -1;
            if (old >= 0 && _wasTables.Concat(_wasRules).Concat(_wasCode.Select(b => b.Opens)).Any(x => x.From == old)) Put(_last, 0, "\n" + noEnd[0].Closes.Keep + "\n", after: true); // the line is of another block
            else Put(line.EndOffset, 0, (line.Offset == _origins.IndexOf(noEnd[0].Opens.From) ? "\n\n" : "\n") + noEnd[0].Closes.Keep, after: true);
        }
        else if (noStart.Count == 1)
        {
            // What is left of the line of code is on the line of the words before it; the block starts from the next.
            var line = Document.GetLineByOffset(_last);
            int end = _origins.IndexOf(noStart[0].Closes.From);
            bool own = _last == line.Offset && line.Length > 0;
            var start = own ? line : line.NextLine;
            if (start != null && start.Offset < end) Put(start.Offset, 0, noStart[0].Opens.Keep + "\n", after: false);
            else if (Document.GetLineByOffset(end) is var last) // no code is left
            {
                if (last.PreviousLine is { } above) Put(above.EndOffset, last.EndOffset - above.EndOffset, "", after: false);
                else Put(last.Offset, last.TotalLength, "", after: false);
            }
        }
        if (changed) CaretOffset = Math.Min(caret, Document.TextLength);
        return changed;

        // True when it is still there. Something next to it, on its line, goes on another.
        bool Alone(Solid x)
        {
            int length = x.To - x.From, at = _origins.IndexOf(x.From);
            if (at < 0) return false;
            for (int k = 0; k < length; k++) if (at + k >= _origins.Count || _origins[at + k] != x.From + k) return false;
            if (at + length < Document.TextLength && Document.GetCharAt(at + length) is not ('\r' or '\n')) Put(at + length, 0, "\n", after: caret == at + length && _last < at + length);
            if (at > 0 && Document.GetCharAt(at - 1) is not ('\r' or '\n')) Put(at, 0, "\n", after: true);
            return true;
        }
        void Clear(Solid x)
        {
            for (int at = _origins.FindIndex(o => x.From <= o && o < x.To); at >= 0; at = _origins.FindIndex(o => x.From <= o && o < x.To))
            {
                int n = 1;
                while (at + n < _origins.Count && _origins[at + n] is var o && x.From <= o && o < x.To) n++;
                Put(at, n, "", after: false);
            }
        }
        // After: the caret, and what has been changed, stay before what is written at their place.
        void Put(int at, int gone, string text, bool after)
        {
            Document.Replace(at, gone, text);
            _origins.RemoveRange(at, gone);
            _origins.InsertRange(at, Enumerable.Repeat(-1, text.Length));
            int Moved(int p) => p < at || p == at && after ? p : p >= at + gone ? p + text.Length - gone : at;
            (caret, _first, _last, changed) = (Moved(caret), Math.Min(_first, at), Moved(_last), true);
        }
    }
}
