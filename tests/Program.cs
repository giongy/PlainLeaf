// Run with: dotnet run --project tests
using System.Text.RegularExpressions;
using PlainLeaf;

int failed = 0, passed = 0;
void Eq(object? expected, object? actual, string name)
{
    if (Equals(expected, actual)) { passed++; return; }
    failed++;
    Console.WriteLine($"FAIL {name}\n--- expected\n{expected}\n--- actual\n{actual}\n");
}
string Merge(string b, string m, string t, out int c)
{
    var mine = Notebook.Parse(m);
    c = mine.Merge(Notebook.Parse(b), Notebook.Parse(t), "conflitto");
    return mine.Serialize();
}

// ---- format
const string sample = "# Scuola\n\n## Gabriele\n\n#mate testo\n\n### Titolo\n\n## Alessandro\n\nciao\n\n# Casa\n\n## Spesa\n\n- [ ] latte\n";
var nb = Notebook.Parse(sample);
Eq("Scuola:Gabriele,Alessandro|Casa:Spesa", string.Join("|", nb.Folders.Select(f => f.Name + ":" + string.Join(",", f.Notes.Select(n => n.Title)))), "structure");
Eq("#mate testo\n\n# Titolo", nb.Folders[0].Notes[0].Body, "headings shifted in app");
Eq("mate", string.Join(",", Notebook.Tags(nb.Folders[0].Notes[0].Body)), "tags");
string[] stable =
[
    sample, "", "# Vuota\n", "testo iniziale\n\n# A\n\nsenza nota\n\n## B\n", "## solo nota\n\nx\n", "# A\n\n##\n\n## B\n\nx\n",
    "# A\n\n## B\n\n```bash\n# commento\n## altro\n```\n\n## C\n\ny\n", "---\ntitle: x\n---\n\n# A\n", "# A\n\n#\n\n## z\n", "# C#\n\n## F#\n\nx\n",
    "# A\n\n## B\n\n```\nmai chiuso\n\n## C\n\ny\n"
];
foreach (var s in stable.Take(10)) Eq(s, Notebook.Parse(s).Serialize(), "round trip: " + s.ReplaceLineEndings("\\n"));
Eq(2, Notebook.Parse(stable[10]).Folders[0].Notes.Count, "unclosed fence in file does not swallow notes");
nb = Notebook.Parse("# A\n\n## B\n\n## C\n\ny\n");
nb.Folders[0].Notes[0].Body = "# mio\n```\n# codice";
Eq("# A\n\n## B\n\n### mio\n```\n# codice\n```\n\n## C\n\ny\n", nb.Serialize(), "open fence closed on save");
Eq("# mio\n```\n# codice\n```", Notebook.Parse(nb.Serialize()).Folders[0].Notes[0].Body, "user headings come back");
Eq(2, Notebook.Parse(sample.Replace("\n", "\r\n")).Folders.Count, "CRLF");

nb = Notebook.Parse("# &#x20;Appunti\n\n## &#x20;Nota&#x20;uno\n\na&#x20;b\n");
Eq("# Appunti\n\n## Nota uno\n\na&#x20;b\n", nb.Serialize(), "coded spaces in titles are cleaned, the text is untouched");

// ---- standard Markdown in the file, shorthands in the app
void Both(string app, string disk, string name)
{
    Eq(disk, Notebook.ToFile(app), name + ": in the file");
    var back = Notebook.Parse("# A\n\n## B\n\n" + disk + "\n");
    Eq(1, back.Folders[0].Notes.Count, name + ": one note");
    Eq(app, back.Folders[0].Notes[0].Body, name + ": back in the app");
}
Both("vedi [[Lista spesa]] e [[Casa/Bollette]]", "vedi [Lista spesa](#lista-spesa) e [Casa/Bollette](#bollette)", "note link");
Both("[qui](#lista-spesa) ![](immagini/a.png) [web](https://a.it)", "[qui](#lista-spesa) ![](immagini/a.png) [web](https://a.it)", "other links");
Eq("[qui](#perché-no)", Notebook.ToFile("[[Perché no?|qui]]"), "labelled link");
Both("==🟢a== e ==🔴b **c**==", "<mark>🟢a</mark> e <mark>🔴b **c**</mark>", "highlight colours");
Both("==a **b** [[C]]== x == y", "<mark>a **b** [C](#c)</mark> x == y", "highlight");
Both("`[[x]] ==y==` e `` ==z== ``", "`[[x]] ==y==` e `` ==z== ``", "inline code untouched");
Both("```\n[[x]]\n==y==  \nz\n```", "```\n[[x]]\n==y==  \nz\n```", "code block untouched");
Both("uno\ndue\n\ntre\n- a\n- b\nsotto\n> q\n> r\n# T\nx", "uno  \ndue\n\ntre\n- a\n- b  \nsotto\n> q  \n> r\n### T\nx", "line breaks");
Eq("testo\n***\naltro", Notebook.ToFile("testo\n---\naltro"), "rule under text is not a heading");
Eq(Notebook.ToFile("a\nb"), Notebook.ToFile("a  \nb   "), "trailing spaces do not count as changes");

// ---- subfolders
{
    var b = Notebook.Parse("# Casa\n\n## Spesa\n\n# Casa/Bollette\n\n## Luce\n\n# Lavoro\n\n# Entrate/Uscite\n\n## x\n");
    string Shape() => string.Join("|", b.Folders.Select(f => (b.Parent(f) == null ? "" : ">") + b.ShortName(f)));
    Folder F(string name) => b.Folders.First(f => f.Name == name);
    Eq("Casa|>Bollette|Lavoro|Entrate/Uscite", Shape(), "a folder is inside another only when that one exists");
    b.RenameFolder(F("Casa"), "Home"); Eq("Home,Home/Bollette,Lavoro,Entrate/Uscite", string.Join(",", b.Folders.Select(f => f.Name)), "renaming takes the subfolders along");
    b.RenameFolder(F("Home/Bollette"), "Conti"); Eq("Home|>Conti|Lavoro|Entrate/Uscite", Shape(), "renaming a subfolder");
    Eq(false, b.MoveFolder(F("Home"), F("Lavoro")), "a folder with subfolders cannot go inside another"); Eq(false, b.MoveFolder(F("Lavoro"), F("Home/Conti")), "no third level");
    b.MoveFolder(F("Home"), null, F("Entrate/Uscite")); Eq("Lavoro|Home|>Conti|Entrate/Uscite", Shape(), "moved with its subfolders");
    b.MoveFolder(F("Lavoro"), F("Home")); Eq("Home|>Conti|>Lavoro|Entrate/Uscite", Shape(), "moved inside");
    b.MoveFolder(F("Home/Lavoro"), F("Home"), F("Home/Conti")); Eq("Home|>Lavoro|>Conti|Entrate/Uscite", Shape(), "moved among the subfolders");
    b.MoveFolder(F("Home/Conti"), null); Eq("Home|>Lavoro|Entrate/Uscite|Conti", Shape(), "back to the first level");
    Eq(b.Serialize(), Notebook.Parse(b.Serialize()).Serialize(), "subfolders in the file"); Eq("Luce", F("Conti").Notes[0].Title, "notes follow the folder");
}

