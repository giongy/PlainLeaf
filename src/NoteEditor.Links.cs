using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;
using static PlainLeaf.Markdown;

namespace PlainLeaf;

/// <summary>Links to notes and to pages: what a click opens, and the commands that write them.</summary>
public sealed partial class NoteEditor
{
    /// <summary>Click on [[Title]].</summary>
    public event Action<string>? NoteLink;

    /// <summary>GetPositionFromPoint needs the scroll viewer, which cells do not have.</summary>
    ICSharpCode.AvalonEdit.TextViewPosition? PositionAt(Point p) => TextArea.TextView.GetPosition(TranslatePoint(p, TextArea.TextView) + TextArea.TextView.ScrollOffset);

    (Point At, Action Open)? _pressed;

    void PressLink(object sender, MouseButtonEventArgs e)
    {
        _pressed = null;
        var at = e.GetPosition(this);
        if (LinkUnder(at) is not { } open) return;
        if (e.ClickCount == 1) _pressed = (at, open);
        e.Handled = true; // the caret stays where it is
    }

    void FollowLink(object sender, MouseButtonEventArgs e)
    {
        if (_pressed is not { } p) return;
        _pressed = null;
        e.Handled = true;
        if ((e.GetPosition(this) - p.At).Length < 5) p.Open();
    }

    /// <summary>
    /// What a click here opens; null when it only moves the caret: outside links, in the plain Markdown, and in the link
    /// that is being written. With Ctrl any link opens.
    /// </summary>
    Action? LinkUnder(Point p)
    {
        bool ctrl = Keyboard.Modifiers == ModifierKeys.Control;
        if (!ctrl && (_raw || Keyboard.Modifiers != ModifierKeys.None) || _tables.Exists(t => t.View.IsMouseOver)) return null;
        var view = TextArea.TextView;
        var at = TranslatePoint(p, view);
        // The letter under the pointer, not the nearest gap between two: the room after a link is not the link.
        if (at.X < 0 || view.GetPositionFloor(at + view.ScrollOffset) is not { } pos || IsCode(pos.Line)) return null;
        var line = Document.GetLineByNumber(pos.Line);
        int start, end;
        Action open;
        if (LinkAt(Document.GetText(line), pos.Column - 1) is var (m, from))
        {
            (start, end) = (line.Offset + from, line.Offset + from + m.Length);
            string address = m.Groups["w"].Success ? m.Groups["w"].Value.Trim() : Address(m);
            if (m.Groups["w"].Success || address.StartsWith('#'))
            {
                if (NoteLink == null) return null; // the quick note has nowhere to go
                open = () => NoteLink?.Invoke(address);
            }
            else if (Web(address) is { } uri) open = () => Ui.Launch(uri.AbsoluteUri);
            else return null;
        }
        else if (view.GetVisualLine(pos.Line) is { } shown && shown.Elements.OfType<VisualLineLinkText>().FirstOrDefault(l => l.VisualColumn <= pos.VisualColumn && pos.VisualColumn < l.VisualColumn + l.VisualLength) is { NavigateUri: { } plain } link && Web(plain.OriginalString) is { } uri)
        {
            start = shown.FirstDocumentLine.Offset + link.RelativeTextOffset;
            end = start + link.DocumentLength;
            open = () => Ui.Launch(uri.AbsoluteUri);
        }
        else return null;
        bool writing = TextArea.IsKeyboardFocused && SelectionStart < end && SelectionStart + SelectionLength > start;
        return ctrl || !writing ? open : null;
    }

    /// <summary>The link at a letter of the line, also inside bold and other marks, and where it starts.</summary>
    static (Match Link, int Start)? LinkAt(string s, int col)
    {
        var m = InlineRx().Matches(s).FirstOrDefault(m => m.Index <= col && col < m.Index + m.Length && !m.Groups["e"].Success);
        if (m == null || m.Groups["c"].Success || m.Groups["tag"].Success || m.Groups["img"].Success) return null;
        if (m.Groups["w"].Success || m.Groups["u"].Success || m.Groups["al"].Success) return (m, m.Index);
        var inner = InnerText(m);
        return LinkAt(inner.Value, col - inner.Index) is var (link, start) ? (link, inner.Index + start) : null;
    }

