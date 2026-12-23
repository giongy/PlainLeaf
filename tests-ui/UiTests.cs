// Drives the real app with real mouse and keyboard, on throw-away notes.
// Run with: dotnet run --project tests-ui -c Release [-- group]        (do not touch the PC for about a minute)
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SimpleNotes;
using static Input;

static class UiTests
{
    static App app = null!;
    static MainWindow w = null!;
    static NoteEditor ed = null!;
    static TreeView tree = null!;
    static TextBox title = null!, search = null!;
    static string file = "", shots = "";
    static int ok, failed;
    static string only = ""; // optional: run just the groups whose name contains this

    public static async Task Idle(int ms)
    {
        await Task.Delay(ms);
        await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
    }

    static void Check(bool good, string name, string? got = null)
    {
        if (good) ok++; else failed++;
        Console.WriteLine((good ? "ok    " : "FAIL  ") + name + (good || got == null ? "" : "\n        → " + got.Replace("\r", "\\r").Replace("\n", "\\n")));
    }

    static void Shot(string name, FrameworkElement? e = null)
    {
        e ??= w;
        var r = new RenderTargetBitmap((int)e.ActualWidth, (int)e.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        r.Render(e);
        var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(r) } };
        using var f = File.Create(Path.Combine(shots, name + ".png"));
        png.Save(f);
    }

    static IEnumerable<T> All<T>(DependencyObject o) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++)
        {
            var c = VisualTreeHelper.GetChild(o, i);
            if (c is T t) yield return t;
            foreach (var x in All<T>(c)) yield return x;
        }
    }

    static string Text => ed.Text.Replace("\r", "");
    static string Disk { get { app.SaveNow(); return File.ReadAllText(file).Replace("\r", ""); } }
    static TableView Table => All<TableView>(ed).First();
    static NoteEditor[] Cells => All<NoteEditor>(Table).ToArray();
    static NoteEditor Cell(int r, int c) => Cells[r * (Cells.Count(x => Grid.GetRow((UIElement)x.Parent) == 0)) + c];
    static TextBlock TableButton(string t) => All<TextBlock>(Table).First(b => b.Text == t);
    static FrameworkElement Item(string name) => All<TextBlock>(tree).First(t => t.Text == name);
    static string Tree => string.Join("|", App.Store.Book.Folders.Select(f => f.Name + ":" + string.Join(",", f.Notes.Select(n => n.Title))));
    static string Grid_ => string.Join("/", Text.Split('\n').Where(l => l.StartsWith('|')).Select(l => string.Join(",", l.Trim('|').Split('|').Select(c => c.Trim() is var s && s.Trim('-', ':') == "" && s != "" ? "---" : s))));
    static T Win<T>() where T : Window => app.Windows.OfType<T>().First(x => x.IsVisible);
    static MenuItem Menu(string header) => PresentationSource.CurrentSources.OfType<System.Windows.Interop.HwndSource>()
        .Where(s => s.RootVisual != null).SelectMany(s => All<MenuItem>(s.RootVisual)).First(m => (string)m.Header == header && m.IsVisible);

    static async Task Fresh(string body)
    {
        w.CurrentNote!.Body = body;
        ed.SetText(body);
        await Idle(120);
    }

    static async Task Group(string name, Func<Task> body)
    {
        if (!name.Contains(only)) return;
        Console.WriteLine("— " + name);
        try { await body(); }
        catch (Interrupted) { throw; }
        catch (Exception e) { Check(false, name + ": " + e.GetType().Name + " " + e.Message, e.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("UiTests.cs"))?.Trim()); }
    }

    [STAThread]
    static int Main(string[] args)
    {
        only = args.FirstOrDefault() ?? "";
        string? home = Settings.TestHome;
        if (home == null) // Settings reads it once: restart with a private folder
        {
            var psi = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!, args) { UseShellExecute = false };
            psi.Environment["SIMPLENOTES_HOME"] = Directory.CreateTempSubdirectory("sn-ui").FullName;
            using var p = System.Diagnostics.Process.Start(psi)!;
            p.WaitForExit();
            return p.ExitCode;
        }
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        shots = Path.Combine(AppContext.BaseDirectory, "shots");
        Directory.CreateDirectory(shots);
        file = Path.Combine(home, "SimpleNotes", "Note.md");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "# Scuola\n\n## Gabriele\n\n#mate testo\n\n## Alessandro\n\nciao\n\n# Casa\n\n## Spesa\n\n- [ ] latte\n- [ ] pane\n\n## Bollette\n\n#urgente luce\n");
        File.WriteAllText(Path.Combine(home, "settings.json"), $$"""{"File":"{{file.Replace("\\", "\\\\")}}","Theme":"scuro","QuickKey":"Ctrl+Alt+U","OpenKey":"Ctrl+Alt+P","Window":[80,60,1000,680,260]}""");

        for (int i = 0; IdleMs() < 3000; i++)
        {
            if (i == 0) Console.WriteLine("Aspetto che mouse e tastiera siano fermi…");
            if (i > 250) { Console.WriteLine("PC in uso: collaudo non eseguito."); return 2; }
            Thread.Sleep(200);
        }
        app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += async (_, _) =>
        {
            try { await Run(); }
            catch (Exception e) { Check(false, "INTERROTTO: " + e.Message, e is Interrupted ? null : e.ToString()); }
            Console.WriteLine($"{ok} ok, {failed} falliti");
            App.Current.Quit();
        };
        app.Run();
        return failed;
    }

    static async Task Run()
    {
        app.Begin(false);
        w = app.Windows.OfType<MainWindow>().First();
        ed = (NoteEditor)w.FindName("Editor");
        tree = (TreeView)w.FindName("Tree");
        title = (TextBox)w.FindName("TitleBox");
        search = (TextBox)w.FindName("Search");
        w.Topmost = true;
        await Idle(500);
        await Surface(w, new Point(620, 5));
        await ClickAt(w, new Point(620, 5)); // takes the foreground, wherever the test was started from

        await Group("tabella", async () =>
        {
            await Fresh("prima\n\n| A | B |\n| --- | --- |\n| 1 | 2 |\n|  |  |\n\ndopo");
            await Click(Cell(1, 0), .8);
            await Type("0abc");
            Check(Grid_ == "A,B/---,---/10abc,2/,", "scrivere in una cella piena", Grid_);
            await Click(Cell(2, 1));
            await Type("vuota");
            Check(Grid_ == "A,B/---,---/10abc,2/,vuota", "cliccare e scrivere in una cella vuota", Text);
            await Click(TableButton("+ colonna"));
            await Type("Nuova");
            Check(Cell(0, 2).Text == "Nuova", "+ colonna: si scrive subito l'intestazione", Text);
            await Click(Cell(1, 2));
            await Type("x");
            Check(Cell(1, 2).Text == "x", "cella della colonna nuova", Text);
            await Click(Cell(0, 2), .98, .06); // the very edge of the cell
            await Type("!");
            Check(Cell(0, 2).Text == "Nuova!", "cliccare l'intestazione nuova", Text);
            await Click(TableButton("+ riga"));
            await Type("riga");
            Check(Cells.Length == 12 && Text.Contains("riga"), "+ riga e scrivere", Text);
            Shot("tabella");
            await Click(TableButton("− riga"));
            Check(Cells.Length == 9, "− riga", Text);
            await Click(Cell(0, 2));
            await Click(TableButton("− colonna"));
            Check(Cells.Length == 6 && !Text.Contains("Nuova"), "− colonna", Text);
            await Click(Cell(0, 0));
            await Click(TableButton("− riga"));
            Check(Cells.Length == 6, "l'intestazione non si elimina", Text);
            await Click(TableButton("Elimina tabella"));
            Check(!Text.Contains('|'), "elimina tabella", Text);
            await Key(System.Windows.Input.Key.Z, ModifierKeys.Control);
            Check(All<TableView>(ed).Any() && Text.Contains("vuota"), "Ctrl+Z la riporta", Text);
        });

        await Group("tasti veri in una cella", async () =>
        {
            await Fresh("| A |  |\n| --- | --- |\n|  |  |");
            await Click(Cell(0, 1));
            await Type("Perché no? 10 € [x] #1 @a, B.");
            Check(Cell(0, 1).Text == "Perché no? 10 € [x] #1 @a, B.", "lettere, numeri, accenti, AltGr", Cell(0, 1).Text);
            await Key(System.Windows.Input.Key.Back); await Key(System.Windows.Input.Key.Left); await Key(System.Windows.Input.Key.Delete); await Type("z");
            Check(Cell(0, 1).Text == "Perché no? 10 € [x] #1 @a, z", "correzioni dentro la cella", Cell(0, 1).Text);
        });

        await Group("tabella da tastiera", async () =>
        {
            await Fresh("prima\n\n| A | B |\n| --- | --- |\n| 1 | 2 |\n\ndopo");
            await Click(Cell(0, 0));
            await Key(System.Windows.Input.Key.Tab); await Type("b2");
            await Key(System.Windows.Input.Key.Tab); await Type("uno");
            await Key(System.Windows.Input.Key.Tab); await Type("due");
            await Key(System.Windows.Input.Key.Tab); await Type("tre");
            Check(Grid_ == "A,b2/---,---/uno,due/tre,", "Tab fra le celle, l'ultimo crea una riga", Grid_);
            await Key(System.Windows.Input.Key.Tab, ModifierKeys.Shift); await Type("DUE");
            await Key(System.Windows.Input.Key.Up); await Type("B");
            await Key(System.Windows.Input.Key.Enter); await Type("sotto");
            Check(Grid_.StartsWith("A,B/") && Grid_.Contains("uno,sotto"), "Maiusc+Tab, Su, Invio", Grid_);
            await Key(System.Windows.Input.Key.Enter, ModifierKeys.Shift); await Type("riga2");
            Check(Text.Contains("sotto<br>riga2"), "Maiusc+Invio va a capo nella cella", Text);
            await Key(System.Windows.Input.Key.Z, ModifierKeys.Control);
            Check(!Text.Contains("sotto<br>riga2"), "Ctrl+Z dentro la cella", Text);
            await Key(System.Windows.Input.Key.Escape); await Type("FUORI");
            Check(Text.Contains("|\n\nFUORIdopo"), "Esc esce sotto la tabella", Text);
            ed.CaretOffset = 0;
            await Key(System.Windows.Input.Key.Down); await Key(System.Windows.Input.Key.Down); await Type("G");
            Check(Cell(0, 0).Text == "G", "freccia Giù dal testo entra nella tabella", Text);
            await Key(System.Windows.Input.Key.Up); await Type("Z");
            Check(Text.StartsWith("prima\nZ\n|"), "freccia Su esce sopra", Text);
        });

        await Group("tabella stretta e lunga", async () =>
        {
            await Fresh("| Colonna uno | Colonna due | Colonna tre | Colonna quattro |\n| --- | --- | --- | --- |\n| " + string.Join(" | ", Enumerable.Repeat("un testo piuttosto lungo che deve andare a capo da solo", 4)) + " |");
            Shot("tabella-larga");
            Check(Table.ActualWidth <= ed.TextArea.TextView.ActualWidth + 1, "una tabella larga resta nella finestra", $"{Table.ActualWidth} > {ed.TextArea.TextView.ActualWidth}");
            await Click(Cell(0, 0)); await Key(System.Windows.Input.Key.Escape); await Type("sotto");
            Check(Text.EndsWith("|\n\nsotto"), "si scrive sotto una tabella a fine nota", Text);
            var p = ed.TextArea.TextView.TranslatePoint(new Point(300, ed.TextArea.TextView.ActualHeight - 30), ed);
            await ClickAt(ed, p); await Type("!");
            Check(Text.EndsWith("sotto!"), "clic nello spazio vuoto sotto il testo", Text);
        });

        await Group("scrittura", async () =>
        {
            await Fresh("");
            await Click(ed, .5, .5);
            await Type("# Titolo\nciao mondo\n- uno\ndue\n\nfine\n- [ ] a\nb");
            Check(Text == "# Titolo\nciao mondo\n- uno\n- due\nfine\n- [ ] a\n- [ ] b", "elenchi che continuano", Text);
            var box = All<TextBlock>(ed.TextArea).Last(t => t.Text == "\uE739");
            await Click(box);
            Check(Text.EndsWith("- [ ] a\n- [x] b"), "clic sulla casella", Text);
            await Key(System.Windows.Input.Key.Home); await Key(System.Windows.Input.Key.Tab);
            Check(Text.EndsWith("\n    - [x] b"), "Tab rientra la voce", Text);
            await Key(System.Windows.Input.Key.Tab, ModifierKeys.Shift);
            Check(Text.EndsWith("\n- [x] b"), "Maiusc+Tab la riporta", Text);
            ed.Select(ed.Text.IndexOf("mondo"), 5);
            await Key(System.Windows.Input.Key.B, ModifierKeys.Control);
            Check(Text.Contains("ciao **mondo**"), "Ctrl+B", Text);
            await Key(System.Windows.Input.Key.Z, ModifierKeys.Control);
            Check(Text.Contains("ciao mondo"), "Ctrl+Z", Text);
        });

        await Group("simboli, evidenziatore e link", async () =>
        {
            int Hidden(int line) => ed.TextArea.TextView.GetVisualLine(line)!.Elements.Count(e => e.GetType().Name == "HiddenElement");
            await Fresh("# Uno **due**\n\n## sotto **tre**\n\nultima");
            await Click(ed, .5, .9);
            Check(Hidden(1) == 3 && Hidden(3) == 3, "simboli nascosti fuori dalla riga attiva", $"{Hidden(1)} {Hidden(3)}");
            await Key(System.Windows.Input.Key.Up); await Key(System.Windows.Input.Key.Up);
            Check(Hidden(3) == 2 && Hidden(1) == 3, "sulla riga attiva si vede solo il titolo", $"{Hidden(1)} {Hidden(3)}");
            await Key(System.Windows.Input.Key.End); await Type("!");
            Check(Text.Contains("sotto **tre**!"), "si scrive nel punto giusto", Text);
            await Key(System.Windows.Input.Key.Home); await Key(System.Windows.Input.Key.Back);
            Check(Text.Contains("due**\n## sotto"), "Backspace a inizio riga", Text);
            ed.Select(ed.Text.IndexOf("ultima"), 6);
            await Key(System.Windows.Input.Key.H, ModifierKeys.Control);
            Check(Text.EndsWith("==ultima=="), "Ctrl+H evidenzia", Text);
            await Key(System.Windows.Input.Key.End); await Type(" ok"); await Key(System.Windows.Input.Key.Back); await Key(System.Windows.Input.Key.Back); await Key(System.Windows.Input.Key.Back);
            for (int i = 0; i < 3; i++) await Key(System.Windows.Input.Key.Back);
            Check(Text.EndsWith("\n==ult=="), "Backspace cancella le lettere, non i simboli", Text);
            for (int i = 0; i < 3; i++) await Key(System.Windows.Input.Key.Back);
            Check(!Text.Contains('='), "senza lettere spariscono anche i simboli", Text);
            await Key(System.Windows.Input.Key.H, ModifierKeys.Control); await Type("due parole"); await Key(System.Windows.Input.Key.H, ModifierKeys.Control); await Type(" fine");
            Check(Text.EndsWith("==due parole== fine"), "Ctrl+H acceso e spento mentre si scrive", Text);
            await Fresh(""); await Click(ed, .5, .5); await Type("vedi [[bol");
            Check(ed.SlashOpen, "[[ propone le note");
            await Key(System.Windows.Input.Key.Enter); await Type(" ok");
            Check(Text == "vedi [[Bollette]] ok", "Invio completa il link", Text);
            var at = ed.TextArea.TextView.GetVisualPosition(new ICSharpCode.AvalonEdit.TextViewPosition(1, 10), ICSharpCode.AvalonEdit.Rendering.VisualYPosition.LineMiddle);
            await CtrlClickAt(ed.TextArea.TextView, at);
            Check(title.Text == "Bollette", "Ctrl+clic apre la nota", title.Text);
            await Click(Item("Gabriele"));
        });

        await Group("barra di formattazione", async () =>
        {
            FrameworkElement Bar(string name) => All<Border>((FormatBar)w.FindName("Format")).First(b => System.Windows.Automation.AutomationProperties.GetName(b) == name);
            await Fresh("alfa beta\n\ngamma"); await Click(ed, .5, .9);
            ed.Select(ed.Text.IndexOf("beta"), 4);
            await Click(Bar("Grassetto")); Check(Text == "alfa **beta**\n\ngamma" && ed.TextArea.IsKeyboardFocused, "grassetto", Text);
            await Click(Bar("Corsivo")); Check(Text.StartsWith("alfa ***beta***"), "più corsivo", Text);
            await Click(Bar("Grassetto")); Check(Text.StartsWith("alfa *beta*\n"), "toglie solo il grassetto", Text);
            await Click(Bar("Pulisci formattazione")); Check(Text.StartsWith("alfa beta\n"), "pulisci", Text);
            await Click(Bar("Titolo")); await Click(Menu("Titolo 2")); await Type("X");
            Check(Text.StartsWith("## alfa beta") && Text.Contains('X') && ed.HeadingLevel == 2, "titolo dal menu, poi si scrive", Text);
            await Key(System.Windows.Input.Key.D0, ModifierKeys.Control); Check(!Text.Contains('#'), "Ctrl+0", Text);
            await Click(Bar("Elenco")); await Click(Menu("Cose da fare")); Check(Text.StartsWith("- [ ] "), "elenco dal menu", Text);
            await Fresh("riga"); await Click(ed, .5, .5); await Click(Bar("Tabella"));
            var cell = PresentationSource.CurrentSources.OfType<System.Windows.Interop.HwndSource>().Where(s => s.RootVisual != null && s.RootVisual != w).SelectMany(s => All<Border>(s.RootVisual)).First(b => b.IsVisible && b.Tag is (4, 2));
            await Click(cell); await Type("Nome");
            Check(Cells.Length == 8 && Cell(0, 0).Text == "Nome", "tabella 2×4 dalla griglia", Text);
            await Click(Bar("Grassetto")); Check(Cell(0, 0).Text == "**Nome**", "grassetto in una cella", Text);
            Check(Cell(0, 0).TextArea.TextView.VisualLines[0].Elements.Count(e => e.GetType().Name == "HiddenElement") == 2, "senza simboli visibili nella cella");
            await Key(System.Windows.Input.Key.End); await Type("!"); Check(Cell(0, 0).Text == "**Nome**!", "Fine esce dal grassetto", Cell(0, 0).Text);
            await Key(System.Windows.Input.Key.Escape); await Click(Bar("Vista")); await Click(Menu("Markdown"));
            Check(!All<TableView>(ed).Any(), "vista Markdown"); await Click(Bar("Vista")); await Click(Menu("Formattata"));
            Check(All<TableView>(ed).Any(), "vista formattata");
        });

        await Group("menu /", async () =>
        {
            await Fresh("");
            await Click(ed, .5, .5);
            await Type("/"); Check(ed.SlashOpen, "si apre");
            await Key(System.Windows.Input.Key.Down); await Key(System.Windows.Input.Key.Enter); await Type("T");
            Check(Text == "## T", "frecce e Invio", Text);
            await Type("\n/tab\n");
            await Type("Nome");
            Check(Cell(0, 0).Text == "Nome", "/tab crea la tabella e si scrive subito", Text);
            await Key(System.Windows.Input.Key.Escape); await Type("/cod\n"); await Type("x = 1");
            Check(Text.Contains("```\nx = 1\n```"), "/cod", Text);
            await Fresh(""); await Click(ed, .5, .5); await Type("/");
            var pop = PresentationSource.CurrentSources.OfType<System.Windows.Interop.HwndSource>().Where(s => s.RootVisual != null && s.RootVisual != w).SelectMany(s => All<TextBlock>(s.RootVisual)).First(t => t.Text == "Elenco puntato" && t.IsVisible);
            await Click(pop); await Type("voce");
            Check(Text == "- voce", "clic col mouse", Text);
            await Fresh(""); await Click(ed, .5, .5); await Type("/"); await Key(System.Windows.Input.Key.Escape);
            Check(!ed.SlashOpen && Text == "/", "Esc chiude", Text);
        });

        await Group("note e cartelle", async () =>
        {
            await Click(Item("Alessandro"));
            Check(title.Text == "Alessandro" && Text == "ciao", "clic su una nota", title.Text);
            await Key(System.Windows.Input.Key.N, ModifierKeys.Control);
            await Type("Compiti\ntesto compiti");
            Check(Tree.StartsWith("Scuola:Compiti,Gabriele") && w.CurrentNote!.Body == "testo compiti", "Ctrl+N, titolo, Invio, testo", Tree);
            await Key(System.Windows.Input.Key.N, ModifierKeys.Control | ModifierKeys.Shift);
            await Type("Lavoro\n");
            Check(Tree.EndsWith("|Lavoro:"), "nuova cartella", Tree);
            await Key(System.Windows.Input.Key.N, ModifierKeys.Control); await Type("Riunione");
            Check(Tree.EndsWith("|Lavoro:Riunione"), "nota nella cartella appena creata", Tree);
            await Drag(Item("Compiti"), Item("Casa"));
            Check(Tree.Contains("Casa:Compiti,Spesa"), "trascinare una nota in una cartella", Tree);
            await Drag(Item("Lavoro"), Item("Scuola"));
            Check(Tree.StartsWith("Lavoro:Riunione|Scuola"), "trascinare una cartella", Tree);
            await Click(Item("Casa")); await Key(System.Windows.Input.Key.R, ModifierKeys.Control); await Type("Casa mia\n");
            Check(Tree.Contains("|Casa mia:"), "Ctrl+R rinomina la cartella", Tree);
            await Click(Item("Riunione"), right: true);
            Shot("menu");
            await Click(Menu("Rinomina")); await Type("Riunione B");
            Check(Tree.StartsWith("Lavoro:Riunione B"), "clic destro → Rinomina", Tree);
            await Click(Item("Riunione B"), right: true);
            await Click(Menu("Elimina"));
            Check(Tree.StartsWith("Lavoro:|"), "clic destro → Elimina", Tree);
            await Click(All<Button>(w).First(b => (string?)b.Content?.ToString() == "Annulla"));
            Check(Tree.StartsWith("Lavoro:Riunione B|"), "Annulla", Tree);
            await Click(Item("Lavoro")); await Key(System.Windows.Input.Key.Delete);
            Check(!Tree.Contains("Lavoro"), "Canc elimina la cartella", Tree);
            Check(Disk.StartsWith("# Scuola\n\n## Gabriele") && Disk.Contains("# Casa mia\n\n## Compiti\n\ntesto compiti"), "tutto salvato nel file", Disk);
        });

        await Group("trascinamento con app occupata", async () =>
        {
            var folders = App.Store.Book.Folders;
            for (int i = 0; i < 4; i++)
            {
                var from = folders[0].Notes[0];
                var drag = Drag(Item(from.Title), Item(folders[1].Name));
                await Task.Delay(35); // the pointer is on its way: freeze the interface while the button goes down
                Thread.Sleep(150);
                await drag;
                Check(folders[1].Notes.Contains(from), "si sposta la nota premuta: " + from.Title, Tree);
                folders[1].Notes.Remove(from); folders[0].Notes.Remove(from); folders[0].Notes.Insert(0, from);
                w.RefreshTree();
                await Idle(300);
            }
        });

        await Group("ricerca e tag", async () =>
        {
            await Key(System.Windows.Input.Key.F, ModifierKeys.Control); await Type("luce");
            Check(tree.Items.Count == 1, "Ctrl+F filtra");
            await Key(System.Windows.Input.Key.Down);
            Check(title.Text == "Bollette", "Giù apre il risultato", title.Text);
            await Click(search); await Key(System.Windows.Input.Key.Escape);
            Check(tree.Items.Count == 2 && search.Text == "", "Esc azzera");
            await Click(All<TextBlock>((WrapPanel)w.FindName("TagPanel")).First(t => t.Text == "#urgente"));
            Check(tree.Items.Count == 1, "clic su un'etichetta");
            await Click(All<TextBlock>((WrapPanel)w.FindName("TagPanel")).First(t => t.Text == "#urgente"));
            Check(tree.Items.Count == 2, "secondo clic: tutte");
        });

        await Group("scorciatoie globali e finestra", async () =>
        {
            w.Close(); await Idle(150);
            Check(!w.IsVisible, "la X nasconde la finestra");
            await Key(System.Windows.Input.Key.U, ModifierKeys.Control | ModifierKeys.Alt, anyWindow: true);
            await Idle(300);
            await Type("Idraulico\nchiamare domani");
            Shot("rapida", Win<QuickWindow>());
            await Key(System.Windows.Input.Key.Enter, ModifierKeys.Control);
            Check(Disk.Contains("## Idraulico\n\nchiamare domani") && !app.Windows.OfType<QuickWindow>().Any(q => q.IsVisible), "nota rapida da finestra nascosta", Disk);
            await Key(System.Windows.Input.Key.U, ModifierKeys.Control | ModifierKeys.Alt, anyWindow: true);
            await Idle(300); await Type("bozza"); await Key(System.Windows.Input.Key.Escape);
            Check(!app.Windows.OfType<QuickWindow>().Any(q => q.IsVisible) && !Disk.Contains("bozza"), "Esc non salva");
            await Key(System.Windows.Input.Key.P, ModifierKeys.Control | ModifierKeys.Alt, anyWindow: true);
            await Idle(300);
            Check(w.IsVisible && w.IsActive, "la scorciatoia riapre la finestra");
        });

        await Group("impostazioni", async () =>
        {
            await Click(All<Button>(w).First(b => (string?)b.ToolTip == "Impostazioni"));
            var s = Win<SettingsWindow>();
            var key = All<TextBox>(s).First(t => t.Text == "Ctrl+Alt+U");
            await Click(key); await Key(System.Windows.Input.Key.Y, ModifierKeys.Control | ModifierKeys.Shift);
            Check(App.Settings.QuickKey == "Ctrl+Shift+Y" && key.Text == "Ctrl+Shift+Y", "cambiare scorciatoia", key.Text);
            await Click(All<ComboBox>(s).First()); await Key(System.Windows.Input.Key.Up); await Key(System.Windows.Input.Key.Enter);
            Check(!Theme.Dark, "tema chiaro"); Shot("impostazioni", s);
            await Key(System.Windows.Input.Key.Escape);
            Check(!app.Windows.OfType<SettingsWindow>().Any(), "Esc chiude");
            await Idle(200); Shot("chiaro");
            await Key(System.Windows.Input.Key.Y, ModifierKeys.Control | ModifierKeys.Shift); await Idle(300);
            Check(app.Windows.OfType<QuickWindow>().Any(q => q.IsVisible), "la scorciatoia nuova funziona");
            await Key(System.Windows.Input.Key.Escape);
        });

        await Group("icona vicino all'orologio", async () =>
        {
            var hidden = FindWindow(null, "SimpleNotes.Hidden");
            w.Close(); await Idle(150);
            SendMessage(hidden, 0x8001, 1, 0x202); await Idle(300);
            Check(w.IsVisible, "clic apre");
            SendMessage(hidden, 0x8001, 1, 0x205); await Idle(300);
            await Click(Menu("Nota rapida")); await Idle(300);
            Check(app.Windows.OfType<QuickWindow>().Any(q => q.IsVisible), "menu → Nota rapida");
            await Key(System.Windows.Input.Key.Escape);
            using var run = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true)!;
            var before = run.GetValue("SimpleNotes");
            try
            {
                Settings.AutoStart = true; Check(((string)run.GetValue("SimpleNotes")!).EndsWith("--tray"), "avvio con Windows attivato");
                Settings.AutoStart = false; Check(!Settings.AutoStart, "e disattivato");
            }
            finally { if (before != null) run.SetValue("SimpleNotes", before); }
        });
    }
}
