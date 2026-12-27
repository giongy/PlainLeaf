// Somebody who writes at random in a real editor, off the screen: it does not take the mouse or the keyboard.
// After every key what one sees must be what a word processor would show: the same letters, with the same formats, and no signs.
// Run with: dotnet run --project tests-ui -c Release -- modifica [how many documents] [first seed]
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using PlainLeaf;

static class TypistTests
{
    static NoteEditor ed = null!;
    static int ok, failed;

    /// <summary>A line as it is seen: its kind (bullet, title...) and its letters.</summary>
    sealed record Line(string Kind, List<Letter> Letters);

    static readonly System.Text.RegularExpressions.Regex Start = new(@"^\s*(?:>\s?)*(?:#{1,6}\s|\s*(?:[-*+]|\d+[.)])\s(?:\[[ xX]\](?:\s|$))?)?");
    static bool Fence(string s) => s.StartsWith("```");
    static bool Solid(string s) => Fence(s) || s.StartsWith('|') || s == "---";
    static List<Line> See()
    {
        bool code = false;
        return ed.Text.Replace("\r", "").Split('\n').Select(s =>
        {
            if (Fence(s)) code = !code;
            else if (code) return new Line("code", [.. s.Select((c, i) => new Letter(c.ToString(), c.ToString(), [], i))]);
            return Solid(s) ? new Line(s, []) : Seen(s);
        }).ToList();
    }
    static Line Seen(string s)
    {
        string kind = Start.Match(s).Value is var k && k.Trim() == "" ? "" : k;
        return new Line(kind, Rich.Read(s, kind.Length));
    }
    static string Words(List<Line> l) => string.Join("\n", l.Select(x => string.Concat(x.Letters.Select(c => c.Shown))));
    /// <summary>Every letter with its formats; those of a space cannot be told.</summary>
    static List<string> Faces(List<Line> l)
    {
        var list = new List<string>();
        foreach (var line in l)
        {
            if (list.Count > 0 || line != l[0]) list.Add("\n");
            list.AddRange(line.Letters.Select(c => c.Shown + (c.Blank ? "" : "{" + string.Join(",", c.Formats.Select(f => f.Kind == "link" ? f.Open.Length > 1 ? f.Open : f.Close : f.Kind == "==" ? f.Open : f.Kind).Order()) + "}")));
        }
        return list;
    }
    /// <summary>How many letters, and ends of lines, are before a place of the text.</summary>
    static int Index(int offset)
    {
        int n = 0;
        var line = ed.Document.GetLineByOffset(offset);
        var seen = See();
        for (int i = 1; i < line.LineNumber; i++) n += seen[i - 1].Letters.Count + 1;
        return n + seen[line.LineNumber - 1].Letters.Count(x => line.Offset + x.End <= offset);
    }

    static void Press(Key key)
    {
        var source = PresentationSource.FromVisual(ed.TextArea)!;
        var e = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        ed.TextArea.RaiseEvent(e);
        if (e.Handled) return;
        e.RoutedEvent = Keyboard.KeyDownEvent;
        ed.TextArea.RaiseEvent(e);
    }
    static void Type(string s) { foreach (char c in s) if (c == '\n') Press(Key.Enter); else ed.TextArea.PerformTextInput(c.ToString()); }

    static void Check(bool good, string name, string got)
    {
        if (good) ok++;
        else if (failed++ < 25) Console.WriteLine("FAIL  " + name + "\n        → " + got.Replace("\n", "⏎"));
    }