    /// <summary>Goes to the heading with this anchor, "#shopping-list". Returns false when the note has none.</summary>
    public bool GoToHeading(string anchor)
    {
        for (var line = Document.GetLineByNumber(1); line != null; line = line.NextLine)
        {
            string s = Document.GetText(line);
            int q = QuoteLength(s);
            if (IsCode(line.LineNumber) || HeadRx().Match(s[q..]) is not { Success: true } h || Notebook.Slug(VisibleText(s[(q + h.Length)..])) != anchor.TrimStart('#').ToLowerInvariant()) continue;
            GoTo(line.EndOffset);
            ScrollTo(line.LineNumber, 0);
            return true;
        }
        return false;
    }

    /// <summary>Addresses written in the text, as the editor finds them; not inside code, nor in a link that has its own words.</summary>
    sealed class AddressGenerator(NoteEditor ed) : LinkElementGenerator
    {
        public override int GetFirstInterestedOffset(int startOffset)
        {
            int at = base.GetFirstInterestedOffset(startOffset);
            while (at >= 0 && Inside(at)) at = base.GetFirstInterestedOffset(at + 1);
            return at;
        }
        bool Inside(int at)
        {
            var line = CurrentContext.Document.GetLineByOffset(at);
            return ed.IsCode(line.LineNumber) || !ed._raw && Rich.Spans(CurrentContext.Document.GetText(line)).Exists(x => x.Mark is "`" or "link" && x.Start <= at - line.Offset && at - line.Offset < x.End);
        }
    }

    /// <summary>The address in the signs of a link: of a page, or the title of a note.</summary>
    static string AddressOf(Format link) => link.Open != "[" ? link.Open[2..^1] : InlineRx().Match("[x" + link.Close) is { Success: true } m ? m.Groups["u"].Value.Trim('<', '>') : "";

    /// <summary>The signs of a link to this address, written by hand: "a.it" is a page, a title is a note.</summary>
    static Format LinkTo(string address)
    {
        address = address.Trim();
        if (App.Store?.Book.Find(address) != null && address.IndexOfAny(['[', ']', '|']) < 0) return new("link", "[[" + address + "|", "]]");
        if (!address.StartsWith('#') && !address.Contains(':')) address = address.Contains('@') && !address.Contains('/') ? "mailto:" + address : "https://" + address;
        return new("link", "[", "](" + address.Replace(" ", "%20").Replace("(", "%28").Replace(")", "%29").Replace("<", "%3C").Replace(">", "%3E") + ")");
    }

    /// <summary>Asks for the words and the address of a link: the one with the caret, or a new one with the words selected.</summary>
    public void InsertLink()
    {
        if (FocusedCell is { } cell) { cell.InsertLink(); return; }
        LeaveCode();
        var line = Document.GetLineByOffset(SelectionStart);
        if (SelectionStart + SelectionLength > line.EndOffset || IsPlain(line) || Window.GetWindow(this) is not { } window) return;
        var chosen = Chosen();
        var piece = PieceAtCaret("link") ?? (chosen.Count > 0 ? chosen[0] : null);
        var (_, _, letters, at) = Around(line);
        var (a, b) = piece is { } p ? (p.A, p.B) : (at, at);
        string words = string.Concat(letters[a..b].Where(x => x.Shown != Rich.Picture).Select(x => x.Shown));
        var old = a < b ? Array.Find(letters[a].Formats, f => f.Link) : null;
        string address = old != null ? AddressOf(old) : AddressRx().IsMatch(words) ? words : "";
        if (Notice.Link(window, words, address) is var (text, to))
        {
            if (text == "") text = to;
            SetLink(line, a, b, text == words ? null : text, old != null && to == address ? old : LinkTo(to));
        }
        TextArea.Focus();
    }