// ---- merge
const string B = "# F\n\n## a\n\n1\n\n## b\n\n2\n";
Eq("# F\n\n## a\n\n1x\n\n## b\n\n2y\n", Merge(B, B.Replace("1", "1x"), B.Replace("2", "2y"), out int c), "different notes"); Eq(0, c, "no conflict");
Eq("# F\n\n## a\n\n1x\n\n## a (conflitto)\n\n1y\n\n## b\n\n2\n", Merge(B, B.Replace("1", "1x"), B.Replace("1", "1y"), out c), "same note"); Eq(1, c, "one conflict");
Eq("# F\n\n## b\n\n2x\n", Merge(B, B.Replace("2", "2x"), "# F\n\n## b\n\n2\n", out c), "deleted by them");
Eq("# F\n\n## a\n\n1x\n\n## b\n\n2\n", Merge(B, B.Replace("1", "1x"), "# F\n\n## b\n\n2\n", out c), "deleted by them but edited by me");
Eq("# F\n\n## b\n\n2y\n", Merge(B, "# F\n\n## b\n\n2\n", B.Replace("2", "2y"), out c), "deleted by me");
Eq("# F\n\n## a\n\n1y\n\n## b\n\n2\n", Merge(B, "# F\n\n## b\n\n2\n", B.Replace("1", "1y"), out c), "deleted by me but edited by them");
Eq("# F\n\n## a\n\n1x\n\n## n\n\nnew\n\n## b\n\n2\n\n# G\n\n## g\n", Merge(B, B.Replace("1", "1x"), "# F\n\n## a\n\n1\n\n## n\n\nnew\n\n## b\n\n2\n\n# G\n\n## g\n", out c), "added by them");
Eq("# G\n\n## b\n\n2\n\n## a\n\n1\n", Merge(B, B, "# G\n\n## b\n\n2\n\n## a\n\n1\n", out c), "untouched: take theirs");
var keep = Notebook.Parse(B); var open = keep.Folders[0].Notes[0];
keep.Merge(Notebook.Parse(B), Notebook.Parse(B.Replace("1", "9")), "x");
Eq(true, ReferenceEquals(open, keep.Folders[0].Notes[0]) && open.Body == "9", "open note keeps identity");

const string S = "# F  uno\n\n## a  b\n\n1\n\n## c\n\n2\n"; // more spaces in the titles, as other editors may leave
Eq("# F uno\n\n## a b\n\n1x\n\n## c\n\n2y\n", Merge(S, S.Replace("1", "1x"), S.Replace("2", "2y"), out c), "double spaces: no second folder");

// ---- favourites, archive, trash
const string Z = "# Casa\n\n## a ★\n\n1\n\n## b\n\n2\n\n# Casa/Bollette\n\n## c\n\n3\n";
nb = Notebook.Parse(Z);
Eq("a True", nb.Folders[0].Notes[0].Title + " " + nb.Folders[0].Notes[0].Favorite, "star read"); Eq(Z, nb.Serialize(), "star written");
{
    const string Y = "# F\n\n## a 🔒 ★\n\n1\n\n## b 🔒\n\n2\n";
    var locked = Notebook.Parse(Y);
    Eq("a True True/b False True", string.Join("/", locked.Notes.Select(n => $"{n.Title} {n.Favorite} {n.Locked}")), "padlock read"); Eq(Y, locked.Serialize(), "padlock written");
    Eq("x", Notebook.CleanTitle(" x 🔒 ★ 🔒"), "signs at the end of a title");
}
Eq("# F\n\n## a 🔒\n\n1x\n\n## b\n\n2\n", Merge(B, B.Replace("1", "1x"), B.Replace("## a", "## a 🔒"), out c), "padlock put by them");
Eq("# F\n\n## a\n\n1\n\n## b\n\n2x\n", Merge(B.Replace("## a", "## a 🔒"), B.Replace("## a", "## a 🔒").Replace("2", "2x"), B, out c), "padlock taken away by them");
Eq("# F\n\n## a ★\n\n1x\n\n## b ★\n\n2\n", Merge(B, B.Replace("1", "1x").Replace("## a", "## a ★"), B.Replace("## b", "## b ★"), out c), "stars from both sides"); Eq(0, c, "a star is not a conflict");
Eq("# F\n\n## a\n\n1\n\n## b\n\n2x\n", Merge(B.Replace("## a", "## a ★"), B.Replace("## a", "## a ★").Replace("2", "2x"), B, out c), "star taken away by them");
var na = nb.Folders[0].Notes[0]; var nc = nb.Folders[1].Notes[0];
nb.Send(na, Zone.Archive); nb.Send(nc, Zone.Trash);
Eq("# Casa\n\n## b\n\n2\n\n# Casa/Bollette\n\n# Archivio/Casa\n\n## a ★\n\n1\n\n# Cestino/Casa/Bollette\n\n## c\n\n3\n", nb.Serialize(), "archive and trash in the file");
Eq("b", string.Join(",", nb.NotesIn(Zone.Active).Select(n => n.Title)), "active notes");
nb.Send(na, Zone.Active); nb.Send(nc, Zone.Active); Eq(Z, nb.Serialize(), "back where they were");
nb.Send(nb.Folders[0], Zone.Archive); Eq("Archivio/Casa,Archivio/Casa/Bollette", string.Join(",", nb.Folders.Select(f => f.Name)), "a whole folder in the archive");
nb.Send(nb.Folders[0], Zone.Active); Eq(Z, nb.Serialize(), "and back");
nb = Notebook.Parse("## sola\n\nx\n\n# Casa\n\n## a\n"); nb.Send(nb.Folders[0].Notes[0], Zone.Trash); nb.Send(nb.Folders[0].Notes[0], Zone.Trash);
Eq("# Casa\n\n# Cestino\n\n## sola\n\nx\n\n# Cestino/Casa\n\n## a\n", nb.Serialize(), "a note without folder");
nb.Send(nb.Folders[1], Zone.Active); Eq("# Casa|Cestino/Casa", "# " + string.Join("|", nb.Folders.Where(f => f.Name != "").Select(f => f.Name)), "the untitled group goes alone");
L.Use("en"); nb.Send(nb.NotesIn(Zone.Active).First(), Zone.Trash); Eq(false, nb.Folders.Any(f => f.Name.StartsWith("Trash")), "one trash, in the language of who made it"); L.Use("it");

// Random edits: every text written by either side must survive unless deliberately deleted or replaced.
var rnd = new Random(1);
for (int round = 0; round < 3000; round++)
{
    var b0 = new Notebook();
    for (int f = 0; f < 3; f++) b0.Folders.Add(new Folder { Name = "f" + rnd.Next(3), Notes = Enumerable.Range(0, rnd.Next(4)).Select(i => new Note { Title = "t" + rnd.Next(3), Body = $"b{f}{i}" }).ToList() });
    string bs = b0.Serialize();
    var fresh = new List<string>();
    string Edit(string who)
    {
        var x = Notebook.Parse(bs);
        for (int k = rnd.Next(4); k > 0; k--)
        {
            var f = x.Folders[rnd.Next(x.Folders.Count)];
            if (f.Notes.Count > 0 && rnd.Next(2) == 0) { var n = f.Notes[rnd.Next(f.Notes.Count)]; fresh.Remove(n.Body); fresh.Add(n.Body = $"{who}-{round}-{k}"); }
            else if (rnd.Next(3) == 0) f.Name = "r" + rnd.Next(3);
            else { var n = new Note { Title = "t" + rnd.Next(3), Body = $"{who}-{round}-{k}" }; f.Notes.Insert(rnd.Next(f.Notes.Count + 1), n); fresh.Add(n.Body); }
        }
        return x.Serialize();
    }
    string ms = Edit("m"), ts = Edit("t"), r = Merge(bs, ms, ts, out _);
    foreach (var s in fresh) if (!r.Contains(s)) { Eq("contains " + s, $"BASE\n{bs}\nMINE\n{ms}\nTHEIRS\n{ts}\nRESULT\n{r}", "random merge"); round = 9999; break; }
}
passed++;

