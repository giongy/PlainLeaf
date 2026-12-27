using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;

namespace PlainLeaf;

/// <summary>Code blocks: the label with the language, the hidden end, the colours.</summary>
public sealed partial class NoteEditor
{
    /// <summary>The fences of a code block give way to the name of the language and a button to copy. The first shows its signs only while it is being typed, before the block has an end.</summary>
    sealed class FenceGenerator(NoteEditor ed) : VisualLineElementGenerator
    {
        (Fenced Block, bool Opens)? At(int offset)
        {
            var line = CurrentContext.Document.GetLineByOffset(offset);
            if (ed._raw || line.Offset != offset || line.Length == 0) return null;
            foreach (var b in ed._fenced)
                if (b.First == line.LineNumber) return line.LineNumber == ed.ActiveLine && !b.Closed ? null : (b, true);
                else if (b.Last == line.LineNumber && b.Closed) return (b, false);
            return null;
        }
        public override int GetFirstInterestedOffset(int startOffset) => At(startOffset) != null ? startOffset : -1;
        public override VisualLineElement? ConstructElement(int offset)
        {
            if (At(offset) is not { } f) return null;
            int length = CurrentContext.Document.GetLineByOffset(offset).Length;
            return f.Opens ? new InlineObjectElement(length, ed.CodeHeader(f.Block)) : new HiddenElement(length);
        }
    }

    /// <summary>The line is the hidden end of a code block. Its text is looked at too: while the text changes the numbers are the old ones.</summary>
    bool ClosesCode(DocumentLine line) =>
        !_raw && !_cell && _fenced.Exists(b => b.Closed && b.Last == line.LineNumber) && Document.GetText(line).Trim() is { Length: > 2 } s && s.All(c => c is '`' or '~');

    /// <summary>The line is the first of a code block, which shows its label.</summary>
    bool OpensCode(DocumentLine line) => !_raw && !_cell && _fenced.Exists(b => b.Closed && b.First == line.LineNumber) && Document.GetText(line).TrimStart() is var s && (s.StartsWith("```", StringComparison.Ordinal) || s.StartsWith("~~~", StringComparison.Ordinal));

    /// <summary>What is written at the hidden end of a code block goes on a new line below it, and what is written at its label on one above.</summary>
    void LeaveCode()
    {
        TrimHeadSign();
        if (SelectionLength == 0 && Document.GetLineByOffset(CaretOffset) is var first && OpensCode(first))
        {
            int start = first.Offset;
            Document.Insert(start, "\n");
            CaretOffset = start;
            return;
        }
        if (SelectionLength > 0 || !ClosesCode(Document.GetLineByOffset(CaretOffset))) return;
        int end = Document.GetLineByOffset(CaretOffset).EndOffset;
        Document.Insert(end, "\n");
        CaretOffset = end + 1;
    }

    /// <summary>Backspace and Delete next to the hidden end of a code block never break it. Returns false when the normal behaviour is fine.</summary>
    bool DeleteAtCodeEnd(bool back)
    {
        if (_raw || _cell) return false;
        TrimHeadSign();
        if (SelectionLength > 0) return false;
        var line = Document.GetLineByOffset(CaretOffset);
        bool Empty(int number) => _fenced.Find(b => b.Closed && (b.First == number || b.Last == number)) is { } b && b.Lines.All(string.IsNullOrWhiteSpace);
        void Remove(int number)
        {
            var b = _fenced.Find(b => b.First == number)!;
            int start = Document.GetLineByNumber(b.First).Offset;
            Document.Remove(start, Document.GetLineByNumber(b.Last).EndOffset - start);
        }
        if (OpensCode(line))
        {
            if (Empty(line.LineNumber)) Remove(line.LineNumber);
            else if (back && line.PreviousLine is { } before) CaretOffset = before.EndOffset;
        }
        else if (back && CaretOffset == line.Offset && line.PreviousLine is { } label && OpensCode(label)) // the first line of the code
        {
            if (Empty(label.LineNumber)) Remove(label.LineNumber);
        }
        else if (ClosesCode(line))
        {
            if (!back) return line.NextLine is { Length: > 0 };
            var block = _fenced.Find(b => b.Closed && b.Last == line.LineNumber)!;
            if (block.Lines.All(string.IsNullOrWhiteSpace)) // nothing in it: the whole block goes away
            {
                int start = Document.GetLineByNumber(block.First).Offset;
                Document.Remove(start, line.EndOffset - start);
            }
            else CaretOffset = line.PreviousLine.EndOffset;
        }
        else if (back && CaretOffset == line.Offset && line.Length > 0 && HeadSign(line) == 0 && line.PreviousLine is { } above && ClosesCode(above)) CaretOffset = above.EndOffset;
        else if (!back && CaretOffset == line.EndOffset && line.NextLine is { } below && ClosesCode(below))
        {
            if (line.Length == 0) Document.Remove(line.Offset, line.TotalLength);
        }
        else return false;
        TextArea.Caret.BringCaretToView();
        return true;
    }

