using System.Text;
using System.Text.RegularExpressions;

namespace PlainLeaf;

/// <summary>A formatted piece of a line: Mark is "**", "*", "~~", "==", "`", "link", or "\" before a protected character.</summary>
readonly record struct Span(string Mark, int Start, int End, int InnerStart, int InnerEnd)
{
    /// <summary>What is hidden: the signs before the words and those after.</summary>
    public (int At, int To)[] Signs => [(Start, InnerStart), (InnerEnd, End)];
}

/// <summary>A format of a letter: Kind as the Mark of a Span, and the signs it is written with. A link keeps its address in them.</summary>
sealed record Format(string Kind, string Open, string Close)
{
    /// <summary>Nothing else can be written inside: code, "[[Note]]".</summary>
    public bool Plain => Kind == "`" || Link && Open != "[";
    public bool Link => Kind == "link";
}

/// <summary>What one sees as a letter, or a picture. At: where it is in the line; Raw: how it is written there, with a "\" when it needs one.</summary>
sealed record Letter(string Shown, string Raw, Format[] Formats, int At = -1)
{
    public bool Blank => Shown.Length == 1 && char.IsWhiteSpace(Shown[0]);
    /// <summary>A space right next to the signs of a format: one inside a code or a "[[Note]]" has theirs in between.</summary>
    public bool Loose => Blank && !Array.Exists(Formats, f => f.Plain);
    public bool Has(string kind) => Array.Exists(Formats, f => f.Kind == kind);
    public Letter Without(string kind) => this with { Formats = [.. Formats.Where(f => f.Kind != kind)] };
    public Letter With(Format f) => this with { Formats = [.. Formats.Where(x => x.Kind != f.Kind), f] };
    public int End => At + Raw.Length;
}

/// <summary>
/// A line as a word processor sees it: letters, each with its formats. Whatever happens to the letters, Write finds the
/// Markdown that says just that, and reads it again to be sure: no sign can be left around.
/// </summary>
static partial class Rich
{
    /// <summary>What stands for a picture among the letters.</summary>
    public const string Picture = "\uFFFC";

    /// <summary>Formatted pieces of a line, nested ones included.</summary>
    public static List<Span> Spans(string s) => Scan(s, null);

    static List<Span> Scan(string s, List<(int At, int Length)>? pictures)
    {
        var list = new List<Span>();
        void Part(int from, int length)
        {
            foreach (Match m in Markdown.InlineRx().Matches(s.Substring(from, length)))
            {
                if (m.Groups["img"].Success) { pictures?.Add((from + m.Index, m.Length)); continue; }
                var (mark, g) = m.Groups["e"].Success ? ("\\", m.Groups["e"]) : m.Groups["al"].Success ? ("link", m.Groups["al"]) : m.Groups["c"].Success ? ("`", m.Groups["ct"]) : m.Groups["u"].Success ? ("link", m.Groups["lt"])
                    : m.Groups["w"].Success ? ("link", m.Groups["wt"].Success ? m.Groups["wt"] : m.Groups["w"])
                    : m.Groups["b"].Success ? ("**", m.Groups["bt"]) : m.Groups["s"].Success ? ("~~", m.Groups["st"]) : m.Groups["h"].Success ? ("==", m.Groups["ht"])
                    : m.Groups["i"].Success ? ("*", m.Groups["it"]) : ("", m.Groups[0]);
                if (mark == "") continue;
                int at = from + g.Index;
                list.Add(new Span(mark, from + m.Index, from + m.Index + m.Length, at, at + g.Length));
                if (mark is not ("`" or "\\") && !m.Groups["w"].Success && !m.Groups["al"].Success) Part(at, g.Length);
            }
        }
        Part(0, s.Length);
        return list;
    }

    /// <summary>The end of a link whose words are its address: "&lt;https://a.it>" is the short way to write it.</summary>
    static string Bare(string words) => "](" + (words.Contains("://") ? "" : "mailto:") + words + ")";

    static Format FormatOf(string s, Span x)
    {
        string open = s[x.Start..x.InnerStart], close = s[x.InnerEnd..x.End];
        string words = s[x.InnerStart..x.InnerEnd];
        if (x.Mark == "link") return open == "[[" ? new("link", "[[" + words + "|", "]]") : open == "<" ? new("link", "[", Bare(words)) : new("link", open, close);
        return x.Mark == "==" ? new("==", open, "==") : new(x.Mark, x.Mark, x.Mark);
    }