// ---- languages
string Here([System.Runtime.CompilerServices.CallerFilePath] string p = "") => Path.GetDirectoryName(p)!;
string Holes(string s) => string.Join(",", Regex.Matches(s, @"\{\d\}").Select(m => m.Value).Distinct().Order());
foreach (var (it, t) in L.Texts) Eq(true, t.Length == 3 && t.All(x => x.Trim() != "" && Holes(x) == Holes(it)), "translated in 3 languages: " + it);
var used = new HashSet<string>();
foreach (var f in Directory.GetFiles(Path.Combine(Here(), "..", "src"), "*.*").Where(f => Path.GetExtension(f) is ".cs" or ".xaml" && Path.GetFileName(f) != "Strings.cs"))
    foreach (var line in File.ReadLines(f).Where(l => !l.TrimStart().StartsWith("//")))
    {
        foreach (Match m in Regex.Matches(line, """L\.T\("((?:[^"\\]|\\.)*)"|\{l:T '([^']*)'\}"""))
        {
            string key = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
            used.Add(key);
            Eq(true, L.Texts.ContainsKey(key), "in the table: " + key);
        }
        if (Path.GetFileName(f) is "Theme.cs" or "Settings.cs" or "Store.cs") continue;
        foreach (Match m in Regex.Matches(Regex.Replace(line, @"\s// .*", ""), """(?<!L\.T\()"((?:[^"\\]|\\.)*)"|="([^"{]+)" """.TrimEnd()))
            Eq(false, m.Value.Trim('=', '"') is var s && s is not ("Link" or "auto") && L.Texts.ContainsKey(s), $"{Path.GetFileName(f)}: written without L.T: {m.Value}");
    }
Eq("", string.Join(" / ", L.Texts.Keys.Where(k => !used.Contains(k) && k is not ("auto" or "chiaro" or "carta" or "neutro" or "menta" or "scuro" or "grafite"))), "texts no longer used");
string? shape = null;
foreach (var code in L.Codes)
{
    L.Use(code);
    var first = Notebook.Parse(Guide.NewFile);
    Eq("1,2", $"{first.Folders.Count},{first.Folders[0].Notes.Count}", "guide and empty note: " + code);
    var (guide, blank) = (first.Folders[0].Notes[0], first.Folders[0].Notes[1]);
    Eq("True,False,", $"{guide.Locked},{blank.Locked},{blank.Body}", "only the guide is locked: " + code);
    Eq(Guide.NewFile, first.Serialize(), "guide is already in the app's own format: " + code);
    var links = Regex.Matches(guide.Body, @"\[\[([^\]\[]+)\]\]");
    Eq(true, links.Count == 2 && links.All(m => first.Find(m.Groups[1].Value) == blank), "the links of the guide lead to the empty note: " + code);
    Eq(1, Notebook.Tags(guide.Body).Count(), "one tag in the guide: " + code);
    // The same kind of line at the same place, with as many formats.
    string Shape(string s) => string.Join("\n", s.Split('\n').Select(l => Regex.Match(l, @"^\s*(#+ |- \[.\] |- |\d\. |> |\||```|---)?").Value + PlainLeaf.Markdown.InlineRx().Matches(l).Count));
    Eq(shape ??= Shape(guide.Body), Shape(guide.Body), "same guide in every language: " + code);

    // The "?": the guide there is, or a new one.
    Eq(true, Guide.In(first, "", out bool changed) == guide && !changed, "the guide is found: " + code);
    first.Send(guide, Zone.Trash);
    first.Need("Casa");
    var fresh = Guide.In(first, "Casa", out changed);
    Eq(true, fresh != guide && changed && first.FolderOf(fresh)!.Name == "Casa" && first.NotesIn(Zone.Trash).Single() == guide, "one in the trash is ignored and stays there: " + code);
    first.Folders.Clear();
    var again = Guide.In(first, "", out changed);
    Eq(true, changed && again.Locked && again.Body == guide.Body && first.Notes.Count() == 1, "deleted forever, it is made again: " + code);
    L.Use(code == "it" ? "en" : "it");
    Eq(true, Guide.In(first, "", out changed) == again && changed && first.Notes.Count() == 1 && again.Title != guide.Title, "it follows the language: " + code);
    L.Use(code);
    again.Body += "mio";
    Eq(true, Guide.In(first, "", out _) != again && first.Notes.Count() == 2 && again.Body.EndsWith("mio"), "one changed by hand is kept: " + code);
    string Where(string file, string quick) { var b = Notebook.Parse(file); return b.FolderOf(Guide.In(b, quick, out _))!.Name; }
    Eq("Casa", Where("# Appunti\n\n# Casa\n", "Casa"), "guide in the folder of the quick notes: " + code);
    Eq(L.T("Appunti"), Where("# Casa\n", "Sparita"), "or in the one of the first notes: " + code);
}
L.Use("it");

