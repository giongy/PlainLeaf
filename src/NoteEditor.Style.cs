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
                if (!ed._cell && !ed._raw && !ed.IsCode(doc.LineNumber) && QuoteLength(view.Document.GetText(doc)) is > 0 and var quote)
                    for (int i = 0, depth = view.Document.GetText(doc.Offset, quote).Count(c => c == '>'); i < depth; i++)
                        dc.DrawRectangle(Theme.Get("Accent"), null, new Rect(i * QuoteStep + 2, line.VisualTop - view.VerticalOffset, 3, line.Height + 1));
                if (ed.IsCode(line.FirstDocumentLine.LineNumber))
                    dc.DrawRectangle(Theme.Get("CodeBg"), null, new Rect(0, line.VisualTop - view.VerticalOffset, view.ActualWidth, line.Height));
            }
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
                Paint(q, s.Length - q, weight: FontWeights.SemiBold, size: size * (level switch { 1 => 1.75, 2 => 1.4, 3 => 1.2, _ => 1.05 }));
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
                    else if (m.Groups["h"].Success) Paint(from + inner.Index, inner.Length, background: "Mark");
                    else Paint(from + inner.Index, inner.Length, italic: true);
                    Marks(inner.Index - m.Index);
                    Inline(s, from + inner.Index, inner.Length);
                }
            }
        }
    }
}
