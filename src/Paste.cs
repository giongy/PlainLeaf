using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace PlainLeaf;

/// <summary>
/// Turns what other programs put on the clipboard into the Markdown of a note: headings, lists, checkboxes, tables, links
/// and inline formatting. Only what is marked in the source is converted; nothing is guessed from how the text looks.
/// </summary>
public static partial class Paste
{
    /// <summary>Every cell is an editor of its own: a bigger table would freeze the window, and stays plain text.</summary>
    public const int MaxCells = 1000;

    /// <summary>The Markdown to insert, or null when the text has no structure and must be pasted as it is.</summary>
    /// <param name="picture">Saves a picture and returns its Markdown, or null to leave it out.</param>
    public static string? Convert(string? html, string? text, Func<string, string?>? picture = null) =>
        (html == null ? null : FromHtml(html, false, picture)) ?? (text == null ? null : FromText(text));

    /// <summary>The same for a table cell: lines and inline formatting only.</summary>
    public static string? ForCell(string? html) => html == null ? null : FromHtml(html, true, null);

    /// <summary>The rows, when what was copied is a table and nothing else.</summary>
    public static List<List<string>>? Grid(string? html, string? text)
    {
        if (Convert(html, text) is not { } md) return null;
        var lines = md.Split('\n');
        if (lines.Length < 2 || !Markdown.IsTable(lines[0], lines[1]) || !lines.All(l => l.StartsWith('|'))) return null;
        return lines.Where((_, i) => i != 1).Select(l => Markdown.SplitRow(l).Select(c => c.Replace("<br>", "\n")).ToList()).ToList();
    }

    // ---------- plain text ----------

    [GeneratedRegex(@"^(\s*)[•◦‣▪▫●○■·\uF0B7\uF0A7][ \t\u00A0]+(?=\S)")] private static partial Regex BulletRx();
    [GeneratedRegex(@"^(\s*)(?:(?:[-*+]|[•◦‣▪▫●○■·])[ \t\u00A0]+)?([☐□◻☑☒🗹])\uFE0F?[ \t\u00A0]*(?=\S)")] private static partial Regex BoxRx();
    [GeneratedRegex(@"^(\s*)(\d{1,3}[.)])\t+(?=\S)")] private static partial Regex NumberRx();

    static bool Ticked(string box) => box is "☑" or "☒" or "🗹";

    /// <summary>"• text" → "- text", "☐ text" → "- [ ] text"; null when the line has none of these signs.</summary>
    static string? Item(string line)
    {
        if (BoxRx().Match(line) is { Success: true } x) return Indent(x) + (Ticked(x.Groups[2].Value) ? "- [x] " : "- [ ] ") + line[x.Length..].TrimEnd();
        if (BulletRx().Match(line) is { Success: true } b) return Indent(b) + "- " + line[b.Length..].TrimEnd();
        if (NumberRx().Match(line) is { Success: true } n) return Indent(n) + n.Groups[2].Value + " " + line[n.Length..].TrimEnd();
        return null;
        static string Indent(Match m) => m.Groups[1].Value.Replace("\t", "    ").Replace('\u00A0', ' ');
    }