// ---- what the editor reads
string Kinds(string s) => string.Join(" ", PlainLeaf.Markdown.InlineRx().Matches(s).Select(m => new[] { "e", "al", "c", "b", "s", "h", "img", "w", "i", "u", "tag" }.First(g => m.Groups[g].Success) + ":" + (m.Groups["u"].Success || m.Groups["al"].Success ? PlainLeaf.Markdown.Address(m) : m.Value)));
Eq("e:\\* e:\\*", Kinds("\\*non corsivo\\*"), "escaped stars");
Eq("e:\\.", Kinds("1986\\. Un anno"), "escaped number");
Eq("e:\\_ e:\\_", Kinds("snake\\_case\\_name"), "escaped underscores");
Eq("e:\\#", Kinds("\\#tag"), "escaped tag");
Eq("", string.Join(",", Notebook.Tags("\\#tag")), "escaped tag is not a tag");
foreach (var path in new[] { @"C:\Users\_old\.git", @"C:\*.txt", @"\pc\_dati\x", @"%TEMP%\_x", @"..\_x", @"\_uno\due", @"C:\Temp\" }) Eq("", Kinds(path), "a Windows path: " + path);
Eq("u:https://a.it", Kinds("[a](https://a.it \"Il titolo\")"), "link with a title");
Eq("u:https://it.wikipedia.org/wiki/A_(b)", Kinds("[wiki](https://it.wikipedia.org/wiki/A_(b))"), "link with brackets");
Eq("u:https://a.it/mia%20pagina", Kinds("[a](<https://a.it/mia pagina>)"), "link between angle brackets");
Eq("al:https://a.it al:mailto:io@a.it", Kinds("<https://a.it> e <io@a.it>"), "addresses between angle brackets");
Eq("u:https://a.it", Kinds("[![x](immagini/x.png)](https://a.it)"), "picture that is a link");
Eq("u:b u:d", Kinds("([a](b)) [c](d)"), "links between brackets");
Eq("", Kinds("===== a < b > c [ ] ( ) [x] (y)"), "loose signs");
Eq("h:==a==", Kinds("==a== ==="), "highlight next to a line of =");
Eq("a\n=====\nb", Notebook.ToFile("a\n\n=====\n\nb").Replace("\n\n", "\n"), "a line of = is saved as it is");
Eq("# Uno\n\n## Due\n\na\nb\n---\n- x\n---", Notebook.Parse("# F\n\n## n\n\nUno\n===\n\nDue\n-----\n\na  \nb\n---\n- x\n---\n").Folders[0].Notes[0].Body, "underlined titles of other programs");
Eq("```\nUno\n===\n```", Notebook.Parse("# F\n\n## n\n\n```\nUno\n===\n```\n").Folders[0].Notes[0].Body, "not in code");
bool[] none = new bool[9];
Eq(2, PlainLeaf.Markdown.TableEnd(["A | B", "--- | :---:", "1 | 2", "", "x"], 0, none), "table without side bars");
Eq(-1, PlainLeaf.Markdown.TableEnd(["A | B", "---"], 0, none), "a divider under a line with a bar");
Eq(-1, PlainLeaf.Markdown.TableEnd(["- A | B", "--- | ---"], 0, none), "not from a list");
Eq(1, PlainLeaf.Markdown.TableEnd(["| A |", "|---|", "fuori | x"], 0, none), "a table with bars ends without them");

// ---- colours of the code
string Colours(string language, string text) => string.Join(" ", Syntax.Colour(language, text).Select(c => c.Colour + ":" + text.Substring(c.Start, c.Length).Replace("\n", "⏎")));
void Lang(string language, string text, string expected) => Eq(expected, Colours(language, text), "colours, " + language);
Lang("", "if x // y", "");
Lang("brainf", "if x // y", "");
Lang("bash", "git commit --amend # nota\necho \"$HOME\" https://a.it#x", "Dim:# nota Kw:echo Str:\"$HOME\"");
Lang("js", "const u = 'https://a.it'; /* uno\ndue */ x++ // tre\n`a\nb`", "Kw:const Str:'https://a.it' Dim:/* uno⏎due */ Dim:// tre Str:`a⏎b`");
Lang("json", "{ \"a\": \"b\", \"n\": -1.5, \"v\": true }", "Kw:\"a\" Str:\"b\" Kw:\"n\" Num:-1.5 Kw:\"v\" Kw:true");
Lang("python", "@app.get\ndef f(x): # no\n    return f\"{x}\" + \"\"\"a\nb\"\"\"", "Kw:@app.get Kw:def Dim:# no Kw:return Str:f\"{x}\" Str:\"\"\"a⏎b\"\"\"");
Lang("c++", "#include <stdio.h>\nint x = 0x1F; // a", "Kw:#include Str:<stdio.h> Kw:int Num:0x1F Dim:// a");
Lang("cs", "var s = @\"C:\\\" + $\"{x}\"; // a", "Kw:var Str:@\"C:\\\" Str:$\"{x}\" Dim:// a");
Lang("css", "#menu a:hover { color: #ff0000; margin: 0 4px } /* x */", "Kw:color Num:#ff0000 Kw:margin Num:0 Num:4px Dim:/* x */");
Lang("html", "<!-- a\nb --><a href=\"x\">if</a>", "Dim:<!-- a⏎b --> Kw:<a Num:href Str:\"x\" Kw:> Kw:</a Kw:>");
Lang("sql", "SELECT * FROM t WHERE a = 'x''y' -- fine", "Kw:SELECT Kw:FROM Kw:WHERE Str:'x''y' Dim:-- fine");
Lang("ps1", "Get-Item $x # a\nif ($a) { \"b\" }", "Kw:Get-Item Num:$x Dim:# a Kw:if Num:$a Str:\"b\"");
Lang("yml", "a: 1 # x\n- b: \"c#d\"", "Kw:a Num:1 Dim:# x Kw:b Str:\"c#d\"");
Lang("php", "<?php $a = 'b'; # x", "Kw:<?php Num:$a Str:'b' Dim:# x");
Lang("java", "@Override public int a = 1;", "Kw:@Override Kw:public Kw:int Num:1");
var perLine = Syntax.ColourLines("js", ["a /* b", "", "c */ if", "x"]);
Eq("2+4|||0+4,5+2||", string.Join("|", perLine.Select(l => string.Join(",", l.Select(c => c.Start + "+" + c.Length)))).Replace("||0", "|||0") + "|", "colours line by line");
foreach (var (id, _) in Syntax.Languages) // each language, on long and hostile text
    foreach (var bad in new[] { new string('"', 50000), new string('<', 50000), string.Concat(Enumerable.Repeat("a: 'b ", 10000)), new string('a', 50000), new string(' ', 50000), string.Concat(Enumerable.Repeat("/*\n", 20000)) })
    {
        var time = System.Diagnostics.Stopwatch.StartNew();
        Syntax.Colour(id, bad);
        Eq(true, time.ElapsedMilliseconds < 2000, $"colours, slow text: {id} {bad[..3]} {time.ElapsedMilliseconds} ms");
    }

// ---- smart paste
void Html(string html, string? expected, string name) =>
    Eq(expected, Paste.Convert("Version:0.9\r\nStartHTML:0000000105\r\nSourceURL:https://a.it/x\r\n<html><body><!--StartFragment-->" + html + "<!--EndFragment--></body></html>", null), "paste, " + name);
Html("<p>solo testo</p>", null, "nothing to convert");
Html("<div>uno</div><div>due</div>", null, "lines without formatting");
Html("<h2 style='font-weight:700'><b>Titolo</b> grande</h2><p>Un <b>testo </b>in <i>corsivo</i>, <s>via</s>, <mark>giallo</mark> e <code>x=1</code>.</p><p>due</p>", "## Titolo grande\n\nUn **testo** in *corsivo*, ~~via~~, ==giallo== e `x=1`.\n\ndue", "headings and marks");
Html("<p>a</p><ul><li>uno<li>due<ul><li>dentro</li></ul></li></ul><ol start=3><li><p>tre</p></li><li>quattro<br>sotto</li></ol><p>fine</p>", "a\n\n- uno\n- due\n    - dentro\n3. tre\n4. quattro\n  sotto\n\nfine", "nested lists, missing end tags");
Html("<ul><li>uno</li><ul><li>dentro</li></ul><li>due</li></ul>", "- uno\n    - dentro\n- due", "list right inside a list");
Html("<ul><li><input type=\"checkbox\" checked disabled> fatto</li><li><input type=checkbox> da fare</li><li role=checkbox aria-checked=false>altro</li></ul>", "- [x] fatto\n- [ ] da fare\n- [ ] altro", "checkboxes");
Html("<b style=\"font-weight:normal;\" id=\"docs-internal-guid-1\"><p dir=ltr style=\"line-height:1.38\"><span style=\"font-weight:400\">Ciao </span><span style=\"font-weight:700;background-color:#ffff00\">Luca</span></p><br><p><span style=\"font-style:italic\">fine</span></p></b>", "Ciao **==Luca==**\n\n*fine*", "Google Docs");
Html("<p>vai <a href=\"https://a.it/b_(c)?x=1&amp;y=2\">al <b>sito</b></a>, <a href='javascript:x()'>no</a>, <a href='https://b.it'>https://b.it</a></p>", "vai [al](https://a.it/b_%28c%29?x=1&y=2) **[sito](https://a.it/b_%28c%29?x=1&y=2)**, no, https://b.it", "links");
Html("<p>prima</p><blockquote><p>uno</p><p>due</p></blockquote><hr><pre><code>if (a &lt; b)\n    # x\n\n    c();</code></pre>", "prima\n\n> uno\n>\n> due\n\n---\n\n```\nif (a < b)\n    # x\n\n    c();\n```", "quote, divider, code");
Html("un<b>g</b>uento e un<i>g</i>uento, <b><i>tutti e due</i></b><style>p{}</style><!-- <b>x</b> --><script>'<b>'</script>", "un**g**uento e unguento, ***tutti e due***", "marks inside a word");
Html("<table><tr><th>Nome</th><th>Costo</th></tr><tr><td>Pane | latte</td><td align=right>2</td></tr><tr><td rowspan=2><b>A</b></td><td align=right>3<br>4</td></tr><tr><td align=right>5</td></tr><tr><td></td><td></td></tr></table><p>dopo</p>",
    "| Nome          | Costo  |\n| ------------- | -----: |\n| Pane \\| latte | 2      |\n| **A**         | 3<br>4 |\n|               | 5      |\n\ndopo", "table");
Html("<table role=presentation><tr><td>a</td><td>b</td></tr></table>", null, "layout table");
Html("<table><tr><td><table><tr><td>Uno</td><td>Due</td></tr></table></td><td><b>fuori</b></td></tr></table>", "| Uno | Due |\n| --- | --- |\n\n**fuori**", "table inside a table");
Html("<table><tr><td>solo</td></tr></table>", null, "one cell");
Html(string.Concat(Enumerable.Repeat("<div><ul>", 5000)) + "x", null, "very deep page");
Html("<b>aperto <ul><li>uno</b></td></p></div><li>due", "**aperto**\n\n- **uno**\n- due", "broken page");
Html("a < b <b>c</b> <", "a < b **c** <", "loose signs");
Html("<p>ok <img alt=\"😀\" src=\"https://x/1.png\"><img src=\"https://x/2.png\" alt=\"foto del mare\"> <b>si</b></p>", "ok 😀 **si**", "web pictures stay out, emoji stay in");
Eq("- a\n\n![](immagini/1.png)", Paste.Convert("<ul><li>a</li></ul><img src='data:image/png;base64,AA=='>", null, s => s.StartsWith("data:") ? "![](immagini/1.png)" : null), "paste, embedded picture");
// Word: lists are paragraphs
string WordItem(string sign, int level, string text) => $"<p class=MsoListParagraphCxSpMiddle style='text-indent:-18.0pt;mso-list:l0 level{level} lfo1'><![if !supportLists]><span style='font-family:Symbol'><span style='mso-list:Ignore'>{sign}<span style='font:7.0pt \"Times New Roman\"'>&nbsp;&nbsp;&nbsp; </span></span></span><![endif]>{text}<o:p></o:p></p>\r\n";
Html("<h1>Titolo<o:p></o:p></h1><p class=MsoNormal>Un\r\n<b style='mso-bidi-font-weight:normal'>testo</b> <i style='mso-bidi-font-style:normal'>vero</i><o:p></o:p></p>" + WordItem("·", 1, "uno") + WordItem("o", 2, "dentro") + WordItem("·", 1, "☐ da fare") + "<p class=MsoNormal>poi</p>" + WordItem("1.", 1, "primo") + WordItem("a)", 2, "sotto") + WordItem("2.", 1, "secondo"),
    "# Titolo\n\nUn **testo** *vero*\n\n- uno\n    - dentro\n- [ ] da fare\n\npoi\n\n1. primo\n    1. sotto\n2. secondo", "Word");
Html("<p class=MsoNormal>Ciao,</p><p class=MsoNormal><o:p>&nbsp;</o:p></p><p class=MsoNormal>a <b>domani</b></p><p class=MsoNormal>Luca</p>", "Ciao,\n\na **domani**\nLuca", "Outlook");
Eq(null, Paste.Convert("<html><body>\n<!--StartFragment--><div style=\"color: #ccc;background-color: #1f1f1f;font-family: Consolas, 'Courier New', monospace;font-weight: normal;font-size: 14px;white-space: pre;\"><div><b>if</b> x:</div></div><!--EndFragment-->", "if x:\n\ty()\n\tz()"), "paste, code editor");
Html("<div class=\"ListContainerWrapper\"><ul><li data-aria-level=\"1\"><p>uno</p></li></ul></div><div class=\"ListContainerWrapper\"><ul><li data-aria-level=\"2\"><p>dentro</p></li></ul></div>", "- uno\n    - dentro", "Word on the web");
void Plain(string text, string? expected, string name) => Eq(expected, Paste.Convert(null, text), "paste text, " + name);
Plain("ciao\n- a\n1. b\n# c", null, "Markdown stays");
Plain("Lista:\r\n  • uno\r\n    ◦ due\r\n•\ttre\r\n1.\tquattro", "Lista:\n  - uno\n    - due\n- tre\n1. quattro", "bullets");
Plain("☐ latte\n☑ pane\n- ☒ olio\n□ sale", "- [ ] latte\n- [x] pane\n- [x] olio\n- [ ] sale", "boxes");
Plain("Spese\nCosa\tQuanto\nPane\t2\nfine", "Spese\n\n| Cosa | Quanto |\n| ---- | ------ |\n| Pane | 2      |\n\nfine", "columns");
Plain("if x:\n\ty()\n\tz()", null, "indented code");
Plain("```\na\tb\nc\td\n• x\n```", null, "code block");
Plain("Nome:\tLuca", null, "a single line with a tab");
Plain(string.Join("\n", Enumerable.Repeat("a\tb", Paste.MaxCells)), null, "too many cells");
Html("<table>" + string.Concat(Enumerable.Repeat("<tr><td>a</td><td>b</td></tr>", Paste.MaxCells)) + "</table>", null, "too many cells");
Eq("a:b/c:1\n2", string.Join("/", Paste.Grid("<table><tr><td>a</td><td>b</td></tr><tr><td>c</td><td>1<br>2</td></tr></table>", null)!.Select(r => string.Join(":", r))), "paste, cells of a table");
Eq(null, Paste.Grid("<p>x</p><table><tr><td>a</td><td>b</td></tr></table>", null), "paste, more than a table");
Eq("**a**\n• b", Paste.ForCell("<p><b>a</b></p><ul><li>b</li></ul>"), "paste in a cell");
// What was pasted survives saving and reopening.
string pasted = Paste.Convert("<h1>T</h1><p>a <b>b</b></p><ul><li>x<ul><li>y</li></ul></li></ul><table><tr><td>1</td><td>2</td></tr></table><pre>c\n\nd</pre>", null)!;
Eq(pasted, Notebook.Parse("# F\n\n## n\n\n" + Notebook.ToFile(pasted) + "\n").Folders[0].Notes[0].Body, "pasted text comes back from the file");
var clock = System.Diagnostics.Stopwatch.StartNew();
foreach (var bad in new[] { new string('<', 300000), string.Concat(Enumerable.Repeat("<a b=\"", 60000)), string.Concat(Enumerable.Repeat("<p style='font-family:mono", 20000)), string.Concat(Enumerable.Repeat("<!--", 60000)), string.Concat(Enumerable.Repeat("<title>", 60000)), string.Concat(Enumerable.Repeat("<b>a</b> <i>b</i> ", 20000)), string.Concat(Enumerable.Repeat("<li><p>a", 20000)) })
{
    clock.Restart();
    Paste.Convert(bad, null);
    Eq(true, clock.ElapsedMilliseconds < 3000, "paste, slow page: " + bad[..Math.Min(20, bad.Length)] + " " + clock.ElapsedMilliseconds + " ms");
}

// ---- export to a web page
string Web(string notes)
{
    var to = new StringWriter();
    HtmlPage.Write(to, "Mie <note>", [new("", Notebook.Parse(notes), l => l.EndsWith("a.png") ? "data:image/png;base64,AA==" : null)]);
    return to.ToString().ReplaceLineEndings("\n");
}
string WebNote(string body) { string p = Web("# F\n\n## n\n\n" + Notebook.ToFile(body) + "\n"); return p[(p.IndexOf("</h2>\n") + 6)..p.IndexOf("</article>")].TrimEnd(); }
void Page(string body, string html, string name) => Eq(html, WebNote(body), "export, " + name);
Page("uno\ndue\n\ntre **a *b* c** ~~x~~ ==y== `z<` #mare", "<p>uno<br>\ndue</p>\n<p>tre <strong>a <em>b</em> c</strong> <del>x</del> <mark>y</mark> <code>z&lt;</code> <span class=\"tag\">#mare</span></p>", "text");
Page("# T\n### U\n---\n> a\n> b", "<h3 id=\"n1-t\">T</h3>\n<h5 id=\"n1-u\">U</h5>\n<hr>\n<blockquote>\n<p>a<br>\nb</p>\n</blockquote>", "headings, divider, quote");
Page("- a\n    1. b\n    2. c\n- [x] d\n- [ ] e\n3. f", "<ul>\n<li>a<ol>\n<li value=\"1\">b</li>\n<li value=\"2\">c</li>\n</ol>\n</li>\n<li class=\"check\"><input type=\"checkbox\" disabled checked> <del>d</del></li>\n<li class=\"check\"><input type=\"checkbox\" disabled> e</li>\n</ul>\n<ol>\n<li value=\"3\">f</li>\n</ol>", "lists");
Page("| A | B |\n| --- | ---: |\n| x \\| y | 1<br>**2** |\nsotto", "<table>\n<thead>\n<tr><th>A</th><th class=\"right\">B</th></tr>\n</thead>\n<tbody>\n<tr><td>x | y</td><td class=\"right\">1<br><strong>2</strong></td></tr>\n</tbody>\n</table>\n<p>sotto</p>", "table");
Page("```js\nif (a<b) # x\n\n**c**\n```\nfine", "<pre><code><span class=\"Kw\">if</span> (a&lt;b) # x\n\n**c**</code></pre>\n<p>fine</p>", "code");
Page("> ## T\n> - a\n>> dentro\n> 1. b", "<blockquote>\n<h4 id=\"n1-t\">T</h4>\n<ul>\n<li>a</li>\n</ul>\n<blockquote>\n<p>dentro</p>\n</blockquote>\n<ol>\n<li value=\"1\">b</li>\n</ol>\n</blockquote>", "quotes inside quotes");
Page("# Mio **titolo**\n[vai](#mio-titolo) \\*no\\* <https://a.it> [**x** `y`](https://a.it \"t\") [https://a.it](https://a.it)", "<h3 id=\"n1-mio-titolo\">Mio <strong>titolo</strong></h3>\n<p><a href=\"#n1-mio-titolo\">vai</a> *no* <a href=\"https://a.it\">https://a.it</a> <a href=\"https://a.it\"><strong>x</strong> <code>y</code></a> <a href=\"https://a.it\">https://a.it</a></p>", "links to headings, escapes");
Page("A | B\n--- | ---\n1 | 2", "<table>\n<thead>\n<tr><th>A</th><th>B</th></tr>\n</thead>\n<tbody>\n<tr><td>1</td><td>2</td></tr>\n</tbody>\n</table>", "table without side bars");
Eq(true, WebNote(new string('>', 20000) + " x").Contains("x"), "export, a line of quote signs only");
Page("==🟢a== ==🟡b== ==🟠c== ==🔵==", "<p><mark class=\"MarkGreen\">a</mark> <mark>b</mark> <mark>&#128992;c</mark> <mark>&#128309;</mark></p>", "highlight colours");
Page("```\naperto", "<pre><code>aperto</code></pre>", "code never closed");
Page("<script>alert(1)</script> <b onclick=\"x\">", "<p>&lt;script&gt;alert(1)&lt;/script&gt; &lt;b onclick=&quot;x&quot;&gt;</p>", "HTML in a note is only text");
Page("[a](https://a.it?x=1&y) [b](javascript:alert(1)) vai su https://b.it/c. e [[manca]]", "<p><a href=\"https://a.it?x=1&amp;y\">a</a> b vai su <a href=\"https://b.it/c\">https://b.it/c</a>. e manca</p>", "links");
Page("![|200](immagini/a.png) ![](immagini/b.png) ![mare](https://x.it/c.png)", "<p><img src=\"data:image/png;base64,AA==\" alt=\"\" style=\"width:200px\"> <span class=\"missing\">Immagine non trovata: b.png</span> <a href=\"https://x.it/c.png\">mare</a></p>", "pictures");
string all = Web("# Casa\n\n## A ★\n\nvedi [B](#b)\n\n# Casa/Conti\n\n## B\n\nx\n\n# Vuota\n\n# Archivio/Casa\n\n## Vecchia\n\ny\n\n# Cestino/Casa\n\n## Buttata\n\nsegreto\n");
Eq("Casa,Casa › Conti,Archivio › Casa", string.Join(",", Regex.Matches(all, "<h1>(.*?)</h1>").Select(m => m.Groups[1].Value)), "export, folders");
Eq(true, all.Contains("<a href=\"#n2\">B</a></p>") && all.Contains("<article id=\"n2\">\n<h2>B</h2>") && all.Contains("<li><a href=\"#n2\">B</a></li>") && all.Contains("A <span class=\"star\">★</span></h2>"), "export, index, links between notes, star");
Eq(false, all.Contains("Buttata") || all.Contains("segreto") || all.Contains("Vuota"), "export, no trash, no empty folders");
Eq(true, all.Contains("<title>Mie &lt;note&gt;</title>"), "export, title");
Eq(false, Regex.IsMatch(all, "<script|<link|src=\"http|url\\(|@import"), "export, the page needs nothing else");

// One note alone.
string One(bool print) { var o = new StringWriter(); HtmlPage.WriteNote(o, new Note { Title = "A & b", Body = "[B](#b) [qui](#t) ![](immagini/a.png)\n\n# T", Favorite = true, Locked = true }, _ => "data:1", print); return o.ToString().ReplaceLineEndings("\n"); }
Eq(true, One(false).Contains("<title>A &amp; b</title>") && One(false).Contains("<body>\n<main>\n<article id=\"n1\">\n<h2>A &amp; b</h2>\n<p>B <a href=\"#n1-t\">qui</a> <img src=\"data:1\" alt=\"\"></p>\n<h3 id=\"n1-t\">T</h3>\n</article>\n</main>\n</body>"), "export, one note: no index, no links to notes that are not there");
Eq("False,True", One(false).Contains("<script") + "," + One(true).Contains("print()"), "export, one note: a script only to print");

// More files in one page.
var pages = new StringWriter();
HtmlPage.Write(pages, "Tutte", [new("Uno", Notebook.Parse("# F\n\n## A\n\n[B](#b) ![](immagini/x.png)\n\n### T\n"), _ => "data:1"), new("Vuoto", Notebook.Parse("# Cestino\n\n## z\n"), _ => null), new("Due & tre", Notebook.Parse("# F\n\n## B\n\n[B](#b) ![](immagini/x.png)\n\n###### Sei\n"), _ => "data:2")]);
all = pages.ToString().ReplaceLineEndings("\n");
Eq("h1 Uno,h2 F,h3 A,h4 T,h1 Due &amp; tre,h2 F,h3 B,h6 Sei", string.Join(",", Regex.Matches(all, "<(h\\d)[^>]*>(.*?)</h\\d>").Select(m => m.Groups[1].Value + " " + m.Groups[2].Value)), "export, a chapter for each file, none for an empty one");
Eq("n1,n2", string.Join(",", Regex.Matches(all, "<article id=\"(.*?)\"").Select(m => m.Groups[1].Value)), "export, more files, every note its own address");
Eq("file open|Uno,folder open|F <small>1</small>,file open|Due &amp; tre,folder open|F <small>1</small>", string.Join(",", Regex.Matches(all, "<details class=\"(\\w+)\"( open)?>\n<summary>(.*?)</summary>").Select(m => m.Groups[1].Value + m.Groups[2].Value + "|" + m.Groups[3].Value)), "export, index by file and by folder");
string Long(bool print) { var o = new StringWriter(); var many = Notebook.Parse(string.Concat(Enumerable.Range(1, 6).Select(f => $"# S{f}\n\n" + string.Concat(Enumerable.Range(1, 10).Select(n => $"## n{n}\n\n"))))); HtmlPage.Write(o, "x", [new("a", many, _ => null), new("b", many, _ => null)], print); return string.Join(",", Regex.Matches(o.ToString(), "<details class=\"(\\w+)\"( open)?>").Select(m => m.Groups[1].Value + m.Groups[2].Value).Distinct()); }
Eq("file open,folder", Long(false), "export, a long index starts with the folders closed"); Eq("file open,folder open", Long(true), "export, all open to print");
Eq(true, all.Contains("<h1 id=\"f2\">") && all.Contains("<a href=\"#n2\">B</a> <img src=\"data:2\"") && !Regex.IsMatch(all[all.IndexOf("id=\"n1\"")..all.IndexOf("id=\"n2\"")], "#n2") && all.Contains("data:1"), "export, more files, links and pictures of its own file");

// ---- store
string dir = Directory.CreateTempSubdirectory("sn-test").FullName, file = Path.Combine(dir, "Note.md");
Store New() => new(file, Path.Combine(dir, "bak"));
var s1 = New(); s1.Open(false); Eq(false, s1.Available || File.Exists(file), "missing file is not created silently");
s1 = New(); s1.Open(true, B);
var s2 = New(); s2.Open(false);
s1.Book.Folders[0].Notes[0].Body = "uno"; s1.MarkDirty();
s2.Book.Folders[0].Notes[1].Body = "due"; s2.MarkDirty();
s1.Save(out _); Eq(true, s2.Save(out c), "second device merges"); Eq(0, c, "store conflicts");
Eq("# F\n\n## a\n\nuno\n\n## b\n\ndue\n".Replace("\n", "\r\n"), File.ReadAllText(file), "both edits on disk");
Eq(true, s1.Pull(out _), "pull"); Eq("due", s1.Book.Folders[0].Notes[1].Body, "pulled");
File.WriteAllText(file, ""); s1.Pull(out _); Eq(2, s1.Book.Folders[0].Notes.Count, "blank file is not a deletion");
s1.Save(out _); Eq(true, File.ReadAllText(file).Contains("due"), "blank file restored");
File.WriteAllText(Path.Combine(dir, "Note-PC2.md"), "# F\n\n## a\n\nuno\n\n## z\n\nzeta\n");
Eq(1, s1.ConflictCopies().Length, "conflict copy found"); s1.Absorb(s1.ConflictCopies()[0]); s1.Save(out _);
Eq("a,z,b", string.Join(",", s1.Book.Folders[0].Notes.Select(n => n.Title)), "absorbed");
s1.Dispose(); s2.Dispose();

// Two notes files opened on the same day: a daily backup for each.
string second = Path.Combine(dir, "Altre.md");
File.WriteAllText(second, "# Seconda\n\n## x\n");
var s3 = new Store(second, Path.Combine(dir, "bak")); s3.Open(false); s3.Dispose();
Eq(true, Directory.GetFiles(Path.Combine(dir, "bak"), "giorno-*.md").Any(f => File.ReadAllText(f).Contains("Seconda")), "a daily backup for every notes file");

// A file of an old program, not in UTF-8: accents are read, and survive the first save.
string ansi = Path.Combine(dir, "Ansi.md");
File.WriteAllBytes(ansi, System.Text.Encoding.Latin1.GetBytes("# Città\r\n\r\n## Perché\r\n\r\nè così\r\n"));
// Left open past midnight: the copy of the new day is made by the first save, with the notes as they were before it.
string DayCopy() => Directory.GetFiles(Path.Combine(dir, "bak"), "giorno-*.md").Single(f => f.Contains("aperto"));
var kept = Path.Combine(dir, "aperto.md"); File.WriteAllText(kept, "# F\n\n## N\n\nieri\n");
var s5 = new Store(kept, Path.Combine(dir, "bak")); s5.Open(false); File.Delete(DayCopy());
s5.Book.Folders[0].Notes[0].Body = "oggi"; s5.MarkDirty(); s5.Save(out _);
s5.Book.Folders[0].Notes[0].Body = "sera"; s5.MarkDirty(); s5.Save(out _); s5.Dispose();
Eq("# F\n\n## N\n\nieri\n", File.ReadAllText(DayCopy()), "a daily copy also when the program stays open");
var s4 = new Store(ansi, Path.Combine(dir, "bak")); s4.Open(false);
Eq("Città Perché è così", $"{s4.Book.Folders[0].Name} {s4.Book.Folders[0].Notes[0].Title} {s4.Book.Folders[0].Notes[0].Body}", "ANSI file");
s4.Book.Folders[0].Notes[0].Body += "!"; s4.MarkDirty(); s4.Save(out c); s4.Dispose();
Eq("# Città\r\n\r\n## Perché\r\n\r\nè così!\r\n", File.ReadAllText(ansi), "ANSI file saved as UTF-8");

// ---- notes that go to another file
string one = Path.Combine(dir, "uno", "Uno.md"), two = Path.Combine(dir, "due", "Due.md"), bak = Path.Combine(dir, "bak");
foreach (var f in new[] { one, two }) Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(f)!, "immagini"));
string Pic(string f, string name) => Path.Combine(Path.GetDirectoryName(f)!, "immagini", name);
string? Resolve(string link, string folder) => link.Contains(':') ? null : Path.Combine(folder, link.Replace('/', '\\'));
void Two(string text) => File.WriteAllText(two, text);
string Now() => File.ReadAllText(two).ReplaceLineEndings("\n");
Transfer Go(params Transfer.Load[] loads) => Transfer.Send(one, two, bak, loads, Resolve);
var moving = new Note { Title = "Nuova", Favorite = true, Body = "vedi [[A]] e ==qui==\n# Titolo\n```\n# codice\n```" };