    sealed record Fenced(int First, int Last, bool Closed, string Language, string[] Lines)
    {
        public readonly List<(int Start, int Length, string Colour)>[] Colours = Syntax.ColourLines(Language, Lines);
    }

    List<Fenced> _fenced = [];

    /// <summary>Finds the code blocks again; colours only those that have changed. Returns true when there are some of these.</summary>
    bool FindCode(string[] lines, List<Notebook.CodeBlock> blocks)
    {
        var old = _fenced;
        bool changed = blocks.Count != old.Count;
        _fenced = blocks.Select(b =>
        {
            int last = b.Closed ? b.Last : b.Last + 1;
            var now = (First: b.First + 1, Last: b.Last + 1, Text: lines[(b.First + 1)..Math.Max(last, b.First + 1)]);
            if (old.Find(o => o.Language == b.Language && o.Lines.AsSpan().SequenceEqual(now.Text)) is { } same) return same with { First = now.First, Last = now.Last, Closed = b.Closed };
            changed = true;
            return new Fenced(now.First, now.Last, b.Closed, b.Language, now.Text);
        }).ToList();
        return changed;
    }

    FrameworkElement CodeHeader(Fenced block)
    {
        var anchor = AnchorAt(Document.GetLineByNumber(block.First).Offset);
        Border Tool(string name, UIElement content, string tip, Action act)
        {
            var b = new Border { Child = content, Padding = new Thickness(7, 1, 7, 2), CornerRadius = Ui.Corner, Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = tip };
            b.Named(name);
            b.MouseEnter += (_, _) => b.SetResourceReference(Border.BackgroundProperty, "Hover");
            b.MouseLeave += (_, _) => b.Background = Brushes.Transparent;
            b.MouseLeftButtonDown += (_, e) => e.Handled = true;
            b.MouseLeftButtonUp += (_, e) => { e.Handled = true; if (!anchor.IsDeleted) act(); };
            return b;
        }
        static TextBlock Small(string text, FontFamily? font = null)
        {
            var t = new TextBlock { Text = text, FontSize = 12, VerticalAlignment = VerticalAlignment.Center }.Ink("Dim");
            if (font != null) t.FontFamily = font;
            return t;
        }
        var arrow = Small("\uE70D", Ui.Icons);
        (arrow.FontSize, arrow.Margin) = (8, new Thickness(6, 1, 0, 0));
        var language = Tool(L.T("Linguaggio"), new StackPanel { Orientation = Orientation.Horizontal, Children = { Small(block.Language == "" ? L.T("Testo semplice") : Syntax.NameOf(block.Language)), arrow } },
            L.T("Scegli il linguaggio, per i colori"), () => ChooseLanguage(block.Language, anchor));
        var icon = Small("\uE8C8", Ui.Icons);
        var copy = Tool(L.T("Copia il codice"), icon, L.T("Copia il codice"), async () =>
        {
            try { Clipboard.SetText(string.Join(Environment.NewLine, block.Lines)); }
            catch (Exception e) when (e is System.Runtime.InteropServices.ExternalException or ArgumentNullException) { return; } // another program is using it
            icon.Text = "\uE73E";
            await Task.Delay(1200);
            icon.Text = "\uE8C8";
        });
        return new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, Width = Math.Max(120, TextArea.TextView.ActualWidth - 6), Height = 22, Cursor = Cursors.Arrow, Children = { language, copy } };
    }

    /// <summary>What a line such as "  ```python" starts with: the spaces and the signs.</summary>
    static (string Indent, string Fence) Fence(string line)
    {
        string rest = line.TrimStart();
        return (line[..^rest.Length], new string([.. rest.TakeWhile(c => c is '`' or '~')]));
    }

    void ChooseLanguage(string now, TextAnchor at)
    {
        // Placed by the line and not by the label: the menu takes the focus, the text is drawn again and that label is gone.
        var view = TextArea.TextView;
        var place = view.GetVisualPosition(new ICSharpCode.AvalonEdit.TextViewPosition(Document.GetLineByOffset(at.Offset).LineNumber, 1), VisualYPosition.LineBottom) - view.ScrollOffset;
        var menu = new ContextMenu { PlacementTarget = view, Placement = PlacementMode.Bottom, PlacementRectangle = new Rect(0, place.Y - 22, 100, 22) };
        foreach (var (id, name) in Syntax.Languages.Prepend((Id: "", Name: L.T("Testo semplice"))))
            menu.Add(name, "", () =>
            {
                if (at.IsDeleted || Refuse()) return;
                var line = Document.GetLineByOffset(at.Offset);
                var (indent, fence) = Fence(Document.GetText(line));
                _trusted = true;
                Document.Replace(line.Offset, line.Length, indent + fence + id);
            }).IsChecked = id == now || id != "" && name == Syntax.NameOf(now);
        menu.IsOpen = true;
    }
}