    /// <summary>Bullets, checkboxes and columns separated by tabs. Null when there is nothing to change.</summary>
    static string? FromText(string text)
    {
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        var code = Notebook.CodeLines(lines, true, out _);
        var items = lines.Select((l, i) => code[i] ? null : Item(l)).ToArray();
        // An indentation shared by the whole list means nothing.
        int shared = items.OfType<string>().Select(l => l.Length - l.TrimStart().Length).DefaultIfEmpty(0).Min();
        var result = new List<string>();
        bool changed = false;
        for (int i = 0; i < lines.Length; i++)
        {
            if (items[i] is { } item) { result.Add(item[shared..]); changed = true; continue; }
            int tabs = Tabs(i), end = i;
            while (tabs > 0 && end < lines.Length && Tabs(end) == tabs) end++;
            var rows = lines[i..Math.Max(end, i)].Select(l => l.Split('\t').Select(c => c.Trim()).ToList()).ToList();
            // Lines that start with a tab are indented code, unless the first of three columns or more has an empty corner.
            if (rows.Count < 2 || rows[0][0] == "" && tabs < 2 || rows.All(r => r[0] == "") || Sheet(rows) is not { } table)
            {
                end = Math.Max(end, i + 1);
                result.AddRange(lines[i..end]);
                i = end - 1;
                continue;
            }
            if (result.Count > 0 && result[^1].Trim() != "") result.Add("");
            result.Add(table);
            if (end < lines.Length && lines[end].Trim() != "") result.Add("");
            changed = true;
            i = end - 1;
        }
        return changed ? string.Join("\n", result).TrimEnd('\n') : null;

        int Tabs(int i) => code[i] || items[i] != null || lines[i].Trim() == "" ? 0 : lines[i].Count(c => c == '\t');
    }

    /// <summary>Drops empty rows and columns at the end; null when what is left is not a table, or is too big.</summary>
    static string? Sheet(List<List<string>> rows, List<string>? aligns = null)
    {
        while (rows.Count > 0 && rows[^1].All(c => c == "")) rows.RemoveAt(rows.Count - 1);
        int cols = rows.Select(r => r.FindLastIndex(c => c != "") + 1).DefaultIfEmpty(0).Max();
        if (cols < 2 || rows.Count * cols > MaxCells) return null;
        foreach (var r in rows)
        {
            if (r.Count > cols) r.RemoveRange(cols, r.Count - cols);
            while (r.Count < cols) r.Add("");
        }
        return Markdown.Table(rows, aligns?.Take(cols).ToList() ?? Enumerable.Repeat("---", cols).ToList());
    }

    // ---------- HTML ----------

    [GeneratedRegex(@"<\w+[^>]*style=[""'][^""'>]*font-family:[^;>]*(?:Consolas|Courier|mono)[^>]*white-space:\s*pre\s*;", RegexOptions.IgnoreCase)]
    private static partial Regex EditorRx();

    static string? FromHtml(string html, bool cell, Func<string, string?>? picture)
    {
        // The clipboard adds some lines before the page. Code editors copy colours, not structure: their plain text is better.
        int start = html.IndexOf('<');
        if (start < 0) return null;
        int body = Math.Max(html.IndexOf("<!--StartFragment", StringComparison.Ordinal), start);
        if (EditorRx().IsMatch(html[body..Math.Min(html.Length, body + 1000)])) return null;
        var root = Html.Parse(html[start..]);
        var w = new Writer(cell, picture);
        w.Page(root);
        return w.Rich && !w.TooBig && w.Text is { Length: > 0 } text ? text : null;
    }

    sealed class Node(string tag)
    {
        public readonly string Tag = tag;
        public string Text = "";
        public readonly List<Node> Children = [];
        public Dictionary<string, string> Attributes = [];
        public string this[string name] => Attributes.GetValueOrDefault(name, "");
        public string Style => this["style"];
        public IEnumerable<Node> All => Children.SelectMany(c => c.All.Prepend(c));
        public string Plain => Tag == "" ? Text : string.Concat(Children.Select(c => c.Plain));
    }