Two("# Casa\n\n## A\n\na\n");
var sent = Go(new Transfer.Load(null, "casa", [moving]));
Eq("Casa|Nuova,A|True", string.Join("|", Store.Peek(two).Folders[0].Name, string.Join(",", Store.Peek(two).Folders[0].Notes.Select(n => n.Title)), Store.Peek(two).Folders[0].Notes[0].Favorite), "transfer, into the folder with that name, whatever its capitals");
Eq(moving.Body, Store.Peek(two).Folders[0].Notes[0].Body, "transfer, the text is the same");
Eq(("Casa", "Nuova"), sent.First!.Value, "transfer, where the note is");
Eq(0, sent.Undo(), "transfer, undo"); Eq("# Casa\n\n## A\n\na\n", Now(), "transfer, undone: as before");

Two("# Casa\n\n## A\n\na\n\n# Fine\n\n# Cestino\n\n## z\n");
sent = Go(new Transfer.Load(null, "Casa", []), new Transfer.Load("Casa", "Conti", [moving, new Note { Title = "Altra" }]), new Transfer.Load(null, "Vuota", []));
Eq("Casa,Casa/Conti,Fine,Vuota,Cestino", string.Join(",", Store.Peek(two).Folders.Select(f => f.Name)), "transfer, folders with subfolders, the empty ones too");
Eq(0, sent.Undo(), "transfer, undo of folders"); Eq("# Casa\n\n## A\n\na\n\n# Fine\n\n# Cestino\n\n## z\n", Now(), "transfer, only the folders made go");
sent = Go(new Transfer.Load("Lavoro", "Clienti", [moving]));
Eq("Casa,Fine,Lavoro,Lavoro/Clienti,Cestino", string.Join(",", Store.Peek(two).Folders.Select(f => f.Name)), "transfer, a subfolder brings the name of its parent");
var edited = new Store(two, bak); edited.Open(false); edited.Book.Notes.First(n => n.Title == "Nuova").Body += "\naltro"; edited.MarkDirty(); edited.Save(out _); edited.Dispose();
Eq(1, sent.Undo(), "transfer, a copy changed there stays"); Eq(true, Now().Contains("altro"), "transfer, nothing written there is lost");

