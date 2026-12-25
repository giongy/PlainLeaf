using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;
using static PlainLeaf.Markdown;

namespace PlainLeaf;

/// <summary>The look of the text.</summary>
public sealed partial class NoteEditor
{
    /// <summary>Where the lines of a ruled sheet go, from the top of the editor: below each row of text, then on to the given height. None under tables and code.</summary>
    public IEnumerable<double> RuledLines(double height)
    {
        var view = TextArea.TextView;
        if (!view.VisualLinesValid) yield break;
        double under = FontSize * .33, next = 0;
        foreach (var line in view.VisualLines)
        {
            int number = line.FirstDocumentLine.LineNumber;
            next = line.VisualTop + line.Height - view.VerticalOffset;
            if (IsCode(number) || _tables.Exists(t => t.Start.Offset == line.FirstDocumentLine.Offset)) continue;
            foreach (var row in line.TextLines) yield return line.GetTextLineVisualYPosition(row, VisualYPosition.Baseline) - view.VerticalOffset + under;
        }
        for (double y = next + view.DefaultBaseline + under; y < height; y += view.DefaultLineHeight) yield return y;
    }

    // The background of some words is drawn by Backdrop, no taller than the letters. Until then an invisible brush tells which one it is.
    static readonly Dictionary<Brush, string> Bands = Markers.Select(m => m.Key).Concat(["Hit", "CodeBg"]).ToDictionary(_ => (Brush)new SolidColorBrush(Colors.Transparent));
    static Brush Band(string key) => Bands.First(b => b.Value == key).Key;

    /// <summary>What is behind the text: code blocks, dividers, the bars of the quotes, highlighted words.</summary>
    sealed class Backdrop(NoteEditor ed) : IBackgroundRenderer
    {
        public KnownLayer Layer => KnownLayer.Background;
        public void Draw(TextView view, DrawingContext dc)
        {
            view.EnsureVisualLines();
            DrawCode(view, dc);
            foreach (var line in view.VisualLines)
            {
                var doc = line.FirstDocumentLine;
                if (!ed._cell && !ed._raw && doc.LineNumber != ed.ActiveLine && doc.Length is > 2 and < 80 && !ed.IsCode(doc.LineNumber) && RuleRx().IsMatch(view.Document.GetText(doc)))
                {
                    double y = Math.Round(line.VisualTop - view.VerticalOffset + line.Height / 2);
                    dc.DrawRectangle(Theme.Get("Line"), null, new Rect(0, y, view.ActualWidth, 1.5));
                }
                if (!ed._cell && !ed._raw && !ed.IsCode(doc.LineNumber) && QuoteLength(view.Document.GetText(doc)) is > 0 and var quote)
                    for (int i = 0, depth = view.Document.GetText(doc.Offset, quote).Count(c => c == '>'); i < depth; i++)
                        dc.DrawRectangle(Theme.Get("Accent"), null, new Rect(i * QuoteStep + 2, line.VisualTop - view.VerticalOffset, 3, line.Height + 1));
                DrawBands(view, line, dc);
            }
        }

        /// <summary>One box for each code block. Where the block goes on out of sight, so does the box.</summary>
        void DrawCode(TextView view, DrawingContext dc)
        {
            foreach (var block in ed._fenced)
            {
                var seen = view.VisualLines.Where(l => block.First <= l.FirstDocumentLine.LineNumber && l.FirstDocumentLine.LineNumber <= block.Last).ToList();
                if (seen.Count == 0) continue;
                double top = seen[0].VisualTop - view.VerticalOffset, bottom = seen[^1].VisualTop + seen[^1].Height - view.VerticalOffset;
                if (seen[0].FirstDocumentLine.LineNumber > block.First) top -= Ui.Corner.TopLeft;
                if (seen[^1].LastDocumentLine.LineNumber < block.Last) bottom += Ui.Corner.TopLeft;
                dc.DrawRoundedRectangle(Theme.Get("CodeBg"), null, new Rect(0, top, view.ActualWidth, bottom - top), Ui.Corner.TopLeft, Ui.Corner.TopLeft);
            }
        }

