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
Eq("", string.Join(" / ", L.Texts.Keys.Where(k => !used.Contains(k) && k is not ("auto" or "chiaro" or "seppia" or "menta" or "scuro" or "grafite" or "blu notte" or "foresta"))), "texts no longer used");
foreach (var code in L.Codes)
{
    L.Use(code);
    var first = Notebook.Parse(L.Welcome);
    Eq("1,1", $"{first.Folders.Count},{first.Folders[0].Notes.Count}", "welcome note: " + code);
    Eq(L.Welcome, first.Serialize(), "welcome note is already in the app's own format: " + code);
}
L.Use("it");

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
var s4 = new Store(ansi, Path.Combine(dir, "bak")); s4.Open(false);
Eq("Città Perché è così", $"{s4.Book.Folders[0].Name} {s4.Book.Folders[0].Notes[0].Title} {s4.Book.Folders[0].Notes[0].Body}", "ANSI file");
s4.Book.Folders[0].Notes[0].Body += "!"; s4.MarkDirty(); s4.Save(out c); s4.Dispose();
Eq("# Città\r\n\r\n## Perché\r\n\r\nè così!\r\n", File.ReadAllText(ansi), "ANSI file saved as UTF-8");
Directory.Delete(dir, true);

Console.WriteLine($"{passed} ok, {failed} falliti");
return failed;
