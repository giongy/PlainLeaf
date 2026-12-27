using System.Text;
using System.Text.RegularExpressions;

namespace PlainLeaf;

/// <summary>How the app reads the text of a note: shared by the editor, the smart paste and the export.</summary>
public static partial class Markdown
{
    [GeneratedRegex(@"^(#{1,6})(\s+|$)")]
    internal static partial Regex HeadRx();
    [GeneratedRegex(@"^(\s*)([-*+]|\d+[.)])\s")]
    internal static partial Regex ListRx();
    [GeneratedRegex(@"^(\s*(?:[-*+]|\d+[.)])\s)\[([ xX])\](?=\s|$)")]
    internal static partial Regex CheckRx();
    [GeneratedRegex(@"^\s*(>\s?)+")]
    internal static partial Regex QuoteRx();
    [GeneratedRegex(@"^\s*([-*_])(\s*\1){2,}\s*$")]
    internal static partial Regex RuleRx();
    /// <summary>All the signs before the text of a line, those of a quote and of what is inside it.</summary>
    [GeneratedRegex(@"^\s*(?:>\s?)*\s*(?:#{1,6}\s+|(?:[-*+]|\d+[.)])\s+(?:\[[ xX]\]\s+)?)?")]
    internal static partial Regex PrefixRx();
    [GeneratedRegex(@"!\[(?<alt>[^\]|]*)(?:\|(?<w>\d{1,4}))?\]\((?<img>[^)\s]+)(?<title>\s+""[^""]*"")?\s*\)")]
    internal static partial Regex ImageRx();
    // A "\" is a sign only before one of these characters, and never inside a Windows path such as C:\_old\x or \\pc\x.
    // The address of a link may have pairs of brackets and a title after it. "*" can also be inside a word, but 2*3*4 is a sum.
    [GeneratedRegex(@"(?<!(?:\b[A-Za-z]:|%\w+%|(?:^|\s)\.{1,2}|\\\\)(?:\\\S*)?|\\)\\(?<e>[*_`#\[\](){}<>+!~=|-])(?!\S*\\[A-Za-z0-9])|(?<=^\s*\d{1,9})\\(?<e>[.)])|<(?<al>https?://[^\s<>]+|[\w.+-]+@[\w-]+(?:\.[\w-]+)+)>|(?<c>`+)(?<ct>.+?)\k<c>(?!`)|(?<b>\*\*|__)(?=\S)(?<bt>.+?)\k<b>(?!(?<=\*)\*|(?<=_)_)|(?<s>~~)(?=\S)(?<st>(?:\\~|\\(?!~)|[^\\])+?)~~|(?<h>==)(?=[^\s=])(?<hc>🟢|🔵|🔴|🟣|🟡)?(?<ht>(?:\\=|\\(?!=)|[^\\])+?)==|!\[[^\]]*\]\((?<img>[^)\s]+)(?:\s+""[^""]*"")?\s*\)|\[\[(?<w>[^\]\[|]+)(?:\|(?<wt>[^\]\[]+))?\]\]|(?<!(?<!\\)\*)(?<!\d(?=\*\d[^*]*\*\d))(?<i>\*)(?=[^\s*])(?<it>(?:\\\*|[^*])+?)(?<=[^\s\\])\*(?!\*)|(?<![\w_])(?<i>_)(?=[^\s_])(?<it>(?:\\_|[^_])+?)(?<=[^\s\\])_(?!\w)|\[(?<lt>(?:!\[[^\]]*\]\([^)]*\)|\[[^\[\]]*\]|[^\[\]])+)\]\((?=[^)\s])(?<u><[^<>]*>|[^\s()<>]*(?:\([^\s()]*\)[^\s()<>]*)*)(?:\s+(?:""[^""]*""|'[^']*'))?\s*\)|(?<![\w#&/\[(\\])(?<tag>#\p{L}[\w-]*)")]
    internal static partial Regex InlineRx();
    [GeneratedRegex(@"^\s*\|?\s*:?-+:?\s*(\|\s*:?-+:?\s*)*\|?\s*$")]
    private static partial Regex DelimiterRx();

    /// <summary>The text between the marks of a bold, italic, struck or highlighted match of InlineRx.</summary>
    internal static Group InnerText(Match m) => new[] { "bt", "st", "ht", "it" }.Select(n => m.Groups[n]).First(g => g.Success);

    /// <summary>The colours of the highlighter: the dot written after "==", as the app Bear does and the name in the theme. Yellow needs no dot.</summary>
    internal static readonly (string Dot, string Key)[] Markers = [("", "Mark"), ("🟢", "MarkGreen"), ("🔵", "MarkBlue"), ("🔴", "MarkPink"), ("🟣", "MarkViolet")];

    /// <summary>The colour of a highlighted match of InlineRx, by its name in the theme.</summary>
    internal static string MarkKey(string dot) => Array.Find(Markers, m => m.Dot == dot).Key ?? "Mark";