    /// <summary>A forgiving reader: what programs copy is seldom a well-formed page.</summary>
    static class Html
    {
        const int MaxDepth = 200; // deeper pieces are attached here: walking the tree must not run out of stack
        static readonly HashSet<string> Void = ["area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "source", "track", "wbr"];
        static readonly HashSet<string> Raw = ["script", "style", "title", "textarea", "xml", "noscript"];
        public static readonly HashSet<string> Blocks = ["address", "article", "aside", "blockquote", "body", "center", "dd", "details", "div", "dl", "dt", "fieldset", "figcaption", "figure", "footer", "form",
            "h1", "h2", "h3", "h4", "h5", "h6", "header", "hr", "html", "li", "main", "nav", "ol", "p", "pre", "section", "summary", "table", "tbody", "td", "tfoot", "th", "thead", "tr", "ul"];

        public static Node Parse(string s)
        {
            var root = new Node("root");
            var open = new List<Node> { root };
            int i = 0;
            while (i < s.Length)
            {
                int lt = s.IndexOf('<', i);
                if (lt < 0) lt = s.Length;
                if (lt > i) open[^1].Children.Add(new Node("") { Text = WebUtility.HtmlDecode(s[i..lt]) });
                if (lt == s.Length) break;
                if (string.CompareOrdinal(s, lt, "<!--", 0, 4) == 0) { i = After("-->", lt + 4); continue; }
                char c = lt + 1 < s.Length ? s[lt + 1] : ' ';
                if (c is '!' or '?') { i = After(">", lt); continue; } // also Word's <![if !supportLists]>
                bool close = c == '/';
                int at = lt + (close ? 2 : 1), end = at;
                while (end < s.Length && (char.IsLetterOrDigit(s[end]) || s[end] is ':' or '-')) end++;
                if (end == at) { open[^1].Children.Add(new Node("") { Text = "<" }); i = lt + 1; continue; }
                string tag = s[at..end].ToLowerInvariant();
                var node = new Node(tag);
                i = Attributes(s, end, node);
                if (close) { Close(open, tag); continue; }
                if (Raw.Contains(tag)) { i = s.IndexOf("</" + tag, i, StringComparison.OrdinalIgnoreCase) is >= 0 and var e ? After(">", e) : s.Length; continue; }
                Implied(open, tag);
                open[^1].Children.Add(node);
                if (!Void.Contains(tag) && open.Count < MaxDepth) open.Add(node);
            }
            return root;

            int After(string mark, int from) => s.IndexOf(mark, from, StringComparison.Ordinal) is >= 0 and var p ? p + mark.Length : s.Length;
        }

        static int Attributes(string s, int i, Node node)
        {
            while (i < s.Length && s[i] != '>')
            {
                if (char.IsWhiteSpace(s[i]) || s[i] is '/' or '"' or '\'' or '=') { i++; continue; }
                int at = i;
                while (i < s.Length && !char.IsWhiteSpace(s[i]) && s[i] is not ('=' or '>' or '/')) i++;
                string name = s[at..i].ToLowerInvariant(), value = "";
                while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
                if (i < s.Length && s[i] == '=')
                {
                    i++;
                    while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
                    if (i < s.Length && s[i] is '"' or '\'')
                    {
                        int end = s.IndexOf(s[i], i + 1);
                        if (end < 0) end = s.Length;
                        value = s[(i + 1)..end];
                        i = Math.Min(end + 1, s.Length);
                    }
                    else
                    {
                        at = i;
                        while (i < s.Length && !char.IsWhiteSpace(s[i]) && s[i] != '>') i++;
                        value = s[at..i];
                    }
                }
                node.Attributes.TryAdd(name, WebUtility.HtmlDecode(value));
            }
            return Math.Min(i + 1, s.Length);
        }

        static void Close(List<Node> open, string tag)
        {
            bool inTable = tag is "table" or "tbody" or "thead" or "tfoot" or "tr" or "td" or "th";
            for (int k = open.Count - 1; k > 0; k--)
            {
                if (open[k].Tag == tag) { open.RemoveRange(k, open.Count - k); return; }
                if (open[k].Tag == "table" || !inTable && open[k].Tag is "td" or "th") return; // a stray end tag does not leave its cell
            }
        }

        /// <summary>End tags one may leave out: a new item ends the one before, and so on.</summary>
        static void Implied(List<Node> open, string tag)
        {
            var (ends, limit) = tag switch
            {
                "li" => (new[] { "li" }, new[] { "ul", "ol", "table", "td", "th" }),
                "td" or "th" => (["td", "th"], ["tr", "table"]),
                "tr" => (["tr"], ["table"]),
                "tbody" or "thead" or "tfoot" => (["tbody", "thead", "tfoot"], ["table"]),
                "dt" or "dd" => (["dt", "dd"], ["dl", "table"]),
                _ when Blocks.Contains(tag) => (["p"], ["table", "td", "th", "li", "div", "blockquote"]),
                _ => ([], Array.Empty<string>())
            };
            if (ends.Length == 0) return;
            for (int k = open.Count - 1; k > 0 && !limit.Contains(open[k].Tag); k--)
                if (ends.Contains(open[k].Tag)) { open.RemoveRange(k, open.Count - k); return; }
        }
    }