Two("# Casa\n");
File.WriteAllText(Pic(one, "a.png"), "A"); File.WriteAllText(Pic(one, "b.png"), "B"); File.WriteAllText(Pic(two, "b.png"), "diversa"); File.WriteAllText(Pic(one, "c.png"), "C"); File.WriteAllText(Pic(two, "c.png"), "C");
Go(new Transfer.Load(null, "Casa", [new Note { Title = "p", Body = "![](immagini/a.png) ![x|50](immagini/b.png \"t\") ![](immagini/c.png) ![](immagini/manca.png) ![](https://x.it/d.png)" }]));
string shown = Store.Peek(two).Folders[0].Notes[0].Body;
Eq(true, Regex.IsMatch(shown, "^!\\[\\]\\(immagini/a\\.png\\) !\\[x\\|50\\]\\(immagini/b-\\w{4}\\.png \"t\"\\) !\\[\\]\\(immagini/c\\.png\\) !\\[\\]\\(immagini/manca\\.png\\) !\\[\\]\\(https://x\\.it/d\\.png\\)$"), "transfer, links to pictures: " + shown);
Eq("A,diversa,B,4", File.ReadAllText(Pic(two, "a.png")) + "," + File.ReadAllText(Pic(two, "b.png")) + "," + File.ReadAllText(Directory.GetFiles(Path.GetDirectoryName(two) + "\\immagini", "b-*.png")[0]) + "," + Directory.GetFiles(Path.GetDirectoryName(two) + "\\immagini").Length, "transfer, pictures copied, none overwritten");