        void DrawBands(TextView view, VisualLine line, DrawingContext dc)
        {
            var parts = line.Elements;
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i].BackgroundBrush is not { } brush || !Bands.TryGetValue(brush, out var key)) continue;
                int from = parts[i].VisualColumn;
                double size = parts[i].TextRunProperties.FontRenderingEmSize;
                while (i + 1 < parts.Count && ReferenceEquals(parts[i + 1].BackgroundBrush, brush)) i++;
                foreach (var r in BackgroundGeometryBuilder.GetRectsFromVisualSegment(view, line, from, parts[i].VisualColumn + parts[i].VisualLength))
                {
                    double top = r.Top + view.VerticalOffset;
                    var row = line.GetTextLineByVisualYPosition(top + 1);
                    double baseline = line.GetTextLineVisualYPosition(row, VisualYPosition.Baseline) - view.VerticalOffset;
                    double width = Math.Min(r.Right, row.Width) - r.Left; // where the text goes on below, the segment would reach the edge
                    if (width < 1) continue;
                    var band = new Rect(r.Left - 1.5, baseline - size * .98, width + 3, size * 1.3);
                    if (Theme.Paper && key.StartsWith("Mark", StringComparison.Ordinal)) dc.DrawGeometry(Theme.Get(key), null, Stroke(band));
                    else dc.DrawRoundedRectangle(Theme.Get(key), null, band, 4, 4);
                }
            }
        }

        /// <summary>The stroke of a marker pen: slanted ends and edges not quite straight, always the same for the same words.</summary>
        static StreamGeometry Stroke(Rect r)
        {
            double wave = Math.Min(1.6, r.Width / 40 + .5), slant = Math.Min(3, r.Width / 6);
            Point At(double x, double y) => new(r.Left + r.Width * x, y);
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(r.Left + slant - 1, r.Top + wave), true, true);
                c.BezierTo(At(.3, r.Top - wave), At(.6, r.Top + wave * 1.5), new Point(r.Right + 1.5, r.Top), true, true);
                c.LineTo(new Point(r.Right + 1.5 - slant, r.Bottom - wave), true, true);
                c.BezierTo(At(.7, r.Bottom + wave), At(.35, r.Bottom - wave * 1.5), new Point(r.Left - 2, r.Bottom), true, true);
            }
            g.Freeze();
            return g;
        }
    }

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
                if (background != null) el.BackgroundBrush = Band(background);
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
                if (ed._fenced.Find(b => b.First <= line.LineNumber && line.LineNumber <= b.Last) is not { } block) return;
                int n = line.LineNumber - block.First - 1;
                if (n < 0 || n >= block.Colours.Length) Paint(0, s.Length, "Dim"); // the fences
                else foreach (var (start, length, colour) in block.Colours[n])
                    if (start + length <= s.Length) Paint(start, length, colour);
                return;
            }
            if (!ed._cell && RuleRx().IsMatch(s)) { Paint(0, s.Length, "Dim", deco: TextDecorations.Strikethrough); return; }

            int q = ed._cell ? 0 : QuoteLength(s);
            string rest = s[q..];
            if (q > 0)
            {
                Paint(0, s.Length, "Dim", italic: true);
                Paint(0, q, "Accent");
            }
            if (ed._cell) { }
            else if (HeadRx().Match(rest) is { Success: true } h)
            {
                int level = h.Groups[1].Length;
                Paint(q, s.Length - q, weight: FontWeights.SemiBold, font: Theme.Titles, size: size * (level switch { 1 => 1.75, 2 => 1.4, 3 => 1.2, _ => 1.05 }));
                Paint(q, h.Length, "Dim", FontWeights.Normal);
            }
            else if (ListRx().Match(rest) is { Success: true } l)
            {
                Paint(q + l.Groups[2].Index, l.Groups[2].Length, "Accent", FontWeights.Bold);
                if (CheckRx().Match(rest) is { Success: true } c && c.Groups[2].Value != " ")
                    Paint(q + c.Length, rest.Length - c.Length, "Dim", deco: TextDecorations.Strikethrough);
            }
            Inline(s, 0, s.Length);

            var compare = CultureInfo.CurrentCulture.CompareInfo;
            foreach (var word in ed._highlight)
                // What is found may be shorter or longer than the word: "ss" and "ß" are the same.
                for (int i = 0; i < s.Length && compare.IndexOf(s.AsSpan(i), word, CompareOptions.IgnoreCase, out int length) is >= 0 and var at; i += at + Math.Max(length, 1))
                    Paint(i + at, length, background: "Hit");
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
                else if (m.Groups["e"].Success) Paint(at, 1, "Dim");
                else if (m.Groups["al"].Success)
                {
                    Marks(1);
                    Paint(at + 1, m.Length - 2, "Link", deco: TextDecorations.Underline);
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
                    if (!m.Groups["lt"].Value.StartsWith("![", StringComparison.Ordinal)) Paint(from + m.Groups["lt"].Index, m.Groups["lt"].Length, "Link", deco: TextDecorations.Underline);
                    Inline(s, from + m.Groups["lt"].Index, m.Groups["lt"].Length);
                }
                else
                {
                    var inner = InnerText(m);
                    if (m.Groups["b"].Success) Paint(from + inner.Index, inner.Length, weight: FontWeights.Bold);
                    else if (m.Groups["s"].Success) Paint(from + inner.Index, inner.Length, "Dim", deco: TextDecorations.Strikethrough);
                    else if (m.Groups["h"].Success) Paint(from + inner.Index, inner.Length, background: MarkKey(m.Groups["hc"].Value));
                    else Paint(from + inner.Index, inner.Length, italic: true);
                    Paint(at, inner.Index - m.Index, "Dim");
                    Paint(from + inner.Index + inner.Length, m.Index + m.Length - inner.Index - inner.Length, "Dim");
                    if (m.Groups["hc"].Success) Paint(from + m.Groups["hc"].Index, m.Groups["hc"].Length, background: MarkKey(m.Groups["hc"].Value)); // seen in the Markdown view
                    Inline(s, from + inner.Index, inner.Length);
                }
            }
        }
    }
}
