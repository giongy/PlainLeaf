using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Rendering;
using static PlainLeaf.Markdown;

namespace PlainLeaf;

/// <summary>Pictures, and what is pasted from other programs.</summary>
public sealed partial class NoteEditor
{
    sealed class ImageGenerator(NoteEditor ed) : VisualLineElementGenerator
    {
        (Match M, int Offset, string File)? Find(int from)
        {
            var line = CurrentContext.Document.GetLineByOffset(from);
            if (ed._raw || ed.IsCode(line.LineNumber)) return null;
            foreach (Match m in ImageRx().Matches(CurrentContext.Document.GetText(line)))
                if (line.Offset + m.Index >= from) return (m, line.Offset + m.Index, Images.Resolve(m.Groups["img"].Value) ?? m.Groups["img"].Value);
            return null;
        }
        public override int GetFirstInterestedOffset(int startOffset) => Find(startOffset)?.Offset ?? -1;
        public override VisualLineElement? ConstructElement(int offset)
        {
            if (Find(offset) is not { } f || f.Offset != offset) return null;
            return new InlineObjectElement(f.M.Length, ed.Picture(f.M, f.File, ed.AnchorAt(offset)));
        }
    }

    /// <summary>A picture of the note; one on the web is not downloaded: its name is shown.</summary>
    FrameworkElement Picture(Match m, string file, TextAnchor anchor)
    {
        bool here = System.IO.Path.IsPathRooted(file), web = file.StartsWith("http", StringComparison.OrdinalIgnoreCase);
        var img = new Image { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, MaxHeight = 700, HorizontalAlignment = HorizontalAlignment.Left };
        img.MaxWidth = Math.Min(TableWidth - 8, int.TryParse(m.Groups["w"].Value, out int w) ? Math.Max(w, 20) : double.MaxValue);
        var host = new Border { Child = img, Margin = new Thickness(0, 4, 4, 4), Cursor = Cursors.Hand, Background = Brushes.Transparent, ToolTip = L.T("Doppio clic per aprirla, clic destro per la dimensione") };
        if (!here)
        {
            string name = m.Groups["alt"].Value.Trim() is { Length: > 0 } alt ? alt : file;
            (host.Child, host.ToolTip) = (new TextBlock { Text = "\U0001F5BC " + name, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 420 }.Ink("Dim"), file);
            host.Margin = new Thickness(0, 0, 4, 0);
            TextBlock.SetBaselineOffset(host, FontFamily.Baseline * 13); // on the line of the words
        }
        else if (Images.TryGet(file, out var ready)) Show(ready);
        else _ = LoadPicture();

        async Task LoadPicture() => Show(await Images.Load(file));
        void Show(ImageSource? source)
        {
            if (source != null) { img.Source = source; return; }
            var missing = new TextBlock { Text = L.T("Immagine non trovata: {0}", System.IO.Path.GetFileName(file)), FontSize = 13 }.Ink("Dim");
            host.Child = missing;
        }
        void Replace(string text)
        {
            if (Refuse() || anchor.IsDeleted || anchor.Offset + m.Length > Document.TextLength || Document.GetText(anchor.Offset, m.Length) != m.Value) return;
            Document.Replace(anchor.Offset, m.Length, text);
        }
        host.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            if (e.ClickCount == 2 && (here || web)) { Ui.Launch(file); return; }
            if (!anchor.IsDeleted) GoTo(Math.Min(anchor.Offset + m.Length, Document.TextLength));
        };
        host.MouseRightButtonDown += (_, e) => e.Handled = true;
        var menu = new ContextMenu();
        if (here) foreach (var (name, width) in new[] { (L.T("Piccola"), "|200"), (L.T("Media"), "|400"), (L.T("Grande"), "|700"), (L.T("Dimensione originale"), "") })
            menu.Add(name, "", () => Replace($"![{m.Groups["alt"].Value}{width}]({m.Groups["img"].Value}{m.Groups["title"].Value})"));
        if (here) menu.Items.Add(new Separator());
        if (here || web) menu.Add(L.T("Apri"), "", () => Ui.Launch(file));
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

    /// <summary>What the editor adds when nothing is selected and the whole line is copied.</summary>
    const string WholeLineFormat = "MSDEVLineSelect";