string Fails(Action act) { try { act(); return "no"; } catch (IOException) { return "yes"; } }
string untouched = Now();
using (File.Open(two, FileMode.Open, FileAccess.Read, FileShare.Read)) Eq("yes", Fails(() => Go(new Transfer.Load(null, "Casa", [moving]))), "transfer, a file in use says so");
Eq(untouched, Now(), "transfer, a file in use is not touched");
File.Delete(two); Eq("yes", Fails(() => Go(new Transfer.Load(null, "Casa", [moving]))), "transfer, a missing file says so"); Eq(false, File.Exists(two), "transfer, a missing file is not made");
var web = Notebook.Parse("# F\n\n## A\n\nvedi [B](#b) e [qui](#c)\n\n## B\n\n[A](#a) [A](#a)\n\n## C\n\nx\n\n# Cestino\n\n## D\n\n[A](#a)\n");
Eq("3,1,0", string.Join(",", new[] { "B", "C", "D" }.Select(x => web.LinksAcross([web.Notes.First(n => n.Title == x)]))), "links that a move breaks, both ways, not from the trash");
Directory.Delete(dir, true);

// ---- the text as a word processor sees it: whatever letters with whatever formats, what is written reads back the same
string Back(string s) => Rich.Write(Rich.Read(s));
foreach (var s in new[] { "**a** b", "*a **b** c*", "[a **b**](https://x.it) c", "[[Spesa]] e [[Spesa|qui]]", "`x*y` ==🟢a==", "\\*a\\*", "![x](a.png) **b**", "<https://a.it>", "par*ola*" }) Eq(s, Back(s), "read and written again: " + s);
Eq("**ab** c", Back("**ab **c"), "a space at the end goes out of the bold");
{
    var random = new Random(7);
    Format[] kinds = [new("**", "**", "**"), new("*", "*", "*"), new("~~", "~~", "~~"), new("==", "==", "=="), new("==", "==🟢", "=="), new("`", "`", "`"), new("link", "[", "](https://a.it)"), new("link", "[[Nota|", "]]")];
    int lost = 0, wrong = 0, runs = 0; string sample1 = "", sample2 = "";
    foreach (string alphabet in new[] { "abc de, fg. ", "ab *_=~`[]1 " })
        for (int n = 0; n < 6000; n++)
        {
            var letters = Enumerable.Range(0, random.Next(1, 14)).Select(_ => alphabet[random.Next(alphabet.Length)].ToString()).Select(c => new Letter(c, c, [])).ToList();
            for (int k = random.Next(0, 4); k > 0; k--)
            {
                int a = random.Next(letters.Count), b = random.Next(a, letters.Count); var f = kinds[random.Next(kinds.Length)];
                for (int i = a; i <= b; i++) if (!letters[i].Has(f.Kind) && !(f.Plain && letters[i].Formats.Any(x => x.Plain))) letters[i] = letters[i].With(f);
            }
            var want = Rich.Trim(letters);
            string text = Rich.Write(letters); var got = Rich.Read(text); runs++;
            string Words(IEnumerable<Letter> l) => string.Concat(l.Select(x => x.Shown));
            if (Words(got) != Words(want)) { wrong++; if (sample1 == "") sample1 = Words(want) + " -> " + text; }
            else if (!Rich.Same(got, want)) { lost++; if (alphabet[0] == 'a' && alphabet[2] == 'c') sample2 += "\n" + Words(want) + " | " + string.Join(" ", want.Select(l => l.Shown + string.Concat(l.Formats.Select(f => f.Kind[0])))) + " -> " + text; }
        }
    Eq("", sample1, "no sign left around"); Eq(0, wrong, "words changed, of " + runs);
    Eq(true, lost < runs * .06, $"formats that no Markdown can say, {lost} of {runs}: {sample2}");
}

Console.WriteLine($"{passed} ok, {failed} falliti");
return failed;