    readonly record struct Look(bool Bold, bool Italic, bool Struck, bool Marked, bool Code, string Link);
    readonly record struct Run(string Text, Look Look);

    enum Kind { None, Text, List, Other }

    [GeneratedRegex(@"(?<![\w-])font-weight:\s*(\w+)", RegexOptions.IgnoreCase)] private static partial Regex WeightRx();
    [GeneratedRegex(@"(?<![\w-])font-style:\s*(\w+)", RegexOptions.IgnoreCase)] private static partial Regex SlantRx();
    [GeneratedRegex(@"(?<![\w-])(?:mso-highlight|background(?:-color)?):\s*(?:yellow|#ff0\b|#ffff00|rgb\(255,\s*255,\s*0\))", RegexOptions.IgnoreCase)] private static partial Regex MarkRx();
    [GeneratedRegex(@"mso-list:\s*\S+\s+level(\d)", RegexOptions.IgnoreCase)] private static partial Regex WordListRx();
    [GeneratedRegex(@"display:\s*none|mso-hide:\s*all", RegexOptions.IgnoreCase)] private static partial Regex HiddenRx();
    [GeneratedRegex(@"mso-list:\s*Ignore", RegexOptions.IgnoreCase)] private static partial Regex WordSignRx();
    [GeneratedRegex(@"(?<![\w-])text-align:\s*(\w+)", RegexOptions.IgnoreCase)] private static partial Regex AlignRx();
    [GeneratedRegex(@"\blang(?:uage)?-([\w+#]+)")] private static partial Regex LanguageRx();
    [GeneratedRegex(@"[\s\u00A0]+")] private static partial Regex SpaceRx();

    /// <summary>Writes the lines of a page, a cell or a heading.</summary>
    sealed class Writer(bool cell, Func<string, string?>? picture)
    {
        readonly List<string> _lines = [];
        readonly List<Run> _runs = [];
        string _quote = "", _indent = "", _sign = "";
        bool _gap, _tight, _first;
        int _list; // how many lists are open
        Kind _last;
        public bool Rich { get; private set; }
        public bool TooBig { get; private set; }
        public string Text => string.Join("\n", _lines).Trim('\n');

        public void Page(Node root)
        {
            // Empty paragraphs mean that who wrote it spaced the text by hand: the others follow each other closely.
            _tight = root.All.Any(n => n.Tag == "p" && n["class"].StartsWith("Mso", StringComparison.Ordinal) && Blank(n));
            Walk(root, default);
            Flush();
        }

        static bool Blank(Node n) => string.IsNullOrWhiteSpace(n.Plain.Replace('\u00A0', ' ')) && !n.All.Any(x => x.Tag is "img" or "br" or "hr");

        // ---------- lines ----------

        void Add(string line, Kind kind)
        {
            // Items follow each other; between anything else a blank line, or Markdown readers would join them.
            if (_gap && !_first && _lines.Count > 0 && !(kind == Kind.List && _last == Kind.List) && !cell) _lines.Add(_quote.TrimEnd());
            _gap = _first = false;
            _last = kind;
            _lines.Add(_quote + line);
        }

