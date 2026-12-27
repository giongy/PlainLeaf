using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace PlainLeaf;

/// <summary>All the notes in one web page that needs nothing else: style and pictures are inside, there are no scripts.</summary>
public sealed partial class HtmlPage
{
    /// <summary>A notes file. Picture: the address to use for a linked picture, usually its content as "data:"; null when it cannot be read.</summary>
    public readonly record struct Source(string Name, Notebook Book, Func<string, string?> Picture);

    readonly TextWriter _out;
    readonly Notebook _book;
    readonly Func<string, string?> _picture;
    readonly Dictionary<Note, string> _ids = [];
    string _note = ""; // id of the note being written: its headings start with it
    readonly HashSet<string> _headings = [];
    readonly Dictionary<string, Note?> _targets = []; // where the links go: a note is looked for once
    int _depth; // quotes inside quotes

    readonly List<Folder> _folders;
    readonly int _in; // 1 when there are more files: each is a chapter, and every heading goes one level down

    /// <summary>With more rows than this the index starts closed.</summary>
    const int Many = 40;

    /// <summary>One file is the page itself; more than one are its chapters. The index opens and closes by file and by folder; open: all of it is in sight, to print it.</summary>
    public static void Write(TextWriter to, string title, IReadOnlyList<Source> files, bool open = false)
    {
        int notes = 0;
        var pages = new List<(string Name, HtmlPage Page)>();
        foreach (var f in files)
        {
            var page = new HtmlPage(to, f, files.Count > 1 ? 1 : 0, notes);
            notes += page._ids.Count;
            if (files.Count == 1 || page._folders.Count > 0) pages.Add((f.Name, page));
        }
        bool more = files.Count > 1;
        Head(to, title, more ? CssFiles : "");
        to.Write($"<nav>\n<p class=\"title\">{E(title)}</p>\n<p class=\"date\">{E(DateTime.Now.ToString("D", L.Culture))}</p>\n");
        string filesOpen = open || pages.Sum(p => p.Page._folders.Count) <= Many ? " open" : "", foldersOpen = open || notes <= Many ? " open" : "";
        foreach (var (name, page) in pages)
        {
            if (more) to.Write($"<details class=\"file\"{filesOpen}>\n<summary>{E(name)}</summary>\n");
            page.Index(foldersOpen);
            if (more) to.Write("</details>\n");
        }
        to.Write(more ? "</nav>\n<main class=\"files\">\n" : "</nav>\n<main>\n");
        for (int i = 0; i < pages.Count; i++)
        {
            if (more) to.Write($"<h1 id=\"f{i + 1}\">{E(pages[i].Name)}</h1>\n");
            pages[i].Page.Notes();
        }
        to.Write("</main>\n</body>\n</html>\n");
    }

    /// <summary>One note alone, without index. Links to other notes stay as text: those notes are not here. print: the page opens the print window by itself, and closes after it.</summary>
    public static void WriteNote(TextWriter to, Note note, Func<string, string?> picture, bool print = false)
    {
        var only = new Note { Title = note.Title, Body = note.Body };
        var page = new HtmlPage(to, new("", new Notebook { Folders = [new Folder { Notes = [only] }] }, picture), 0, 0);
        Head(to, NameOf(only), CssNote);
        to.Write("<main>\n");
        page.Article(only);
        to.Write("</main>\n" + (print ? "<script>addEventListener(\"load\", () => print()); addEventListener(\"afterprint\", () => close());</script>\n" : "") + "</body>\n</html>\n");
    }

    static void Head(TextWriter to, string title, string css) =>
        to.Write($"<!DOCTYPE html>\n<html lang=\"{L.Code}\">\n<head>\n<meta charset=\"utf-8\">\n<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n<meta name=\"generator\" content=\"PlainLeaf\">\n<title>{E(title)}</title>\n<style>\n{Css}{css}</style>\n</head>\n<body>\n");