    /// <summary>The address of a link found by InlineRx.</summary>
    internal static string Address(Match m) => m.Groups["al"] is { Success: true } a ? (a.Value.Contains("://") ? "" : "mailto:") + a.Value : m.Groups["u"].Value.Trim('<', '>').Replace(" ", "%20");

    /// <summary>An address the app opens, of a page or of a mailbox; null for anything else, such as a program.</summary>
    internal static Uri? Web(string address) => Uri.TryCreate(address, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" or "mailto" ? u : null;

    /// <summary>The lines of a text, whatever ends them.</summary>
    internal static string[] Lines(string s) => s.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

    /// <summary>Length of the "> > " that starts a quoted line; 0 when there is none.</summary>
    internal static int QuoteLength(string line) => QuoteRx().Match(line).Length;

    /// <summary>Titles underlined with === or ---, which other programs write, become "# Title" and "## Title".</summary>
    public static void Underlined(List<string> lines, IReadOnlyList<bool> skip)
    {
        for (int i = lines.Count - 1; i > 0; i--)
        {
            string line = lines[i].Trim(), title = lines[i - 1];
            if (line.Length < 3 || !(line.All(c => c == '=') || line.All(c => c == '-')) || lines[i].StartsWith("    ", StringComparison.Ordinal) || skip[i] || skip[i - 1]) continue;
            // Only a paragraph of one line: of more, one cannot tell what is title.
            if (title.Trim() == "" || title.StartsWith("    ", StringComparison.Ordinal) || title.Contains('|') || PrefixRx().Match(title) is { } p && p.Value.Trim() != "" || RuleRx().IsMatch(title) || i > 1 && lines[i - 2].Trim() != "" && !skip[i - 2] && !HeadRx().IsMatch(lines[i - 2])) continue;
            lines[i - 1] = (line[0] == '=' ? "# " : "## ") + title.Trim();
            lines.RemoveAt(i);
        }
    }

    /// <summary>A code block with this text, between fences longer than any in it.</summary>
    public static string InFences(string text, string language = "")
    {
        string fence = "```";
        while (text.Contains(fence)) fence += "`";
        return fence + language + "\n" + text + "\n" + fence;
    }

    // ---------- tables ----------

    static bool Barred(string line) => line.TrimStart().StartsWith('|');

    /// <summary>True when these two lines start a table. The bars at the sides may be missing, when there are two columns or more.</summary>
    public static bool IsTable(string header, string delimiter) =>
        delimiter.Contains('|') && header.Contains('|') && DelimiterRx().IsMatch(delimiter) && SplitRow(header) is var cells && cells.Count == SplitRow(delimiter).Count
        && (Barred(header) && Barred(delimiter) || cells.Count > 1 && !ListRx().IsMatch(header) && QuoteLength(header) == 0);

    /// <summary>The last line of the table that starts at this line; -1 when there is no table.</summary>
    public static int TableEnd(IReadOnlyList<string> lines, int first, IReadOnlyList<bool> code)
    {
        if (first + 1 >= lines.Count || code[first] || code[first + 1] || !IsTable(lines[first], lines[first + 1])) return -1;
        bool bars = Barred(lines[first]);
        int last = first + 1;
        while (last + 1 < lines.Count && !code[last + 1] && (bars ? Barred(lines[last + 1]) : lines[last + 1].Contains('|'))) last++;
        return last;
    }

    public static List<string> SplitRow(string line)
    {
        line = line.Trim();
        if (line.StartsWith('|')) line = line[1..];
        var cells = new List<string>();
        var sb = new StringBuilder();
        bool closed = false;
        for (int i = 0; i < line.Length; i++)
        {
            closed = false;
            if (line[i] == '\\' && i + 1 < line.Length && line[i + 1] == '|') { sb.Append('|'); i++; }
            else if (line[i] == '|') { cells.Add(sb.ToString().Trim()); sb.Clear(); closed = true; }
            else sb.Append(line[i]);
        }
        if (!closed) cells.Add(sb.ToString().Trim());
        return cells;
    }

    /// <summary>The Markdown of a table, with its columns lined up. The first row is the header; aligns: "---", ":--", "--:", ":-:".</summary>
    public static string Table(IReadOnlyList<List<string>> rows, IReadOnlyList<string> aligns)
    {
        var cells = rows.Select(r => r.Select(c => c.Trim().ReplaceLineEndings("<br>").Replace("|", "\\|")).ToList()).ToList();
        var width = aligns.Select((_, c) => Math.Max(3, cells.Max(r => r[c].Length))).ToList();
        string Row(IEnumerable<string> r) => "| " + string.Join(" | ", r) + " |";
        var lines = cells.Select(r => Row(r.Select((c, i) => c.PadRight(width[i])))).ToList();
        lines.Insert(1, Row(aligns.Select((a, i) => (a.StartsWith(':') ? ":" : "-") + new string('-', width[i] - 2) + (a.EndsWith(':') ? ":" : "-"))));
        return string.Join("\n", lines);
    }
}