    /// <summary>Makes a link of some letters, or of other words in their place; one goes on writing after it.</summary>
    void SetLink(DocumentLine line, int a, int b, string? words, Format link)
    {
        var (s, prefix, letters, _) = Around(line);
        var around = a < letters.Count && a < b ? letters[a].Formats : Rich.FormatsAt(s, CaretOffset - line.Offset);
        var piece = words == null ? letters[a..b] : [.. words.Replace('[', '(').Replace(']', ')').Select(c => new Letter(c.ToString(), c.ToString(), around))];
        // The names of the notes, and code, cannot have other formats inside.
        var linked = piece.Select(x => (link.Plain ? x.Without("`") : x).With(link)).ToList();
        string text = Rich.Write([.. letters[..a], .. linked, .. letters[b..]], s[..prefix], StartOf);
        Rewrite(line, text);
        TextArea.ClearSelection();
        CaretOffset = line.Offset + Place(text, prefix, a + linked.Count);
        LeaveLink();
        TextArea.Caret.BringCaretToView();
    }

    /// <summary>The words of the link with the caret stay, without the link.</summary>
    void RemoveLink()
    {
        if (PieceAtCaret("link") is { } piece) Change([piece], x => x.Without("link"));
    }

    TextAnchor? _opened;
    /// <summary>The "[[" written by the command, when no note has been chosen: going elsewhere it does not stay in the text.</summary>
    void DropLink(bool now)
    {
        if (_opened is not { } start || _mending || _was != null) return;
        var line = start.IsDeleted ? null : Document.GetLineByOffset(start.Offset);
        if (line == null || line.EndOffset < start.Offset + 2 || Document.GetText(start.Offset, 2) != "[[" || Rich.Spans(Document.GetText(line)).Exists(x => x.Mark == "link" && x.Start == start.Offset - line.Offset)) { _opened = null; return; }
        if (!now && CaretOffset >= start.Offset + 2 && CaretOffset <= line.EndOffset) return;
        _opened = null;
        int at = start.Offset;
        Dispatcher.BeginInvoke(() =>
        {
            if (at + 2 > Document.TextLength || Document.GetText(at, 2) != "[[") return;
            _trusted = true;
            Document.Remove(at, 2);
        });
    }

    bool _linking;

    /// <summary>Opens the list of the notes to link one; the selected words stay as the text of the link.</summary>
    public void InsertNoteLink()
    {
        if (FocusedCell is { } cell) { cell.InsertNoteLink(); return; }
        LeaveCode();
        TextArea.Focus();
        int at = SelectionStart;
        if (IsCode(Document.GetLineByOffset(at).LineNumber)) return;
        string chosen = Shown(SelectionStart, SelectionStart + SelectionLength); // as one sees them: half of a bold phrase has half of its signs
        if (chosen != SelectedText && chosen.Trim() != "") { TextArea.Selection.ReplaceSelectionWithText(chosen); at = CaretOffset - chosen.Length; Select(at, chosen.Length); }
        bool label = chosen.Trim() != "" && chosen.IndexOfAny(['\n', '[', ']', '|']) < 0;
        if (!label) at += SelectionLength;
        _dismissed = -1;
        _opened = null;
        _linking = true;
        Document.Replace(at, label ? chosen.Length : 0, label ? $"[[|{chosen}]]" : "[[");
        Select(at + 2, 0);
        UpdateSlash();
        _linking = label && SlashOpen;
        if (!label) (_opened = Document.CreateAnchor(at)).MovementType = AnchorMovementType.AfterInsertion;
    }

    /// <summary>"|words]]" after the caret: the text of a link whose note is being chosen.</summary>
    string LinkLabel() => LabelRx().Match(Document.GetText(CaretOffset, Document.GetLineByOffset(CaretOffset).EndOffset - CaretOffset)).Value;
    [GeneratedRegex(@"^\|[^\]\[|]+\]\]")] private static partial Regex LabelRx();
}