    HtmlPage(TextWriter to, Source file, int inside, int before)
    {
        (_out, _book, _picture, _in) = (to, file.Book, file.Picture, inside);
        // The trash stays out; the archive comes last.
        _folders = _book.In(Zone.Active).Concat(_book.In(Zone.Archive)).Where(f => f.Notes.Count > 0).ToList();
        foreach (var n in _folders.SelectMany(f => f.Notes)) _ids[n] = "n" + (before + _ids.Count + 1);
    }

    static string E(string s) => WebUtility.HtmlEncode(s);
    static string NameOf(Note n) => n.Title == "" ? L.T("Senza titolo") : n.Title;

    string NameOf(Folder f)
    {
        bool archived = Notebook.ZoneOf(f.Name) == Zone.Archive;
        string name = archived ? Notebook.Origin(f.Name) : _book.PathOf(f);
        if (name == "") name = L.T("Senza cartella");
        return archived ? L.T("Archivio") + " › " + name : name;
    }

    void Index(string open)
    {
        foreach (var f in _folders)
        {
            _out.Write($"<details class=\"folder\"{open}>\n<summary>{E(NameOf(f))} <small>{f.Notes.Count}</small></summary>\n<ul>\n");
            foreach (var n in f.Notes) _out.Write($"<li><a href=\"#{_ids[n]}\">{E(NameOf(n))}</a></li>\n");
            _out.Write("</ul>\n</details>\n");
        }
    }

    void Notes()
    {
        foreach (var f in _folders)
        {
            _out.Write($"<section>\n<h{1 + _in}>{E(NameOf(f))}</h{1 + _in}>\n");
            foreach (var n in f.Notes) Article(n);
            _out.Write("</section>\n");
        }
    }

