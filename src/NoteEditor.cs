using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;
using static PlainLeaf.Markdown;

namespace PlainLeaf;

/// <summary>Markdown editor that formats while typing, with inline table grids, clickable checkboxes and a "/" menu.</summary>
public sealed partial class NoteEditor : TextEditor
{
    sealed class TableBlock
    {
        public required TableView View;
        public required TextAnchor Start;
        public int Length;
        public CollapsedLineSection? Collapsed;
        public int End => Start.Offset + Length;
    }

    readonly List<TableBlock> _tables = [];
    bool[] _code = [];
    bool _loading, _fromTable;

    /// <summary>Raised when the user (not SetText) changes the text.</summary>
    public event Action? UserEdited;
    /// <summary>Words highlighted in the text, set by the search box.</summary>
    public string[] Highlight { get => _highlight; set { _highlight = value; foreach (var t in _tables) t.View.Highlight = value; TextArea.TextView.Redraw(); } }
    string[] _highlight = [];

    // The themed style lookup must use the base editor's.
    static NoteEditor() => DefaultStyleKeyProperty.OverrideMetadata(typeof(NoteEditor), new FrameworkPropertyMetadata(typeof(TextEditor)));

    /// <summary>True inside a table: one paragraph, with inline formatting only.</summary>
    readonly bool _cell;
    /// <summary>The table of a cell.</summary>
    public TableView? Table { get; init; }

    static ControlTemplate? _cellTemplate;
    /// <summary>No ScrollViewer: a cell grows with its text and lets the mouse wheel scroll the note.</summary>
    static ControlTemplate CellTemplate
    {
        get
        {
            if (_cellTemplate != null) return _cellTemplate;
            var content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(ContentPresenter.ContentProperty, new TemplateBindingExtension(CellContentProperty));
            return _cellTemplate = new ControlTemplate(typeof(NoteEditor)) { VisualTree = content };
        }
    }
    static readonly DependencyProperty CellContentProperty = DependencyProperty.Register("CellContent", typeof(object), typeof(NoteEditor));

    static readonly FontFamily CellFont = new("Segoe UI Variable Text, Segoe UI"), TextFont = Ui.Spaced("Segoe UI Variable Text, Segoe UI", 1.6);

    public NoteEditor() : this(false) { }