        void Flush()
        {
            if (_runs.Count == 0) return;
            string text = Render(_runs, 0, ' ').Trim();
            _runs.Clear();
            if (text == "") return;
            if (cell || _list == 0 && _sign == "")
            {
                if (!cell && Item(text) is { } item) { Rich = true; Add(item.TrimStart(), Kind.List); _gap = true; return; }
                Add(_sign + text, Kind.Text);
                _sign = "";
                return;
            }
            if (_sign != "" && BoxRx().Match(text) is { Success: true } box) { _sign += Ticked(box.Groups[2].Value) ? "[x] " : "[ ] "; text = text[box.Length..]; }
            Add(_indent + (_sign != "" ? _sign : "  ") + text, Kind.List);
            _sign = "";
        }

        void Break(bool gap = false)
        {
            Flush();
            _gap |= gap;
        }

        // ---------- tree ----------

        void Walk(Node node, Look look)
        {
            foreach (var n in node.Children) Visit(n, look);
        }

        void Visit(Node n, Look look)
        {
            if (n.Tag == "") { Say(n.Text, look); return; }
            string style = n.Style;
            if (style != "" && (HiddenRx().IsMatch(style) || WordSignRx().IsMatch(style))) return;
            look = Restyle(n, look);
            switch (n.Tag)
            {
                case "head" or "svg" or "button" or "select" or "iframe" or "object" or "video" or "audio" or "template": return;
                case "br":
                    if (_runs.Count == 0 || string.IsNullOrWhiteSpace(string.Concat(_runs.Select(r => r.Text)))) { _runs.Clear(); _gap = true; }
                    else Flush();
                    return;
                case "hr": Break(true); if (!cell) { Rich = true; Add("---", Kind.Other); } _gap = true; return;
                case "img": Picture(n, look); return;
                case "h1" or "h2" or "h3" or "h4" or "h5" or "h6" when !cell: Heading(n, n.Tag[1] - '0'); return;
                case "p" when !cell && WordListRx().Match(style) is { Success: true } m: WordItem(n, look, m.Groups[1].Value[0] - '1'); return;
                case "p":
                    Break(!_tight && _list == 0);
                    if (Blank(n)) _gap = true;
                    Walk(n, look);
                    Break(!_tight && _list == 0);
                    return;
                case "ul" or "ol" or "menu": List(n, look); return;
                case "li": Entry(n, look, "- ", 0); return; // an item copied without its list
                case "blockquote" when !cell && _list == 0:
                    Break(true);
                    string outer = _quote;
                    _quote += "> ";
                    int before = _lines.Count;
                    // The blank line before a quote is not part of it.
                    if (before > 0 && outer == "") { _lines.Add(""); before++; }
                    _first = true;
                    Walk(n, look);
                    Flush();
                    _quote = outer;
                    _first = false;
                    Rich |= _lines.Count > before;
                    _gap = true;
                    return;
                case "pre" when !cell: Code(n); return;
                case "table": Table(n, look); return;
            }
            bool block = Html.Blocks.Contains(n.Tag);
            if (block) Break();
            Walk(n, look);
            if (block) Break();
        }

        Look Restyle(Node n, Look look)
        {
            switch (n.Tag)
            {
                case "b" or "strong": look = look with { Bold = true }; break;
                case "i" or "em": look = look with { Italic = true }; break;
                case "s" or "strike" or "del": look = look with { Struck = true }; break;
                case "mark": look = look with { Marked = true }; break;
                case "code" or "tt" or "kbd" or "samp": look = look with { Code = true }; break;
                case "a": look = look with { Link = Address(n["href"]) }; break;
            }
            string style = n.Style;
            if (style == "") return look;
            if (WeightRx().Match(style) is { Success: true } w) look = look with { Bold = w.Groups[1].Value.ToLowerInvariant() is "bold" or "bolder" or "600" or "700" or "800" or "900" };
            if (SlantRx().Match(style) is { Success: true } s) look = look with { Italic = s.Groups[1].Value.ToLowerInvariant() is "italic" or "oblique" };
            if (style.Contains("line-through", StringComparison.OrdinalIgnoreCase)) look = look with { Struck = true };
            if (MarkRx().IsMatch(style)) look = look with { Marked = true };
            return look;
        }