    void Article(Note n)
    {
        _out.Write($"<article id=\"{_ids[n]}\">\n<h{2 + _in}>{E(NameOf(n))}{(n.Favorite ? " <span class=\"star\">★</span>" : "")}</h{2 + _in}>\n");
        _note = _ids[n];
        Headings(n.Body);
        Body(n.Body);
        _out.Write("</article>\n");
    }

    // ---------- blocks ----------

    readonly HashSet<string> _written = [];

    /// <summary>The headings of the note, for the links that point to them.</summary>
    void Headings(string body)
    {
        _headings.Clear();
        _written.Clear();
        var lines = Markdown.Lines(body);
        var code = Notebook.CodeLines(lines, true, out _);
        for (int i = 0; i < lines.Length; i++)
            if (!code[i] && lines[i][Markdown.QuoteLength(lines[i])..] is var s && Markdown.HeadRx().Match(s) is { Success: true } h) _headings.Add(Slug(s[h.Length..]));
    }

    /// <summary>The anchor of a heading, without the signs of its formatting.</summary>
    string Slug(string heading) => Notebook.Slug(WebUtility.HtmlDecode(TagsRx().Replace(Inline(heading), "")));
    [GeneratedRegex("<[^>]*>")] private static partial Regex TagsRx();

    void Body(string body)
    {
        var lines = Markdown.Lines(body);
        var blocks = Notebook.CodeBlocks(lines, true, out _);
        var code = Notebook.CodeLines(blocks, lines.Length);
        var paragraph = new List<string>();
        for (int i = 0; i < lines.Length; i++)
        {
            string s = lines[i];
            if (code[i])
            {
                EndParagraph();
                var block = blocks.Find(b => b.First == i);
                Code(block.Language, string.Join("\n", lines[(i + 1)..Math.Max(i + 1, block.Closed ? block.Last : block.Last + 1)]));
                i = block.Last;
            }
            else if (Markdown.TableEnd(lines, i, code) is > 0 and var last)
            {
                EndParagraph();
                Table(lines[i..(last + 1)]);
                i = last;
            }
            else if (s.Trim() == "") EndParagraph();
            else if (Markdown.RuleRx().IsMatch(s)) { EndParagraph(); _out.Write("<hr>\n"); }
            else if (Markdown.HeadRx().Match(s) is { Success: true } h)
            {
                EndParagraph();
                int level = Math.Min(h.Groups[1].Length + 2 + _in, 6);
                string slug = Slug(s[h.Length..]);
                if (h.Length < s.Length) _out.Write($"<h{level}{(slug != "" && _written.Add(slug) ? $" id=\"{_note}-{E(slug)}\"" : "")}>{Inline(s[h.Length..])}</h{level}>\n");
            }
            else if (_depth < 50 && Markdown.QuoteRx().IsMatch(s)) // every level calls this method again: no end of them would run out of stack
            {
                EndParagraph();
                var quote = new List<string>();
                // One level at a time: what is left may be another quote, a list, a heading.
                for (; i < lines.Length && !code[i] && Markdown.QuoteLength(lines[i]) > 0; i++) quote.Add(FirstQuoteRx().Replace(lines[i], ""));
                i--;
                _out.Write("<blockquote>\n");
                _depth++;
                Body(string.Join("\n", quote));
                _depth--;
                _out.Write("</blockquote>\n");
            }
            else if (Markdown.ListRx().IsMatch(s))
            {
                EndParagraph();
                int end = i;
                while (end < lines.Length && !code[end] && !Markdown.RuleRx().IsMatch(lines[end]) && Markdown.ListRx().IsMatch(lines[end])) end++;
                List(lines[i..end]);
                i = end - 1;
            }
            else paragraph.Add(Inline(s.Trim()));
        }
        EndParagraph();

        void EndParagraph()
        {
            if (paragraph.Count > 0) _out.Write("<p>" + string.Join("<br>\n", paragraph) + "</p>\n");
            paragraph.Clear();
        }
    }

    [GeneratedRegex(@"^\s*>\s?")] private static partial Regex FirstQuoteRx();

    void Code(string language, string text)
    {
        var sb = new StringBuilder("<pre><code>");
        int at = 0;
        foreach (var (start, length, colour) in Syntax.Colour(language, text))
        {
            sb.Append(E(text[at..start])).Append($"<span class=\"{colour}\">{E(text.Substring(start, length))}</span>");
            at = start + length;
        }
        _out.Write(sb.Append(E(text[at..])).Append("</code></pre>\n"));
    }

    void List(string[] lines)
    {
        var open = new Stack<(int Indent, string Tag)>();
        foreach (var s in lines)
        {
            var m = Markdown.ListRx().Match(s);
            int indent = m.Groups[1].Value.Sum(c => c == '\t' ? 4 : 1);
            string sign = m.Groups[2].Value, tag = char.IsDigit(sign[0]) ? "ol" : "ul", text = s[m.Length..];
            while (open.Count > 1 && indent < open.Peek().Indent) Close();
            if (open.Count == 0 || indent > open.Peek().Indent + 1) Open();
            else if (open.Peek().Tag != tag) { Close(); Open(); }
            else _out.Write("</li>\n");
            string value = tag == "ol" && int.TryParse(sign[..^1], out int n) ? $" value=\"{n}\"" : "";
            if (Markdown.CheckRx().Match(s) is { Success: true } c)
            {
                bool on = c.Groups[2].Value != " ";
                text = $"<input type=\"checkbox\" disabled{(on ? " checked" : "")}> " + (on ? "<del>" : "") + Inline(s[c.Length..].Trim()) + (on ? "</del>" : "");
                _out.Write($"<li class=\"check\"{value}>{text}");
            }
            else _out.Write($"<li{value}>{Inline(text)}");

            void Open() { open.Push((indent, tag)); _out.Write($"<{tag}>\n"); }
        }
        while (open.Count > 0) Close();
        void Close() => _out.Write($"</li>\n</{open.Pop().Tag}>\n");
    }

    void Table(string[] lines)
    {
        var aligns = Markdown.SplitRow(lines[1]).Select(a => (a.StartsWith(':'), a.EndsWith(':')) switch { (true, true) => " class=\"center\"", (false, true) => " class=\"right\"", _ => "" }).ToList();
        void Row(string line, string tag) => _out.Write("<tr>" + string.Concat(Markdown.SplitRow(line).Select((c, i) =>
            $"<{tag}{(i < aligns.Count ? aligns[i] : "")}>{string.Join("<br>", c.Split("<br>").Select(Inline))}</{tag}>")) + "</tr>\n");
        _out.Write("<table>\n<thead>\n");
        Row(lines[0], "th");
        _out.Write("</thead>\n<tbody>\n");
        foreach (var l in lines.Skip(2)) Row(l, "td");
        _out.Write("</tbody>\n</table>\n");
    }

    // ---------- inside a line ----------

    [GeneratedRegex(@"https?://[^\s<>""]+[^\s<>"".,;:!?)\]'»]")] private static partial Regex AddressRx();

    /// <summary>Addresses written in the text are links, as in the app.</summary>
    static string Text(string s)
    {
        var sb = new StringBuilder();
        int at = 0;
        foreach (Match m in AddressRx().Matches(s))
        {
            sb.Append(E(s[at..m.Index])).Append($"<a href=\"{E(m.Value)}\">{E(m.Value)}</a>");
            at = m.Index + m.Length;
        }
        return sb.Append(E(s[at..])).ToString();
    }

    string Inline(string s)
    {
        var sb = new StringBuilder();
        int at = 0;
        foreach (Match m in Markdown.InlineRx().Matches(s))
        {
            sb.Append(Text(s[at..m.Index]));
            at = m.Index + m.Length;
            if (m.Groups["e"].Success) sb.Append(E(m.Groups["e"].Value));
            else if (m.Groups["al"].Success) sb.Append(Link(Markdown.Address(m), E(m.Groups["al"].Value)));
            else if (m.Groups["c"].Success) sb.Append("<code>" + E(m.Groups["ct"].Value) + "</code>");
            else if (m.Groups["tag"].Success) sb.Append("<span class=\"tag\">" + E(m.Value) + "</span>");
            else if (m.Groups["img"].Success) sb.Append(Picture(m.Value));
            else if (m.Groups["w"].Success) sb.Append(Link(m.Groups["w"].Value.Trim(), E(m.Groups["wt"].Success ? m.Groups["wt"].Value : m.Groups["w"].Value)));
            else if (m.Groups["u"].Success) sb.Append(Link(Markdown.Address(m), Inline(m.Groups["lt"].Value)));
            else
            {
                string tag = m.Groups["b"].Success ? "strong" : m.Groups["s"].Success ? "del" : m.Groups["h"].Success ? "mark" : "em";
                string colour = Markdown.MarkKey(m.Groups["hc"].Value) is var key && key != "Mark" ? $" class=\"{key}\"" : "";
                sb.Append($"<{tag}{colour}>{Inline(Markdown.InnerText(m).Value)}</{tag}>");
            }
        }
        return sb.Append(Text(s[at..])).ToString();
    }

    /// <param name="html">What to click on, already in HTML.</param>
    string Link(string target, string html)
    {
        if (Markdown.Web(target) != null) return $"<a href=\"{E(target)}\">{AnchorRx().Replace(html, "")}</a>";
        if (!_targets.TryGetValue(target, out var note)) _targets[target] = note = _book.Find(target);
        return note is { } n && _ids.TryGetValue(n, out var id) ? $"<a href=\"#{id}\">{html}</a>"
            : target.StartsWith('#') && _headings.Contains(target[1..].ToLowerInvariant()) ? $"<a href=\"#{_note}-{E(target[1..].ToLowerInvariant())}\">{html}</a>" : html;
    }

    [GeneratedRegex(@"</?a\b[^>]*>")] private static partial Regex AnchorRx(); // an address used as the words of a link

    string Picture(string markdown)
    {
        var m = Markdown.ImageRx().Match(markdown);
        string link = m.Success ? m.Groups["img"].Value : "";
        // Pictures of the web stay links: the page must not need the network.
        if (Markdown.Web(link) != null) return Link(link, m.Groups["alt"].Value is { Length: > 0 } alt ? E(alt) : E(link));
        if (link == "" || _picture(link) is not { } source) return "<span class=\"missing\">" + E(L.T("Immagine non trovata: {0}", link[(link.LastIndexOf('/') + 1)..])) + "</span>";
        string width = m.Groups["w"].Success ? " style=\"width:" + Math.Max(int.Parse(m.Groups["w"].Value, CultureInfo.InvariantCulture), 20) + "px\"" : "";
        return $"<img src=\"{E(source)}\" alt=\"{E(m.Groups["alt"].Value)}\"{width}>";
    }

    /// <summary>With more files: the look of every heading goes one level down with it.</summary>
    const string CssFiles = """
        nav .file { margin: 0 0 14px; }
        nav .file > summary { font-size: 18px; color: var(--accent); }
        nav .file > .folder { margin-left: 14px; }
        .files h1 { color: var(--fg); font-size: 34px; margin: 64px 0 0; border: 0; }
        .files h2 { color: var(--accent); font-size: 17px; margin: 28px 0 0; border-bottom: 1px solid var(--line); }
        .files h3 { font-size: 28px; margin: 28px 0 8px; }
        .files h4 { font-size: 23px; margin: 22px 0 6px; }
        .files h5 { font-size: 19px; margin: 18px 0 6px; }
        @media print {
          .files h1 { font-size: 25pt; margin-top: 0; }
          .files h1:not(:first-child) { break-before: page; }
          .files h2 { font-size: 13pt; } .files h3 { font-size: 19pt; } .files h4 { font-size: 15pt; } .files h5 { font-size: 13pt; }
        }

        """;

    const string CssNote = """
        main { margin: 0 auto !important; }
        h2:first-child { margin-top: 0; }

        """;

    const string Css = """
        :root { color-scheme: light dark; --bg: #fefdfc; --side: #f4efea; --fg: #26211c; --dim: #665f58; --accent: #b64e00; --line: #d3cfc8; --code: #f4efea; --mark: #fff08a; --green: #c9efb4; --blue: #bfe3ff; --pink: #ffc9d6; --violet: #e2d0ff; --link: #005fb8; --str: #4f7a28; --kw: #8a4b9e; --num: #b3541e; }
        @media (prefers-color-scheme: dark) { :root { --bg: #23211f; --side: #191715; --fg: #edebe7; --dim: #b1ada8; --accent: #fd8204; --line: #504c48; --code: #2d2b28; --mark: #6b6220; --green: #35602b; --blue: #1f5277; --pink: #7a3148; --violet: #573c82; --link: #60cdff; --str: #a3be8c; --kw: #b48ead; --num: #d08770; } }
        * { box-sizing: border-box; }
        body { margin: 0; background: var(--bg); color: var(--fg); font: 16px/1.55 "Segoe UI Variable Text", "Segoe UI", system-ui, sans-serif; overflow-wrap: anywhere; }
        nav { background: var(--side); padding: 24px; }
        nav .title { font-size: 22px; font-weight: 600; margin: 0; }
        nav .date { color: var(--dim); margin: 0 0 16px; }
        nav summary { font-weight: 600; padding: 3px 0; cursor: pointer; break-after: avoid; }
        nav summary:hover { color: var(--accent); }
        nav summary::marker { color: var(--dim); font-size: 12px; }
        nav small { color: var(--dim); font-weight: 400; margin-left: 4px; }
        nav ul { list-style: none; margin: 0 0 8px; padding: 0 0 0 18px; }
        nav a { color: var(--fg); text-decoration: none; }
        nav a:hover { color: var(--accent); }
        main { padding: 8px 32px 64px; max-width: 980px; }
        h1 { color: var(--accent); font-size: 17px; margin: 40px 0 0; border-bottom: 1px solid var(--line); }
        h2 { font-size: 28px; margin: 28px 0 8px; }
        h3 { font-size: 23px; margin: 22px 0 6px; }
        h4 { font-size: 19px; margin: 18px 0 6px; }
        h5, h6 { font-size: 16px; margin: 16px 0 4px; }
        h1, h2, h3, h4, h5, h6 { font-weight: 600; line-height: 1.25; break-after: avoid; }
        p { margin: 0 0 12px; }
        ul, ol { margin: 0 0 12px; padding-left: 26px; }
        li > ul, li > ol { margin: 0; }
        li.check { list-style: none; margin-left: -22px; }
        li.check ul, li.check ol { margin-left: 22px; }
        li input { accent-color: var(--accent); }
        a { color: var(--link); }
        del, .missing, blockquote { color: var(--dim); }
        blockquote { margin: 0 0 12px; padding: 2px 0 2px 14px; border-left: 3px solid var(--accent); font-style: italic; }
        blockquote > :last-child { margin-bottom: 0; }
        .Dim { color: var(--dim); } .Str { color: var(--str); } .Kw { color: var(--kw); } .Num { color: var(--num); }
        mark { background: var(--mark); color: inherit; border-radius: 3px; padding: 0 2px; }
        .MarkGreen { background: var(--green); } .MarkBlue { background: var(--blue); } .MarkPink { background: var(--pink); } .MarkViolet { background: var(--violet); }
        code { font: 14px "Cascadia Mono", Consolas, monospace; background: var(--code); border-radius: 3px; padding: 1px 4px; }
        pre { background: var(--code); border-radius: 6px; padding: 12px 14px; margin: 0 0 12px; white-space: pre-wrap; }
        pre code { padding: 0; background: none; }
        table { border-collapse: collapse; margin: 0 0 14px; }
        th, td { border: 1px solid var(--line); padding: 5px 10px; text-align: left; vertical-align: top; }
        th { background: var(--code); font-weight: 600; }
        .right { text-align: right; }
        .center { text-align: center; }
        img { max-width: 100%; vertical-align: middle; }
        hr { border: 0; border-top: 1px solid var(--line); margin: 18px 0; }
        .tag, .star { color: var(--accent); font-weight: 600; }
        @media screen and (min-width: 900px) {
          nav { position: fixed; inset: 0 auto 0 0; width: 280px; overflow-y: auto; }
          main { margin-left: 280px; }
        }
        @page { size: A4; margin: 18mm 16mm 20mm; @bottom-center { content: counter(page); font: 9pt "Segoe UI", sans-serif; color: #665f58; } }
        @media print {
          :root { color-scheme: light; --bg: #fff; --side: #fff; --fg: #26211c; --dim: #665f58; --accent: #b64e00; --line: #d3cfc8; --code: #f4efea; --mark: #fff08a; --green: #c9efb4; --blue: #bfe3ff; --pink: #ffc9d6; --violet: #e2d0ff; --link: #005fb8; --str: #4f7a28; --kw: #8a4b9e; --num: #b3541e; }
          * { print-color-adjust: exact; }
          body { font-size: 11pt; }
          nav { padding: 0; break-after: page; }
          nav summary { list-style: none; }
          nav details::details-content { content-visibility: visible; block-size: auto; }
          main { padding: 0; max-width: none; }
          section:first-child h1 { margin-top: 0; }
          h2 { font-size: 19pt; } h3 { font-size: 15pt; } h4 { font-size: 13pt; } h5, h6 { font-size: 11pt; }
          code { font-size: 9.5pt; }
          tr, img { break-inside: avoid; }
          img { max-height: 235mm; }
        }

        """;
}