    static readonly string[] Pieces =
    [
        "uno due tre", "una **frase in grassetto** qui", "**tutto grassetto**", "parola *corsiva* e basta", "*corsivo*", "**a *b* c**", "==evidenziato== e no", "==🟢verde qui==",
        "~~barrato~~ poi", "usa `il codice` qui", "vedi [il sito](https://a.it/x) ora", "[solo link](https://a.it)", "nota [[Spesa]] ok", "[[Casa|la casa]]", "**vai [qui](https://a.it) ora**",
        "***tutti e due***", "un _**misto** di_ cose", "perché àèì", "ciao 😀 mondo", "**ciao 😀**", "", "", "mezza**parola**", "x *y* **z** ~~w~~", "3 * 4 = 12", "file_di_prova_1", "a\\*b\\*c", "5*3", "<https://a.it/b>", "==a **b** c=="
    ];
    static readonly string[] Kinds = ["", "", "", "", "- ", "- ", "1. ", "- [ ] ", "- [x] ", "> ", "# ", "## ", "    - ", "> - "];

    /// <summary>A place where the caret can be: not inside a sign, a bullet or an emoji.</summary>
    static int Place(Random r)
    {
        for (int n = 0; ; n++)
        {
            int at = n < 500 ? r.Next(ed.Document.TextLength + 1) : ed.Document.TextLength;
            if (n >= 500) return at;
            var line = ed.Document.GetLineByOffset(at);
            string s = ed.Document.GetText(line);
            int col = at - line.Offset;
            if (col >= Start.Match(s).Value.Trim().Length && (col >= Start.Match(s).Length || Start.Match(s).Value.Trim() == "") && !Rich.Spans(s).Exists(x => x.Signs.Any(g => g.At < col && col < g.To)) && !(col < s.Length && char.IsLowSurrogate(s[col]))) return at;
        }
    }

    // ---------- what one does every day, one thing at a time ----------