    /// <summary>The formats of what is written at a place of the line, which may be the edge of a piece.</summary>
    public static Format[] FormatsAt(string s, int at) => [.. Spans(s).Where(x => x.Mark != "\\" && (x.Mark == "link" ? x.InnerStart < at && at < x.InnerEnd : x.InnerStart <= at && at <= x.InnerEnd)).Select(x => FormatOf(s, x))];

    /// <summary>A link in the words of another, as pasted text can make: only one can be written.</summary>
    public static bool Tangled(string s) => Spans(s).Where(x => x.Mark == "link").ToList() is var links && links.Exists(a => links.Exists(b => b != a && a.Start <= b.Start && b.End <= a.End));

    /// <summary>The letters of a line from there on, after the signs of its kind.</summary>
    public static List<Letter> Read(string s, int from = 0)
    {
        var pictures = new List<(int At, int Length)>();
        var spans = Scan(s, pictures);
        var formats = spans.Select(x => FormatOf(s, x)).ToArray();
        var hidden = new bool[s.Length];
        foreach (var (at, to) in spans.SelectMany(x => x.Signs)) hidden.AsSpan(at..to).Fill(true);
        var letters = new List<Letter>(s.Length);
        for (int i = from; i < s.Length; i++)
        {
            Format[] Here() => [.. Enumerable.Range(0, spans.Count).Where(n => spans[n].Mark != "\\" && spans[n].InnerStart <= i && i < spans[n].InnerEnd).Select(n => formats[n]).Reverse().DistinctBy(f => f.Kind).Reverse()];
            if (pictures.Find(p => p.At == i) is { Length: > 0 } p)
            {
                letters.Add(new(Picture, s.Substring(i, p.Length), Here(), i));
                i += p.Length - 1;
            }
            else if (!hidden[i])
            {
                bool safe = spans.Exists(x => x.Mark == "\\" && x.InnerStart == i);
                letters.Add(new(s[i].ToString(), safe ? s.Substring(i - 1, 2) : s[i].ToString(), Here(), safe ? i - 1 : i));
            }
        }
        return letters;
    }

    /// <summary>Formats next to a space would not count, or stay open in other programs: the spaces at the ends of a formatted piece lose them.</summary>
    public static List<Letter> Trim(IEnumerable<Letter> letters)
    {
        var list = letters.ToList();
        foreach (string kind in (string[])["**", "*", "~~", "=="])
            for (int i = 0; i < list.Count; i++)
            {
                if (Array.Find(list[i].Formats, f => f.Kind == kind) is not { } format) continue;
                int end = i;
                while (end < list.Count && list[end].Formats.Contains(format)) end++;
                for (int a = i; a < end && list[a].Loose; a++) list[a] = list[a].Without(kind);
                for (int b = end - 1; b >= i && list[b].Loose; b--) list[b] = list[b].Without(kind);
                i = end - 1;
            }
        return list;
    }

    /// <summary>The same letters with the same formats, however they are written and nested. Whether a space is bold cannot be seen.</summary>
    public static bool Same(IReadOnlyList<Letter> a, IReadOnlyList<Letter> b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
        {
            Letter x = a[i], y = b[i];
            if (x.Shown != y.Shown || x.Shown == Picture && x.Raw != y.Raw) return false;
            foreach (var (one, other) in ((Letter, Letter)[])[(x, y), (y, x)])
                foreach (var f in one.Formats)
                    if ((f.Link || f.Plain || !x.Blank) && !other.Formats.Contains(f)) return false;
        }
        return true;
    }

    /// <summary>The Markdown of the letters, after the signs that start the line. prefixOf: how long these signs are; what is written must not add any.</summary>
    public static string Write(IEnumerable<Letter> letters, string prefix = "", Func<string, int>? prefixOf = null)
    {
        var list = Trim(letters);
        if (list.Count == 0) return prefix;
        bool Good(string s) => (prefixOf == null || prefixOf(prefix + s) == prefix.Length) && !Tangled(s) && Same(Read(prefix + s, prefix.Length), list);
        string? Try()
        {
            foreach (bool safe in (bool[])[false, true])
                foreach (string first in (string[])["", "**", "*", "==", "~~"])
                    foreach (string bold in (string[])["**", "__"])
                        foreach (string italic in (string[])["*", "_", "?"])
                        {
                            string s = Compose(list, first, bold, italic, safe);
                            if (Good(s)) return prefix + s;
                            if (prefixOf != null && Guarded(s) is { } g && Good(g)) return prefix + g;
                        }
            return null;
        }
        if (Try() is { } done) return done;
        // Two or three formats that change in the middle of a word may have no Markdown at all: the words come first.
        list = Trim(Loosen(list));
        if (Try() is { } loose) return loose;
        list = [.. list.Select(l => l.Without("*"))];
        if (Try() is { } upright) return upright;
        list = [.. list.Select(l => l with { Formats = [.. l.Formats.Where(f => f.Link)] })];
        if (Try() is { } links) return links;
        list = [.. list.Select(l => l with { Formats = [] })];
        return Try() ?? prefix + string.Concat(list.Select(l => l.Raw));
    }