    /// <summary>Other programs get the words as one sees them, without signs: a password must stay a password. The Markdown goes along for this one.</summary>
    void OnCopying(object sender, DataObjectCopyingEventArgs e)
    {
        if (e.OriginalSource != TextArea) return; // copied from a cell, which has done it already
        if (e.IsDragDrop) // the text is moved as it is
        {
            string moved = Fragment(SelectionStart, SelectionStart + SelectionLength);
            e.DataObject.SetData(OwnFormat, moved);
            e.DataObject.SetData(DataFormats.UnicodeText, moved);
            return;
        }
        var line = Document.GetLineByOffset(CaretOffset);
        var (from, to) = SelectionLength > 0 ? (SelectionStart, SelectionStart + SelectionLength) : (line.Offset, line.Offset + line.TotalLength);
        e.DataObject.SetData(OwnFormat, SelectionLength > 0 ? Fragment(from, to) : Document.GetText(from, to - from).ReplaceLineEndings("\n"));
        if (_raw) return;
        string text = Shown(from, to);
        e.DataObject.SetData(DataFormats.UnicodeText, text.ReplaceLineEndings());
        if (e.DataObject is DataObject data) HtmlClipboard.SetHtml(data, System.Net.WebUtility.HtmlEncode(text).Replace("\n", "<br>"));
    }

    /// <summary>A piece of the note without its hidden signs. Bullets and checkboxes stay, code is untouched, the cells of a table are separated by tabs.</summary>
    string Shown(int from, int to)
    {
        var lines = new List<string>();
        for (var l = Document.GetLineByOffset(from); l != null && l.Offset <= to; l = l.NextLine)
        {
            string s = Document.GetText(l);
            int a = Math.Max(from - l.Offset, 0), b = Math.Min(to - l.Offset, s.Length);
            if (a > b) { lines.Add(""); continue; } // only the end of the line is chosen
            if (_fenced.Exists(f => f.First == l.LineNumber || f.Closed && f.Last == l.LineNumber) && a == 0 && b == s.Length && from != to) continue;
            if (_tables.Find(t => t.Start.Offset <= l.Offset && l.Offset <= t.End) is { } table)
            {
                if (Document.GetLineByOffset(table.Start.Offset).LineNumber + 1 != l.LineNumber) lines.Add(string.Join('\t', SplitRow(s).Select(c => VisibleText(c.Replace("<br>", " ")))));
                continue;
            }
            if (!IsCode(l.LineNumber))
            {
                var hidden = Rich.Spans(s).SelectMany(x => x.Signs).Append((At: 0, To: HeadSign(l)));
                var gone = new bool[s.Length];
                foreach (var (at, end) in hidden) gone.AsSpan(at..end).Fill(true);
                lines.Add(string.Concat(Enumerable.Range(a, b - a).Where(i => !gone[i]).Select(i => s[i])));
            }
            else lines.Add(s[a..b]);
        }
        return string.Join("\n", lines);
    }

    /// <summary>Cells copied from a table: the Markdown of a table of their own.</summary>
    public const string TableFormat = "PlainLeaf.Table";

    static IDataObject? ClipboardData()
    {
        try { return Clipboard.GetDataObject(); }
        catch (System.Runtime.InteropServices.COMException) { return null; } // clipboard busy
    }

    const string OwnFormat = "PlainLeaf.Markdown";
    [GeneratedRegex(@"^https?://[^\s()]+$")] private static partial Regex AddressRx();
    /// <summary>A line that needs a place of its own.</summary>
    [GeneratedRegex(@"^\s*(#{1,6}\s|[-*+]\s|\d+[.)]\s|>|\||`{3}|---$)")] private static partial Regex BlockRx();

    /// <summary>The cells of a table have been pasted in this cell.</summary>
    public event Action<List<List<string>>>? GridPasted;