        /// <summary>Only addresses the app opens; signs that would end the link early are coded.</summary>
        static string Address(string href) =>
            Uri.TryCreate(href.Trim(), UriKind.Absolute, out var u) && u.Scheme is "http" or "https" or "mailto" ? href.Trim().Replace(" ", "%20").Replace("(", "%28").Replace(")", "%29") : "";

        void Say(string text, Look look)
        {
            text = SpaceRx().Replace(text.Replace("\u200B", "").Replace("\uFEFF", ""), " ");
            if (_runs.Count == 0 || _runs[^1].Text.EndsWith(' ')) text = text.TrimStart(' ');
            if (text != "") _runs.Add(new Run(text, look));
        }

        void Picture(Node n, Look look)
        {
            string alt = n["alt"].Trim();
            if (alt.Length is > 0 and <= 8 && alt.All(c => c > 0x2000)) Say(alt, look); // an emoji drawn as a picture
            else if (picture?.Invoke(n["src"]) is { } text) { Rich = true; _runs.Add(new Run(text, default)); }
        }

        /// <summary>A piece on its own: the lines of a cell, or the words of a heading.</summary>
        string Inside(Node n, string join, bool bold)
        {
            var w = new Writer(true, picture);
            if (bold) w.Walk(n, default); else w.Walk(Light(n), default);
            w.Flush();
            Rich |= w.Rich;
            return string.Join(join, w._lines);
        }

        /// <summary>The same piece without bold: headings and table headers already are.</summary>
        static Node Light(Node n)
        {
            var copy = new Node(n.Tag is "b" or "strong" ? "span" : n.Tag) { Text = n.Text, Attributes = n.Attributes };
            if (WeightRx().IsMatch(n.Style)) copy.Attributes = new(n.Attributes) { ["style"] = WeightRx().Replace(n.Style, "") };
            copy.Children.AddRange(n.Children.Select(Light));
            return copy;
        }

        void Heading(Node n, int level)
        {
            string text = Inside(n, " ", false);
            if (text == "") return;
            Break(true);
            Rich = true;
            Add(new string('#', level) + " " + text, Kind.Other);
            _gap = true;
        }

        void Code(Node n)
        {
            var sb = new StringBuilder();
            void Collect(Node x)
            {
                if (x.Tag == "") sb.Append(x.Text);
                else if (x.Tag == "br") sb.Append('\n');
                foreach (var c in x.Children) Collect(c);
            }
            Collect(n);
            string language = n.All.Prepend(n).Select(x => LanguageRx().Match(x["class"])).FirstOrDefault(m => m.Success)?.Groups[1].Value.ToLowerInvariant() ?? "";
            string text = sb.ToString().ReplaceLineEndings("\n").Replace('\u00A0', ' ').Trim('\n').TrimEnd();
            if (text == "") return;
            Break(true);
            Rich = true;
            string fence = "```";
            while (text.Contains(fence)) fence += "`";
            string pad = _list > 0 ? _indent + "  " : "";
            foreach (var line in (fence + language + "\n" + text + "\n" + fence).Split('\n')) Add(pad + line, Kind.Other);
            _gap = true;
        }

        // ---------- lists ----------

        void List(Node n, Look look)
        {
            Break(_list == 0);
            int number = int.TryParse(n["start"], out int s) ? s : 1;
            bool nested = _list > 0;
            _list++;
            foreach (var c in n.Children)
                if (c.Tag == "li")
                {
                    if (int.TryParse(c["value"], out int v)) number = v;
                    // Word on the web makes a list of every item and writes the level aside.
                    int level = !nested && int.TryParse(c["data-aria-level"], out int l) ? Math.Clamp(l, 1, 9) - 1 : _list - 1;
                    Entry(c, look, n.Tag == "ol" ? number++ + ". " : "- ", level);
                }
                else Visit(c, look); // a list right inside a list, as Google Docs does
            Flush();
            _list--;
            _gap |= _list == 0;
        }