    /// <summary>A "\" before what would make a list, a title or a divider of the line.</summary>
    static string? Guarded(string s) => StartRx().Match(s) is { Success: true } m ? s[..m.Groups[2].Index] + "\\" + s[m.Groups[2].Index..] : null;
    [GeneratedRegex(@"^\s*(\d{1,9}(?=[.)])|)([-*+#>_.)`~])")] private static partial Regex StartRx();

    [GeneratedRegex(@"^(https?://[^\s<>]+|[\w.+-]+@[\w-]+(\.[\w-]+)+)$")] private static partial Regex ShortRx();

    /// <summary>Italic only where a whole word is.</summary>
    static List<Letter> Loosen(List<Letter> list)
    {
        var result = list.ToList();
        for (int a = 0; a < list.Count; a++)
        {
            int b = a;
            while (b < list.Count && !list[b].Blank) b++;
            if (list[a..b].Exists(l => !l.Has("*"))) for (int i = a; i < b; i++) result[i] = list[i].Without("*");
            a = b;
        }
        return result;
    }

    /// <summary>One way to write the letters. First: the format to put outside the others; with none, the one that goes on for longer. Safe: with a "\" before every sign that is a letter.</summary>
    static string Compose(List<Letter> list, string first, string bold, string italic, bool safe)
    {
        var sb = new StringBuilder();
        void Text(Letter l, bool plain)
        {
            if (l.Shown == Picture) sb.Append(l.Raw);
            else if (plain) sb.Append(l.Shown);
            else if (safe && l.Raw.Length == 1 && "*_`=~[]<".Contains(l.Raw)) sb.Append('\\').Append(l.Raw);
            else sb.Append(l.Raw);
        }
        int Run(int i, int to, Format f)
        {
            while (i < to && list[i].Formats.Contains(f)) i++;
            return i;
        }
        void Put(int from, int to, List<Format> open)
        {
            for (int i = from; i < to;)
            {
                // A sign next to a space would not count: a space never starts a format.
                var left = list[i].Formats.Where(f => !open.Contains(f) && (f.Link || f.Plain || !list[i].Loose)).ToList();
                if (left.Count == 0) { Text(list[i++], false); continue; }
                var f = left.Where(x => !x.Plain).OrderBy(x => first != "" && x.Kind == first ? 0 : 1).ThenByDescending(x => Run(i, to, x)).FirstOrDefault() ?? left[0];
                int end;
                if (f.Plain) // the same formats all along: inside there cannot be any
                {
                    end = i + 1;
                    while (end < to && list[end].Formats.Length == list[i].Formats.Length && list[i].Formats.All(list[end].Formats.Contains)) end++;
                }
                else
                {
                    end = Run(i, to, f);
                    // A link is never cut in two: a format that ends inside one stops before it, and goes on within.
                    if (!f.Link && end < to && list[end - 1].Formats.FirstOrDefault(x => x is { Link: true, Plain: false } && !open.Contains(x) && list[end].Formats.Contains(x)) is { } link)
                    {
                        while (end > i && list[end - 1].Formats.Contains(link)) end--;
                        if (end == i) (f, end) = (link, Run(i, to, link));
                    }
                    if (!f.Link) while (list[end - 1].Loose) end--;
                }
                var piece = list[i..end];
                string words = string.Concat(piece.Select(l => l.Shown)), start = f.Open, stop = f.Close;
                if (f.Kind == "**") start = stop = bold;
                else if (f.Kind == "*") start = stop = italic != "?" ? italic : sb.Length > 0 && sb[^1] == '*' || piece.Exists(l => l.Has("**")) && !open.Exists(o => o.Kind == "**") ? "_" : "*";
                else if (f.Kind == "`") while (words.Contains(start)) start = stop += "`";
                else if (f.Open == "[[" + words + "|") start = "[[";
                else if (f.Link && f.Close == Bare(words) && ShortRx().IsMatch(words)) (start, stop) = ("<", ">");
                sb.Append(start);
                if (f.Plain) piece.ForEach(l => Text(l, true));
                else { open.Add(f); Put(i, end, open); open.Remove(f); }
                sb.Append(stop);
                i = end;
            }
        }
        Put(0, list.Count, []);
        return sb.ToString();
    }
}