    /// <summary>
    /// Pastes pictures and formatted text of other programs, as Markdown. Returns false when the clipboard
    /// has only plain text to paste as it is.
    /// </summary>
    public bool PasteSmart()
    {
        if (ClipboardData() is not { } data) return false;
        LeaveCode();
        if (InsertPictures(data)) return true;
        if (IsCode(Document.GetLineByOffset(SelectionStart).LineNumber)) return false;
        string? html, text;
        try
        {
            if (data.GetData(TableFormat) is string table)
            {
                if (_cell) GridPasted?.Invoke(Lines(table).Where((_, i) => i != 1).Select(SplitRow).ToList()); // the second is the one of the dashes
                else InsertMarkdown(table);
                return true;
            }
            if (data.GetData(OwnFormat) is string own)
            {
                bool wholeLine = own.EndsWith('\n') && data.GetDataPresent(WholeLineFormat);
                if (wholeLine && _cell) own = own.TrimEnd('\n');
                if (wholeLine && !_cell && SelectionLength == 0) Document.Insert(Document.GetLineByOffset(CaretOffset).Offset, own);
                else if (!_cell && own.Length > 0 && SelectionLength < Document.TextLength && BlockRx().IsMatch(Lines(own)[0])) InsertMarkdown(own); // an item in the middle of a line would leave its bullet there
                else TextArea.Selection.ReplaceSelectionWithText(own);
                TextArea.Caret.BringCaretToView();
                return true;
            }
            html = data.GetData(DataFormats.Html) as string;
            text = data.GetData(DataFormats.UnicodeText) as string;
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.ExternalException or OutOfMemoryException) { return false; }

        TrimHeadSign();
        if (Chosen() is [var piece] && text?.Trim() is { } address && AddressRx().IsMatch(address) && Document.GetLineByNumber(piece.Line) is var line && SelectionStart + SelectionLength <= line.EndOffset
            && !AddressRx().IsMatch(Shown(SelectionStart, SelectionStart + SelectionLength).Trim()))
        {
            SetLink(line, piece.A, piece.B, null, new("link", "[", $"]({address})"));
            return true;
        }
        if (_cell)
        {
            if (GridPasted != null && PlainLeaf.Paste.Grid(html, text) is { } rows) { GridPasted(rows); return true; }
            if (PlainLeaf.Paste.ForCell(html) is not { } lines) return false;
            TextArea.Selection.ReplaceSelectionWithText(lines);
            return true;
        }
        if (PlainLeaf.Paste.Convert(html, text, PastedPicture) is not { } markdown) return false;
        InsertMarkdown(markdown);
        return true;
    }

    static string? PastedPicture(string source)
    {
        try { return App.Store.Available ? Images.FromHtml(source) : null; }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Headings, lists and tables start on their own line; the text around them stays outside.</summary>
    void InsertMarkdown(string text)
    {
        var lines = text.Split('\n');
        // In a quote every line that is pasted belongs to it.
        string here = Document.GetText(Document.GetLineByOffset(SelectionStart)), quote = here[..QuoteLength(here)];
        if (quote != "") lines = lines.Select((l, i) => i == 0 ? l : quote + l).ToArray();
        text = string.Join("\n", lines);
        bool first = BlockRx().IsMatch(lines[0]), last = BlockRx().IsMatch(lines[^1]);
        // Tables, code and dividers want a blank line; items and headings are fine with a new one.
        static string Space(string line) => line.TrimStart() is var l && (l.StartsWith('|') || l.StartsWith("```", StringComparison.Ordinal) || l == "---") ? "\n\n" : "\n";
        using (Document.RunUpdate())
        {
            TrimHeadSign();
            if (SelectionLength > 0) TextArea.Selection.ReplaceSelectionWithText("");
            var line = Document.GetLineByOffset(CaretOffset);
            int at = CaretOffset, length = 0;
            string s = Document.GetText(line), before = s[..(at - line.Offset)], after = s[(at - line.Offset)..], start = "", end = "";
            if (_tables.Find(t => t.Start.Offset == at || t.End == at) is { } table)
            {
                if (table.End == at) start = "\n\n"; else end = "\n\n";
            }
            else
            {
                if (first && before.Trim() != "" && PrefixRx().Match(before).Length < before.Length) start = Space(lines[0]);
                else if (first)
                {
                    // An empty item or heading gives way to what is pasted.
                    (at, length) = (line.Offset + quote.Length, before.Length - quote.Length);
                    if (line.PreviousLine is { } above && Document.GetText(above).Trim() != "" && Space(lines[0]) == "\n\n") start = "\n";
                }
                if (last && after.Trim() != "") end = Space(lines[^1]);
                else if (last && Space(lines[^1]) == "\n\n" && (line.NextLine is not { } below || Document.GetText(below).Trim() != "")) end = "\n";
            }
            Document.Replace(at, length, start + text + end);
            CaretOffset = at + start.Length + text.Length + (lines[^1].StartsWith('|') ? 1 : 0); // after a table, not in its hidden text
        }
        TextArea.Caret.BringCaretToView();
    }

    void ChoosePicture()
    {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = Images.Filter, Multiselect = true };
        if (d.ShowDialog(Window.GetWindow(this)) != true) return;
        LeaveCode();
        InsertPictures(new DataObject(DataFormats.FileDrop, d.FileNames));
        TextArea.Focus();
    }
}