        void Entry(Node n, Look look, string sign, int level)
        {
            Flush();
            look = Restyle(n, look);
            var box = Own(n).FirstOrDefault(x => x.Tag == "input" && x["type"].Equals("checkbox", StringComparison.OrdinalIgnoreCase));
            if (box != null) sign += box.Attributes.ContainsKey("checked") ? "[x] " : "[ ] ";
            else if (n["role"] == "checkbox") sign += n["aria-checked"] == "true" ? "[x] " : "[ ] ";
            string indent = _indent;
            int list = _list;
            (_indent, _sign) = (new string(' ', 4 * level), cell ? "• " : sign);
            Rich = true;
            _list = Math.Max(list, 1); // also for an item without its list
            Walk(n, look);
            Flush();
            _list = list;
            (_indent, _sign) = (indent, "");
        }

        /// <summary>What is inside an item, without its sublists.</summary>
        static IEnumerable<Node> Own(Node n) => n.Children.Where(c => c.Tag is not ("ul" or "ol")).SelectMany(c => Own(c).Prepend(c));

        readonly int[] _numbers = new int[10];

        /// <summary>Word copies its lists as paragraphs, with the level in the style and the sign in a piece marked "Ignore".</summary>
        void WordItem(Node n, Look look, int level)
        {
            level = Math.Clamp(level, 0, 8);
            string sign = n.All.FirstOrDefault(x => WordSignRx().IsMatch(x.Style))?.Plain.Replace('\u00A0', ' ').Trim() ?? "";
            bool ordered = sign.Length > 1 && sign[^1] is '.' or ')' && char.IsLetterOrDigit(sign[0]);
            Break(true);
            if (_last != Kind.List) Array.Clear(_numbers);
            int number = _numbers[level] = int.TryParse(sign.TrimEnd('.', ')'), out int given) ? given : _numbers[level] + 1;
            Array.Clear(_numbers, level + 1, _numbers.Length - level - 1);
            Entry(n, look, ordered ? number + ". " : "- ", level);
            _gap = true;
        }

        // ---------- tables ----------

        static IEnumerable<Node> Rows(Node table) => table.Children.SelectMany(c => c.Tag == "tr" ? [c] : c.Tag is "tbody" or "thead" or "tfoot" ? Rows(c) : []);

        void Table(Node n, Look look)
        {
            var trs = Rows(n).ToList();
            static IEnumerable<Node> Cells(Node tr) => tr.Children.Where(c => c.Tag is "td" or "th");
            // Mail and old pages use tables to place things on the screen: only their text counts.
            if (cell || n["role"] == "presentation" || n.All.Any(x => x.Tag == "table") || trs.Count == 0 || trs.Max(r => Cells(r).Count()) < 2) { Break(); Walk(n, look); Break(); return; }
            if ((long)trs.Count * trs.Max(r => Cells(r).Count()) > 50 * MaxCells) { TooBig = true; return; }
            var rows = new List<List<string>>();
            var aligns = new List<List<string>>();
            var below = new Dictionary<int, int>(); // column → rows still covered by a cell above
            foreach (var tr in trs)
            {
                List<string> row = [], align = [];
                void Covered() { while (below.GetValueOrDefault(row.Count) > 0) { below[row.Count]--; row.Add(""); align.Add(""); } }
                foreach (var td in Cells(tr))
                {
                    Covered();
                    int rowspan = int.TryParse(td["rowspan"], out int rs) ? rs : 1, colspan = int.TryParse(td["colspan"], out int cs) ? Math.Clamp(cs, 1, 50) : 1;
                    string side = (AlignRx().Match(td.Style) is { Success: true } a ? a.Groups[1].Value : td["align"]).ToLowerInvariant();
                    for (int k = 0; k < colspan; k++)
                    {
                        if (rowspan > 1) below[row.Count] = rowspan - 1;
                        row.Add(k == 0 ? Inside(td, "\n", rows.Count > 0) : "");
                        align.Add(row[^1] == "" ? "" : side is "right" or "end" ? "--:" : side == "center" ? ":-:" : "---");
                    }
                }
                Covered();
                rows.Add(row);
                aligns.Add(align);
            }
            int cols = rows.Max(r => r.Count);
            var sides = Enumerable.Range(0, cols).Select(c => aligns.Skip(1).Where(r => c < r.Count && r[c] != "").Select(r => r[c]).Distinct().ToList() is [var one] ? one : "---").ToList();
            if (rows.Count * cols > MaxCells && rows.Count(r => r.Exists(c => c != "")) * cols > MaxCells) { TooBig = true; return; }
            if (Sheet(rows, sides) is not { } text) { Break(); Walk(n, look); Break(); return; }
            Break(true);
            Rich = true;
            foreach (var line in text.Split('\n')) Add(line, Kind.Other);
            _gap = true;
        }