    public NoteEditor(bool cell)
    {
        _cell = cell;
        if (cell)
        {
            SetValue(CellContentProperty, TextArea);
            Options.EnableTextDragDrop = false; // dragging chooses more cells
            Template = CellTemplate;
        }
        FontFamily = cell ? CellFont : TextFont;
        FontSize = 15;
        WordWrap = true;
        ShowLineNumbers = false;
        BorderThickness = new Thickness(0);
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        if (!cell) Padding = new Thickness(0, 0, 16, 0); // the scroll bar is drawn over the content: the text stays clear of it, also when there is none, so it does not move
        Options.EnableEmailHyperlinks = Options.EnableHyperlinks = false; // AddressGenerator finds them
        Options.HighlightCurrentLine = false;
        Options.AllowScrollBelowDocument = false;
        Options.ConvertTabsToSpaces = true;
        Options.IndentationSize = 4;
        TextArea.IndentationStrategy = null;
        TextArea.SelectionCornerRadius = 3;
        TextArea.SelectionBorder = null;
        Background = Brushes.Transparent; // the sheet, or the cell, is behind
        SetResourceReference(ForegroundProperty, "Fg");

        var view = TextArea.TextView;
        view.LineTransformers.Add(new Styler(this));
        view.ElementGenerators.Insert(0, new TableGenerator(this));
        view.ElementGenerators.Insert(1, new FenceGenerator(this));
        view.ElementGenerators.Insert(2, new CheckGenerator(this));
        view.ElementGenerators.Insert(3, new ImageGenerator(this));
        view.ElementGenerators.Insert(4, new MarkerGenerator(this));
        view.ElementGenerators.Insert(5, new AddressGenerator(this) { RequireControlModifierForClick = true });
        view.BackgroundRenderers.Add(new Backdrop(this));

        Follow();
        DocumentChanged += (_, _) => Follow();
        TextChanged += (_, _) =>
        {
            Rescan();
            bool typed = _typed, stay = _stay >= 0;
            Mend();
            if (stay) _stay = typed ? CaretOffset : -1;
            if (typed && !_raw && !_cell && Document.GetLineByOffset(CaretOffset) is var now && RuleRx().IsMatch(Document.GetText(now))) _draft = now.LineNumber;
            if (!_loading) UserEdited?.Invoke();
            UpdateSlash();
        };
        TextArea.Caret.PositionChanged += (_, _) => { if (!_mending && _was == null) { if (_next?.Offset != CaretOffset) _next = null; if (_stay != CaretOffset) _stay = -1; } SkipHeadSign(); DropLink(false); UpdateSlash(); UpdateActiveLine(); };
        TextArea.GotKeyboardFocus += (_, e) => { if (e.NewFocus != TextArea) TextArea.Caret.Hide(); }; // a cell has the focus: one caret is enough
        TextArea.GotKeyboardFocus += (_, _) => Dispatcher.BeginInvoke(() => { SkipHeadSign(); UpdateActiveLine(); }); // never at once: focus also moves in the middle of a layout pass, when a focused table goes away
        TextArea.LostKeyboardFocus += (_, _) => Dispatcher.BeginInvoke(UpdateActiveLine);
        PreviewMouseLeftButtonDown += PressLink;
        TextArea.PreviewMouseLeftButtonDown += PressBelowTable;
        TextArea.PreviewMouseLeftButtonDown += (_, _) => _pressing = true;
        AddHandler(MouseLeftButtonUpEvent, new MouseButtonEventHandler((_, _) => UpdateActiveLine()), true);
        TextArea.LostMouseCapture += (_, _) => UpdateActiveLine();
        PreviewMouseLeftButtonUp += FollowLink;
        view.QueryCursor += (_, e) => { if (LinkUnder(e.GetPosition(this)) != null) (e.Cursor, e.Handled) = (Cursors.Hand, true); };
        DataObject.AddCopyingHandler(TextArea, OnCopying);
        AllowDrop = true;
        PreviewDragOver += (_, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effects = DragDropEffects.Copy; e.Handled = true; } };
        PreviewDrop += (_, e) =>
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            e.Handled = true;
            if (Refuse()) return;
            if (PositionAt(e.GetPosition(this)) is { } p) CaretOffset = Document.GetOffset(p.Location);
            TextArea.ClearSelection();
            LeaveCode();
            InsertPictures(e.Data);
        };
        TextArea.PreviewMouseRightButtonDown += (_, e) =>
        {
            TextArea.ContextMenu = Menu; // not on the editor: table cells keep their own
            // The commands are about what was clicked.
            if (PositionAt(e.GetPosition(this)) is { } p && Document.GetOffset(p.Location) is var at && !(SelectionStart <= at && at <= SelectionStart + SelectionLength) && !InTable(Document.GetLineByOffset(at))) { TextArea.ClearSelection(); CaretOffset = at; }
        };
        TextArea.TextEntering += OnEntering;
        TextArea.LostKeyboardFocus += (_, _) => { CloseMenu(); DropLink(true); };
        PreviewKeyDown += OnKey;
        view.SizeChanged += (_, _) => { foreach (var t in _tables) t.View.Available = TableWidth; if (_fenced.Count > 0) view.Redraw(); };
        // Subscribed only while on screen: cells are thrown away often, a static event would keep them all alive.
        Loaded += (_, _) => { Theme.Changed -= ApplyTheme; Theme.Changed += ApplyTheme; ApplyTheme(); };
        Unloaded += (_, _) => Theme.Changed -= ApplyTheme;
        ApplyTheme();
    }

    void ApplyTheme()
    {
        TextArea.Caret.CaretBrush = Theme.Get("Fg");
        TextArea.SelectionForeground = null;
        var accent = ((SolidColorBrush)Theme.Get("Accent")).Color;
        TextArea.SelectionBrush = new SolidColorBrush(Color.FromArgb((byte)(Theme.Dark ? 90 : 60), accent.R, accent.G, accent.B));
        TextArea.TextView.LinkTextForegroundBrush = Theme.Get("Link");
        TextArea.TextView.Redraw();
    }

    /// <summary>Loads a note: new document, so undo never crosses into another note.</summary>
    public void SetText(string text)
    {
        _loading = true;
        _tables.Clear();
        if (!_cell) Images.Forget();
        Document = new TextDocument(text.ReplaceLineEndings("\n"));
        _loading = false;
        Rescan();
        ScrollToHome();
    }

    /// <summary>Replaces the text in place after a sync, keeping caret and scroll where possible.</summary>
    public void UpdateText(string text)
    {
        int caret = CaretOffset;
        double scroll = VerticalOffset;
        _loading = true;
        Document.Text = text.ReplaceLineEndings("\n");
        _loading = false;
        CaretOffset = Math.Min(caret, Document.TextLength);
        ScrollToVerticalOffset(scroll);
    }

    // ---------- structure: code lines and tables ----------

    void Rescan()
    {
        if (_cell) return;
        var lines = Lines(Document.Text); // Enter and paste may bring in Windows line endings
        var blocks = Notebook.CodeBlocks(lines, true, out _);
        var code = Notebook.CodeLines(blocks, lines.Length);
        bool redraw = !code.AsSpan().SequenceEqual(_code) && (code.Contains(true) || _code.Contains(true));
        _code = code;
        redraw |= FindCode(lines, blocks);

        var found = new List<(int Start, int Length, int First, int Last, string Text)>();
        for (int i = 0; !_raw && i + 1 < lines.Length; i++)
        {
            int last = TableEnd(lines, i, code);
            if (last < 0) continue;
            int start = Document.GetLineByNumber(i + 1).Offset;
            int end = Document.GetLineByNumber(last + 1).EndOffset;
            found.Add((start, end - start, i + 1, last + 1, string.Join("\n", lines[i..(last + 1)])));
            i = last;
        }

        var old = _tables.ToList();
        _tables.Clear();
        foreach (var f in found)
        {
            var block = old.Find(t => !t.Start.IsDeleted && t.Start.Offset == f.Start);
            bool same = false;
            if (block != null)
            {
                old.Remove(block);
                same = block.Length == f.Length && block.View.Markdown == f.Text;
                if (!_fromTable && block.View.Markdown != f.Text) block.View.Load(f.Text);
            }
            else
            {
                block = new TableBlock { View = new TableView(f.Text) { Locked = Locked }, Start = AnchorAt(f.Start) };
                Wire(block);
            }
            block.Length = f.Length;
            if (!same || block.Collapsed?.Start == null)
            {
                block.Collapsed?.Uncollapse();
                block.Collapsed = TextArea.TextView.CollapseLines(Document.GetLineByNumber(f.First + 1), Document.GetLineByNumber(f.Last));
                redraw = true;
            }
            _tables.Add(block);
        }
        foreach (var t in old) { t.Collapsed?.Uncollapse(); redraw = true; }
        if (redraw) TextArea.TextView.Redraw();
    }

    void Wire(TableBlock block)
    {
        block.View.Edited += v =>
        {
            _fromTable = true;
            try { Document.Replace(block.Start.Offset, block.Length, v.Markdown, OffsetChangeMappingType.CharacterReplace); }
            finally { _fromTable = false; }
        };
        block.View.Deleted += _ =>
        {
            int at = block.Start.Offset;
            TextArea.Focus();
            Document.Remove(at, block.Length);
            CaretOffset = at;
        };
        block.View.Undo = back =>
        {
            if (back) Undo(); else Redo();
            bool here = _tables.Contains(block);
            if (!here) TextArea.Focus();
            return here;
        };
        // The caret beside the table is drawn at its top, where the text typed before it goes, and not below it.
        TextBlock.SetBaselineOffset(block.View, block.View.Margin.Top + FontFamily.Baseline * FontSize);
        block.View.Leave += _ => GoBelow(block);
        block.View.LeaveUp += _ =>
        {
            if (Document.GetLineByOffset(block.Start.Offset).PreviousLine == null) { if (Locked) return; Document.Insert(0, "\n\n"); }
            GoTo(Document.GetLineByOffset(block.Start.Offset).PreviousLine!.EndOffset);
        };
        block.View.Available = TableWidth;
        block.View.Highlight = _highlight;
        block.View.NoteLink += l => NoteLink?.Invoke(l);
        block.View.CellStateChanged += () => StateChanged?.Invoke();
        block.View.Refused += () => Refuse();
    }

    /// <summary>To the text after a table, making room for it when there is none.</summary>
    void GoBelow(TableBlock block)
    {
        // Keep an empty line after the table, or Markdown readers take the text for another row.
        var next = Document.GetLineByOffset(block.End).NextLine;
        if (Locked) { if (next != null) GoTo(next.Offset); return; }
        if (next == null || !string.IsNullOrWhiteSpace(Document.GetText(next))) Document.Insert(block.End, "\n\n");
        else if (next.NextLine == null) Document.Insert(next.EndOffset, "\n");
        GoTo(Document.GetLineByOffset(block.End).NextLine!.NextLine!.Offset);
    }

    /// <summary>A click in the empty space below a table that ends the note: one wants to write there.</summary>
    void PressBelowTable(object sender, MouseButtonEventArgs e)
    {
        if (_tables.Count == 0 || Keyboard.Modifiers != ModifierKeys.None) return;
        var last = _tables[^1];
        if (last.End != Document.TextLength || !last.View.IsVisible || e.OriginalSource is Visual v && last.View.IsAncestorOf(v)) return;
        if (e.GetPosition(last.View).Y <= last.View.GridHeight) return;
        e.Handled = true;
        TextArea.ClearSelection();
        GoBelow(last);
    }

    double TableWidth => Math.Max(120, TextArea.TextView.ActualWidth - 4);

    void GoTo(int offset)
    {
        CaretOffset = offset;
        TextArea.Focus();
        TextArea.Caret.BringCaretToView();
    }

    /// <summary>Caret on the first or last row on screen, wrapped lines included.</summary>
    public bool CaretOnEdge(bool last)
    {
        var line = Document.GetLineByOffset(CaretOffset);
        if ((last ? line.NextLine : line.PreviousLine) != null) return false;
        var visual = TextArea.TextView.GetOrConstructVisualLine(line);
        return visual.GetTextLine(TextArea.Caret.VisualColumn) == (last ? visual.TextLines[^1] : visual.TextLines[0]);
    }

    /// <summary>What remains of a table cell once the signs are hidden.</summary>
    public static string VisibleText(string s) => string.Join("\n", Lines(s).Select(l =>
    {
        foreach (var (at, to) in Rich.Spans(l).SelectMany(x => x.Signs).OrderByDescending(c => c.At)) l = l.Remove(at, to - at);
        return l;
    }));

    /// <summary>Up/Down from the text next to a table go into its cells.</summary>
    bool EnterTable(bool down)
    {
        if (SelectionLength == 0 && _tables.Find(t => t.Start.Offset == CaretOffset || t.End == CaretOffset) is { } here) // on the table itself
        {
            bool after = here.End == CaretOffset;
            if (after && down) GoBelow(here);
            else if (after || down) here.View.FocusCell(down ? 0 : here.View.RowCount - 1, 0);
            else return false;
            return true;
        }
        var line = Document.GetLineByOffset(CaretOffset);
        var beside = down ? line.NextLine : line.PreviousLine;
        var t = beside == null ? null : _tables.Find(t => down ? t.Start.Offset == beside.Offset : t.End == beside.EndOffset);
        if (t == null) return false;
        var visual = TextArea.TextView.GetOrConstructVisualLine(line);
        var row = visual.GetTextLine(TextArea.Caret.VisualColumn);
        if (row != (down ? visual.TextLines[^1] : visual.TextLines[0])) return false; // still inside a wrapped paragraph
        t.View.FocusCell(down ? 0 : t.View.RowCount - 1, 0);
        return true;
    }

    public TableView? TableAt(int offset) => _tables.Find(t => t.Start.Offset <= offset && offset <= t.End)?.View;

    sealed class TableGenerator(NoteEditor ed) : VisualLineElementGenerator
    {
        TableBlock? Next(int from) => ed._tables.Find(t => !t.Start.IsDeleted && t.Start.Offset >= from);
        public override int GetFirstInterestedOffset(int startOffset)
        {
            var t = Next(startOffset);
            return t != null && t.Start.Offset <= CurrentContext.VisualLine.LastDocumentLine.EndOffset ? t.Start.Offset : -1;
        }
        public override VisualLineElement? ConstructElement(int offset)
        {
            var t = Next(offset);
            return t?.Start.Offset == offset ? new InlineObjectElement(t.Length, t.View) : null;
        }
    }

    // ---------- checkboxes ----------

    bool IsCode(int line) => line <= _code.Length && _code[line - 1];

    sealed class CheckGenerator(NoteEditor ed) : VisualLineElementGenerator
    {
        (int Offset, bool On)? Find(int from)
        {
            var line = CurrentContext.Document.GetLineByOffset(from);
            if (ed._cell || ed._raw || ed.IsCode(line.LineNumber)) return null;
            string s = CurrentContext.Document.GetText(line);
            int q = QuoteLength(s);
            var m = CheckRx().Match(s[q..]);
            int at = line.Offset + q + m.Groups[1].Length;
            return m.Success && at >= from ? (at, m.Groups[2].Value != " ") : null;
        }
        public override int GetFirstInterestedOffset(int startOffset) => Find(startOffset)?.Offset ?? -1;
        public override VisualLineElement? ConstructElement(int offset)
        {
            if (Find(offset) is not { } f || f.Offset != offset) return null;
            var box = new TextBlock
            {
                Text = f.On ? "\uE73A" : "\uE739", FontFamily = Ui.Icons,
                FontSize = 16, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 1, -3), Background = Brushes.Transparent
            };
            box.Ink(f.On ? "Accent" : "Dim");
            box.RenderTransform = new TranslateTransform(0, 3); // centred on the letters
            var anchor = ed.AnchorAt(offset); // text may be added above before the click
            box.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                if (ed.Refuse()) return;
                if (box.Tag != null || anchor.IsDeleted) return; // element already replaced
                box.Tag = true;
                ed.Document.Replace(anchor.Offset + 1, 1, f.On ? " " : "x");
            };
            return new InlineObjectElement(3, box);
        }
    }

    TextAnchor AnchorAt(int offset)
    {
        var a = Document.CreateAnchor(offset);
        a.MovementType = AnchorMovementType.AfterInsertion;
        return a;
    }

    // ---------- hidden markers ----------

    int _shownLine = -1;

    /// <summary>The line being written, which shows a divider or the start of a code block while they are typed; -1 when the editor has no focus.</summary>
    int ActiveLine => _pressing ? _shownLine : TextArea.IsKeyboardFocused ? TextArea.Caret.Line : -1;

    /// <summary>
    /// The mouse button is down in the text: the lines keep their look until it is released. If signs appeared at once
    /// the letters would move under the pointer, and a simple click would select some of them.
    /// </summary>
    bool _pressing;

    /// <summary>Right before or after the words of a link one writes outside it.</summary>
    void LeaveLink()
    {
        if (SelectionLength > 0 || _raw || _linking || !TextArea.IsKeyboardFocused || CaretOffset == _stay) return;
        var line = Document.GetLineByOffset(CaretOffset);
        int at = CaretOffset - line.Offset;
        if (IsCode(line.LineNumber)) return;
        foreach (var x in Rich.Spans(Document.GetText(line)).Where(x => x.Mark == "link"))
            if (x.InnerEnd <= at && at < x.End) { CaretOffset = line.Offset + x.End; return; }
            else if (x.Start < at && at <= x.InnerStart) { CaretOffset = line.Offset + x.Start; return; }
    }

    void UpdateActiveLine()
    {
        if (_pressing && Mouse.LeftButton == MouseButtonState.Released)
        {
            _pressing = false;
            LeaveLink();
        }
        if (_shownLine == ActiveLine) return;
        _shownLine = ActiveLine;
        _draft = -1;
        TextArea.TextView.Redraw();
    }

    /// <summary>
    /// Signs at the start of a line replaced on screen: with nothing, with a nicer symbol, or (">") with the bars of a quote.
    /// A divider still being typed stays as it is.
    /// </summary>
    static List<(int Start, int Length, string Show)> Signs(string s, bool draft)
    {
        if (RuleRx().IsMatch(s)) return draft ? [] : [(0, s.Length, "")];
        var list = new List<(int, int, string)>();
        int q = QuoteLength(s);
        string rest = s[q..];
        if (q > 0) list.Add((0, q, ">"));
        if (HeadRx().Match(rest) is { Success: true } h && h.Groups[2].Length > 0) list.Add((q, h.Groups[1].Length + 1, ""));
        else if (ListRx().Match(rest) is { Success: true } l && !char.IsDigit(l.Groups[2].Value[0]))
        {
            if (CheckRx().Match(rest) is not { Success: true } c) list.Add((q + l.Groups[2].Index, 1, "•"));
            else list.Add((q + l.Groups[2].Index, c.Groups[1].Length - l.Groups[2].Index, ""));
        }
        return list;
    }

    /// <summary>Length of the hidden signs that start the line, "> " of a quote and "## " of a heading; 0 when there are none.</summary>
    int HeadSign(DocumentLine line)
    {
        if (_raw || _cell || IsCode(line.LineNumber)) return 0;
        string s = Document.GetText(line);
        int q = QuoteLength(s);
        return q + (HeadRx().Match(s[q..]) is { Success: true } h && h.Groups[2].Length > 0 ? h.Groups[1].Length + 1 : 0);
    }

    /// <summary>What the caret never goes into: these signs, bullets, dividers, the first and the last line of a code block.</summary>
    int HiddenStart(DocumentLine line) => _raw || _cell || InTable(line) ? 0 : ClosesCode(line) || OpensCode(line) ? line.Length : IsCode(line.LineNumber) ? 0 : Prefix(Document.GetText(line), line.LineNumber == _draft);

    /// <summary>Takes away the last ">" of the line.</summary>
    void Unquote(DocumentLine line)
    {
        string signs = Document.GetText(line)[..QuoteLength(Document.GetText(line))];
        int last = signs.LastIndexOf('>');
        Document.Remove(line.Offset + last, signs.Length - last);
    }

    bool _free;

    /// <summary>The caret never stays before a hidden heading sign: what is typed there would break the heading.</summary>
    void SkipHeadSign()
    {
        if (_free || _loading || _raw || _cell || Document == null || SelectionLength > 0) return;
        var line = Document.GetLineByOffset(CaretOffset);
        int text = line.Offset + HiddenStart(line);
        if (CaretOffset < text) CaretOffset = text;
    }

    /// <summary>A selection inside a heading leaves out its hidden sign.</summary>
    void TrimHeadSign()
    {
        int from = SelectionStart, to = from + SelectionLength;
        var line = Document.GetLineByOffset(from);
        if (to <= line.EndOffset && ClosesCode(line)) { Select(line.EndOffset, 0); return; } // nothing one can see
        int text = line.Offset + HiddenStart(line);
        if (from < text && text < to && to <= line.EndOffset) Select(text, to - text);
    }

    /// <summary>Left from the first letter of a heading: over the hidden sign, to the line above.</summary>
    bool LeftOfHeading(ModifierKeys mod)
    {
        var line = Document.GetLineByOffset(CaretOffset);
        int head = HiddenStart(line), at = CaretOffset;
        if (head == 0 || SelectionLength > 0 || at != line.Offset + head) return false;
        if (line.PreviousLine is not { } above) return true;
        if (!mod.HasFlag(ModifierKeys.Shift))
        {
            _free = true;
            CaretOffset = line.Offset;
            _free = false;
            return false; // the normal key goes on from there
        }
        if (InTable(above)) return true;
        CaretOffset = above.EndOffset;
        TextArea.Selection = ICSharpCode.AvalonEdit.Editing.Selection.Create(TextArea, at, above.EndOffset);
        return true;
    }

    /// <summary>Backspace before the first letter of a heading: takes away the empty line above, or joins the text to that line, or makes it plain text.</summary>
    void JoinHeadingUp(DocumentLine line, int head)
    {
        // In a quote the signs go away one at a time, from the inner one.
        if (QuoteLength(Document.GetText(line)) is > 0 and var quote)
        {
            if (head > quote) Document.Remove(line.Offset + quote, head - quote); else Unquote(line);
            SkipHeadSign();
            TextArea.Caret.BringCaretToView();
            return;
        }
        var above = line.PreviousLine;
        if (line.Length == head || above == null || InTable(above) || IsCode(above.LineNumber)) Document.Remove(line.Offset, head);
        else if (above.Length == 0) Document.Remove(above.Offset, above.TotalLength);
        else Document.Remove(above.EndOffset, above.DelimiterLength + head);
        SkipHeadSign();
        TextArea.Caret.BringCaretToView();
    }

    sealed class HiddenElement(int length) : VisualLineElement(1, length)
    {
        public override System.Windows.Media.TextFormatting.TextRun CreateTextRun(int start, ITextRunConstructionContext context) => new System.Windows.Media.TextFormatting.TextHidden(1);
    }

    const double QuoteStep = 18;

    /// <summary>The room for the bars of a quote, drawn by Backdrop. A long text goes on below its own start, not below the bars.</summary>
    sealed class QuoteElement(int length, int depth, NoteEditor ed) : InlineObjectElement(length, Room(depth, ed))
    {
        /// <summary>As tall as a line of text, also when there is no text.</summary>
        static Border Room(int depth, NoteEditor ed)
        {
            var room = new Border { Width = depth * QuoteStep, Height = ed.FontFamily.LineSpacing * ed.FontSize, IsHitTestVisible = false };
            TextBlock.SetBaselineOffset(room, ed.FontFamily.Baseline * ed.FontSize);
            return room;
        }
        public override bool IsWhitespace(int visualColumn) => true;
    }

    sealed class MarkerGenerator(NoteEditor ed) : VisualLineElementGenerator
    {
        List<(int Start, int Length, string Show)> _items = [];
        int _line;
        public override void StartGeneration(ITextRunConstructionContext context)
        {
            base.StartGeneration(context);
            var line = context.VisualLine.FirstDocumentLine;
            _line = line.Offset;
            string text = context.Document.GetText(line);
            bool active = line.LineNumber == ed.ActiveLine;
            _items = [];
            if (ed._raw || ed.IsCode(line.LineNumber) || ed._tables.Exists(t => t.Start.Offset == line.Offset)) return;
            if (!ed._cell) _items.AddRange(Signs(text, line.LineNumber == ed._draft));
            // The link whose note is being chosen shows its signs.
            _items.AddRange(Rich.Spans(text).Where(x => x.Mark != "link" || !active || !ed._linking).SelectMany(x => x.Signs).Select(x => (x.At, x.To - x.At, "")));
            _items.RemoveAll(i => i.Length == 0);
            _items.Sort();
        }
        public override int GetFirstInterestedOffset(int startOffset)
        {
            foreach (var i in _items) if (_line + i.Start >= startOffset) return _line + i.Start;
            return -1;
        }
        public override VisualLineElement? ConstructElement(int offset)
        {
            var i = _items.Find(x => _line + x.Start == offset);
            return i.Length == 0 ? null : i.Show switch
            {
                "" => new HiddenElement(i.Length),
                ">" => new QuoteElement(i.Length, CurrentContext.Document.GetText(_line, i.Length).Count(c => c == '>'), ed),
                _ => new FormattedTextElement(i.Show, i.Length)
            };
        }
    }

    // ---------- keyboard ----------

    /// <summary>Text typed right before or after a table goes on its own line instead of inside the hidden Markdown.</summary>
    void OnEntering(object sender, TextCompositionEventArgs e)
    {
        if (e.Text.Length == 0) return;
        if (Refuse()) { e.Handled = true; return; }
        bool enter = e.Text is "\n" or "\r" or "\r\n";
        if (TextArea.Selection.IsEmpty) SkipHeadSign(); else TrimHeadSign();
        if (TextArea.Selection.IsEmpty && !enter)
        {
            int length = Document.TextLength;
            Document.UndoStack.StartUndoGroup(); // the new line and what is typed on it go away together
            try
            {
                LeaveCode();
                if (IsRule(Document.GetLineByOffset(CaretOffset))) // next to a divider: on a new line below it
                {
                    int end = Document.GetLineByOffset(CaretOffset).EndOffset;
                    Document.Insert(end, "\n");
                    CaretOffset = end + 1;
                }
                if (Beside() is { } table) Leave(table);
                if (Document.TextLength != length)
                {
                    _typed = true;
                    Document.Insert(CaretOffset, e.Text);
                    e.Handled = true;
                    return;
                }
            }
            finally { Document.UndoStack.EndUndoGroup(); }
            LeaveLink();
        }
        _typed = !enter;
        if (!enter || !TextArea.Selection.IsEmpty || Beside() is not { } t) return;
        Leave(t);
        e.Handled = true;

        TableBlock? Beside() => _tables.Find(t => t.Start.Offset == CaretOffset || t.End == CaretOffset);
        void Leave(TableBlock t)
        {
            int at = CaretOffset;
            bool after = t.End == at;
            Document.Insert(at, "\n\n");
            CaretOffset = after ? at + 2 : at;
        }
    }

    void OnKey(object sender, KeyEventArgs e)
    {
        if (!TextArea.IsKeyboardFocused) return; // a table cell has the focus and handles its own keys
        _typed = false;
        if (Locked && Writes(e.Key, _cell)) { e.Handled = Refuse(); return; }
        if (SlashOpen && SlashKey(e.Key)) { e.Handled = true; return; }
        var mod = Keyboard.Modifiers;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (mod == ModifierKeys.None && key is Key.Back or Key.Delete || mod == ModifierKeys.Shift && key == Key.Back) e.Handled = DeleteVisible(key == Key.Back);
        else if (mod == ModifierKeys.Control && key is Key.Back or Key.Delete) e.Handled = DeleteVisible(key == Key.Back, word: true);
        else if (_cell && (key is Key.Enter or Key.Tab or Key.Up or Key.Down || mod == ModifierKeys.Control && key is >= Key.D0 and <= Key.D4)) return; // the table moves between cells
        else if (mod is ModifierKeys.None or ModifierKeys.Shift && key == Key.Enter) e.Handled = NewLine();
        else if (mod is ModifierKeys.None or ModifierKeys.Shift && key == Key.Tab) e.Handled = IndentList(mod == ModifierKeys.Shift);
        else if (key == Key.Left && (mod & ModifierKeys.Alt) == 0) e.Handled = LeftOfHeading(mod) || mod is ModifierKeys.None or ModifierKeys.Shift && MoveVisible(left: true, mod == ModifierKeys.Shift);
        else if (key == Key.Right && mod is ModifierKeys.None or ModifierKeys.Shift) e.Handled = MoveVisible(left: false, mod == ModifierKeys.Shift);
        else if (mod == ModifierKeys.None && key is Key.Up or Key.Down) e.Handled = EnterTable(key == Key.Down);
        else if (mod == ModifierKeys.Control && key == Key.B) { Wrap("**"); e.Handled = true; }
        else if (mod == ModifierKeys.Control && key == Key.I) { Wrap("*"); e.Handled = true; }
        else if (mod == ModifierKeys.Control && key == Key.K) { InsertLink(); e.Handled = true; }
        else if (mod == (ModifierKeys.Control | ModifierKeys.Shift) && key == Key.K) { InsertNoteLink(); e.Handled = true; }
        else if (mod == ModifierKeys.Control && key is >= Key.D0 and <= Key.D4) { SetHeading(key - Key.D0); e.Handled = true; }
        else if (mod == ModifierKeys.Control && key == Key.H) { Wrap("=="); e.Handled = true; }
        else if (mod == ModifierKeys.Control && key == Key.V || mod == ModifierKeys.Shift && key == Key.Insert) e.Handled = PasteSmart();
        else if (mod == (ModifierKeys.Control | ModifierKeys.Shift) && key == Key.V) { LeaveCode(); Paste(); e.Handled = true; }
        else if (mod == ModifierKeys.Control && key == Key.E) { Code(); e.Handled = true; }
    }

    ContextMenu? _commands; // made at the first use
    /// <summary>The menu of the right click.</summary>
    public ContextMenu Menu => _commands ??= NewCommands();

    ContextMenu NewCommands()
    {
        var menu = new ContextMenu();
        var locked = Ui.LockedSign(L.T("Bloccata, non modificabile")); // why nearly everything below is off
        menu.Items.Add(locked);
        menu.Opened += (_, _) => locked.Visibility = Locked ? Visibility.Visible : Visibility.Collapsed;
        void Add(string text, string key, Action act, bool needsSelection = false, bool writes = true)
        {
            var i = menu.Add(text, key, () => { TextArea.Focus(); act(); });
            menu.Opened += (_, _) => i.IsEnabled = !(writes && Locked) && (!needsSelection || SelectionLength > 0 || Table is { Many: true });
        }
        Add(L.T("Taglia"), "Ctrl+X", () => { if (Table?.CopyPicked(cut: true) != true) Cut(); }, true);
        Add(L.T("Copia"), "Ctrl+C", () => { if (Table?.CopyPicked(cut: false) != true) Copy(); }, true, writes: false);
        Add(L.T("Incolla"), "Ctrl+V", () => { if (!PasteSmart()) Paste(); });
        Add(L.T("Incolla solo testo"), "Ctrl+Shift+V", () => { LeaveCode(); Paste(); });
        menu.Items.Add(Ui.Divider());
        Add(L.T("Evidenzia"), "Ctrl+H", () => Wrap("=="), true);
        var colours = new MenuItem { Header = L.T("Colore dell'evidenziatore") };
        colours.SubmenuOpened += (_, _) => { colours.Items.Clear(); AddMarkers(colours); }; // in the colours of the theme in use
        AddMarkers(colours);
        menu.Items.Add(colours);
        menu.Opened += (_, _) => colours.IsEnabled = !Locked;
        Add(L.T("Grassetto"), "Ctrl+B", () => Wrap("**"), true);
        Add(L.T("Corsivo"), "Ctrl+I", () => Wrap("*"), true);
        Add(L.T("Barrato"), "", () => Wrap("~~"), true);
        Add(L.T("Codice"), "Ctrl+E", Code, true);
        var line = Ui.Divider();
        menu.Items.Add(line);
        var edit = menu.Add(L.T("Modifica link…"), "Ctrl+K", () => { TextArea.Focus(); InsertLink(); });
        var remove = menu.Add(L.T("Togli link"), "", () => { TextArea.Focus(); RemoveLink(); });
        menu.Opened += (_, _) => line.Visibility = edit.Visibility = remove.Visibility = !_raw && !Locked && PieceAtCaret("link") != null ? Visibility.Visible : Visibility.Collapsed;
        return menu;
    }
}