    /// <summary>In the text "‹" and "›" are the ends of the selection, or "|" is the caret, before and after.</summary>
    static void Do(string name, string before, Action act, string after)
    {
        int a = before.IndexOf('‹'), b = before.IndexOf('›'), at = before.IndexOf('|');
        ed.SetText(before.Replace("‹", "").Replace("›", "").Replace("|", ""));
        ed.TextArea.Focus();
        ed.TextArea.ClearSelection();
        if (a >= 0) ed.Select(a, b - a - 1); else ed.CaretOffset = at;
        ed.TextArea.TextView.EnsureVisualLines();
        act();
        string got = ed.Text.Replace("\r", "");
        if (after.Contains('|')) got = got.Insert(ed.CaretOffset - ed.Text[..ed.CaretOffset].Count(c => c == '\r'), "|");
        Check(got == after, name, $"{before} → {got} invece di {after}");
    }
    static void Call(string name, params object?[] with) => typeof(NoteEditor).GetMethod(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(ed, with);

    static void EveryDay()
    {
        Do("spazio in una parola corsiva", "una *cor|siva* qui", () => Type(" "), "una *cor |siva* qui");
        Do("Invio in una parola corsiva", "una *cor|siva* qui", () => Type("\n"), "una *cor*\n|*siva* qui");
        Do("Invio in una frase in grassetto", "a **uno due| tre** b", () => Type("\n"), "a **uno due**\n|**tre** b");
        Do("e di nuovo insieme", "a **uno**\n|**due** b", () => Press(Key.Back), "a **uno|due** b");
        Do("Invio nel grassetto di un elenco", "- **uno |due**", () => Type("\n"), "- **uno**\n- |**due**");
        Do("Invio in un link", "[uno| due](https://a.it)", () => Type("\n"), "[uno](https://a.it)\n|[due](https://a.it)");
        Do("cancellare tutto il grassetto", "a **‹uno›** b", () => Press(Key.Delete), "a | b");
        Do("cancellare l'ultima lettera del grassetto", "a **u|** b", () => Press(Key.Back), "a | b");
        Do("scrivere sopra il grassetto", "a **‹uno›** b", () => Type("xy"), "a **xy|** b");
        Do("scrivere sopra il grassetto, segni compresi", "a ‹**uno**› b", () => Type("xy"), "a **xy|** b");
        Do("scrivere sopra un link intero", "a ‹[uno](https://a.it)› b", () => Type("xy"), "a xy| b");
        Do("cancellare a cavallo", "a **un‹o** b›c", () => Press(Key.Delete), "a **un|**c");
        Do("scrivere dopo il grassetto, da dentro", "a **uno|** b", () => Type("x"), "a **unox|** b");
        Do("scrivere dopo il grassetto, da fuori", "a **uno**| b", () => Type("x"), "a **uno**x| b");
        Do("cambiare le parole di un link", "vedi [il s|ito](https://a.it) ora", () => Type("xx"), "vedi [il sxx|ito](https://a.it) ora");
        Do("cancellare le parole di un link", "vedi [‹il sito›](https://a.it) ora", () => Press(Key.Delete), "vedi | ora");
        Do("cambiare il nome di una nota collegata", "vedi [[Spe|sa]] ora", () => { Type("x"); Check(ed.Text == "vedi [[Spesa|Spexsa]] ora", "il nome di una nota collegata", ed.Text); ed.SetText(""); }, "");
        Do("grassetto su mezza frase", "uno ‹due tre› x", () => ed.Wrap("**"), "uno **due tre** x");
        Do("grassetto tolto a metà", "**uno ‹due› tre**", () => ed.Wrap("**"), "**uno** due **tre**");
        Do("corsivo dentro il grassetto", "**uno ‹due› tre**", () => ed.Wrap("*"), "**uno *due* tre**");
        Do("grassetto e poi scrivere", "uno | due", () => { ed.Wrap("**"); Type("xy"); }, "uno **xy|** due");
        Do("grassetto, scrivere e smettere", "uno |", () => { ed.Wrap("**"); Type("xy"); ed.Wrap("**"); Type("z"); }, "uno **xy**z|");
        Do("grassetto e poi due parole", "uno |", () => { ed.Wrap("**"); Type("xy ab"); }, "uno **xy ab|**");
        Do("grassetto su più righe", "‹uno\n- due\n\ntre›", () => ed.Wrap("**"), "**uno**\n- **due**\n\n**tre**");
        Do("togliere un link", "vedi [il **s|ito**](https://a.it) ora", () => Call("RemoveLink"), "vedi il **sito** ora");
        Do("cancellare il segno dell'elenco", "- |uno", () => Press(Key.Back), "|uno");
        Do("cancellare il titolo", "a\n## |uno", () => Press(Key.Back), "a|uno");
        Do("unire due punti dell'elenco", "- uno|\n- due", () => Press(Key.Delete), "- uno|due");
        Do("cancellare dal testo al codice", "un‹o\n```py\na\nb›c\nd\n```\nz", () => Press(Key.Delete), "un|c\n```py\nd\n```\nz");
        Do("cancellare dal codice al testo", "```\na‹b\n```\nx›y\nz", () => Press(Key.Delete), "```\na|y\n```\nz");
        Do("cancellare tutto il codice e il testo attorno", "a‹b\n```\nx\n```\nc›d", () => Press(Key.Delete), "a|d");
        foreach (string x in new[] { "*", "**", "**c", "**ciao", "**ciao*", "**ciao**", "*a*", "~~a~~", "==a==", "`a`", "__a__", "_a_", "[a](https://a.it)", "a *b* c", "x **a b** c" }) Do("scrivere a mano " + x, "|", () => Type(x), x + "|");
        Do("scrivere «**ciao**» a mano", "|", () => Type("**ciao** x"), "**ciao** x|");
        Do("scrivere una moltiplicazione", "|", () => Type("5*3*2 = 30"), "5\\*3\\*2 = 30|");
        Do("scrivere un file", "|", () => Type("a_b_c e __init"), "a_b_c e __init|");
        Do("scrivere «- » a mano", "|", () => Type("- x\ny"), "- x\n- y|");
        Do("scrivere un conto", "|", () => Type("2 * 3 * 4 = 24"), "2 * 3 * 4 = 24|");
        Do("titolo mandato a capo", "## Uno| due", () => Type("\n"), "## Uno\n| due");
        Do("Canc in fondo a una frase in corsivo", "*uno|*\n**due**", () => Press(Key.Delete), "_uno|_**due**");
        Do("incollare parole nel grassetto", "**un|o**", () => ed.TextArea.Selection.ReplaceSelectionWithText("xx"), "**unxx|o**");
        Do("evidenziare parte di un link", "[uno ‹due›](https://a.it)", () => ed.Wrap("=="), "[uno ==" + (App.Settings?.Marker ?? "") + "due==](https://a.it)");
    }

    /// <summary>With the padlock nothing changes the text, whatever one presses or clicks; without it everything works again.</summary>
    static async Task Padlock()
    {
        const string Note = "# Uno\n- [ ] due **tre**\n\n| a | b |\n|---|---|\n| c | d |\n\n```\nx\n```\n---\n[link](https://a.it) `fine`";
        ed.SetText(Note);
        ed.Locked = true;
        int refused = 0;
        void Count() => refused++;
        ed.Refused += Count;
        await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        Key[] keys = [Key.Back, Key.Delete, Key.Enter, Key.Tab, Key.Left, Key.Right, Key.Up, Key.Down, Key.Home, Key.End];
        Action[] commands = [.. keys.Select(k => (Action)(() => Press(k))), () => Type("k"), () => Type(" "), () => Type("/")];
        for (int at = 0; at <= Note.Length; at++)
            foreach (var act in commands)
            {
                ed.TextArea.Focus(); ed.TextArea.ClearSelection(); ed.CaretOffset = at; if (at % 3 == 0 && at + 4 < Note.Length) ed.Select(at, 4);
                act();
                if (ed.Text != Note) { Check(false, "lucchetto", $"{at}: {ed.Text}"); ed.SetText(Note); }
            }
        Check(refused > Note.Length, "lucchetto: lo dice", refused + "");
        refused = 0;
        var table = UiTests.All<TableView>(ed).First();
        for (int r = 0; r < 2; r++)
            for (int c = 0; c < 2; c++)
                foreach (var act in commands)
                {
                    table.FocusCell(r, c);
                    if (table.FocusedCell is not { } box) { Check(false, "lucchetto: la cella non ha il fuoco", ""); continue; }
                    var whole = ed; ed = box;
                    try { act(); } finally { ed = whole; }
                    if (ed.Text != Note) { Check(false, "lucchetto in una cella", ed.Text); return; }
                }
        Check(refused >= 4 * 5, "lucchetto: lo dice anche una cella", refused + "");
        foreach (var box in UiTests.All<TextBlock>(ed.TextArea).Where(t => t.Text is "\uE739" or "\uE73A").ToList()) box.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent });
        Check(ed.Text == Note, "lucchetto: la casella non cambia", ed.Text);
        ed.Refused -= Count;
        ed.Locked = false; ed.TextArea.Focus(); ed.TextArea.ClearSelection(); ed.CaretOffset = 5; Type("k"); Check(ed.Text.StartsWith("# Unok\n"), "tolto il lucchetto si scrive", ed.Text);
        table.FocusCell(1, 1); { var whole = ed; ed = table.FocusedCell!; Type("k"); ed = whole; } Check(ed.Text.Contains("| k"), "e anche nelle celle", ed.Text);
    }

    // ---------- code, tables, dividers ----------

    static readonly string[] Blocks = ["---", "```\nx = *a* + `b`\n\n**fine**\n```", "```python\nprint(1)\n```", "| a | b |\n|---|---|\n| **c** | d |"];

    /// <summary>The same writer among blocks. The words outside a block, and the lines of the block, are all there; nothing becomes code, or stops being.</summary>
    static void Among(int seed, int steps)
    {
        var r = new Random(seed);
        string text = string.Join("\n", Enumerable.Range(0, r.Next(2, 6)).Select(n => n % 2 == seed % 2 ? Blocks[r.Next(Blocks.Length)] : r.Next(4) == 0 ? "" : Kinds[r.Next(Kinds.Length)] + Pieces[r.Next(Pieces.Length)]));
        ed.SetText(text);
        ed.TextArea.Focus();
        for (int step = 0; step < steps; step++)
        {
            string raw = ed.Text;
            ed.TextArea.TextView.EnsureVisualLines();
            int Free() { for (int n = 0; ; n++) { int at = Place(r); var l = ed.Document.GetLineByOffset(at); if (!ed.Document.GetText(l).StartsWith('|')) return at; if (n > 300) return ed.Document.TextLength; } }
            ed.CaretOffset = Free();
            if (r.Next(3) == 0) { int a = Free(), b = Free(); if (a > b) (a, b) = (b, a); ed.Select(a, b - a); }
            int from = ed.SelectionStart, to = from + ed.SelectionLength;
            bool chosen = to > from;
            string what = "";
            var was = See();
            switch (r.Next(6))
            {
                case 0: what = "scrive «k»"; Type("k"); break;
                case 1: what = "Backspace"; Press(Key.Back); break;
                case 2: what = "Canc"; Press(Key.Delete); break;
                case 3: what = "Invio"; Press(Key.Enter); break;
                case 4: string mark = new[] { "**", "==", "~~", "`" }[r.Next(4)]; what = "formato " + mark; ed.Wrap(mark); break;
                case 5: what = "Backspace parola"; if (chosen) continue; ed.DeleteVisible(true, true); break;
            }
            var now = See();
            string Story() => $"[b{seed}.{step}] {raw} | {(chosen ? $"scelti {from}-{to}" : "cursore " + from)} | {what} | {ed.Text}";
            static string Flat(IEnumerable<Line> l) => string.Concat(l.SelectMany(x => x.Letters.Select(c => c.Shown)));
            string old = Flat(was).Replace(" ", ""), got = Flat(now).Replace(" ", "");
            int fences = now.Count(x => Fence(x.Kind)), rows = now.Count(x => x.Kind.StartsWith('|'));
            Check(fences % 2 == 0, what + ": blocco di codice a metà", Story());
            bool wasNested = Nested(was);
            Check(wasNested || !Nested(now), what + ": un blocco dentro l'altro", Story());
            static bool Nested(List<Line> l) => l.Where(x => Fence(x.Kind)).Where((x, i) => i % 2 == 1).Any(x => x.Kind.Trim() != "```");
            Check(rows % 3 == 0 || chosen, what + ": tabella a metà", Story());
            // No letter that was hidden before can be seen now.
            foreach (var g in old.Concat("k").GroupBy(c => c)) { int more = got.Count(c => c == g.Key) - old.Count(c => c == g.Key); if (more > (g.Key == 'k' ? 1 : 0)) { Check(false, what + ": segni in vista", Story()); break; } }
            Check(got.All(c => c == 'k' || old.Contains(c)), what + ": segni in vista", Story());

            if (!chosen) Check(what switch { "scrive «k»" => got.Length == old.Length + 1, "Backspace" or "Canc" => old.Length - got.Length is 0 or 1 or 2, "Backspace parola" => got.Length <= old.Length, _ => got == old }, what + ": le lettere", Story());
            if (!chosen && what != "scrive «k»") Check(now.Count(x => x.Kind == "code") is var n && n - was.Count(x => x.Kind == "code") is 0 or 1 or -1 || fences < was.Count(x => Fence(x.Kind)), what + ": diventa codice", Story());
            if (r.Next(5) == 0 && ed.Text != raw) { string done = ed.Text; ed.Undo(); Check(ed.Text == raw, "Ctrl+Z in un colpo solo", $"[b{seed}.{step}] {raw} | {what} | {done} | {ed.Text}"); ed.Redo(); Check(ed.Text == done, "Ctrl+Y", Story()); }
        }
    }

    static void Write(int seed, int steps)
    {
        var r = new Random(seed);
        string text = string.Join("\n", Enumerable.Range(0, r.Next(1, 5)).Select(_ => Kinds[r.Next(Kinds.Length)] + Pieces[r.Next(Pieces.Length)]));
        ed.SetText(text);
        ed.TextArea.Focus();
        ed.CaretOffset = Place(r);
        var log = new List<string>();
        for (int step = 0; step < steps; step++)
        {
            string raw = ed.Text;
            ed.TextArea.TextView.EnsureVisualLines(); // as it happens between one key and the next
            if (r.Next(4) == 0) { ed.TextArea.ClearSelection(); ed.CaretOffset = Place(r); }
            else if (r.Next(5) == 0) { int a = Place(r), b = Place(r); for (int n = 0; n < 40 && (b <= a || b > a + 14); n++) b = Place(r); if (b > a) ed.Select(a, b - a); }
            else ed.TextArea.ClearSelection();
            int from = ed.SelectionStart, to = from + ed.SelectionLength;
            var was = See();
            var faces = Faces(was);
            int i = Index(from), j = Index(to), caret = ed.CaretOffset;
            bool chosen = to > from;
            string what;
            string shown = "";
            switch (r.Next(chosen ? 5 : 9))
            {
                case 0 or 5: shown = r.Next(5) == 0 ? " " : "k"; what = $"scrive «{shown}»"; Type(shown); break;
                case 1 or 6:
                {
                    bool back = r.Next(2) == 0, word = !chosen && r.Next(4) == 0;
                    what = (back ? "Backspace" : "Canc") + (word ? " parola" : "");
                    var line = ed.Document.GetLineByOffset(caret);
                    if (word) ed.DeleteVisible(back, true); else Press(back ? Key.Back : Key.Delete);
                    if (!chosen)
                    {
                        var now = Faces(See());
                        // One letter, one word or one end of line less; or only the bullet, the title sign or a level.
                        if (now.Count == faces.Count) { Check(back && now.SequenceEqual(faces) && (was[line.LineNumber - 1].Kind != "" || i == 0) || !back && i == faces.Count, what + ": niente da togliere", Story()); continue; }
                        int gone = faces.Count - now.Count;
                        if (back) i -= gone; else j += gone;
                        Check(gone == 1 || word || gone > 0 && string.Concat(faces.Skip(i).Take(gone)).Any(char.IsSurrogate), what + ": una lettera sola", Story());
                    }
                    break;
                }
                case 2 or 7:
                {
                    if (chosen && r.Next(2) == 0) continue;
                    what = "Invio"; Press(Key.Enter);
                    string now = Words(See()), before = Words(was)[..i], after = Words(was)[j..];
                    static string Tight(string s) => System.Text.RegularExpressions.Regex.Replace(s, " *\n *", "\n");
                    bool same = Tight(now) == Tight(before + "\n" + after), ended = Tight(now).TrimEnd() == Tight(before + after).TrimEnd() || Tight(now) == Tight(before + after); // an empty item, or title, ends
                    Check(same || ended, what, Story());
                    Letters(what); Undo(); continue;
                }
                case 3:
                {
                    string mark = new[] { "**", "*", "==", "~~", "`" }[r.Next(5)];
                    what = "formato " + mark; ed.Wrap(mark);
                    Check(Words(See()) == Words(was), what + ": le parole non cambiano", Story());
                    Undo(); ed.TextArea.ClearSelection(); continue;
                }
                case 4 or 8:
                {
                    int a = Place(r), b = Place(r); if (b < a) (a, b) = (b, a);
                    string piece = (string)typeof(NoteEditor).GetMethod("Fragment", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(ed, [a, b])!;
                    if (piece.Contains('\n') || Start.Match(piece).Value.Trim() != "") continue;
                    shown = string.Concat(Rich.Read(piece).Select(x => x.Shown)); what = $"incolla «{piece}»";
                    ed.TextArea.Selection.ReplaceSelectionWithText(piece); break;
                }
                default: continue;
            }
            {
                string old = Words(was), now = Words(See());
                if (shown == " " && See()[ed.Document.GetLineByOffset(ed.CaretOffset).LineNumber - 1].Kind != was[ed.Document.GetLineByOffset(ed.CaretOffset).LineNumber - 1].Kind) continue; // "* " and "1. " start a list, on purpose
                Check(now == old[..i] + shown + old[j..], what + ": le lettere", Story());
                Letters(what);
                if (shown != "") Check(Index(ed.CaretOffset) == i + shown.Length, what + ": il cursore", Story() + $" cursore {Index(ed.CaretOffset)} invece di {i + shown.Length}");
            }
            Undo();

            string Story() => $"[{seed}.{step}] {raw} | {(chosen ? $"scelti {from}-{to}" : "cursore " + caret)} | {what} | {ed.Text}";
            // What was not touched keeps its formats.
            void Letters(string name)
            {
                var now = Faces(See());
                static List<string> Solid(IEnumerable<string> l) => l.Where(x => x is not ("\n" or " ")).ToList();
                var before = Solid(faces.Take(i)); var after = Solid(faces.Skip(j)); var all = Solid(now);
                Check(all.Count >= before.Count + after.Count && all.Take(before.Count).SequenceEqual(before) && all.Skip(all.Count - after.Count).SequenceEqual(after), name + ": i formati intorno", Story());
            }
            void Undo()
            {
                if (r.Next(6) != 0 || ed.Text == raw) return;
                string done = ed.Text, story = Story();
                ed.Undo(); Check(ed.Text == raw, "Ctrl+Z in un colpo solo", story + " | " + ed.Text);
                ed.Redo(); Check(ed.Text == done, "Ctrl+Y", story + " | " + ed.Text);
            }
        }
    }

    public static int Run(string[] args)
    {
        bool blocks = args.Contains("blocchi"); args = [.. args.Where(a => a != "blocchi")];
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        int count = args.Length > 0 ? int.Parse(args[0]) : 400, first = args.Length > 1 ? int.Parse(args[1]) : 1;
        var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += async (_, _) =>
        {
            try
            {
                Theme.Apply("chiaro");
                ed = new NoteEditor();
                var w = new Window { Content = ed, Width = 700, Height = 500, Left = -5000, Top = -5000, WindowStartupLocation = WindowStartupLocation.Manual, ShowActivated = false, ShowInTaskbar = false };
                w.Show();
                ed.TextArea.Focus();
                await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
                for (int wait = 0; wait < 50 && !ed.TextArea.IsKeyboardFocused; wait++) { await Task.Delay(100); w.Activate(); ed.TextArea.Focus(); }
                if (!ed.TextArea.IsKeyboardFocused) Console.WriteLine("nota: senza fuoco della tastiera");
                var clock = System.Diagnostics.Stopwatch.StartNew();
                int n = 0;
                if (first == 1 && !blocks) { EveryDay(); await Padlock(); }
                for (; n < count && clock.Elapsed.TotalSeconds < 50; n++)
                {
                    try { if (blocks) Among(first + n, 25); else Write(first + n, 25); }
                    catch (Exception e) { Check(false, "errore: " + e.GetType().Name + " " + e.Message, $"[{first + n}] {ed.Text} {string.Join(" ", e.StackTrace!.Split('\n').Take(3))}"); }
                    if (n % 20 == 0) await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
                }
                Console.WriteLine($"{n} documenti in {clock.Elapsed.TotalSeconds:0} s");
            }
            catch (Exception e) { failed++; Console.WriteLine(e); }
            Console.WriteLine($"{ok} ok, {failed} falliti");
            Environment.ExitCode = failed;
            app.Shutdown();
        };
        app.Run();
        return failed;
    }
}