        // ---------- inline formatting ----------

        static bool Has(Look l, int level) => level switch { 0 => l.Bold, 1 => l.Struck, 2 => l.Marked, 3 => l.Italic, _ => false };
        static readonly string[] Marks = ["**", "~~", "==", "*"];

        /// <summary>
        /// Puts the marks around the runs, from the outer to the inner: they cannot start or end with a space,
        /// and where Markdown would not read them back the text stays without.
        /// </summary>
        string Render(List<Run> runs, int level, char before)
        {
            var sb = new StringBuilder();
            char Previous() => sb.Length > 0 ? sb[^1] : before;
            if (level == Marks.Length)
            {
                for (int i = 0; i < runs.Count;)
                {
                    var look = runs[i].Look;
                    int from = i;
                    while (i < runs.Count && runs[i].Look == look) i++;
                    sb.Append(Piece(string.Concat(runs.Skip(from).Take(i - from).Select(r => r.Text)), look));
                }
                return sb.ToString();
            }
            for (int i = 0; i < runs.Count;)
            {
                bool on = Has(runs[i].Look, level);
                int from = i;
                while (i < runs.Count && Has(runs[i].Look, level) == on) i++;
                var group = runs.GetRange(from, i - from);
                string mark = Marks[level], inner = Render(group, level + 1, on ? ' ' : Previous()), text = inner.Trim();
                if (!on || text == "" || text.Contains(mark) || text.StartsWith(mark[0]) && level != 0) { sb.Append(inner); continue; }
                int lead = inner.Length - inner.TrimStart().Length;
                sb.Append(inner[..lead]);
                // "un*fini*to" would not be read as italic, nor "**a***b*".
                char p = Previous();
                bool readable = p != mark[0] && (level != 3 || !char.IsLetterOrDigit(p) && p != '_');
                if (readable) { sb.Append(mark).Append(text).Append(mark); Rich = true; } else sb.Append(text);
                sb.Append(inner[(lead + text.Length)..]);
            }
            return sb.ToString();
        }

        string Piece(string text, Look look)
        {
            if (look is { Code: false, Link: null or "" } || text.Trim() is not { Length: > 0 } core) return text;
            int lead = text.Length - text.TrimStart().Length;
            string tail = text[(lead + core.Length)..];
            if (!string.IsNullOrEmpty(look.Link))
            {
                if (core == look.Link || core.StartsWith('!')) return text; // an address is a link by itself; a picture stays a picture
                Rich = true;
                return text[..lead] + "[" + core.Replace('[', '(').Replace(']', ')') + "](" + look.Link + ")" + tail;
            }
            if (core.Contains("``")) return text;
            Rich = true;
            string tick = core.Contains('`') ? "``" : "`";
            return text[..lead] + tick + core + tick + tail;
        }
    }
}
