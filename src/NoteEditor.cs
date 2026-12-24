using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Navigation;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;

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

    public NoteEditor() : this(false) { }

    public NoteEditor(bool cell)
    {
        _cell = cell;
        if (cell)
        {
            SetValue(CellContentProperty, TextArea);
            Template = CellTemplate;
        }
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        FontSize = 15;
        WordWrap = true;
        ShowLineNumbers = false;
        BorderThickness = new Thickness(0);
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        Options.EnableEmailHyperlinks = false;
        Options.HighlightCurrentLine = false;
        Options.AllowScrollBelowDocument = false;
        Options.ConvertTabsToSpaces = true;
        Options.IndentationSize = 4;
        TextArea.IndentationStrategy = null;
        TextArea.SelectionCornerRadius = 2;
        TextArea.SelectionBorder = null;
        if (cell) Background = Brushes.Transparent; else SetResourceReference(BackgroundProperty, "Bg");
        SetResourceReference(ForegroundProperty, "Fg");

        var view = TextArea.TextView;
        view.LineTransformers.Add(new Styler(this));
        view.ElementGenerators.Insert(0, new TableGenerator(this));
        view.ElementGenerators.Insert(1, new CheckGenerator(this));
        view.ElementGenerators.Insert(2, new ImageGenerator(this));
        view.ElementGenerators.Insert(3, new MarkerGenerator(this));
        view.BackgroundRenderers.Add(new CodeBackground(this));

        TextChanged += (_, _) =>
        {
            Rescan();
            if (!_loading) UserEdited?.Invoke();
            UpdateSlash();
        };
        TextArea.Caret.PositionChanged += (_, _) => { SkipHeadSign(); UpdateSlash(); UpdateActiveLine(); };
        TextArea.GotKeyboardFocus += (_, e) => { if (e.NewFocus != TextArea) TextArea.Caret.Hide(); }; // a cell has the focus: one caret is enough
        TextArea.GotKeyboardFocus += (_, _) => Dispatcher.BeginInvoke(() => { SkipHeadSign(); UpdateActiveLine(); }); // never at once: focus also moves in the middle of a layout pass, when a focused table goes away
        TextArea.LostKeyboardFocus += (_, _) => Dispatcher.BeginInvoke(UpdateActiveLine);
        PreviewMouseLeftButtonDown += FollowLink;
        AllowDrop = true;
        PreviewDragOver += (_, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effects = DragDropEffects.Copy; e.Handled = true; } };
        PreviewDrop += (_, e) =>
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            e.Handled = true;
            if (PositionAt(e.GetPosition(this)) is { } p) CaretOffset = Document.GetOffset(p.Location);
            TextArea.ClearSelection();
            InsertPictures(e.Data);
        };
        TextArea.PreviewMouseRightButtonDown += (_, _) => { if (TextArea.ContextMenu == null) BuildMenu(); };
        TextArea.TextEntering += OnEntering;
        TextArea.LostKeyboardFocus += (_, _) => _popup.IsOpen = false;
        PreviewKeyDown += OnKey;
        AddHandler(Hyperlink.RequestNavigateEvent, new RequestNavigateEventHandler(OpenLink));
        view.SizeChanged += (_, _) => { foreach (var t in _tables) t.View.Available = TableWidth; };
        // Subscribed only while on screen: cells are thrown away often, a static event would keep them all alive.
        Loaded += (_, _) => { Theme.Changed -= ApplyTheme; Theme.Changed += ApplyTheme; ApplyTheme(); };
        Unloaded += (_, _) => Theme.Changed -= ApplyTheme;
        ApplyTheme();
        InitSlash();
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

    static void OpenLink(object sender, RequestNavigateEventArgs e)
    {
        e.Handled = true;
        OpenLink(e.Uri);
    }

    static void OpenLink(Uri uri)
    {
        if (uri is not { IsAbsoluteUri: true, Scheme: "http" or "https" or "mailto" }) return;
        try { Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception) { }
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

    static string Unix(string s) => s.Replace("\r\n", "\n").Replace('\r', '\n');

    void Rescan()
    {
        if (_cell) return;
        var lines = Unix(Document.Text).Split('\n'); // Enter and paste may bring in Windows line endings
        var code = Notebook.CodeLines(lines, true, out _);
        bool redraw = !code.AsSpan().SequenceEqual(_code) && (code.Contains(true) || _code.Contains(true));
        _code = code;

        var found = new List<(int Start, int Length, int First, int Last, string Text)>();
        for (int i = 0; !_raw && i + 1 < lines.Length; i++)
        {
            if (code[i] || code[i + 1] || !TableView.IsStart(lines[i], lines[i + 1])) continue;
            int last = i + 1;
            while (last + 1 < lines.Length && !code[last + 1] && lines[last + 1].TrimStart().StartsWith('|')) last++;
            int start = Document.GetLineByNumber(i + 1).Offset;
            int end = Document.GetLineByNumber(last + 1).EndOffset;
            found.Add((start, end - start, i + 1, last + 1, Unix(Document.GetText(start, end - start))));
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
                var anchor = Document.CreateAnchor(f.Start);
                anchor.MovementType = AnchorMovementType.AfterInsertion;
                block = new TableBlock { View = new TableView(f.Text), Start = anchor };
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
        block.View.Leave += _ =>
        {
            // Keep an empty line after the table, or Markdown readers take the text for another row.
            var next = Document.GetLineByOffset(block.End).NextLine;
            if (next == null || !string.IsNullOrWhiteSpace(Document.GetText(next))) Document.Insert(block.End, "\n\n");
            else if (next.NextLine == null) Document.Insert(next.EndOffset, "\n");
            GoTo(Document.GetLineByOffset(block.End).NextLine!.NextLine!.Offset);
        };
        block.View.LeaveUp += _ =>
        {
            if (Document.GetLineByOffset(block.Start.Offset).PreviousLine == null) Document.Insert(0, "\n\n");
            GoTo(Document.GetLineByOffset(block.Start.Offset).PreviousLine!.EndOffset);
        };
        block.View.Available = TableWidth;
        block.View.Highlight = _highlight;
        block.View.NoteLink += l => NoteLink?.Invoke(l);
        block.View.CellStateChanged += () => StateChanged?.Invoke();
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
    public static string VisibleText(string s) => string.Join("\n", Unix(s).Split('\n').Select(l =>
    {
        foreach (var x in Spans(l).SelectMany(x => new[] { (At: x.Start, To: x.InnerStart), (At: x.InnerEnd, To: x.End) }).OrderByDescending(c => c.At)) l = l.Remove(x.At, x.To - x.At);
        return l;
    }));

    /// <summary>Up/Down from the text next to a table go into its cells.</summary>
    bool EnterTable(bool down)
    {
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

    [GeneratedRegex(@"^(\s*(?:[-*+]|\d+[.)])\s)\[([ xX])\](?=\s|$)")]
    private static partial Regex CheckRx();

    bool IsCode(int line) => line <= _code.Length && _code[line - 1];

    sealed class CheckGenerator(NoteEditor ed) : VisualLineElementGenerator
    {
        (int Offset, bool On)? Find(int from)
        {
            var line = CurrentContext.Document.GetLineByOffset(from);
            if (ed._cell || ed._raw || ed.IsCode(line.LineNumber)) return null;
            var m = CheckRx().Match(CurrentContext.Document.GetText(line));
            int at = line.Offset + m.Groups[1].Length;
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
            box.SetResourceReference(TextBlock.ForegroundProperty, f.On ? "Accent" : "Dim");
            var anchor = ed.AnchorAt(offset); // text may be added above before the click
            box.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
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

    // ---------- pictures ----------

    [GeneratedRegex(@"!\[(?<alt>[^\]|]*)(?:\|(?<w>\d{1,4}))?\]\((?<img>[^)\s]+)\)")]
    private static partial Regex ImageRx();

    sealed class ImageGenerator(NoteEditor ed) : VisualLineElementGenerator
    {
        (Match M, int Offset, string File)? Find(int from)
        {
            var line = CurrentContext.Document.GetLineByOffset(from);
            if (ed._raw || ed.IsCode(line.LineNumber)) return null;
            foreach (Match m in ImageRx().Matches(CurrentContext.Document.GetText(line)))
                if (line.Offset + m.Index >= from && Images.Resolve(m.Groups["img"].Value) is { } file) return (m, line.Offset + m.Index, file);
            return null;
        }
        public override int GetFirstInterestedOffset(int startOffset) => Find(startOffset)?.Offset ?? -1;
        public override VisualLineElement? ConstructElement(int offset)
        {
            if (Find(offset) is not { } f || f.Offset != offset) return null;
            return new InlineObjectElement(f.M.Length, ed.Picture(f.M, f.File, ed.AnchorAt(offset)));
        }
    }

    FrameworkElement Picture(Match m, string file, TextAnchor anchor)
    {
        var img = new Image { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, MaxHeight = 700, HorizontalAlignment = HorizontalAlignment.Left };
        img.MaxWidth = Math.Min(TableWidth - 8, int.TryParse(m.Groups["w"].Value, out int w) ? Math.Max(w, 20) : double.MaxValue);
        var host = new Border { Child = img, Margin = new Thickness(0, 4, 4, 4), Cursor = Cursors.Hand, Background = Brushes.Transparent, ToolTip = L.T("Doppio clic per aprirla, clic destro per la dimensione") };
        if (Images.TryGet(file, out var ready)) Show(ready);
        else _ = LoadPicture();

        async Task LoadPicture() => Show(await Images.Load(file));
        void Show(ImageSource? source)
        {
            if (source != null) { img.Source = source; return; }
            var missing = new TextBlock { Text = L.T("Immagine non trovata: {0}", System.IO.Path.GetFileName(file)), FontSize = 13 };
            missing.SetResourceReference(TextBlock.ForegroundProperty, "Dim");
            host.Child = missing;
        }
        void Open()
        {
            try { Process.Start(new ProcessStartInfo(file) { UseShellExecute = true }); }
            catch (System.ComponentModel.Win32Exception) { }
        }
        void Replace(string text)
        {
            if (anchor.IsDeleted || anchor.Offset + m.Length > Document.TextLength || Document.GetText(anchor.Offset, m.Length) != m.Value) return;
            Document.Replace(anchor.Offset, m.Length, text);
        }
        host.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            if (e.ClickCount == 2) { Open(); return; }
            if (!anchor.IsDeleted) GoTo(Math.Min(anchor.Offset + m.Length, Document.TextLength));
        };
        host.MouseRightButtonDown += (_, e) => e.Handled = true;
        var menu = new ContextMenu();
        foreach (var (name, width) in new[] { (L.T("Piccola"), "|200"), (L.T("Media"), "|400"), (L.T("Grande"), "|700"), (L.T("Dimensione originale"), "") })
            menu.Add(name, "", () => Replace($"![{m.Groups["alt"].Value}{width}]({m.Groups["img"].Value})"));
        menu.Items.Add(new Separator());
        menu.Add(L.T("Apri"), "", Open);
        menu.Add(L.T("Togli dalla nota"), "", () => Replace(""));
        host.ContextMenu = menu;
        return host;
    }

    /// <summary>Inserts the pictures found in the data. Returns false when there are none.</summary>
    public bool InsertPictures(IDataObject? data)
    {
        try
        {
            if (data == null || !App.Store.Available || Images.From(data) is not { } text) return false;
            TextArea.Selection.ReplaceSelectionWithText(text);
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException or NotSupportedException) { Ui.Say(L.T("Non riesco a salvare l'immagine: {0}", e.Message)); }
        return true;
    }

    static IDataObject? ClipboardData()
    {
        try { return Clipboard.GetDataObject(); }
        catch (System.Runtime.InteropServices.COMException) { return null; } // clipboard busy
    }

    void ChoosePicture()
    {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = Images.Filter, Multiselect = true };
        if (d.ShowDialog(Window.GetWindow(this)) == true) InsertPictures(new DataObject(DataFormats.FileDrop, d.FileNames));
        TextArea.Focus();
    }

    // ---------- hidden markers ----------

    int _shownLine = -1;

    /// <summary>The line being written shows links, checkbox dashes and dividers as Markdown; -1 when the editor has no focus.</summary>
    int ActiveLine => TextArea.IsKeyboardFocused ? TextArea.Caret.Line : -1;

    void UpdateActiveLine()
    {
        if (_shownLine == ActiveLine) return;
        _shownLine = ActiveLine;
        TextArea.TextView.Redraw();
    }

    /// <summary>Parts of a line replaced on screen: with nothing, or with a nicer symbol.</summary>
    static List<(int Start, int Length, string Show)> Markers(string s)
    {
        var list = new List<(int, int, string)>();
        if (RuleRx().IsMatch(s)) { list.Add((0, s.Length, "")); return list; }
        if (HeadRx().Match(s) is { Success: true } h && h.Groups[2].Length > 0) list.Add((0, h.Length, ""));
        else if (CheckRx().Match(s) is { Success: true } c && ListRx().Match(s) is { } cl && !char.IsDigit(cl.Groups[2].Value[0])) list.Add((cl.Groups[2].Index, c.Groups[1].Length - cl.Groups[2].Index, ""));
        else if (ListRx().Match(s) is { Success: true } l && !char.IsDigit(l.Groups[2].Value[0])) list.Add((l.Groups[2].Index, 1, "•"));

        void Inline(int from, int length)
        {
            foreach (Match m in InlineRx().Matches(s.Substring(from, length)))
            {
                int at = from + m.Index, end = at + m.Length;
                void Sides(Group inner) { list.Add((at, from + inner.Index - at, "")); list.Add((from + inner.Index + inner.Length, end - from - inner.Index - inner.Length, "")); }
                if (m.Groups["tag"].Success || m.Groups["img"].Success) continue;
                if (m.Groups["c"].Success) { Sides(m.Groups["ct"]); continue; }
                if (m.Groups["w"].Success) { Sides(m.Groups["wt"].Success ? m.Groups["wt"] : m.Groups["w"]); continue; }
                if (m.Groups["u"].Success) { Sides(m.Groups["lt"]); continue; }
                var g = InnerText(m);
                Sides(g);
                Inline(from + g.Index, g.Length);
            }
        }
        Inline(0, s.Length);
        list.Sort();
        return list;
    }

    /// <summary>Length of the hidden "## " that starts the line; 0 when there is none.</summary>
    int HeadSign(DocumentLine line) =>
        !_raw && !_cell && !IsCode(line.LineNumber) && HeadRx().Match(Document.GetText(line)) is { Success: true } h && h.Groups[2].Length > 0 ? h.Length : 0;

    bool _free;

    /// <summary>The caret never stays before a hidden heading sign: what is typed there would break the heading.</summary>
    void SkipHeadSign()
    {
        if (_free || _loading || _raw || _cell || Document == null || SelectionLength > 0) return;
        var line = Document.GetLineByOffset(CaretOffset);
        int head = HeadSign(line);
        if (CaretOffset < line.Offset + head) CaretOffset = line.Offset + head;
    }

    /// <summary>A selection inside a heading leaves out its hidden sign.</summary>
    void TrimHeadSign()
    {
        int from = SelectionStart, to = from + SelectionLength;
        var line = Document.GetLineByOffset(from);
        int text = line.Offset + HeadSign(line);
        if (from < text && text < to && to <= line.EndOffset) Select(text, to - text);
    }

    /// <summary>Left from the first letter of a heading: over the hidden sign, to the line above.</summary>
    bool LeftOfHeading(ModifierKeys mod)
    {
        var line = Document.GetLineByOffset(CaretOffset);
        int head = HeadSign(line), at = CaretOffset;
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
        var above = line.PreviousLine;
        if (line.Length == head || above == null || InTable(above) || IsCode(above.LineNumber)) Document.Remove(line.Offset, head);
        else if (above.Length == 0) Document.Remove(above.Offset, above.TotalLength);
        else Document.Remove(above.EndOffset, above.DelimiterLength + head);
        SkipHeadSign();
        TextArea.Caret.BringCaretToView();
    }

    static Group InnerText(Match m) => new[] { "bt", "st", "ht", "it" }.Select(n => m.Groups[n]).First(g => g.Success);

    sealed class HiddenElement(int length) : VisualLineElement(1, length)
    {
        public override System.Windows.Media.TextFormatting.TextRun CreateTextRun(int start, ITextRunConstructionContext context) => new System.Windows.Media.TextFormatting.TextHidden(1);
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
            _items = ed._raw || ed.IsCode(line.LineNumber) || ed._tables.Exists(t => t.Start.Offset == line.Offset) ? []
                : !ed._cell && !active ? Markers(text)
                // On the line being written links, checkbox dashes and dividers show their signs.
                : (ed._cell || RuleRx().IsMatch(text) || CheckRx().IsMatch(text) ? [] : Markers(text).Take(1).Where(x => x.Show != "" || x.Start == 0 && x.Length == ed.HeadSign(line))).Concat(Spans(text).Where(x => x.Mark != "link" || !active).SelectMany(x => new[] { (Start: x.Start, Length: x.InnerStart - x.Start, Show: ""), (Start: x.InnerEnd, Length: x.End - x.InnerEnd, Show: "") })).Order().ToList();
        }
        public override int GetFirstInterestedOffset(int startOffset)
        {
            foreach (var i in _items) if (_line + i.Start >= startOffset) return _line + i.Start;
            return -1;
        }
        public override VisualLineElement? ConstructElement(int offset)
        {
            var i = _items.Find(x => _line + x.Start == offset);
            return i.Length == 0 ? null : i.Show == "" ? new HiddenElement(i.Length) : new FormattedTextElement(i.Show, i.Length);
        }
    }

    // ---------- links ----------

    /// <summary>Ctrl+click on [[Title]].</summary>
    public event Action<string>? NoteLink;

    /// <summary>GetPositionFromPoint needs the scroll viewer, which cells do not have.</summary>
    ICSharpCode.AvalonEdit.TextViewPosition? PositionAt(Point p) => TextArea.TextView.GetPosition(TranslatePoint(p, TextArea.TextView) + TextArea.TextView.ScrollOffset);

    void FollowLink(object sender, MouseButtonEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control || _tables.Exists(t => t.View.IsMouseOver) || PositionAt(e.GetPosition(this)) is not { } pos) return;
        var line = Document.GetLineByNumber(pos.Line);
        if (IsCode(pos.Line)) return;
        int col = pos.Column - 1;
        var m = InlineRx().Matches(Document.GetText(line)).FirstOrDefault(m => m.Index <= col && col <= m.Index + m.Length && (m.Groups["w"].Success || m.Groups["u"].Success));
        if (m == null) return;
        e.Handled = true;
        if (m.Groups["w"].Success) NoteLink?.Invoke(m.Groups["w"].Value.Trim());
        else if (m.Groups["u"].Value.StartsWith('#')) NoteLink?.Invoke(m.Groups["u"].Value);
        else if (Uri.TryCreate(m.Groups["u"].Value, UriKind.Absolute, out var uri)) OpenLink(uri);
    }

    // ---------- styling ----------

    sealed class CodeBackground(NoteEditor ed) : IBackgroundRenderer
    {
        public KnownLayer Layer => KnownLayer.Background;
        public void Draw(TextView view, DrawingContext dc)
        {
            view.EnsureVisualLines();
            foreach (var line in view.VisualLines)
            {
                var doc = line.FirstDocumentLine;
                if (!ed._cell && !ed._raw && doc.LineNumber != ed.ActiveLine && doc.Length is > 2 and < 80 && !ed.IsCode(doc.LineNumber) && RuleRx().IsMatch(view.Document.GetText(doc)))
                {
                    double y = Math.Round(line.VisualTop - view.VerticalOffset + line.Height / 2);
                    dc.DrawRectangle(Theme.Get("Line"), null, new Rect(0, y, view.ActualWidth, 1.5));
                }
                if (ed.IsCode(line.FirstDocumentLine.LineNumber))
                    dc.DrawRectangle(Theme.Get("CodeBg"), null, new Rect(0, line.VisualTop - view.VerticalOffset, view.ActualWidth, line.Height));
            }
        }
    }

    [GeneratedRegex(@"^(#{1,6})(\s+|$)")] private static partial Regex HeadRx();
    [GeneratedRegex(@"^(\s*)([-*+]|\d+[.)])\s")] private static partial Regex ListRx();
    [GeneratedRegex(@"^\s*(>\s?)+")] private static partial Regex QuoteRx();
    [GeneratedRegex(@"^\s*([-*_])(\s*\1){2,}\s*$")] private static partial Regex RuleRx();
    [GeneratedRegex(@"(?<c>`+)(?<ct>.+?)\k<c>(?!`)|(?<b>\*\*|__)(?=\S)(?<bt>.+?)\k<b>(?!(?<=\*)\*|(?<=_)_)|(?<s>~~)(?=\S)(?<st>.+?)~~|(?<h>==)(?=\S)(?<ht>.+?)==|!\[[^\]]*\]\((?<img>[^)\s]+)\)|\[\[(?<w>[^\]\[|]+)(?:\|(?<wt>[^\]\[]+))?\]\]|(?<![\w*])(?<i>\*)(?=[^\s*])(?<it>[^*]+?)(?<=\S)\*(?!\*)|(?<![\w_])(?<i>_)(?=[^\s_])(?<it>[^_]+?)(?<=\S)_(?!\w)|\[(?<lt>[^\]]+)\]\((?<u>[^)\s]+)\)|(?<![\w#&/\[(])(?<tag>#\p{L}[\w-]*)")]
    private static partial Regex InlineRx();
    [GeneratedRegex(@"(?<com>//.*$|(?<!\S)#.*$|(?<!\S)--.*$|/\*.*?\*/)|(?<str>""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*')|(?<num>\b\d+(?:\.\d+)?\b)|\b(?<kw>if|else|elif|for|foreach|while|do|return|break|continue|switch|case|default|try|catch|except|finally|throw|raise|new|class|struct|enum|interface|function|func|fn|def|lambda|var|let|const|static|public|private|protected|void|int|string|bool|float|double|true|false|null|None|True|False|import|from|using|namespace|package|include|async|await|yield|in|is|not|and|or|with|as|this|self|select|insert|update|delete|where|join|group|order|by|SELECT|INSERT|UPDATE|DELETE|FROM|WHERE|JOIN|GROUP|ORDER|BY|echo|then|fi|done)\b")]
    private static partial Regex CodeRx();

    static readonly FontFamily Mono = new("Cascadia Mono, Consolas");

    sealed class Styler(NoteEditor ed) : DocumentColorizingTransformer
    {
        int _start;

        void Paint(int from, int length, string? brush = null, FontWeight? weight = null, bool italic = false, double size = 0, FontFamily? font = null, TextDecorationCollection? deco = null, string? background = null)
        {
            if (length <= 0) return;
            ChangeLinePart(_start + from, _start + from + length, el =>
            {
                var p = el.TextRunProperties;
                if (brush != null) p.SetForegroundBrush(Theme.Get(brush));
                if (background != null) el.BackgroundBrush = Theme.Get(background);
                if (weight != null || italic || font != null)
                {
                    var t = p.Typeface;
                    p.SetTypeface(new Typeface(font ?? t.FontFamily, italic ? FontStyles.Italic : t.Style, weight ?? t.Weight, t.Stretch));
                }
                if (size > 0) { p.SetFontRenderingEmSize(size); p.SetFontHintingEmSize(size); }
                if (deco != null) p.SetTextDecorations(deco);
            });
        }

        protected override void ColorizeLine(DocumentLine line)
        {
            if (line.Length == 0 || ed._tables.Exists(t => t.Start.Offset <= line.Offset && line.Offset <= t.End)) return;
            _start = line.Offset;
            string s = CurrentContext.Document.GetText(line);
            double size = ed.FontSize;

            if (ed.IsCode(line.LineNumber))
            {
                Paint(0, s.Length, font: Mono, size: size - 1.5);
                if (s.TrimStart().StartsWith("```", StringComparison.Ordinal) || s.TrimStart().StartsWith("~~~", StringComparison.Ordinal)) { Paint(0, s.Length, "Dim"); return; }
                foreach (Match m in CodeRx().Matches(s))
                    Paint(m.Index, m.Length, m.Groups["com"].Success ? "Dim" : m.Groups["str"].Success ? "Str" : m.Groups["num"].Success ? "Num" : "Kw");
                return;
            }
            if (!ed._cell && RuleRx().IsMatch(s)) { Paint(0, s.Length, "Dim", deco: TextDecorations.Strikethrough); return; }

            if (ed._cell) { }
            else if (HeadRx().Match(s) is { Success: true } h)
            {
                int level = h.Groups[1].Length;
                Paint(0, s.Length, weight: FontWeights.SemiBold, size: size * (level switch { 1 => 1.75, 2 => 1.4, 3 => 1.2, _ => 1.05 }));
                Paint(0, h.Length, "Dim", FontWeights.Normal);
            }
            else if (QuoteRx().Match(s) is { Success: true } q)
            {
                Paint(0, s.Length, "Dim", italic: true);
                Paint(0, q.Length, "Accent");
            }
            else if (ListRx().Match(s) is { Success: true } l)
            {
                Paint(l.Groups[2].Index, l.Groups[2].Length, "Accent", FontWeights.Bold);
                if (CheckRx().Match(s) is { Success: true } c && c.Groups[2].Value != " ")
                    Paint(c.Length, s.Length - c.Length, "Dim", deco: TextDecorations.Strikethrough);
            }
            Inline(s, 0, s.Length);

            foreach (var word in ed._highlight)
                for (int i = 0; (i = s.IndexOf(word, i, StringComparison.CurrentCultureIgnoreCase)) >= 0; i += word.Length)
                    Paint(i, Math.Min(word.Length, s.Length - i), background: "Hit");
        }

        void Inline(string s, int from, int length)
        {
            foreach (Match m in InlineRx().Matches(s.Substring(from, length)))
            {
                int at = from + m.Index;
                void Marks(int n) { Paint(at, n, "Dim"); Paint(at + m.Length - n, n, "Dim"); }
                if (m.Groups["c"].Success)
                {
                    Paint(at, m.Length, "Num", font: Mono, size: ed.FontSize - 1, background: "CodeBg");
                    Marks(m.Groups["c"].Length);
                }
                else if (m.Groups["tag"].Success) Paint(at, m.Length, "Accent", FontWeights.SemiBold);
                else if (m.Groups["img"].Success) Paint(at, m.Length, "Dim");
                else if (m.Groups["w"].Success)
                {
                    var shown = m.Groups["wt"].Success ? m.Groups["wt"] : m.Groups["w"];
                    Paint(at, m.Length, "Dim");
                    Paint(from + shown.Index, shown.Length, "Link", FontWeights.SemiBold);
                }
                else if (m.Groups["u"].Success)
                {
                    Paint(at, m.Length, "Dim");
                    Paint(from + m.Groups["lt"].Index, m.Groups["lt"].Length, "Link", deco: TextDecorations.Underline);
                }
                else
                {
                    var inner = InnerText(m);
                    if (m.Groups["b"].Success) Paint(from + inner.Index, inner.Length, weight: FontWeights.Bold);
                    else if (m.Groups["s"].Success) Paint(from + inner.Index, inner.Length, "Dim", deco: TextDecorations.Strikethrough);
                    else if (m.Groups["h"].Success) Paint(from + inner.Index, inner.Length, background: "Mark");
                    else Paint(from + inner.Index, inner.Length, italic: true);
                    Marks(inner.Index - m.Index);
                    Inline(s, from + inner.Index, inner.Length);
                }
            }
        }
    }

    // ---------- keyboard ----------

    /// <summary>Text typed right before or after a table goes on its own line instead of inside the hidden Markdown.</summary>
    void OnEntering(object sender, TextCompositionEventArgs e)
    {
        if (e.Text.Length == 0) return;
        if (TextArea.Selection.IsEmpty) SkipHeadSign(); else TrimHeadSign();
        if (!TextArea.Selection.IsEmpty) return;
        int at = CaretOffset;
        var t = _tables.Find(t => t.Start.Offset == at || t.End == at);
        if (t == null) return;
        if (t.End == at) { Document.Insert(at, "\n\n"); CaretOffset = at + 2; }
        else { Document.Insert(at, "\n\n"); CaretOffset = at; }
        if (e.Text is "\n" or "\r" or "\r\n") e.Handled = true;
    }

    void OnKey(object sender, KeyEventArgs e)
    {
        if (!TextArea.IsKeyboardFocused) return; // a table cell has the focus and handles its own keys
        if (_popup.IsOpen && SlashKey(e.Key)) { e.Handled = true; return; }
        var mod = Keyboard.Modifiers;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (mod == ModifierKeys.None && key is Key.Back or Key.Delete || mod == ModifierKeys.Shift && key == Key.Back) e.Handled = DeleteVisible(key == Key.Back);
        else if (_cell && (key is Key.Enter or Key.Tab or Key.Up or Key.Down || mod == ModifierKeys.Control && key is >= Key.D0 and <= Key.D4)) return; // the table moves between cells
        else if (mod is ModifierKeys.None or ModifierKeys.Shift && key == Key.Enter) e.Handled = NewLine();
        else if (mod is ModifierKeys.None or ModifierKeys.Shift && key == Key.Tab) e.Handled = IndentList(mod == ModifierKeys.Shift);
        else if (key == Key.Left && (mod & ModifierKeys.Alt) == 0) e.Handled = LeftOfHeading(mod);
        else if (mod == ModifierKeys.None && key is Key.Up or Key.Down) e.Handled = EnterTable(key == Key.Down);
        else if (mod == ModifierKeys.Control && key == Key.B) { Wrap("**"); e.Handled = true; }
        else if (mod == ModifierKeys.Control && key == Key.I) { Wrap("*"); e.Handled = true; }
        else if (mod == ModifierKeys.Control && key == Key.K) { InsertLink(); e.Handled = true; }
        else if (mod == ModifierKeys.Control && key is >= Key.D0 and <= Key.D4) { SetHeading(key - Key.D0); e.Handled = true; }
        else if (mod == ModifierKeys.Control && key == Key.H) { Wrap("=="); e.Handled = true; }
        else if (mod == ModifierKeys.Control && key == Key.V || mod == ModifierKeys.Shift && key == Key.Insert) e.Handled = InsertPictures(ClipboardData());
        else if (mod == ModifierKeys.Control && key == Key.E) { Code(); e.Handled = true; }
    }

    void BuildMenu()
    {
        var menu = new ContextMenu();
        void Add(string text, string key, Action act, bool needsSelection = false)
        {
            var i = menu.Add(text, key, () => { TextArea.Focus(); act(); });
            if (needsSelection) menu.Opened += (_, _) => i.IsEnabled = SelectionLength > 0;
        }
        Add(L.T("Taglia"), "Ctrl+X", Cut, true);
        Add(L.T("Copia"), "Ctrl+C", Copy, true);
        Add(L.T("Incolla"), "Ctrl+V", () => { if (!InsertPictures(ClipboardData())) Paste(); });
        menu.Items.Add(new Separator());
        Add(L.T("Evidenzia"), "Ctrl+H", () => Wrap("=="), true);
        Add(L.T("Grassetto"), "Ctrl+B", () => Wrap("**"), true);
        Add(L.T("Corsivo"), "Ctrl+I", () => Wrap("*"), true);
        Add(L.T("Barrato"), "", () => Wrap("~~"), true);
        Add(L.T("Codice"), "Ctrl+E", Code, true);
        TextArea.ContextMenu = menu; // not on the editor: table cells keep their own
    }

    // ---------- formatting commands ----------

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
        }
    }

    /// <summary>Something the toolbar shows may have changed.</summary>
    public event Action? StateChanged;

    NoteEditor? FocusedCell => _tables.Select(t => t.View.FocusedCell).FirstOrDefault(c => c != null);
    public bool InTableCell => FocusedCell != null;

    readonly record struct Span(string Mark, int Start, int End, int InnerStart, int InnerEnd);

    /// <summary>Formatted pieces of a line, nested ones included.</summary>
    static List<Span> Spans(string s)
    {
        var list = new List<Span>();
        void Scan(int from, int length)
        {
            foreach (Match m in InlineRx().Matches(s.Substring(from, length)))
            {
                var (mark, g) = m.Groups["c"].Success ? ("`", m.Groups["ct"]) : m.Groups["u"].Success ? ("link", m.Groups["lt"])
                    : m.Groups["w"].Success ? ("link", m.Groups["wt"].Success ? m.Groups["wt"] : m.Groups["w"])
                    : m.Groups["b"].Success ? ("**", m.Groups["bt"]) : m.Groups["s"].Success ? ("~~", m.Groups["st"]) : m.Groups["h"].Success ? ("==", m.Groups["ht"])
                    : m.Groups["i"].Success ? ("*", m.Groups["it"]) : ("", m.Groups[0]);
                if (mark == "") continue;
                int at = from + g.Index;
                list.Add(new Span(mark, from + m.Index, from + m.Index + m.Length, at, at + g.Length));
                if (mark != "`" && !m.Groups["w"].Success) Scan(at, g.Length);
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

    /// <summary>Adds or removes a mark on part of a line. Without a selection it works on the word, or opens an empty pair.</summary>
    static (string Text, int Start, int Length) Toggle(string s, int start, int length, string mark)
    {
        while (length > 0 && char.IsWhiteSpace(s[start])) { start++; length--; }
        while (length > 0 && char.IsWhiteSpace(s[start + length - 1])) length--;
        int end = start + length, n = mark.Length;
        var inside = Spans(s).Where(x => x.Mark == mark && x.Start <= start && end <= x.End).ToList();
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
        string text = s[..start] + mark + s[start..end] + mark + s[end..];
        return caret >= 0 ? (text, caret + n, 0) : (text, start + n, end - start);
    }

    /// <summary>
    /// Backspace and Delete near hidden signs: act on the letters one sees, and drop the signs once nothing is left between them.
    /// Returns false when the normal behaviour is fine.
    /// </summary>
    public bool DeleteVisible(bool back)
    {
        if (_raw) return false;
        int from = SelectionStart, to = from + SelectionLength;
        var line = Document.GetLineByOffset(from);
        if (to > line.EndOffset || IsCode(line.LineNumber) || InTable(line)) return false;
        string s = Document.GetText(line);
        var spans = Spans(s).Where(x => x.Mark != "link").ToList();
        int head = HeadSign(line), a = from - line.Offset, b = to - line.Offset;
        if (a != b && a < head && head < b && b < s.Length) a = head;
        else if (spans.Count == 0 && (a != b || (back ? a > head : head <= a && a < s.Length))) return false;
        var sign = new bool[s.Length];
        foreach (var x in spans)
        {
            Array.Fill(sign, true, x.Start, x.InnerStart - x.Start);
            Array.Fill(sign, true, x.InnerEnd, x.End - x.InnerEnd);
        }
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
                Array.Fill(gone, true, x.Start, x.InnerStart - x.Start);
                Array.Fill(gone, true, x.InnerEnd, x.End - x.InnerEnd);
            }
        TextArea.ClearSelection();
        using (Document.RunUpdate())
            for (int i = s.Length - 1; i >= 0; i--)
                if (gone[i]) Document.Remove(line.Offset + i, 1);
        TextArea.Caret.BringCaretToView();
        return true;
    }

    [GeneratedRegex(@"^\s*(?:#{1,6}\s+|(?:>\s?)+|(?:[-*+]|\d+[.)])\s+(?:\[[ xX]\]\s+)?)?")] private static partial Regex PrefixRx();

    /// <summary>Code: inside the line, or a block when several lines are selected.</summary>
    public void Code()
    {
        DocumentLine first = Document.GetLineByOffset(SelectionStart), last = Document.GetLineByOffset(SelectionStart + SelectionLength);
        if (last != first && last.Offset == SelectionStart + SelectionLength) last = last.PreviousLine; // only its start is selected
        bool already = Enumerable.Range(first.LineNumber, last.LineNumber - first.LineNumber + 1).Any(IsCode);
        if (first == last || _cell || InTableCell || already) { Wrap("`"); return; }
        string text = Document.GetText(first.Offset, last.EndOffset - first.Offset), fence = "```";
        while (text.Contains(fence)) fence += "`";
        int at = first.Offset;
        Document.Replace(at, text.Length, fence + "\n" + text + "\n" + fence);
        Select(at + fence.Length + 1, text.Length);
    }

    public void Wrap(string mark)
    {
        if (FocusedCell is { } cell) { cell.Wrap(mark); return; }
        TrimHeadSign();
        int start = SelectionStart, end = start + SelectionLength;
        DocumentLine first = Document.GetLineByOffset(start), last = Document.GetLineByOffset(end);
        if (first == last)
        {
            if (IsCode(first.LineNumber)) return;
            var r = Toggle(Document.GetText(first), start - first.Offset, end - start, mark);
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
                    if (!all && Has(p)) continue;
                    var l = Document.GetLineByNumber(p.Line);
                    Document.Replace(l.Offset, l.Length, Toggle(Document.GetText(l), p.From, p.To - p.From, mark).Text);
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

    public int HeadingLevel => Document is { } d && d.GetLineByOffset(CaretOffset) is var l && !IsCode(l.LineNumber) && HeadRx().Match(d.GetText(l)) is { Success: true } m ? m.Groups[1].Length : 0;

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

    public void SetHeading(int level) => EditLines(s => (level == 0 ? "" : new string('#', level) + " ") + (level == 0 && !HeadRx().IsMatch(s) ? s : s[PrefixRx().Match(s).Length..]));

    /// <summary>prefix: "- ", "1. ", "- [ ] " or "> ". Lines that already have it lose it.</summary>
    public void ToggleList(string prefix)
    {
        static string Kind(string p) => p.TrimStart() is var t && t.StartsWith('>') ? ">" : t.Contains('[') ? "[" : t.Length > 0 && char.IsDigit(t[0]) ? "1" : t.StartsWith('#') || t == "" ? "" : "-";
        string kind = Kind(prefix);
        int first = Document.GetLineByOffset(SelectionStart).LineNumber, last = Document.GetLineByOffset(SelectionStart + SelectionLength).LineNumber, n = 0;
        var texts = Enumerable.Range(first, last - first + 1).Select(i => Document.GetText(Document.GetLineByNumber(i))).Where(s => s.Trim() != "").ToList();
        bool remove = texts.Count > 0 && texts.All(s => Kind(PrefixRx().Match(s).Value) == kind);
        EditLines(s =>
        {
            string old = PrefixRx().Match(s).Value, indent = old[..(old.Length - old.TrimStart().Length)], rest = s[old.Length..];
            return indent + (remove ? "" : kind == "1" ? ++n + ". " : prefix) + rest;
        });
    }

    public void InsertLink()
    {
        if (FocusedCell is { } cell) { cell.InsertLink(); return; }
        string sel = SelectedText.Trim();
        if (sel.Contains('\n')) return;
        bool url = Uri.TryCreate(sel, UriKind.Absolute, out var u) && u.Scheme is "http" or "https";
        int at = SelectionStart;
        string text = url ? L.T("testo") : sel == "" ? L.T("testo") : sel, address = url ? sel : "https://";
        Document.Replace(at, SelectionLength, $"[{text}]({address})");
        // Leave selected the part still to be written.
        if (url || sel == "") Select(at + 1, text.Length); else Select(at + text.Length + 3, address.Length);
        TextArea.Focus();
    }

    public void ClearFormatting()
    {
        if (FocusedCell is { } cell) { cell.ClearFormatting(); return; }
        int start = SelectionStart, end = start + SelectionLength;
        DocumentLine first = Document.GetLineByOffset(start), last = Document.GetLineByOffset(end);
        bool part = start != end && first == last && end - start < first.Length;
        int a = start - first.Offset, b = end - first.Offset;
        // Remove just the signs: caret and selection stay on the same letters.
        using (Document.RunUpdate())
            for (int i = first.LineNumber; i <= last.LineNumber; i++)
            {
                var l = Document.GetLineByNumber(i);
                if (IsCode(i) || InTable(l)) continue;
                string s = Document.GetText(l);
                var cuts = Spans(s).Where(x => !part || x.Start < b && a < x.End).SelectMany(x => new[] { (At: x.Start, To: x.InnerStart), (At: x.InnerEnd, To: x.End) }).ToList();
                if (!part && !_cell) cuts.Add((0, PrefixRx().Match(s).Length));
                foreach (var (at, to) in cuts.OrderByDescending(c => c.At)) Document.Remove(l.Offset + at, to - at);
            }
        TextArea.Focus();
    }

    /// <summary>Inserts an empty table on its own lines and moves into its first cell.</summary>
    public void InsertTable(int rows, int cols)
    {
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
                // At the start of a heading the new line goes above it; an empty heading becomes plain text.
                if (line.Length == head) Document.Remove(line.Offset, head);
                else Document.Insert(line.Offset, "\n");
                TextArea.Caret.BringCaretToView();
                return true;
            }
            if (Keyboard.Modifiers == ModifierKeys.None && ContinueList()) return true;
            if (split) TextArea.PerformTextInput("\n");
            return split;
        }
    }

    public bool ContinueList()
    {
        if (SelectionLength > 0) return false;
        var line = Document.GetLineByOffset(CaretOffset);
        if (IsCode(line.LineNumber)) return false;
        string s = Document.GetText(line);
        string next;
        int prefix;
        if (ItemRx().Match(s) is { Success: true } m)
        {
            prefix = m.Length;
            string marker = m.Groups[2].Success ? m.Groups[2].Value : (long.TryParse(m.Groups[3].Value, out var n) ? n + 1 : 1) + m.Groups[4].Value;
            next = m.Groups[1].Value + marker + m.Groups[5].Value + (m.Groups[6].Success ? "[ ] " : "");
        }
        else if (QuoteRx().Match(s) is { Success: true } q) { prefix = q.Length; next = q.Value; }
        else return false;
        if (CaretOffset - line.Offset < prefix) return false;
        if (string.IsNullOrWhiteSpace(s[prefix..])) Document.Replace(line.Offset, line.Length, ""); // Enter on an empty item ends the list
        else Document.Insert(CaretOffset, "\n" + next);
        TextArea.Caret.BringCaretToView();
        return true;
    }

    bool IndentList(bool back)
    {
        var first = Document.GetLineByOffset(SelectionStart);
        var last = Document.GetLineByOffset(SelectionStart + SelectionLength);
        if (!ListRx().IsMatch(Document.GetText(first)) || IsCode(first.LineNumber)) return false;
        using (Document.RunUpdate())
            for (int i = first.LineNumber; i <= last.LineNumber; i++)
            {
                var l = Document.GetLineByNumber(i);
                if (!back) Document.Insert(l.Offset, "    ");
                else Document.Remove(l.Offset, Document.GetText(l).TakeWhile(c => c == ' ').Take(4).Count());
            }
        return true;
    }

    // ---------- "/" menu ----------

    sealed record SlashItem(string Label, string Keywords, string Insert, int Caret = -1);

    static SlashItem[] Items =>
    [
        new(L.T("Titolo {0}", 1), L.T("h1 • titolo • grande"), "# "),
        new(L.T("Titolo {0}", 2), L.T("h2 • titolo • sezione"), "## "),
        new(L.T("Titolo {0}", 3), L.T("h3 • titolo • paragrafo"), "### "),
        new(L.T("Elenco puntato"), L.T("lista • punti • ul"), "- "),
        new(L.T("Elenco numerato"), L.T("lista • numeri • ol"), "1. "),
        new(L.T("Cose da fare"), L.T("todo • attività • casella • spunta"), "- [ ] "),
        new(L.T("Tabella"), L.T("table • griglia • righe • colonne"), "{tab}"),
        new(L.T("Immagine"), L.T("foto • figura • screenshot"), "{img}"),
        new(L.T("Link a una nota"), L.T("collegamento • wikilink"), "[["),
        new(L.T("Citazione"), L.T("quote • nota"), "> "),
        new(L.T("Blocco di codice"), L.T("code • snippet"), "```\n\n```\n", 4),
        new(L.T("Linea divisoria"), L.T("separatore • hr"), "---\n"),
        new(L.T("Data di oggi"), L.T("oggi • giorno • date"), "{data}"),
    ];

    readonly Popup _popup = new() { AllowsTransparency = true, StaysOpen = true, Placement = PlacementMode.Bottom };
    readonly StackPanel _menu = new();
    readonly ScrollViewer _menuScroll = new() { MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
    List<SlashItem> _shown = [];
    int _active, _dismissed = -1, _from;

    [GeneratedRegex(@"^\s*/([\p{L}\d ]{0,20})$")] private static partial Regex SlashRx();

    public bool SlashOpen => _popup.IsOpen;

    void InitSlash()
    {
        _menuScroll.Content = _menu;
        var border = new Border { Width = 270, CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1), Padding = new Thickness(5), Child = _menuScroll };
        border.SetResourceReference(Border.BackgroundProperty, "Popup");
        border.SetResourceReference(Border.BorderBrushProperty, "Line");
        _popup.Child = border;
        _popup.PlacementTarget = TextArea.TextView;
    }

    string? SlashQuery()
    {
        var line = Document.GetLineByOffset(CaretOffset);
        if (IsCode(line.LineNumber) || line.Offset == _dismissed) return null;
        if (line.EndOffset != CaretOffset || line.Length > 25) return null;
        var m = SlashRx().Match(Document.GetText(line));
        _from = line.Offset;
        return m.Success ? m.Groups[1].Value.Trim() : null;
    }

    [GeneratedRegex(@"\[\[([^\]\[|]{0,60})$")] private static partial Regex LinkStartRx();

    /// <summary>After "[[": the notes whose title contains what has been typed.</summary>
    List<SlashItem> LinkItems()
    {
        var line = Document.GetLineByOffset(CaretOffset);
        if (IsCode(line.LineNumber) || line.Offset == _dismissed || App.Store == null) return [];
        var m = LinkStartRx().Match(Document.GetText(line.Offset, CaretOffset - line.Offset));
        if (!m.Success) return [];
        _from = line.Offset + m.Index;
        string q = m.Groups[1].Value.Trim();
        // The link is already whole: there is nothing to suggest, and Enter must go to a new line.
        if (MainWindow.FindNote(q) != null && Document.GetText(CaretOffset, line.EndOffset - CaretOffset).StartsWith("]]", StringComparison.Ordinal)) return [];
        var all = App.Store.Book.In(Zone.Active).SelectMany(f => f.Notes.Select(n => (Folder: f.Name, Title: Notebook.OneLine(n.Title)))).Where(n => n.Title != "" && n.Title.IndexOfAny(['[', ']', '|']) < 0).ToList();
        var twice = all.GroupBy(n => n.Title, StringComparer.CurrentCultureIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        return all.Where(n => n.Title.Contains(q, StringComparison.CurrentCultureIgnoreCase)).OrderBy(n => !n.Title.StartsWith(q, StringComparison.CurrentCultureIgnoreCase)).Take(30)
            .Select(n => new SlashItem(n.Title, n.Folder == "" ? L.T("Senza cartella") : n.Folder, twice.Contains(n.Title) && n.Folder.IndexOfAny(['[', ']', '|']) < 0 && n.Folder != "" ? $"[[{n.Folder}/{n.Title}]]" : $"[[{n.Title}]]")).ToList();
    }

    void UpdateSlash()
    {
        if (_loading || Document == null) return;
        if (_dismissed >= 0 && (_dismissed > Document.TextLength || Document.GetLineByOffset(CaretOffset) is var l && (l.Offset != _dismissed || l.Length == 0))) _dismissed = -1;
        string? q = TextArea.IsKeyboardFocused && !_cell ? SlashQuery() : null;
        var shown = q == null ? (TextArea.IsKeyboardFocused ? LinkItems() : []) : Items.Where(i => (i.Label + " " + i.Keywords).Contains(q, StringComparison.CurrentCultureIgnoreCase)).ToList();
        if (shown.Count == 0) { _popup.IsOpen = false; return; }
        if (!shown.SequenceEqual(_shown) || !_popup.IsOpen) _active = 0;
        _shown = shown;
        DrawMenu();
        var view = TextArea.TextView;
        view.EnsureVisualLines();
        var pos = view.GetVisualPosition(TextArea.Caret.Position, VisualYPosition.LineBottom) - view.ScrollOffset;
        _popup.PlacementRectangle = new Rect(pos.X, pos.Y - 24, 1, 26);
        _popup.IsOpen = true;
    }

    void DrawMenu()
    {
        _menu.Children.Clear();
        for (int i = 0; i < _shown.Count; i++)
        {
            var item = _shown[i];
            int index = i;
            var title = new TextBlock { Text = item.Label, FontWeight = FontWeights.SemiBold, FontSize = 13 };
            title.SetResourceReference(TextBlock.ForegroundProperty, "Fg");
            var sub = new TextBlock { Text = item.Keywords, FontSize = 11, Margin = new Thickness(0, 2, 0, 0) };
            sub.SetResourceReference(TextBlock.ForegroundProperty, "Dim");
            var row = new Border { Padding = new Thickness(9, 6, 9, 7), CornerRadius = new CornerRadius(6), Cursor = Cursors.Hand, Background = Brushes.Transparent, Child = new StackPanel { Children = { title, sub } } };
            row.MouseMove += (_, _) => { if (_active != index) { _active = index; Mark(); } };
            row.MouseLeftButtonDown += (_, e) => { e.Handled = true; _active = index; RunSlash(); };
            _menu.Children.Add(row);
        }
        Mark();
    }

    void Mark()
    {
        for (int i = 0; i < _menu.Children.Count; i++)
        {
            var row = (Border)_menu.Children[i];
            if (i == _active) { row.SetResourceReference(Border.BackgroundProperty, "Hover"); row.BringIntoView(); }
            else row.Background = Brushes.Transparent;
        }
    }

    public bool SlashKey(Key key)
    {
        switch (key)
        {
            case Key.Down: _active = (_active + 1) % _shown.Count; Mark(); return true;
            case Key.Up: _active = (_active + _shown.Count - 1) % _shown.Count; Mark(); return true;
            case Key.Enter or Key.Tab: RunSlash(); return true;
            case Key.Escape: _dismissed = Document.GetLineByOffset(CaretOffset).Offset; _popup.IsOpen = false; return true;
            default: return false;
        }
    }

    void RunSlash()
    {
        var item = _shown[_active];
        _popup.IsOpen = false;
        var line = Document.GetLineByOffset(CaretOffset);
        int at = _from, length = CaretOffset - at;
        if (item.Insert == "{tab}") { Document.Remove(at, length); InsertTable(3, 3); return; }
        if (item.Insert == "{img}") { Document.Remove(at, length); ChoosePicture(); return; }
        if (item.Insert.EndsWith("]]", StringComparison.Ordinal) && Document.GetText(CaretOffset, Math.Min(2, line.EndOffset - CaretOffset)) == "]]") length += 2;
        string text = item.Insert.Replace("{data}", DateTime.Now.ToString(L.T("dddd d MMMM yyyy"), L.Culture));
        Document.Replace(at, length, text);
        CaretOffset = at + (item.Caret >= 0 ? item.Caret : text.Length);
        TextArea.Focus();
    }
}
