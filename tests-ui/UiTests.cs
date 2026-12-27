// Drives the real app with real mouse and keyboard, on throw-away notes.
// Run with: dotnet run --project tests-ui -c Release [-- veloce | group...]        (do not touch the PC meanwhile)
//   veloce      the short round, for every day: the groups in Quick
//   group...    the groups whose name contains one of these, for the part that has changed ("incolla" "tabella")
//   nothing     everything, before a release
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using PlainLeaf;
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
    static string[] only = []; // optional: run just the groups whose name contains one of these
    static readonly string[] Quick = ["scrittura", "tabella da tastiera", "note e cartelle", "ricerca e tag", "scorciatoie globali", "rinomina e link", "immagini", "esportazione", "chiusura"];
    static readonly bool reopen = Environment.GetEnvironmentVariable("PLAINLEAF_REOPEN") == "1"; // second start, on what the first one left
    const string Sample = "# Scuola\n\n## Gabriele\n\n#mate testo\n\n## Alessandro\n\nciao\n\n# Casa\n\n## Spesa\n\n- [ ] latte\n- [ ] pane\n\n## Bollette\n\n#urgente luce\n";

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

    public static IEnumerable<T> All<T>(DependencyObject o) where T : DependencyObject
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
    static ListBox list => (ListBox)w.FindName("NoteList");
    static string[] Listed => list.Items.Cast<NoteItem>().Select(i => i.Note.Title).ToArray();
    /// <summary>A folder, or a note: when it is of another folder all the notes are listed.</summary>
    static FrameworkElement Item(string name)
    {
        if (Seen() is { } seen) return seen;
        ShowAll();
        return Seen() ?? throw new Exception("non si vede: " + name);
        FrameworkElement? Seen() => All<TextBlock>(tree).Concat(All<TextBlock>(list)).FirstOrDefault(t => t.Text == name);
    }
    static void ShowAll()
    {
        ((Grid)w.FindName("ViewsSwitch")).Children[0].RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
        w.UpdateLayout();
    }
    static string Tree => string.Join("|", App.Store.Book.In(Zone.Active).Select(f => f.Name + ":" + string.Join(",", f.Notes.Select(n => n.Title))));
    static string Grid_ => string.Join("/", Text.Split('\n').Where(l => l.StartsWith('|')).Select(l => string.Join(",", l.Trim('|').Split('|').Select(c => c.Trim() is var s && s.Trim('-', ':') == "" && s != "" ? "---" : s))));
    static T Win<T>() where T : Window => app.Windows.OfType<T>().First(x => x.IsVisible);
    /// <summary>A command of the open menus; inside: of this submenu.</summary>
    static MenuItem Menu(string header, string? inside = null)
    {
        var found = FindMenu(header, inside);
        if (found.FontFamily.Source?.Contains("Icons") == true) throw new Exception("voce scritta con le icone: " + header);
        return found;
    }
    static MenuItem FindMenu(string header, string? inside) => PresentationSource.CurrentSources.OfType<System.Windows.Interop.HwndSource>()
        .Where(s => s.RootVisual != null).SelectMany(s => All<MenuItem>(s.RootVisual)).First(m => (string)m.Header == header && m.IsVisible && (inside == null || m.Parent is MenuItem p && (string)p.Header == inside));

    static async Task Fresh(string body)
    {
        w.CurrentNote!.Body = body;
        ed.SetText(body);
        await Idle(120);
    }

    static async Task Group(string name, Func<Task> body)
    {
        if (only.Length > 0 && !only.Any(name.Contains)) return;
        Console.WriteLine("— " + name);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        try { await body(); Console.WriteLine($"      {clock.Elapsed.TotalSeconds:0} s"); }
        catch (Interrupted) { throw; }
        catch (Exception e) { Check(false, name + ": " + e.GetType().Name + " " + e.Message, e.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("UiTests.cs"))?.Trim()); }
    }

    [STAThread]
    static int Main(string[] args)
    {
        if (args is ["modifica", ..]) return TypistTests.Run(args[1..]);
        only = args is ["veloce"] ? Quick : args;
        string? home = Settings.TestHome;
        if (home == null) // Settings reads it once: restart with a private folder
        {
            var psi = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!, args) { UseShellExecute = false };
            psi.Environment["PLAINLEAF_HOME"] = Directory.CreateTempSubdirectory("pl-ui").FullName;
            using var p = System.Diagnostics.Process.Start(psi)!;
            p.WaitForExit();
            if (p.ExitCode != 0 || only.Length > 0) return p.ExitCode;
            psi.Environment["PLAINLEAF_REOPEN"] = "1";
            using var again = System.Diagnostics.Process.Start(psi)!;
            again.WaitForExit();
            return again.ExitCode;
        }
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        shots = Path.Combine(AppContext.BaseDirectory, "shots");
        Directory.CreateDirectory(shots);
        file = Path.Combine(home, "PlainLeaf", "Note.md");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        if (!reopen) File.WriteAllText(file, Sample);
        if (!reopen) File.WriteAllText(Path.Combine(home, "settings.json"), $$"""{"File":"{{file.Replace("\\", "\\\\")}}","Theme":"scuro","Language":"it","QuickKey":"Ctrl+Alt+U","OpenKey":"Ctrl+Alt+P","StayInTray":true,"Window":[80,60,1000,680,260]}""");

        for (int i = 0; IdleMs() < 3000; i++)
        {
            if (i == 0) Console.WriteLine("Aspetto che mouse e tastiera siano fermi…");
            if (i > 250) { Console.WriteLine("PC in uso: collaudo non eseguito."); return 2; }
            Thread.Sleep(200);
        }
        app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += async (_, _) =>
        {
            try
            {
                await Start();
                if (only is ["store", ..]) await StoreShots.Run(app, file, Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "store", "images"), only is [_, "guide"]);
                else await Run();
            }
            catch (Exception e) { Check(false, "INTERROTTO: " + e.Message, e is Interrupted ? null : e.ToString()); }
            if (ok + failed == 0 && only is not ["store", ..]) Check(false, "nessun gruppo con questo nome: " + string.Join(", ", only));
            Console.WriteLine($"{ok} ok, {failed} falliti");
            App.Current.Quit();
        };
        app.Run();
        return failed;
    }

    static void Bind()
    {
        w = app.Windows.OfType<MainWindow>().First();
        ed = (NoteEditor)w.FindName("Editor");
        tree = (TreeView)w.FindName("Tree");
        title = (TextBox)w.FindName("TitleBox");
        search = (TextBox)w.FindName("Search");
        w.Topmost = true;
    }

    static async Task Start()
    {
        app.Begin(false);
        Bind();
        await Idle(500);
        await Surface(w, new Point(620, 5));
        await ClickAt(w, new Point(620, 5)); // takes the foreground, wherever the test was started from
    }

    static async Task Run()
    {

        if (reopen)
        {
            Console.WriteLine("— riapertura");
            Check(title.Text == "Bollette", "torna all'ultima nota", title.Text);
            Check(Text.Contains("ultima frase"), "testo conservato", Text);
            Check(!Theme.Dark, "tema conservato");
            Check(w.WindowState == WindowState.Maximized, "si riapre a schermo intero", w.WindowState + "");
            w.WindowState = WindowState.Normal; await Idle(300);
            Check(Math.Abs(w.Width - 1000) < 2 && Math.Abs(w.Height - 680) < 2, "e torna alla misura di prima", $"{w.Width}x{w.Height}");
            w.WindowState = WindowState.Maximized; await Idle(200); w.WindowState = WindowState.Minimized; await Idle(300);
            app.ShowMain(); await Idle(300);
            Check(w.WindowState == WindowState.Maximized, "da ridotta a icona torna a schermo intero", w.WindowState + "");
            await Click(All<Button>(w).First(b => (string?)b.ToolTip == L.T("Impostazioni")));
            var stay = All<CheckBox>(Win<SettingsWindow>()).Last();
            Shot("chiusura", Win<SettingsWindow>());
            await Click(stay); Check(!App.Settings.StayInTray, "opzione: la X chiude");
            await Key(System.Windows.Input.Key.Escape);
            await Click(ed, .5, .5); await Key(System.Windows.Input.Key.End, ModifierKeys.Control); await Type(" prima della X"); Check(Text.Contains("prima della X"), "scritto prima della X", Text);
            app.Exit += (_, _) => { Check(File.ReadAllText(App.Settings.File).Contains("prima della X"), "la X salva e chiude l'app", File.ReadAllText(App.Settings.File)); Console.WriteLine($"{ok} ok, {failed} falliti"); };
            w.Close(); await Idle(3000);
            Check(false, "la X non ha chiuso l'app");
            return;
        }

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
            await Fresh("| A | B | C |\n| --- | --- | --- |\n| 1 | 2 | 3 |\n| 4 | 5 | 6 |");
            string Shown() => string.Join(",", Cells.Select(c => c.Text));
            await Click(Cell(1, 1)); await Click(TableButton("+ riga")); await Type("r");
            Check(Shown() == "A,B,C,1,2,3,,r,,4,5,6" && Grid_ == "A,B,C/---,---,---/1,2,3/,r,/4,5,6", "+ riga in mezzo: ogni testo resta al suo posto", Shown() + "  " + Grid_);
            await Click(Cell(3, 0)); await Click(TableButton("+ colonna")); await Type("k");
            Check(Shown() == "A,k,B,C,1,,2,3,,,r,,4,,5,6", "+ colonna in mezzo", Shown() + "  " + Grid_);
            await Click(Cell(1, 2)); await Click(TableButton("− riga"));
            Check(Shown() == "A,k,B,C,,,r,,4,,5,6", "− riga in mezzo", Shown());
            await Click(Cell(2, 0)); await Click(TableButton("− colonna")); await Click(Cell(2, 1)); await Type("x");
            Check(Shown().StartsWith("k,B,C,,r,,") && Grid_.EndsWith("/,5x,6") , "− colonna in mezzo, e si scrive nella cella giusta", Shown() + "  " + Grid_);
            await Fresh("prima\n\n| A | B |\n| --- | --- |\n|  | vuota |\n\ndopo");
            await Click(Cell(1, 1));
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
            // A note made of a table only.
            const string Only = "| A | B |\n| --- | --- |\n| 1 | 2 |";
            double CaretTop() => ed.TextArea.Caret.CalculateCaretRectangle().Top;
            await Fresh(Only); ed.CaretOffset = 0; ed.TextArea.Focus(); await Idle(100); Shot("solo-tabella");
            Check(CaretTop() < 20, "prima della tabella il cursore si vede in alto", CaretTop() + "");
            await Key(System.Windows.Input.Key.Down); await Type("G"); Check(Cell(0, 0).Text == "G", "Giù entra nella tabella", Text);
            await Key(System.Windows.Input.Key.Down); await Key(System.Windows.Input.Key.Down); await Type("sotto");
            Check(Text.EndsWith("|\n\nsotto"), "Giù dall'ultima riga esce sotto", Text);
            foreach (double y in new[] { .5, .95 })
            {
                await Fresh(Only); await Click(ed, .3, y); await Idle(100); if (y == .5) Shot("sotto-tabella");
                Check(CaretTop() > Table.GridHeight, "clic sotto la tabella: il cursore è sotto", CaretTop() + "");
                await Type("uno\ndue"); Check(Text == Only + "\n\nuno\ndue", "e si scrive sotto, anche con Invio", Text);
            }
            await Fresh(Only); await Click(ed, .95, (Table.GridHeight + 18) / ed.ActualHeight); await Type("x"); Check(Text == Only + "\n\nx", "clic subito sotto, accanto ai comandi", Text);
            await Fresh(Only); ed.CaretOffset = Only.Length; ed.TextArea.Focus(); await Key(System.Windows.Input.Key.Down); await Type("x"); Check(Text == Only + "\n\nx", "dalla fine della tabella Giù va sotto", Text);
            await Fresh(Only); ed.CaretOffset = Only.Length; ed.TextArea.Focus(); await Key(System.Windows.Input.Key.Up); await Type("k"); Check(Cell(1, 0).Text == "k", "e Su entra nell'ultima riga", Text);
        });

        await Group("più celle insieme", async () =>
        {
            const ModifierKeys Ctrl = ModifierKeys.Control;
            string old = Clipboard.ContainsText() ? Clipboard.GetText() : "";
            const string Start = "| A | B | C |\n| --- | --- | --- |\n| 1 | 2 | 3 |\n| 4 | 5 |  |";
            await Fresh(Start);
            await Click(Cell(1, 0)); await Key(System.Windows.Input.Key.A, Ctrl); Check(!Table.Many, "Ctrl+A: prima la cella");
            await Key(System.Windows.Input.Key.A, Ctrl); Check(Table.Many, "di nuovo: tutta la tabella"); Shot("celle");
            await Key(System.Windows.Input.Key.B, Ctrl); Check(Grid_ == "**A**,**B**,**C**/---,---,---/**1**,**2**,**3**/**4**,**5**,", "grassetto a tutte", Grid_);
            await Key(System.Windows.Input.Key.Z, Ctrl); Check(Grid_ == "A,B,C/---,---,---/1,2,3/4,5,", "un solo Ctrl+Z", Grid_);
            await Key(System.Windows.Input.Key.Y, Ctrl); Check(Grid_.StartsWith("**A**"), "Ctrl+Y", Grid_);
            await Key(System.Windows.Input.Key.B, Ctrl); Check(Grid_ == "A,B,C/---,---,---/1,2,3/4,5,", "lo toglie a tutte", Grid_);
            await Drag(Cell(1, 1), Cell(2, 0)); Check(Table.Many && Cells.All(c => c.SelectionLength == 0), "trascinando si scelgono le celle");
            await Key(System.Windows.Input.Key.I, Ctrl); Check(Grid_ == "A,B,C/---,---,---/*1*,*2*,3/*4*,*5*,", "corsivo a quattro celle", Grid_);
            await Move(Screen(Cell(0, 2), 5, 5)); Check(Cells.All(c => c.SelectionLength == 0), "dopo, il mouse non seleziona altro");
            await Key(System.Windows.Input.Key.C, Ctrl); Check(Clipboard.GetText().Replace("\r", "") == "1\t2\n4\t5", "copia per Excel", Clipboard.GetText());
            await Key(System.Windows.Input.Key.Delete); Check(Grid_ == "A,B,C/---,---,---/,,3/,,", "Canc svuota", Grid_);
            await Click(Cell(1, 1)); await Key(System.Windows.Input.Key.V, Ctrl); Check(Grid_ == "A,B,C/---,---,---/,*1*,*2*/,*4*,*5*", "incolla con i formati", Grid_);
            await Click(Cell(1, 1)); await Type("x"); Check(!Table.Many && Cell(1, 1).Text.Contains('x'), "un clic torna a una cella", Grid_);
            await Fresh(Start); await Click(TableButton("Seleziona tutto")); await Click(All<Border>((FormatBar)w.FindName("Format")).First(b => System.Windows.Automation.AutomationProperties.GetName(b) == "Colore dell'evidenziatore"));
            await Key(System.Windows.Input.Key.Down); await Key(System.Windows.Input.Key.Down); await Key(System.Windows.Input.Key.Enter); await Idle(150);
            Check(Grid_ == "==🟢A==,==🟢B==,==🟢C==/---,---,---/==🟢1==,==🟢2==,==🟢3==/==🟢4==,==🟢5==,", "colore a tutta la tabella", Grid_);
            await Key(System.Windows.Input.Key.Escape); Check(!Table.Many && Cell(0, 0).IsKeyboardFocusWithin, "Esc lascia la scelta");
            await Fresh(Start); await Drag(Cell(1, 0), Cell(2, 0)); await Click(TableButton("− riga")); Check(Grid_ == "A,B,C/---,---,---", "− riga: tutte quelle scelte", Grid_);
            // The right click on a selected text: on its letters, and on the empty part of the cell around them.
            await Fresh("| Nome | Nota |\n| --- | --: |\n| parola | molto più lunga della prima colonna |\n| due | tre |");
            foreach (var (what, r, c, x, y) in new[] { ("sulle lettere", 1, 0, .2, .5), ("sul margine", 1, 0, -.04, .5), ("sul lato vuoto", 2, 1, -2.0, .5) })
            {
                Clipboard.SetText("prima");
                await Click(Cell(r, c), c == 0 ? .1 : .5, times: 2); string chosen = Cell(r, c).SelectedText;
                await Click(Cell(r, c), x, y, right: true); await Idle(200);
                Check(chosen != "" && Menu("Copia").IsEnabled && Menu("Taglia").IsEnabled, "clic destro " + what + ": Copia è attiva", $"«{chosen}» → «{Cell(r, c).SelectedText}»"); if (r == 1) Shot("menu-cella");
                if (Menu("Copia").IsEnabled) await Click(Menu("Copia")); else await Key(System.Windows.Input.Key.Escape);
                await Idle(100); Check(Clipboard.GetText() == chosen, "copia " + what, Clipboard.GetText());
            }
            await Drag(Cell(1, 0), Cell(2, 0)); await Click(Cell(1, 0), -.04, .5, right: true); await Idle(200);
            Check(Table.Many && Menu("Copia").IsEnabled, "clic destro su più celle"); await Click(Menu("Copia")); await Idle(100); Check(Clipboard.GetText().Replace("\r", "") == "parola\ndue", "copia più celle", Clipboard.GetText());
            App.Settings.Marker = "";
            if (old != "") Clipboard.SetText(old); else Clipboard.Clear();
            // Ctrl+Z from inside the table, also for what was done with its buttons.
            const string Before = "A,B,C/---,---,---/1,2,3/4,5,";
            async Task Back(int times, ModifierKeys mod = Ctrl) { for (int i = 0; i < times; i++) await Key(System.Windows.Input.Key.Z, mod); }
            foreach (string button in new[] { "− colonna", "− riga", "+ colonna", "+ riga" })
            {
                await Fresh(Start); await Click(Cell(1, 1)); await Click(TableButton(button)); string after = Grid_;
                await Back(1); Check(after != Before && Grid_ == Before && Table.FocusedCell != null, button + ": Ctrl+Z", after + "  " + Grid_);
                await Key(System.Windows.Input.Key.Y, Ctrl); Check(Grid_ == after && Table.FocusedCell != null, button + ": Ctrl+Y", Grid_);
            }
            await Fresh(Start); await Click(Cell(1, 1)); await Click(TableButton("− colonna")); await Click(TableButton("− colonna")); await Back(2); Check(Grid_ == Before, "due colonne tolte, due Ctrl+Z", Grid_);
            await Fresh(Start); await Click(Cell(1, 0)); await Type("xy"); await Click(Cell(1, 1)); await Click(TableButton("− colonna")); await Back(1); Check(Grid_.Contains("xy") && Grid_.StartsWith("A,B,C"), "prima torna la colonna", Grid_);
            await Back(3); Check(Grid_ == Before, "poi si annulla ciò che era scritto, senza andare avanti e indietro", Grid_);
            await Fresh(Start.Replace("| 1 |", "| parola |")); await Click(Cell(1, 0)); Cell(1, 0).CaretOffset = 3; await Type("z"); await Back(1); await Type("k"); Check(Grid_.Contains("parkola"), "dopo Ctrl+Z il cursore resta al suo posto", Grid_);
            await Fresh("testo"); ed.Document.Insert(5, "\n\n| A | B |\n| --- | --- |"); await Idle(100);
            if (All<TableView>(ed).Any()) { Table.FocusCell(0, 0); await Idle(50); await Back(1); await Type("q"); Check(!All<TableView>(ed).Any() && Text.Contains('q'), "annullare la tabella stessa riporta nel testo", Text); }
            else Check(false, "tabella inserita", Text);
            var heading = All<Border>((FormatBar)w.FindName("Format")).First(b => System.Windows.Automation.AutomationProperties.GetName(b) == "Titolo");
            await Fresh("testo\n\n" + Start); await Click(Cell(1, 0)); Check(heading.Opacity < .5, "in una cella il titolo è spento"); Shot("cella");
            await Click(ed, .3, .02); Check(heading.Opacity == 1, "fuori si riaccende");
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

        await Group("finestra stretta", async () =>
        {
            await Fresh(string.Join("\n\n", Enumerable.Repeat("un testo abbastanza lungo da andare a capo più volte, per vedere dove finisce la riga rispetto alla barra che scorre sul lato destro della nota aperta, senza finirci sotto", 20))); await Idle(300);
            var scroll = All<System.Windows.Controls.Primitives.ScrollBar>(ed).First(b => b.IsVisible && b.Orientation == Orientation.Vertical);
            double gap = scroll.TranslatePoint(new Point(0, 0), ed).X - ed.TextArea.TextView.TranslatePoint(new Point(ed.TextArea.TextView.ActualWidth, 0), ed).X;
            Shot("barra-scorrimento"); Check(gap is >= 2 and < 20, "il testo non finisce sotto la barra di scorrimento", $"{gap}");
            var bar = (FormatBar)w.FindName("Format");
            var side = ((Grid)w.Content).ColumnDefinitions[2];
            bool OneRow() => bar.ActualHeight < 40 && bar.Children.OfType<Border>().All(b => b.TranslatePoint(new Point(b.ActualWidth, 0), w).X <= w.ActualWidth);
            await Fresh("| a | b |\n| --- | --- |\n| x | y |");
            var (width, height, chosen) = (w.Width, w.Height, side.ActualWidth);
            Check(OneRow(), "barra su una riga nella misura normale", $"{bar.ActualHeight}");
            w.Width = 850; await Idle(200); Check(OneRow(), "a 850", $"{bar.ActualHeight}");
            (w.Width, w.Height) = (300, 200); await Idle(300);
            Check(OneRow() && w.ActualWidth < 768 && side.ActualWidth >= 116, "alla misura minima, che sta in mezzo schermo", $"{w.ActualWidth}x{w.ActualHeight}, barra {bar.ActualHeight}, lato {side.ActualWidth}");
            Check(w.ActualHeight >= 420, "altezza minima", $"{w.ActualHeight}");
            await Click(Cell(1, 0)); Shot("minima");
            Check(((UIElement)w.FindName("FileButton")).IsVisible && All<Button>(w).Any(b => b.IsVisible && (string?)b.ToolTip == L.T("Impostazioni")), "file e impostazioni restano a portata");
            await Click((FrameworkElement)w.FindName("RecentButton")); await Idle(200); Shot("menu-recenti", (FrameworkElement)VisualTreeHelper.GetParent(Menu("Copia altrove…")));
            Check(Menu("Rinomina").IsVisible && Menu(Path.GetFileNameWithoutExtension(file)).IsChecked, "senza linguette, i file sono in un pulsante"); await Key(System.Windows.Input.Key.Escape);
            (w.Width, w.Height) = (width, height); await Idle(200);
            Check(Math.Abs(side.ActualWidth - chosen) < 1, "la barra laterale riprende la sua larghezza", $"{side.ActualWidth}");
            side.Width = new GridLength(480); await Idle(200); Check(OneRow(), "allargandola, cede prima del testo", $"{side.ActualWidth}, barra {bar.ActualHeight}"); Shot("lato-largo");
            side.Width = new GridLength(chosen); await Idle(200);
        });

        await Group("finestra a schermo intero", async () =>
        {
            await Fresh("| a | b |\n| --- | --- |\n| " + string.Join(" ", Enumerable.Repeat("parola", 60)) + " | c |\n\n" + string.Join(" ", Enumerable.Repeat("parola", 120)));
            double grid = Table.ActualWidth;
            w.WindowState = WindowState.Maximized; await Idle(500);
            var view = ed.TextArea.TextView;
            double right = view.TranslatePoint(new Point(view.ActualWidth, 0), w).X, left = view.TranslatePoint(new Point(0, 0), w).X;
            Shot("schermo-intero");
            Check(w.ActualWidth - right < 60 && left < 520, "la nota usa tutta la larghezza", $"{left}-{right} di {w.ActualWidth}");
            Check(Table.ActualWidth > grid + 100, "la tabella si allarga", $"{grid} → {Table.ActualWidth}");
            w.WindowState = WindowState.Normal; await Idle(500);
            Check(Table.ActualWidth <= view.ActualWidth + 1, "e torna stretta", $"{Table.ActualWidth} > {view.ActualWidth}");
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
            Check(Hidden(3) == 3 && Hidden(1) == 3, "nascosti anche sulla riga attiva", $"{Hidden(1)} {Hidden(3)}");
            await Key(System.Windows.Input.Key.End); await Type("!");
            Check(Text.Contains("sotto **tre**!"), "si scrive nel punto giusto", Text);
            await Key(System.Windows.Input.Key.Home); await Key(System.Windows.Input.Key.Back);
            Check(Text.Contains("due**\n## sotto"), "Backspace a inizio riga", Text);
            async Task Head(string from, string expected, string what, params System.Windows.Input.Key[] keys)
            {
                await Fresh(from); await Click(ed, .5, .9);
                ed.CaretOffset = ed.Text.IndexOf("Due") is >= 0 and var i ? i : ed.Text.Length;
                foreach (var k in keys) await Key(k);
                await Type("x");
                Check(Text == expected, "titolo, " + what, Text);
            }
            const System.Windows.Input.Key Home = System.Windows.Input.Key.Home, Left = System.Windows.Input.Key.Left, Right = System.Windows.Input.Key.Right, Up = System.Windows.Input.Key.Up,
                Back = System.Windows.Input.Key.Back, Del = System.Windows.Input.Key.Delete, Enter = System.Windows.Input.Key.Enter, End = System.Windows.Input.Key.End;
            await Head("uno\n## Due", "uno\n## xDue", "si scrive a inizio riga", Home);
            await Head("uno\n## Due", "unox\n## Due", "Sinistra va alla riga sopra", Left);
            await Head("uno\n## Due", "uno\n## xDue", "Destra torna all'inizio", Left, Right);
            await Head("uno\n## Due", "unoxDue", "Backspace unisce alla riga sopra", Back);
            await Head("## Due", "xDue", "Backspace sulla prima riga: testo normale", Back);
            await Head("uno\n## Due", "unoxDue", "Canc dalla riga sopra", Left, Del);
            await Head("\n## Due", "## xDue", "Canc su una riga vuota sopra", Up, Del);
            await Head("uno\n## Due", "uno\n## xue", "Canc a inizio riga", Home, Del);
            await Head("uno\n## Due", "uno\n\n## xDue", "Invio a inizio riga", Enter);
            await Head("uno\n## Due", "uno\n## Due\nx", "Invio alla fine", End, Enter);
            await Head("## **Due**", "**xDue**", "Backspace prima del grassetto", Back);
            await Head("uno\n## ", "uno\nx", "Invio su un titolo vuoto", Enter);
            await Fresh("uno\n## Due"); await Click(ed, .5, .9);
            ed.Select(4, 6); await Key(System.Windows.Input.Key.B, ModifierKeys.Control);
            Check(Text == "uno\n## **Due**", "grassetto su tutta la riga del titolo", Text);
            ed.Select(4, ed.Text.Length - 4); await Type("Tre");
            Check(Text == "uno\n## **Tre**", "scrivere sopra il titolo selezionato: resta com'era", Text);
            await Key(Left, ModifierKeys.Shift); await Key(Home); await Key(Left, ModifierKeys.Shift); await Key(Del);
            Check(Text == "uno**Tre**", "Maiusc+Sinistra seleziona anche l'a capo", Text);
            await Fresh("uno\n## Due"); await Click(ed, .5, .9); await Key(Home); await Key(Back, ModifierKeys.Shift);
            Check(Text == "unoDue", "Maiusc+Backspace come Backspace", Text);
            await Fresh("- voce"); await Click(ed, .5, .5); await Key(End);
            Check(ed.TextArea.TextView.GetVisualLine(1)!.Elements.Any(e => e.GetType().Name == "FormattedTextElement"), "il pallino resta anche sulla riga attiva");
            await Fresh("#### Accesso:\n`nome`\n\n- voce"); await Click(ed, .5, .9); ed.CaretOffset = 8; await Idle(200); Shot("titolo-attivo");
            await Fresh("# Uno **due**\n## sotto **tre**!\n\nultima"); await Click(ed, .5, .9);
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

        await Group("link con un clic", async () =>
        {
            var view = ed.TextArea.TextView;
            Point Letter(int line, int col, double right = 3) => view.GetVisualPosition(new ICSharpCode.AvalonEdit.TextViewPosition(line, col), ICSharpCode.AvalonEdit.Rendering.VisualYPosition.LineMiddle) + new Vector(right, 0);
            async Task Open(string body) { await Click(Item("Gabriele")); await Fresh(body); ed.TextArea.Focus(); ed.CaretOffset = ed.Text.Length; await Idle(120); }
            Cursor? Pointer() { var e = new QueryCursorEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.QueryCursorEvent }; view.RaiseEvent(e); return e.Cursor; }

            await Open("vedi [[Bollette]] ora\nfine"); await Move(Screen(view, Letter(1, 10).X, Letter(1, 10).Y)); Check(Pointer() == Cursors.Hand, "manina sul link");
            await Move(Screen(view, Letter(1, 2).X, Letter(1, 2).Y)); Check(Pointer() != Cursors.Hand, "ma non sul testo vicino");
            await ClickAt(view, Letter(1, 10)); Check(title.Text == "Bollette", "un clic apre la nota", title.Text);
            await Open("vedi [[Bollette]]\nfine"); await ClickAt(view, Letter(1, 18, 60)); await Type("!"); Check(title.Text == "Gabriele" && Text == "vedi [[Bollette]]!\nfine", "a destra del link si scrive", Text);
            await ClickAt(view, Letter(1, 10)); Check(title.Text == "Bollette", "si apre anche dalla riga che si sta scrivendo", title.Text);
            await Open("vedi [[Bollette]]"); await Key(System.Windows.Input.Key.Left); await Key(System.Windows.Input.Key.Left); await Key(System.Windows.Input.Key.Left); await ClickAt(view, Letter(1, 10)); Check(title.Text == "Gabriele", "col cursore dentro il link il clic sposta il cursore", title.Text);
            await Open("**vai [[Bollette|qui]]**\nfine"); await ClickAt(view, Letter(1, 18)); Check(title.Text == "Bollette", "con un nome suo, dentro il grassetto", title.Text);
            await Open("| a | b |\n| --- | --- |\n| [[Bollette]] | x |\n\nfine"); await Click(Cell(1, 0), .15); Check(title.Text == "Bollette", "in una cella", title.Text);

            await Open("vedi "); await Click(Tool("Link a una nota")); Check(ed.SlashOpen && Text == "vedi [[", "il pulsante propone le note", Text); Shot("link-nota");
            await Type("bol\n"); Check(Text == "vedi [[Bollette]]", "e Invio la collega", Text);
            await Open("vedi qui ora"); ed.Select(5, 3); await Key(System.Windows.Input.Key.K, ModifierKeys.Control | ModifierKeys.Shift); await Type("bol\n"); Check(Text == "vedi [[Bollette|qui]] ora", "le parole scelte restano il testo del link", Text);
            await Open("vedi qui ora"); ed.Select(5, 3); await Click(Tool("Link a una nota")); await Key(System.Windows.Input.Key.Escape); Check(Text == "vedi qui ora", "Esc le lascia come prima", Text);
            await Open("| a | b |\n| --- | --- |\n| x | y |"); await Click(Cell(1, 0)); await Click(Tool("Link a una nota")); await Type("bol\n"); Check(Cell(1, 0).Text.Contains("[[Bollette]]"), "anche in una cella", Cell(1, 0).Text);
            await Click(Item("Gabriele")); await Fresh("#mate testo");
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
            await Key(System.Windows.Input.Key.A, ModifierKeys.Control); await Click(Bar("Grassetto")); Check(Cell(0, 0).Text == "**Nome**", "grassetto in una cella", Text);
            Check(Cell(0, 0).TextArea.TextView.VisualLines[0].Elements.Count(e => e.GetType().Name == "HiddenElement") == 2, "senza simboli visibili nella cella");
            await Key(System.Windows.Input.Key.End); await Type("!"); Check(Cell(0, 0).Text == "**Nome**!", "Fine esce dal grassetto", Cell(0, 0).Text);
            await Key(System.Windows.Input.Key.Escape); await Click(Bar("Markdown"));
            Check(!All<TableView>(ed).Any(), "vista Markdown"); Shot("vista"); await Click(Bar("Markdown"));
            Check(All<TableView>(ed).Any(), "vista formattata");
        });

        await Group("colori evidenziatore", async () =>
        {
            FrameworkElement Tool(string name) => All<Border>((FormatBar)w.FindName("Format")).First(b => System.Windows.Automation.AutomationProperties.GetName(b) == name);
            async Task Pick(int down) // from the arrow next to the highlighter
            {
                await Click(Tool("Colore dell'evidenziatore"));
                for (int i = 0; i < down; i++) await Key(System.Windows.Input.Key.Down);
                await Key(System.Windows.Input.Key.Enter); await Idle(100);
            }
            const ModifierKeys Ctrl = ModifierKeys.Control;
            await Fresh("uno due tre"); ed.Select(4, 3); await Pick(2);
            Check(Text == "uno ==🟢due== tre", "verde dal menu", Text);
            await Type("X"); Check(Text == "uno ==🟢X== tre", "si scrive nel colore", Text);
            await Fresh("alfa beta"); ed.Select(5, 4); await Key(System.Windows.Input.Key.H, Ctrl);
            Check(Text == "alfa ==🟢beta==", "Ctrl+H ricorda il colore", Text);
            await Key(System.Windows.Input.Key.H, Ctrl); Check(Text == "alfa beta", "e lo toglie", Text);
            await Fresh("==uno due tre=="); ed.Select(6, 3); await Pick(4);
            Check(Text == "==uno== ==🔴due== ==tre==", "altro colore a una sola parola", Text);
            ed.CaretOffset = Text.IndexOf("ue=="); await Pick(5); Check(Text == "==uno== ==🟣due== ==tre==", "cursore dentro: cambia tutto il pezzo", Text);
            Shot("evidenziatori");
            ed.SelectAll(); await Pick(3); Check(Text == "==🔵uno due tre==", "più pezzi diventano uno", Text);
            await Pick(6); Check(Text == "uno due tre", "togli evidenziazione", Text);
            await Fresh("- uno\n- due"); ed.SelectAll(); await Pick(2); Check(Text == "- ==🟢uno==\n- ==🟢due==", "più righe", Text);
            await Fresh("a ==🟢bc== d"); ed.CaretOffset = 8; ed.TextArea.Focus(); await Key(System.Windows.Input.Key.Back); await Key(System.Windows.Input.Key.Back);
            Check(Text == "a  d", "cancellate le lettere, spariscono segni e pallino", Text);
            await Fresh(""); await Click(ed, .5, .5); await Key(System.Windows.Input.Key.H, Ctrl); await Type("ab\nc"); Check(Text == "==🟢ab==\nc", "pallino e poi si scrive", Text);
            await Fresh("| a | b |\n| --- | --- |\n| x | y |"); await Click(Cell(1, 0)); await Key(System.Windows.Input.Key.A, Ctrl); await Pick(3); Check(Cell(1, 0).Text == "==🔵x==", "in una cella", Cell(1, 0).Text);
            await Fresh("solo testo"); ed.Select(0, 4); await Pick(1); Check(Text == "==solo== testo", "giallo, senza pallino", Text);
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
            await Type("\n"); Check(Application.Current.Windows.OfType<Notice>().Any(n => n.IsVisible), "senza nome il riquadro resta aperto");
            await Type("Lavoro\n");
            Check(Tree.EndsWith("|Lavoro:"), "nuova cartella", Tree);
            await Key(System.Windows.Input.Key.N, ModifierKeys.Control); await Type("Riunione");
            Check(Tree.EndsWith("|Lavoro:Riunione"), "nota nella cartella appena creata", Tree);
            await Drag(Item("Compiti"), Item("Casa"));
            Check(Tree.Contains("Casa:Compiti,Spesa"), "trascinare una nota in una cartella", Tree);
            await Drag(Item("Lavoro"), Item("Scuola"), .1);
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
            ShowAll();
            bool Whole() => Listed.Length == App.Store.Book.NotesIn(Zone.Active).Count();
            await Key(System.Windows.Input.Key.F, ModifierKeys.Control); await Type("luce");
            Check(Listed is ["Bollette"], "Ctrl+F filtra", string.Join(",", Listed));
            await Key(System.Windows.Input.Key.Down);
            Check(title.Text == "Bollette", "Giù apre il risultato", title.Text);
            await Click(search); await Key(System.Windows.Input.Key.Escape);
            Check(Whole() && search.Text == "", "Esc azzera");
            await Click(search); await Type("luce"); await Click((FrameworkElement)w.FindName("SearchClear"));
            Check(Whole() && search.Text == "" && search.IsKeyboardFocused && !((UIElement)w.FindName("SearchClear")).IsVisible, "la × svuota la ricerca e si continua a scrivere");
            await Click(All<TextBlock>((WrapPanel)w.FindName("TagPanel")).First(t => t.Text == "#urgente"));
            Check(Listed.Contains("Bollette") && !Whole(), "clic su un'etichetta");
            await Click(All<TextBlock>((WrapPanel)w.FindName("TagPanel")).First(t => t.Text == "#urgente"));
            Check(Whole(), "secondo clic: tutte");
            TextBlock Chip(string t) => All<TextBlock>((WrapPanel)w.FindName("TagPanel")).First(x => x.Text == t);
            bool Seen(string t) => Listed.Contains(t);
            App.Store.Book.Notes.First(n => n.Title == "Gabriele").Body = "#mate testo"; w.BookChanged(); await Idle(200); // other groups may have written there
            await Click(Chip("#urgente")); await Click(Chip("#mate"));
            Check(Seen("Bollette") && Seen("Gabriele") && !Seen("Spesa") && !Seen("Alessandro"), "due etichette: le note con almeno una");
            await Click(search); await Type("luce"); Check(Seen("Bollette") && !Seen("Gabriele"), "due etichette e una ricerca"); await Key(System.Windows.Input.Key.Escape);
            await Click(Chip("#urgente")); Check(!Seen("Bollette") && Seen("Gabriele"), "toglierne una lascia l'altra");
            await Click(search); await Type("a"); await Click((FrameworkElement)w.FindName("NotesClose")); Check(Whole() && search.Text == "", "la × dei risultati toglie parole ed etichette", string.Join(",", Listed));
            // Signs that do not count in a comparison: what is found can be shorter than the word looked for.
            await Fresh("so\u00ADle strasse sole\nstra\u00DFe\nsole");
            foreach (string word in (string[])["sole", "strasse", "so\u00ADle", "\u00AD"])
            {
                ed.Highlight = [word];
                ed.TextArea.TextView.Redraw();
                await Idle(60);
            }
            Check(ed.TextArea.TextView.VisualLines.Count == 3, "parole evidenziate con segni invisibili");
            ed.Highlight = [];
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
            Check(All<TextBlock>(s).Any(t => t.Text == "PlainLeaf " + SettingsWindow.Version) && SettingsWindow.Version.Split('.').Length == 3, "versione in uso", SettingsWindow.Version);
            var folder = All<ComboBox>(s).ElementAt(3);
            var names = App.Store.Book.Folders.Select(f => f.Name).Where(n => n != "").ToList();
            Check((string)folder.SelectedItem == names[0], "note rapide: senza scelta, la prima cartella", folder.SelectedItem + "");
            await Click(folder); await Key(System.Windows.Input.Key.Down); await Key(System.Windows.Input.Key.Enter);
            Check(names.Count > 1 && App.Settings.QuickFolder == names[1], "note rapide: cartella scelta", App.Settings.QuickFolder);
            await Click(All<ComboBox>(s).First()); await Key(System.Windows.Input.Key.Up); await Key(System.Windows.Input.Key.Enter);
            await Click(All<Button>(s).First(b => b.Content is "Crea")); await Idle(200);
            string link = Path.Combine(Settings.TestHome!, "PlainLeaf.lnk");
            dynamic shell = Activator.CreateInstance(System.Type.GetTypeFromProgID("WScript.Shell")!)!;
            Check(File.Exists(link) && ((string)shell.CreateShortcut(link).TargetPath).Equals(Settings.Exe, StringComparison.OrdinalIgnoreCase) && All<TextBlock>(s).Any(t => t.Text == "Fatto"), "collegamento sul desktop", Settings.Exe);
            Check(All<Button>(s).Any(b => b.Content is "Apri la cartella" && b.IsVisible) && App.Store.LastCopy is { } copy && File.Exists(copy) && copy.Contains(DateTime.Now.ToString("yyyy-MM-dd")), "copie di sicurezza: quella di oggi", App.Store.LastCopy);
            Check(!Theme.Dark, "tema chiaro"); Shot("impostazioni", s);
            await Key(System.Windows.Input.Key.Escape);
            Check(!app.Windows.OfType<SettingsWindow>().Any(), "Esc chiude");
            string theme = App.Settings.Theme;
            await Click(All<Button>(w).First(b => (string?)b.ToolTip == "Impostazioni"));
            s = Win<SettingsWindow>();
            var ruled = All<CheckBox>(s).First();
            Check(!ruled.IsVisible, "righe sul foglio: solo con il tema carta");
            All<ComboBox>(s).First().SelectedIndex = Array.IndexOf(Theme.Names, "carta"); await Idle(200);
            Check(Theme.Paper && !Theme.Dark && ruled.IsVisible, "tema carta");
            await Click(ruled, .1); Check(!App.Settings.Ruled, "foglio senza righe");
            await Click(ruled, .1); Check(App.Settings.Ruled, "foglio a righe");
            Shot("carta opzioni", s);
            await Key(System.Windows.Input.Key.Escape);
            string before = Text;
            await Fresh("uno\n# due\n\n| A | B |\n| --- | --- |\n| 1 | 2 |\n\n```\ncodice\n```\n\n- [ ] ==tre==");
            var rules = ed.RuledLines(ed.ActualHeight).ToList();
            double Under(int line) => ed.TextArea.TextView.GetVisualLine(line)!.VisualTop;
            Check(rules.SequenceEqual(rules.Order()) && rules[^1] > ed.ActualHeight - 30, "righe fino in fondo al foglio", string.Join(" ", rules));
            Check(!rules.Any(y => y > Under(4) && y < Under(7) || y > Under(8) && y < Under(11)), "niente righe sotto tabella e codice", string.Join(" ", rules));
            Shot("carta");
            App.Settings.Theme = theme; Theme.Apply(theme); await Fresh(before);
            Check(!Theme.Paper, "ritorno al tema di prima");
            await Idle(200); Shot("chiaro");
            await Key(System.Windows.Input.Key.Y, ModifierKeys.Control | ModifierKeys.Shift); await Idle(300);
            Check(app.Windows.OfType<QuickWindow>().Any(q => q.IsVisible), "la scorciatoia nuova funziona");
            ComboBox Quick() => All<ComboBox>(Win<QuickWindow>()).First();
            Check(Quick().Text == names[1], "nota rapida: propone la cartella scelta", Quick().Text);
            Shot("rapida-cartella", Win<QuickWindow>());
            // Another folder for one note only: the choice in the settings stays.
            await Type("Solo questa"); Quick().Text = names[0];
            await Key(System.Windows.Input.Key.Enter, ModifierKeys.Control);
            Check(App.Store.Book.Folders.First(f => f.Name == names[0]).Notes[0].Title == "Solo questa", "nota rapida in un'altra cartella");
            await Key(System.Windows.Input.Key.Y, ModifierKeys.Control | ModifierKeys.Shift); await Idle(300);
            Check(Quick().Text == names[1], "la volta dopo torna quella scelta", Quick().Text);
            await Key(System.Windows.Input.Key.Escape);
            await Click(Item(names[1])); await Key(System.Windows.Input.Key.R, ModifierKeys.Control); await Idle(200);
            await Type("Rinominata"); await Key(System.Windows.Input.Key.Enter); await Idle(200);
            Check(App.Settings.QuickFolder == "Rinominata", "la scelta segue la cartella rinominata", App.Settings.QuickFolder);
            await Click(Item("Rinominata")); await Key(System.Windows.Input.Key.R, ModifierKeys.Control); await Idle(200);
            await Type(names[1]); await Key(System.Windows.Input.Key.Enter); await Idle(200);
            Check(App.Settings.QuickFolder == names[1], "e torna al nome di prima", App.Settings.QuickFolder);
        });

        await Group("icona vicino all'orologio", async () =>
        {
            var hidden = FindWindow(null, "PlainLeaf.Hidden");
            w.Close(); await Idle(150);
            SendMessage(hidden, 0x8001, 1, 0x202); await Idle(300);
            Check(w.IsVisible, "clic apre");
            SendMessage(hidden, 0x8001, 1, 0x205); await Idle(300);
            await Click(Menu("Nota rapida")); await Idle(300);
            Check(app.Windows.OfType<QuickWindow>().Any(q => q.IsVisible), "menu → Nota rapida");
            await Key(System.Windows.Input.Key.Escape);
            using var run = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true)!;
            var before = run.GetValue("PlainLeaf");
            try
            {
                Settings.AutoStart = true; Check(((string)run.GetValue("PlainLeaf")!).EndsWith("--tray"), "avvio con Windows attivato");
                Settings.AutoStart = false; Check(!Settings.AutoStart, "e disattivato");
            }
            finally { if (before != null) run.SetValue("PlainLeaf", before); }
        });

        // From here on, a second notes file: the groups above have changed the first one.
        file = Path.Combine(Settings.Home, "PlainLeaf", "Prove.md");
        File.WriteAllText(file, Sample);
        Files.Switch(file);
        string dir = Path.GetDirectoryName(file)!;
        string Bar2() => ((FrameworkElement)w.FindName("Bar")).IsVisible ? ((TextBlock)w.FindName("BarText")).Text : "";
        FrameworkElement Tool(string name) => All<Border>((FormatBar)w.FindName("Format")).First(b => System.Windows.Automation.AutomationProperties.GetName(b) == name);
        const ModifierKeys Ctrl = ModifierKeys.Control;
        await Idle(300);

        await Group("lucchetto", async () =>
        {
            const string Body = "uno **due**\n- [ ] tre\n\n| a | b |\n| --- | --- |\n| parola | d |\n\nfine";
            var padlock = (Button)w.FindName("LockButton"); var bar = (FrameworkElement)w.FindName("Bar");
            async Task Answer(Func<Task> open, System.Windows.Input.Key key) { var asked = open(); await Idle(700); await Key(key, anyWindow: true); await asked; await Idle(200); }
            await Click(Item("Gabriele")); await Fresh(Body);
            await Click(padlock); Check(w.CurrentNote!.Locked && Disk.Contains("## Gabriele 🔒"), "un clic la blocca, e resta nel file", Disk);
            await Click(ed, .5, .9); await Type("x"); await Key(System.Windows.Input.Key.Back); await Key(System.Windows.Input.Key.V, Ctrl); await Key(System.Windows.Input.Key.B, Ctrl); await Key(System.Windows.Input.Key.Z, Ctrl);
            Check(Text == Body && bar.IsVisible, "non si scrive, e lo dice", Text); Shot("lucchetto");
            await Click(Cell(1, 0)); await Type("x"); Check(Text == Body, "nemmeno in una cella", Text);
            bool Said() => PresentationSource.CurrentSources.OfType<System.Windows.Interop.HwndSource>().Where(s => s.RootVisual != null).SelectMany(s => All<MenuItem>(s.RootVisual)).Any(m => (string)m.Header == "Bloccata, non modificabile" && m.IsVisible);
            await Click(ed, .5, .9, right: true); await Idle(200); Check(Said() && !Menu("Incolla").IsEnabled, "il clic destro dice che è bloccata"); Shot("menu-bloccata", (FrameworkElement)PresentationSource.FromVisual(Menu("Incolla")).RootVisual); await Key(System.Windows.Input.Key.Escape, anyWindow: true);
            await Click(Cell(1, 0), .1, times: 2); await Click(Cell(1, 0), .1, right: true); await Idle(200); Check(Said() && Menu("Copia").IsEnabled, "anche in una cella, dove si copia", $"{Said()}, «{Cell(1, 0).SelectedText}»"); await Key(System.Windows.Input.Key.Escape, anyWindow: true);
            await Click(All<TextBlock>(ed.TextArea).First(t => t.Text == "\uE739")); Check(Text == Body, "né la casella", Text);
            await Click(Tool("Elenco")); await Click(Tool("Tabella")); await Click(Tool("Grassetto")); Check(Text == Body, "né i pulsanti", Text);
            await Click(title); await Type("x"); await Key(System.Windows.Input.Key.Back); Check(title.Text == "Gabriele", "né il titolo", title.Text);
            await Click(Item("Gabriele")); await Answer(() => Key(System.Windows.Input.Key.Delete), System.Windows.Input.Key.Escape); Check(title.Text == "Gabriele" && Item("Gabriele") != null, "per eliminarla chiede", title.Text);
            await Click(Item("Alessandro")); Check(!bar.IsVisible && !ed.Locked, "un'altra nota si scrive"); await Click(Item("Gabriele")); Check(ed.Locked, "tornando è ancora bloccata");
            var asking = Click(padlock); await Idle(700); Shot("lucchetto-chiede", Win<Notice>()); await Key(System.Windows.Input.Key.Escape, anyWindow: true); await asking; Check(w.CurrentNote!.Locked, "Annulla: resta bloccata");
            await Answer(() => Click(padlock), System.Windows.Input.Key.Enter); Check(!w.CurrentNote!.Locked && !Disk.Contains("🔒"), "confermando si sblocca", Disk);
            await Click(ed, .5, .9); await Key(System.Windows.Input.Key.End, Ctrl); await Type("!"); Check(Text == Body + "!", "e si scrive", Text);
            await Click(ed, .5, .9, right: true); await Idle(200); Check(!Said() && Menu("Incolla").IsEnabled, "sbloccata, il clic destro non lo dice più"); await Key(System.Windows.Input.Key.Escape, anyWindow: true);
            var star = (Button)w.FindName("StarButton");
            await Click(star); Check(w.CurrentNote!.Favorite && Disk.Contains("## Gabriele ★"), "la stella accanto al titolo", Disk);
            await Click(padlock); await Move(Screen(ed, 60, 60)); await Idle(150); Shot("stella-lucchetto"); await Answer(() => Click(padlock), System.Windows.Input.Key.Enter);
            await Click(star); Check(!Disk.Contains("★"), "e la toglie", Disk);
            await Click(Item("Gabriele"), right: true); await Idle(200); Shot("menu-nota", (FrameworkElement)PresentationSource.FromVisual(Menu("Archivia")).RootVisual); await Click(Menu("Metti il lucchetto")); Check(ed.Locked, "anche dal clic destro");
            await Click(Item("Gabriele"), right: true); await Answer(() => Click(Menu("Togli il lucchetto")), System.Windows.Input.Key.Enter); Check(!ed.Locked, "e si toglie", "");
            await Fresh("#mate testo");
        });
        await Group("altre scorciatoie", async () =>
        {
            await Fresh("alfa beta"); await Click(ed, .5, .5);
            ed.Select(5, 4); await Key(System.Windows.Input.Key.I, Ctrl); Check(Text == "alfa *beta*", "Ctrl+I", Text);
            await Fresh("alfa beta"); ed.Select(5, 4); await Key(System.Windows.Input.Key.E, Ctrl); Check(Text == "alfa `beta`", "Ctrl+E", Text);
            await Fresh("alfa beta"); ed.Select(5, 4); await Click(Tool("Barrato")); Check(Text == "alfa ~~beta~~", "barrato", Text);
            await Fresh("alfa beta"); ed.Select(5, 4); await Click(Tool("Evidenzia")); Check(Text == "alfa ==beta==", "evidenzia", Text);
            await Fresh("alfa beta"); ed.Select(5, 4); await Click(Tool("Codice")); Check(Text == "alfa `beta`", "pulsante codice", Text);
            await Click(Tool("Codice")); Check(Text == "alfa beta", "secondo clic: lo toglie", Text);
            await Fresh("prima\nuno\ndue\ndopo"); ed.Select(6, 7); await Click(Tool("Codice")); Check(Text == "prima\n```\nuno\ndue\n```\ndopo", "più righe: un blocco", Text);
            Shot("codice"); await Key(System.Windows.Input.Key.Z, Ctrl); Check(Text == "prima\nuno\ndue\ndopo", "Ctrl+Z toglie il blocco", Text);
            await Fresh("`uno();`\n`due x`"); ed.SelectAll(); await Click(Tool("Codice")); Check(Text == "```\nuno();\ndue x\n```", "righe già di codice: un blocco senza i loro apici", Text);
            await Click(Tool("Codice")); Check(Text == "uno();\ndue x", "secondo clic: toglie il blocco", Text);
            await Key(System.Windows.Input.Key.Z, Ctrl); await Key(System.Windows.Input.Key.Z, Ctrl); Check(Text == "`uno();`\n`due x`", "Ctrl+Z torna alle righe di prima", Text);
            await Fresh("prima\n```\n# uno\n`due`\n```\n**dopo**"); ed.CaretOffset = 12; await Click(Tool("Pulisci formattazione")); Check(Text == "prima\n# uno\n`due`\n**dopo**", "pulisci dentro un blocco: diventa testo", Text);
            await Fresh("**prima**\n```\nuno\n```"); ed.SelectAll(); await Click(Tool("Pulisci formattazione")); Check(Text == "prima\nuno", "pulisci tutto: anche il blocco", Text);
            await Fresh("prima\n```\nuno"); ed.CaretOffset = 12; await Click(Tool("Pulisci formattazione")); Check(Text == "prima\nuno", "anche un blocco senza fine", Text);
            await Fresh("alfa beta"); ed.Select(5, 4); var asking = Key(System.Windows.Input.Key.K, Ctrl); await Idle(700); Shot("link", Win<Notice>()); Win<Notice>().Close(); await asking; Check(Text == "alfa beta", "Ctrl+K: chiudere la finestra non cambia niente", Text);
            async Task Link(Func<Task> open, string words, string address)
            {
                var asked = open(); await Idle(700);
                var boxes = All<TextBox>(Win<Notice>()).ToArray(); // the words, and the address
                foreach (var b in boxes) b.Text = System.Windows.Automation.AutomationProperties.GetName(b) == L.T("Indirizzo") ? address : words;
                await Key(System.Windows.Input.Key.Enter, anyWindow: true); await asked; await Idle(150);
            }
            ed.Select(5, 4); await Link(() => Key(System.Windows.Input.Key.K, Ctrl), "beta", "a.it"); Check(Text == "alfa [beta](https://a.it)", "Ctrl+K: un link", Text);
            await Type(" x"); Check(Text == "alfa [beta](https://a.it) x", "poi si scrive fuori dal link", Text); Shot("link-fatto");
            Point Inside() => ed.TextArea.TextView.GetVisualPosition(new ICSharpCode.AvalonEdit.TextViewPosition(1, 8), ICSharpCode.AvalonEdit.Rendering.VisualYPosition.LineMiddle);
            await Move(Screen(ed.TextArea.TextView, Inside().X, Inside().Y)); await Press(true, 1); await Idle(200); Shot("menu-link");
            await Link(() => Click(Menu("Modifica link…")), "gamma", "https://b.it"); Check(Text == "alfa [gamma](https://b.it) x", "clic destro: modifica link", Text);
            await Move(Screen(ed.TextArea.TextView, Inside().X, Inside().Y)); await Press(true, 1); await Idle(200); await Click(Menu("Togli link")); Check(Text == "alfa gamma x", "clic destro: togli link", Text);
            await Fresh("una ![foto](https://a.it/b.png) dal web"); await Idle(150); Shot("immagine-web"); Check(All<TextBlock>(ed.TextArea).Any(t => t.Text.EndsWith("foto")), "un'immagine del web mostra il suo nome, non i segni");
            for (int i = 1; i <= 4; i++) { await Fresh("riga"); ed.CaretOffset = 0; await Key(System.Windows.Input.Key.D0 + i, Ctrl); Check(Text == new string('#', i) + " riga", "Ctrl+" + i, Text); }
            foreach (var (m, p) in new[] { ("Elenco puntato", "- "), ("Elenco numerato", "1. "), ("Citazione", "> ") })
            { await Fresh("riga"); ed.CaretOffset = 0; await Click(Tool("Elenco")); await Click(Menu(m)); Check(Text == p + "riga", m, Text); }
            await Fresh(""); await Click(ed, .5, .5); await Type("1. uno\ndue\n\nfine"); Check(Text == "1. uno\n2. due\nfine", "elenco numerato che continua", Text);
            await Fresh("abc"); ed.CaretOffset = 3; await Type("d"); await Key(System.Windows.Input.Key.Z, Ctrl); await Key(System.Windows.Input.Key.Y, Ctrl); Check(Text == "abcd", "Ctrl+Y ripristina", Text);
        });
        await Group("a capo nel testo formattato", async () =>
        {
            async Task Enter(string before, int caret, string after, string name)
            {
                await Fresh(before); ed.TextArea.Focus(); ed.CaretOffset = caret;
                await Key(System.Windows.Input.Key.Enter); await Type("X");
                Check(Text == after, name, Text);
            }
            foreach (var m in new[] { "==", "**", "*", "~~", "`" }) await Enter($"{m}prova{m}", m.Length + 5, $"{m}prova{m}\nX", "Invio a fine " + m);
            await Enter("==prova==", 9, "==prova==\nX", "Invio dopo i simboli");
            await Enter("==prova==", 2, "\nX==prova==", "Invio all'inizio");
            await Enter("a ==prova e vai== b", 9, "a ==prova==\nX==e vai== b", "Invio a metà: il formato continua sotto");
            await Key(System.Windows.Input.Key.Z, Ctrl); await Key(System.Windows.Input.Key.Z, Ctrl); Check(Text == "a ==prova e vai== b", "Ctrl+Z torna com'era", Text);
            await Enter("**a ==bc== d**", 7, "**a ==b==**\nX**==c== d**", "Invio in due formati");
            await Enter("- ==uno==", 7, "- ==uno==\n- X", "Invio in un elenco");
            await Enter("vedi [[Spesa]]", 12, "vedi [[Spesa]]\nX", "Invio a fine link");
            await Fresh("==prova=="); ed.TextArea.Focus(); ed.CaretOffset = 7; await Key(System.Windows.Input.Key.Enter, ModifierKeys.Shift); await Type("X"); Check(Text == "==prova==\nX", "Maiusc+Invio", Text);
            await Fresh(""); await Click(ed, .5, .5); await Key(System.Windows.Input.Key.H, Ctrl); await Type("prova e vai \nX"); Check(Text == "==prova e vai== \nX", "evidenziare, scrivere, spazio e Invio", Text);
            await Fresh("==prova lunga=="); ed.TextArea.Focus(); ed.Select(8, 5); await Key(System.Windows.Input.Key.Enter); await Type("X"); Check(Text == "==prova== \nX", "Invio con del testo selezionato", Text);
            await Fresh("| A |\n| --- |\n| ==uno== |"); await Click(Cell(1, 0)); Cell(1, 0).CaretOffset = 5; await Key(System.Windows.Input.Key.Enter, ModifierKeys.Shift); await Type("X");
            Check(Text.Contains("| ==uno==<br>X |"), "Maiusc+Invio in una cella", Text);
        });
        await Group("testo riscritto da Notepad", async () =>
        {
            await Fresh("|fdgdf|==Colonna== 2|Colonna 3|\n|-|-|-|\n||gfdgdf|gfdgd|\n\n* *uno*\n* [ ] fare\n* tre"); await Idle(300);
            Shot("notepad");
            Check(All<TableView>(ed).Any() && Cells.Length == 6, "tabella compatta riconosciuta", Text);
            await Click(Cell(1, 0)); await Type("nuovo"); Check(Text.Contains("nuovo") && Text.Contains("gfdgd"), "si scrive nella tabella compatta", Text);
            await Click(All<TextBlock>(ed.TextArea).Last(t => t.Text == "\uE739")); Check(Text.Contains("* [x] fare"), "casella con *", Text);
            ed.TextArea.Focus(); ed.CaretOffset = ed.Text.Length; await Type("\nquattro"); Check(Text.EndsWith("* tre\n* quattro"), "l'elenco con * continua", Text);
        });
        await Group("rinomina e link", async () =>
        {
            App.Store.Book.Need("Cestino/Casa").Notes.Add(new Note { Title = "Spesa" }); // one in the trash with the same title does not count
            await Click(Item("Gabriele")); await Fresh("vedi [[Spesa]] e [[Casa/Spesa]] e [[Spesa|qui]]");
            await Click(Item("Spesa")); await Click(title); await Key(System.Windows.Input.Key.A, Ctrl); await Type("Spesa nuova\n"); await Idle(200);
            await Click(Item("Gabriele"));
            Check(Text == "vedi [[Spesa nuova]] e [[Casa/Spesa nuova]] e [[Spesa nuova|qui]]", "i link seguono la nota rinominata", Text);
            Check(Disk.Contains("[Spesa nuova](#spesa-nuova)"), "link standard nel file", Disk);
            await Fresh("vai [[Mai vista]] ora"); w.FollowLink("Mai vista"); await Idle(200);
            await Click(All<Button>(w).First(b => b.Content?.ToString() == "Creala")); Check(title.Text == "Mai vista", "crea la nota mancante dal link", title.Text);
        });
        await Group("immagini", async () =>
        {
            await Click(Item("Alessandro")); await Fresh("");
            string src = Path.Combine(Settings.Home, "foto prova.png");
            var bmp = BitmapSource.Create(600, 300, 96, 96, PixelFormats.Bgr24, null, Enumerable.Repeat((byte)150, 600 * 300 * 3).ToArray(), 1800);
            var enc = new PngBitmapEncoder { Frames = { BitmapFrame.Create(bmp) } }; using (var fs = File.Create(src)) enc.Save(fs);
            ed.InsertPictures(new DataObject(DataFormats.FileDrop, new[] { src })); await Idle(600);
            Check(Directory.GetFiles(Path.Combine(dir, "immagini")).Length == 1 && All<Image>(ed.TextArea).Any(i => i.Source != null), "file immagine inserito e mostrato", Text);
            await Click(All<Image>(ed.TextArea).First(), right: true); await Click(Menu("Piccola")); await Idle(200);
            Check(Text.Contains("![|200](") && All<Image>(ed.TextArea).First().ActualWidth <= 200, "dimensione Piccola", Text);
            await Click(All<Image>(ed.TextArea).First(), right: true); await Click(Menu("Togli dalla nota")); Check(!Text.Contains("!["), "togli dalla nota", Text);
            ed.InsertPictures(new DataObject(DataFormats.Bitmap, bmp)); await Idle(400); Check(Text.Contains("immagini/") && Text.Contains(".png"), "immagine dagli appunti", Text);
        });
        await Group("citazioni, codice, allineamento", async () =>
        {
            const System.Windows.Input.Key Enter = System.Windows.Input.Key.Enter, Back = System.Windows.Input.Key.Back, Home = System.Windows.Input.Key.Home, End = System.Windows.Input.Key.End, Tab = System.Windows.Input.Key.Tab,
                Delete = System.Windows.Input.Key.Delete, Down = System.Windows.Input.Key.Down, Left = System.Windows.Input.Key.Left;
            Border Tool(string name) => All<Border>(w).First(b => b.IsVisible && System.Windows.Automation.AutomationProperties.GetName(b) == name);
            TextBlock Align(string name) => All<TextBlock>(ed).First(b => System.Windows.Automation.AutomationProperties.GetName(b) == name);
            int Bars() => ed.TextArea.TextView.VisualLines.Count(l => l.Elements.Any(e => e.GetType().Name == "QuoteElement"));
            async Task Start(string body, int caret) { await Fresh(body); ed.TextArea.Focus(); ed.CaretOffset = caret; await Idle(120); }
            await Click(Item("Alessandro"));

            await Start("", 0); await Type("> uno\ndue"); Check(Text == "> uno\n> due" && Bars() == 2, "citazione: Invio continua, si vedono le barre", Text);
            await Key(Tab); Check(Text == "> uno\n> > due", "Tab: un livello più dentro", Text); await Type("!"); Check(Text.EndsWith("> > due!"), "e si continua a scrivere", Text);
            await Key(Tab, ModifierKeys.Shift); Check(Text == "> uno\n> due!", "Maiusc+Tab: un livello fuori", Text);
            await Key(Enter); await Key(Enter); await Type("fuori"); Check(Text == "> uno\n> due!\nfuori", "Invio su una riga vuota: fuori dalla citazione", Text);
            await Start("a\n> > uno", 8); await Key(Home); await Type("x"); Check(Text == "a\n> > xuno", "Inizio va prima del testo, non dei segni", Text);
            await Key(Left); await Key(Back); Check(Text == "a\n> xuno", "Backspace toglie un livello", Text); await Key(Back); Check(Text == "a\nxuno", "poi la citazione", Text); await Key(Back); Check(Text == "axuno", "poi unisce le righe", Text);
            await Start("> - uno", 7); await Type("\ndue"); await Key(Tab); Check(Text == "> - uno\n>     - due", "elenco dentro una citazione", Text);
            await Key(Enter); await Key(Enter); await Type("testo"); Check(Text.EndsWith("- due\n> testo"), "fuori dall'elenco, ancora nella citazione", Text);
            await Start("> - [ ] uno\n\nx", 13); await Click(All<TextBlock>(ed.TextArea).First(t => t.Text == "\uE739")); Check(Text.StartsWith("> - [x] uno"), "casella in una citazione", Text);
            await Start("> uno", 5); await Key(System.Windows.Input.Key.D2, Ctrl); Check(Text == "> ## uno" && ed.HeadingLevel == 2, "titolo in una citazione", Text);
            await Key(Home); await Key(Back); Check(Text == "> uno", "Backspace toglie il titolo, non la citazione", Text);
            await Start("uno\ndue", 0); ed.SelectAll(); await Click(Tool("Elenco")); await Click(Menu("Citazione")); Check(Text == "> uno\n> due", "citazione dal menu", Text);
            await Click(Tool("Elenco")); await Click(Menu("Citazione")); Check(Text == "uno\ndue", "e di nuovo per toglierla", Text);

            await Start("", 0); await Type("```\nx = 1"); Check(Text == "```\nx = 1\n```", "Invio dopo ``` chiude il blocco", Text);
            await Start("ciao\n\n```\nif x: # no\n```\n\nfine", 0); Shot("codice");
            Check(Tool("Linguaggio").IsVisible && !ed.TextArea.TextView.VisualLines.Any(l => l.Elements.Any(e => e.GetType().Name == "HyperlinkText")), "l'etichetta al posto di ```");
            foreach (var from in new FrameworkElement[] { ed.TextArea, tree }) // with and without the focus in the text
            {
                from.Focus(); await Idle(150); var label = Tool("Linguaggio"); var below = label.PointToScreen(new Point(0, label.ActualHeight)); await Click(label); await Idle(250);
                var first = Menu("Testo semplice").PointToScreen(new Point(0, 0));
                Check(Math.Abs(first.X - below.X) < 40 && first.Y - below.Y is > -10 and < 40, "l'elenco dei linguaggi si apre sotto l'etichetta", $"{first} invece di {below}");
                await Key(System.Windows.Input.Key.Escape, anyWindow: true); await Idle(150);
            }
            await Click(Tool("Linguaggio")); await Click(Menu("Python")); await Idle(200); Check(Text.Contains("```python\nif x"), "scelta del linguaggio", Text); Shot("codice-python");
            Check(ed.TextArea.TextView.GetVisualLine(4)!.Elements.Select(e => e.TextRunProperties.ForegroundBrush).Distinct().Count() == 3, "i colori arrivano subito");
            string old = Clipboard.ContainsText() ? Clipboard.GetText() : "";
            await Click(Tool("Copia il codice")); await Idle(100); Check(Clipboard.GetText() == "if x: # no", "copia il codice", Clipboard.GetText());
            if (old != "") Clipboard.SetText(old); else Clipboard.Clear();
            ed.TextArea.Focus(); ed.CaretOffset = 0; await Key(Down); await Key(Down); await Key(End); await Type("3"); Check(Text.StartsWith("ciao\n\n3\n```python\n"), "sull'etichetta del codice si scrive nella riga sopra", Text);

            bool Ticks() => ed.TextArea.TextView.GetVisualLine(ed.Document.GetLineByOffset(ed.CaretOffset).LineNumber)!.Elements.All(e => e.GetType().Name != "HiddenElement");
            const string Block = "```\nab\n```\ndopo";
            await Start(Block, 10); Shot("codice-fine"); Check(!Ticks() && ed.CaretOffset == 10, "la fine del blocco non si vede, nemmeno col cursore");
            await Type("x"); Check(Text == "```\nab\n```\nx\ndopo", "scrivere alla fine del blocco: riga nuova sotto", Text);
            await Start(Block, 10); await Key(Enter); await Type("x"); Check(Text == "```\nab\n```\nx\ndopo", "e con Invio", Text);
            await Start(Block, 10); await Key(Back); await Type("c"); Check(Text == "```\nabc\n```\ndopo", "Backspace torna nel codice", Text);
            await Start(Block, 10); await Key(Left); await Type("c"); Check(Text == "```\nabc\n```\ndopo", "e anche la freccia", Text);
            await Start(Block, 10); await Key(Delete); Check(Text == Block, "Canc non unisce la riga sotto", Text);
            await Start(Block, 6); await Key(Delete); Check(Text == Block, "Canc alla fine del codice", Text);
            await Start(Block, 11); await Key(Back); Check(Text == Block && ed.CaretOffset == 10, "Backspace sotto il blocco", Text);
            await Start(Block, 10); await Key(Back, Ctrl); Check(Text == Block, "Ctrl+Backspace", Text);
            await Start(Block, 10); await Key(Home, ModifierKeys.Shift); await Type("x"); Check(Text == "```\nab\n```\nx\ndopo", "Maiusc+Inizio non prende i segni", Text);
            await Start(Block, 5); await Key(Enter); await Type("x"); Check(Text == "```\na\nxb\n```\ndopo", "Invio in mezzo al codice", Text);
            await Start("```\n\n```\ndopo", 8); await Key(Back); Check(Text == "\ndopo", "un blocco vuoto si toglie", Text);

            await Start("uno", 3); await Click(Tool("Linea divisoria")); await Type("due"); Check(Text == "uno\n---\ndue", "linea divisoria dal pulsante", Text);
            await Start("A | B\n--- | ---\n1 | 2\n\nx", 24); Check(All<TableView>(ed).Count() == 1, "tabella senza barre ai lati");
            await Click(Cell(1, 1)); await Click(Align("Allinea la colonna a destra")); Check(Text.Contains("| --: |") || Text.Contains(" --: |"), "colonna a destra", Text);
            await Click(Align("Centra la colonna")); await Type("7"); Check(Text.Contains(":-: |") && Cell(1, 1).Text == "7", "colonna al centro, poi si scrive", Text); Shot("allineamento");
            await Click(Align("Allinea la colonna a sinistra")); Check(!Text.Contains(':'), "di nuovo a sinistra", Text);

            await Start("\\*a\\*", 5); await Key(Back); Check(Text == "\\*a", "Backspace su un carattere protetto toglie anche la barra", Text);
            await Start("vai [qui](#in-fondo)\n" + string.Concat(Enumerable.Repeat("riga\n", 60)) + "# In **fondo**\nx", 25); await Idle(100);
            await CtrlClickAt(ed.TextArea.TextView, ed.TextArea.TextView.GetVisualPosition(new ICSharpCode.AvalonEdit.TextViewPosition(1, 7), ICSharpCode.AvalonEdit.Rendering.VisualYPosition.LineMiddle)); await Idle(150);
            Check(ed.Document.GetLineByOffset(ed.CaretOffset).LineNumber == 62 && title.Text == "Alessandro", "il link salta al titolo nella nota", ed.CaretOffset + "");
            await Fresh("");
        });
        await Group("incolla da altri programmi", async () =>
        {
            string old = Clipboard.ContainsText() ? Clipboard.GetText() : ""; // given back at the end
            void Copy(string? html, string text)
            {
                var d = new DataObject();
                if (html != null) d.SetData(DataFormats.Html, "Version:0.9\r\nStartHTML:0000000000\r\n<html><body><!--StartFragment-->" + html + "<!--EndFragment--></body></html>");
                d.SetData(DataFormats.UnicodeText, text);
                Clipboard.SetDataObject(d, true);
            }
            async Task PasteAt(string body, int caret) { await Fresh(body); ed.TextArea.Focus(); ed.CaretOffset = caret; await Idle(100); await Key(System.Windows.Input.Key.V, Ctrl); await Idle(200); }
            const string Rich = "<h2>Perché no €</h2><ul><li>uno</li><li><b>due</b></li></ul>", Sheet = "<table><tr><td>Nome</td><td>Costo</td></tr><tr><td>Pane</td><td align=right>2</td></tr></table>";
            await Click(Item("Alessandro"));
            Copy(Rich, "Perché no €\nuno\ndue");
            await PasteAt("", 0); Check(Text == "## Perché no €\n\n- uno\n- **due**", "titolo ed elenco da una pagina", Text); Shot("incolla");
            await Type("!"); Check(Text.EndsWith("**due**!") || Text.EndsWith("**due!**"), "si continua a scrivere", Text);
            await Key(System.Windows.Input.Key.Z, Ctrl); await Key(System.Windows.Input.Key.Z, Ctrl); Check(Text == "", "Ctrl+Z toglie tutto insieme", Text);
            await Key(System.Windows.Input.Key.V, Ctrl | ModifierKeys.Shift); await Idle(150); Check(Text == "Perché no €\nuno\ndue", "Ctrl+Shift+V: solo il testo", Text);
            Copy("<ul><li>uno</li><li>due</li></ul>", "uno\ndue");
            await PasteAt("- latte\n- ", 10); Check(Text == "- latte\n- uno\n- due", "un elenco dentro un punto vuoto", Text);
            await PasteAt("prima dopo", 6); Check(Text == "prima \n- uno\n- due\ndopo", "in mezzo a una riga", Text);
            Copy("un <b>po'</b>", "un po'");
            await PasteAt("ecco  qui", 5); Check(Text == "ecco un **po'** qui", "parole dentro una riga", Text);
            Copy(Sheet, "Nome\tCosto\r\nPane\t2\r\n");
            await PasteAt("prima\ndopo", 5); Check(All<TableView>(ed).Count() == 1 && Text == "prima\n\n| Nome | Costo |\n| ---- | ----: |\n| Pane | 2     |\n\ndopo", "tabella da Excel", Text); Shot("incolla-tabella");
            await PasteAt("", 0); await Type("poi"); Check(Text.EndsWith("| 2     |\npoi") || Text.EndsWith("| 2     |\n\npoi"), "dopo la tabella si scrive sotto", Text);
            Copy(null, "Nome\tCosto\r\nPane\t2\r\n");
            await PasteAt("", 0); Check(All<TableView>(ed).Count() == 1, "tabella dal testo con tabulazioni", Text);
            Copy(null, "• uno\r\n☐ due"); await PasteAt("", 0); Check(Text == "- uno\n- [ ] due", "pallini e caselle dal testo", Text);
            Copy(null, "https://a.it/x"); await Fresh("vai al sito ora"); ed.TextArea.Focus(); ed.Select(7, 4); await Key(System.Windows.Input.Key.V, Ctrl); Check(Text == "vai al [sito](https://a.it/x) ora", "indirizzo sopra una parola: link", Text);
            Copy(Rich, "a <b>\nc"); await PasteAt("```\n\n```", 4); Check(Text == "```\na <b>\nc\n```", "nel codice resta com'è", Text);
            await PasteAt("```\nx\n```", 9); Check(Text.StartsWith("```\nx\n```\n## Perché"), "alla fine del codice si incolla sotto", Text);

            Copy(Sheet, "Nome\tCosto\r\nPane\t2\r\n");
            await Fresh("| A | B |\n| --- | --- |\n| 1 | 2 |"); await Click(Cell(1, 1)); await Key(System.Windows.Input.Key.V, Ctrl); await Idle(200);
            Check(Grid_ == "A,B,/---,---,---/1,Nome,Costo/,Pane,2", "celle di Excel dentro una tabella", Grid_);
            Copy("<p>uno <b>due</b></p><p>tre</p>", "uno due\ntre"); await Click(Cell(1, 0)); await Key(System.Windows.Input.Key.A, Ctrl); await Key(System.Windows.Input.Key.V, Ctrl); await Idle(150);
            Check(Cell(1, 0).Text == "uno **due**\ntre", "testo formattato in una cella", Cell(1, 0).Text);

            await Fresh("**a** b\n- c"); ed.TextArea.Focus(); ed.SelectAll(); await Key(System.Windows.Input.Key.C, Ctrl); await PasteAt("", 0); Check(Text == "**a** b\n- c", "da una nota all'altra non cambia niente", Text);

            Copy("<table>" + string.Concat(Enumerable.Range(0, Paste.MaxCells / 5).Select(i => $"<tr><td>riga {i}</td><td>b</td><td>c</td><td>d</td><td>e</td></tr>")) + "</table>", "x");
            await Fresh(""); ed.TextArea.Focus(); var clock = System.Diagnostics.Stopwatch.StartNew(); ed.PasteSmart(); await Idle(0);
            Console.WriteLine($"      {Paste.MaxCells} celle: {clock.ElapsedMilliseconds} ms"); Check(clock.ElapsedMilliseconds < 4000, "tabella grande in tempi accettabili", clock.ElapsedMilliseconds + " ms");
            if (old != "") Clipboard.SetText(old); else Clipboard.Clear();
            await Fresh("");
        });
        await Group("copiare senza segni", async () =>
        {
            const ModifierKeys Ctrl = ModifierKeys.Control;
            string old = Clipboard.ContainsText() ? Clipboard.GetText() : "";
            string Clip() => Clipboard.GetText().Replace("\r", "");
            await Fresh("| a | b |\n| --- | --- |\n| ==🟢nome@posta.it== | ==🟢G4!x*y_z== |");
            await Click(Cell(1, 0)); await Key(System.Windows.Input.Key.C, Ctrl); Check(Clip() == "nome@posta.it", "da una cella, senza selezionare", Clip());
            await Click(Cell(1, 1)); await Key(System.Windows.Input.Key.A, Ctrl); await Key(System.Windows.Input.Key.C, Ctrl); Check(Clip() == "G4!x*y_z", "da una cella, con Ctrl+A", Clip());
            Check(!(Clipboard.GetData(DataFormats.Html) as string ?? "").Contains("=="), "nemmeno in HTML");
            await Click(Cell(1, 0)); await Key(System.Windows.Input.Key.A, Ctrl); await Key(System.Windows.Input.Key.V, Ctrl); Check(Cell(1, 0).Text == "==🟢G4!x*y_z==", "incollato in PlainLeaf resta verde", Cell(1, 0).Text);
            await Fresh("## Ti**to**lo\n- uno ==due==\n- [ ] `tre` [quattro](https://a.it)\n> cit \\*no\\*\n\n```\n**x** = 1\n```\n\n| A | B |\n| --- | --- |\n| *1* | 2 |\nfine");
            string all = Text;
            await Click(ed, .5, .02); ed.SelectAll(); await Key(System.Windows.Input.Key.C, Ctrl);
            Check(Clip() == "Titolo\n- uno due\n- [ ] tre quattro\ncit *no*\n\n**x** = 1\n\nA\tB\n1\t2\nfine", "nota intera", Clip());
            await Key(System.Windows.Input.Key.V, Ctrl); Check(Text == all, "incollata resta uguale", Text);
            await Fresh("alfa **beta** gamma\nsotto"); ed.TextArea.Focus(); ed.Select(2, 9); await Key(System.Windows.Input.Key.X, Ctrl);
            Check(Clip() == "fa beta" , "taglia", Clip() + " / " + Text);
            await Fresh("uno **due**\ntre"); ed.TextArea.Focus(); ed.CaretOffset = 2; await Key(System.Windows.Input.Key.C, Ctrl); await Key(System.Windows.Input.Key.V, Ctrl);
            Check(Text == "uno **due**\nuno **due**\ntre", "riga intera", Text);
            ed.Raw = true; ed.SelectAll(); await Key(System.Windows.Input.Key.C, Ctrl); Check(Clip().StartsWith("uno **due**"), "vista Markdown: con i segni", Clip()); ed.Raw = false;
            if (old != "") Clipboard.SetText(old); else Clipboard.Clear();
        });

        await Group("esportazione", async () =>
        {
            string images = Path.Combine(dir, "immagini"), html = Path.Combine(shots, "note.html"), pdf = Path.Combine(shots, "note.pdf");
            Directory.CreateDirectory(images); File.Delete(html); File.Delete(pdf);
            using (var tif = File.Create(Path.Combine(images, "esporta.tif"))) new TiffBitmapEncoder { Frames = { BitmapFrame.Create(BitmapSource.Create(60, 30, 96, 96, PixelFormats.Bgr24, null, Enumerable.Repeat((byte)150, 60 * 30 * 3).ToArray(), 180)) } }.Save(tif);
            var book = Notebook.Parse("# Casa\n\n## Spesa ★\n\nPerché **sì**, ==oggi== #urgente, vedi [Conti](#conti)\n\n- [x] latte\n- [ ] pane\n    - dentro\n\n| Cosa | Quanto |\n| --- | ---: |\n| Pane | 2 € |\n\n![|300](immagini/esporta.tif)\n\n# Casa/Lavoro\n\n## Conti\n\n### Titolo\n\n```\nx = 1;\n```\n\n> citazione\n\n" + string.Concat(Enumerable.Range(1, 80).Select(i => $"Paragrafo {i} abbastanza lungo da riempire qualche pagina del documento.\n\n")));
            await Task.Run(() => Export.Html(book, "Note", dir, html));
            Check(File.ReadAllText(html).Contains("src=\"data:image/png;base64,iVBOR"), "HTML con le immagini dentro");
            var clock = System.Diagnostics.Stopwatch.StartNew();
            await Task.Run(() => Export.Pdf(book, "Note", dir, pdf));
            Console.WriteLine($"      PDF: {clock.ElapsedMilliseconds} ms, {new FileInfo(pdf).Length} byte");
            Check(System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(pdf)).StartsWith("%PDF-"), "PDF creato");
            Check(!Directory.Exists(Path.Combine(Settings.Home, "export")), "nessuna copia delle note lasciata in giro");
            Check(!((UIElement)w.FindName("RecentButton")).IsVisible, "con le linguette il pulsante dei recenti non serve");
            await Click((FrameworkElement)w.FindName("ExportButton")); await Idle(200); Shot("menu-esporta", (FrameworkElement)VisualTreeHelper.GetParent(Menu("Esporta tutto in PDF…"))); Check(Menu("Esporta tutto in PDF…").IsVisible && Menu("Esporta tutto in HTML…").IsVisible, "voci nel menu del file"); await Key(System.Windows.Input.Key.Escape);

            // One note alone: in a PDF, and to the printer.
            string one = Path.Combine(shots, "nota.pdf"); File.Delete(one);
            await Task.Run(() => Export.Pdf(book.Folders[0].Notes[0], dir, one));
            Check(System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(one)).StartsWith("%PDF-") && new FileInfo(one).Length < new FileInfo(pdf).Length, "PDF di una nota sola");
            Check(Export.FileName("a/b: c?") + "|" + Export.FileName("...") + "|" + Export.FileName(" x. ") == "a b c|Senza titolo|x", "il titolo come nome del file");
            await Click(Item("Gabriele"));
            Check(((UIElement)w.FindName("PdfButton")).IsVisible && ((UIElement)w.FindName("PrintButton")).IsVisible, "pulsanti accanto al titolo"); Shot("pulsanti-nota");
            await Click(Item("Gabriele"), right: true); await Idle(200); Check(Menu("Esporta in PDF…").IsVisible && Menu("Stampa…").IsVisible, "e nel clic destro"); Shot("menu-nota-stampa", (FrameworkElement)PresentationSource.FromVisual(Menu("Stampa…")).RootVisual); await Key(System.Windows.Input.Key.Escape);
            string saved = Path.Combine(dir, "una nota.pdf");
            await Click((FrameworkElement)w.FindName("PdfButton")); await Idle(1500); await Type(saved + "\n");
            for (int i = 0; i < 50 && !((TextBlock)w.FindName("BarText")).Text.Contains("una nota.pdf"); i++) await Idle(200);
            Check(File.Exists(saved), "il pulsante PDF chiede dove e la salva", ((TextBlock)w.FindName("BarText")).Text); w.HideBar();
            var before = System.Diagnostics.Process.GetProcessesByName("msedge").Select(p => p.Id).ToHashSet();
            System.Diagnostics.Process? Edge() => System.Diagnostics.Process.GetProcessesByName("msedge").FirstOrDefault(p => !before.Contains(p.Id) && p.MainWindowTitle == "Gabriele");
            w.Topmost = false;
            ed.TextArea.Focus(); await Key(System.Windows.Input.Key.P, Ctrl);
            for (int i = 0; i < 50 && Edge() == null; i++) await Idle(200);
            var printing = Edge(); Check(printing != null, "Ctrl+P apre la finestra di stampa di Edge sulla nota");
            if (printing != null)
            {
                await Idle(4000); await Key(System.Windows.Input.Key.Escape, anyWindow: true); // Annulla
                bool closed = await Task.Run(() => printing.WaitForExit(8000)); Check(closed, "annullando si chiude da sola");
                if (!closed) printing.Kill(true);
            }
            for (int i = 0; i < 30 && Directory.Exists(Path.Combine(Settings.Home, "export")); i++) await Idle(200);
            Check(!Directory.Exists(Path.Combine(Settings.Home, "export")), "e la copia della nota sparisce");
            w.Topmost = true; w.Activate(); await Idle(200);
        });
        await Group("modifiche da altri programmi", async () =>
        {
            await Click(Item("Bollette")); string d = Disk;
            File.WriteAllText(file, d.Replace("#urgente luce", "#urgente luce da fuori")); await Idle(1800);
            Check(Text.Contains("da fuori"), "la nota aperta si aggiorna da sola", Text);
            ed.TextArea.Focus(); ed.CaretOffset = ed.Text.Length; await Type(" MIO"); 
            File.WriteAllText(file, d.Replace("#urgente luce", "#urgente ALTRO")); string after = Disk;
            Check(after.Contains("MIO") && after.Contains("ALTRO"), "stessa nota cambiata in due posti: restano entrambe", after);
            await Idle(600); Shot("conflitto");
            using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { await Type("x"); await Idle(1800); Check(Bar2().Contains("salvare"), "file occupato: avvisa", Bar2()); }
            await Idle(4000); Check(!App.Store.Dirty && !Bar2().Contains("salvare"), "poi salva da sola", Bar2());
            File.WriteAllText(file, File.ReadAllText(file).Replace("# Casa", "# &#x20;Casa")); await Idle(1800);
            Check(Tree.Contains("|Casa:"), "spazio in codice nel titolo: non si vede", Tree);
            ShowAll(); await Idle(150);
            var sv = All<ScrollViewer>(list).First();
            var name = All<TextBlock>(list).First(t => t.Text.StartsWith("Bollette (conflitto"));
            name.Text += " con un nome molto lungo"; await Idle(150);
            Check(sv.ComputedHorizontalScrollBarVisibility != Visibility.Visible && name.TranslatePoint(new Point(name.ActualWidth, 0), list).X <= list.ActualWidth, "un nome lungo resta nell'elenco", $"{name.TranslatePoint(new Point(name.ActualWidth, 0), list).X} > {list.ActualWidth}");
            Shot("nome-lungo");
        });
        await Group("menu del file", async () =>
        {
            string two = Path.Combine(Settings.Home, "secondo.md"), three = Path.Combine(Settings.Home, "copia", "terzo.md"); Directory.CreateDirectory(Path.GetDirectoryName(three)!);
            var fb = (FrameworkElement)w.FindName("FileButton");
            await Click(fb); Shot("menu-piu", (FrameworkElement)VisualTreeHelper.GetParent(Menu("Nuovo file…"))); await Click(Menu("Nuovo file…")); await Idle(1500); await Type(two + "\n"); await Idle(1000);
            Check(App.Settings.File == two && File.Exists(two), "nuovo file", App.Settings.File);
            Check(w.CurrentNote!.Locked && title.Text == "Guida a PlainLeaf" && Text.Contains("# Tasti") && Listed.SequenceEqual(["Guida a PlainLeaf", "Nuova nota"]), "un file nuovo si apre sulla guida, bloccata", title.Text); Shot("file-nuovo");
            await Key(System.Windows.Input.Key.O, Ctrl); await Idle(1500); await Type(file + "\n"); await Idle(1000);
            Check(App.Settings.File == file && Tree.Contains("Gabriele"), "Ctrl+O apre un file", App.Settings.File);
            var kept = App.Store.Book.NotesIn(Zone.Active).Last(); w.Open(kept); await Idle(200);
            FrameworkElement Tab(string f) => ((StackPanel)w.FindName("FilesPanel")).Children.Cast<FrameworkElement>().First(t => (string)t.ToolTip == f);
            await Click(Tab(file), right: true); Shot("menu-linguetta"); await Click(Menu("Copia altrove…")); await Idle(1500); await Type(three + "\n"); await Idle(1000);
            Check(title.Text == kept.Title, "nella copia resta aperta la stessa nota", title.Text);
            Check(App.Settings.File == three && File.ReadAllText(three) == File.ReadAllText(file), "copia altrove", App.Settings.File);
            Check(Directory.Exists(Path.Combine(Path.GetDirectoryName(three)!, "immagini")), "copia anche le immagini");
            await Click(Tab(file)); await Idle(400); Check(App.Settings.File == file, "file recente", App.Settings.File);
            await Click(Tab(two), right: true); await Click(Menu("Togli dall'elenco"));
            Check(!App.Settings.Recent.Contains(two) && App.Settings.Recent.Contains(file) && File.Exists(two) && !Settings.Load().Recent.Contains(two), "tolto dall'elenco, il file resta", string.Join(" ", App.Settings.Recent));
        });
        await Group("sottocartelle", async () =>
        {
            string start = Tree;
            var kept = App.Store.Book.Serialize();
            await Click(Item("Casa"), right: true); await Click(Menu("Nuova sottocartella")); await Idle(200); await Type("Conti\n");
            Check(Tree.Contains("|Casa/Conti:"), "nuova sottocartella dal menu", Tree);
            await Click(Item("Conti")); await Key(System.Windows.Input.Key.N, Ctrl); await Type("Gas\ntesto gas"); await Idle(150);
            Check(Tree.Contains("Casa/Conti:Gas") && Disk.Contains("# Casa/Conti\n\n## Gas\n\ntesto gas"), "nota nella sottocartella, nel file", Tree);
            await Key(System.Windows.Input.Key.F, Ctrl); await Type("testo gas"); await Key(System.Windows.Input.Key.Down);
            Check(title.Text == "Gas" && list.SelectedItem is NoteItem, "Giù dalla ricerca apre la nota, non la sottocartella", title.Text);
            await Click(search); await Key(System.Windows.Input.Key.Escape);
            await Drag(Item("Gabriele"), Item("Conti")); Check(Tree.Contains("Casa/Conti:Gabriele,Gas"), "trascinare una nota nella sottocartella", Tree);
            Shot("sottocartelle");
            var going = Drag(Item("Scuola"), Item("Casa")); bool seen = false;
            while (!going.IsCompleted) { if (!seen && All<System.Windows.Documents.Adorner>(w).Any(a => a.GetType().Name == "DropMark")) { seen = true; Shot("trascina"); } await Task.Delay(10); }
            await going; Check(seen, "durante il trascinamento si vede dove andrà");
            Check(Tree.Contains("|Casa/Scuola:") && !Tree.StartsWith("Scuola"), "trascinare una cartella dentro un'altra", Tree);
            await Drag(Item("Scuola"), Item("Conti"), .1); Check(Tree.IndexOf("Casa/Scuola") < Tree.IndexOf("Casa/Conti"), "riordinare le sottocartelle", Tree);
            await Click(Item("Scuola"), right: true); await Click(Menu("Sposta in")); await Idle(400); await Click(Menu("Primo livello"));
            Check(Tree.Contains("|Scuola:"), "riportarla al primo livello dal menu", Tree);
            await Drag(Item("Casa"), Item("Scuola")); Check(!Tree.Contains("Scuola/Casa"), "niente terzo livello", Tree);
            await Click(Item("Casa")); await Key(System.Windows.Input.Key.R, Ctrl); await Idle(200); await Type("Home\n"); Check(Tree.Contains("Home/Conti:") && !Tree.Contains("Casa"), "rinominare la cartella principale", Tree);
            await Click(Item("Conti")); await Key(System.Windows.Input.Key.R, Ctrl); await Idle(200); await Type("Spese\n"); Check(Tree.Contains("Home/Spese:"), "rinominare la sottocartella", Tree);
            await Key(System.Windows.Input.Key.F, Ctrl); await Type("testo gas"); Check(Listed is ["Gas"], "la ricerca trova dentro le sottocartelle");
            await Key(System.Windows.Input.Key.Escape); await Idle(100);
            string before = Tree; await Click(Item("Home")); await Key(System.Windows.Input.Key.Delete); Check(!Tree.Contains("Home"), "eliminare anche le sottocartelle", Tree);
            await Click(All<Button>(w).First(b => b.Content?.ToString() == "Annulla")); Check(Tree == before, "Annulla le riporta", Tree);
            App.Store.Book.Folders = Notebook.Parse(kept).Folders; w.BookChanged(); app.Touch(); await Idle(200); Check(Tree == start, "situazione di partenza", Tree);
        });
        await Group("barra laterale", async () =>
        {
            Border Row(string name) => All<Border>(w).First(b => b.IsVisible && System.Windows.Automation.AutomationProperties.GetName(b) == name);
            string Shown() => string.Join(",", Listed);
            var kept = Disk; // also saves: changes still in memory would be merged with the file below
            File.WriteAllText(file, "# Uno\n\n## alfa\n\ntesto a\n\n## beta\n\n# Due\n\n## gamma\n\nvedi\n"); await Idle(1800);
            await Click(Row("Tutte le note")); Shot("barra"); Check(Shown() == "alfa,beta,gamma", "tutte le note", Shown());
            await Click(Item("beta"), right: true); await Click(Menu("Aggiungi ai preferiti")); await Click(Row("Preferiti"));
            Check(Shown() == "beta" && Disk.Contains("## beta ★"), "preferiti, anche nel file", Disk);
            await Click(Row("Tutte le note")); await Drag(Item("alfa"), Row("Preferiti")); await Click(Row("Preferiti"));
            Check(Shown() == "alfa,beta", "trascinare sui preferiti", Shown());
            bool Named(string name, string? text = null) => All<TextBlock>(Row(name)).Any(t => t.IsVisible && t.Text == (text ?? name));
            Check(Named("Preferiti") && Named("Tutte le note", "Tutte"), "i filtri mostrano il nome");
            Check(!All<Border>(w).Any(b => b.IsVisible && System.Windows.Automation.AutomationProperties.GetName(b) == "Senza cartella"), "senza note sciolte il filtro non si vede");
            await Click(Row("Tutte le note")); await Click(Item("gamma"), right: true); await Click(Menu("Sposta in")); await Idle(400); await Click(Menu("Senza cartella"));
            await Click(Row("Senza cartella")); Check(Shown() == "gamma" && Disk.StartsWith("## gamma"), "senza cartella", Disk);
            await Key(System.Windows.Input.Key.N, Ctrl); await Type("sciolta"); Check(App.Store.Book.Folders[0].Name == "" && App.Store.Book.Folders[0].Notes[0].Title == "sciolta", "nota nuova senza cartella", Disk);
            await Click(Row("Tutte le note")); await Click(Item("beta"), right: true); await Click(Menu("Archivia"));
            Check(!Shown().Contains("beta") && Disk.Contains("# Archivio/Uno\n\n## beta ★"), "archivia", Disk);
            await Click(Row("Archivio")); Shot("archivio"); Check(Shown() == "beta", "nell'archivio", Shown());
            await Click(Item("beta"), right: true); await Click(Menu("Ripristina")); await Click(Row("Tutte le note")); Check(Shown().EndsWith("beta,alfa"), "ripristina", Shown());
            await Click(Item("alfa")); await Key(System.Windows.Input.Key.Delete); Check(Disk.Contains("# Cestino/Uno\n\n## alfa ★\n\ntesto a"), "eliminata: va nel cestino", Disk);
            await Click(All<Button>(w).First(b => b.IsVisible && b.Content?.ToString() == "Annulla")); Check(Shown().EndsWith("beta,alfa") && !Disk.Contains("Cestino"), "Annulla la riporta al suo posto", Disk);
            await Drag(Item("Uno"), Row("Cestino")); Check(!Shown().Contains("alfa") && Disk.Contains("# Cestino/Uno\n\n## beta"), "trascinare una cartella nel cestino", Disk);
            await Click(Row("Cestino")); Shot("cestino"); Check(Shown() == "beta,alfa", "nel cestino", Shown());
            await Click(Item("alfa")); await Key(System.Windows.Input.Key.Delete); Check(!Disk.Contains("alfa"), "dal cestino: per sempre", Disk);
            await Click(Row("Cestino"), right: true); var asking = Click(Menu("Svuota il cestino")); await Idle(700); var box = Application.Current.Windows.OfType<Notice>().FirstOrDefault(); Check(box is { IsVisible: true, IsActive: true } && Math.Abs(box.Left + box.ActualWidth / 2 - w.Left - w.ActualWidth / 2) < 20, "chiede conferma, al centro della finestra", box?.Left + ""); await Key(System.Windows.Input.Key.Enter, anyWindow: true); await asking; await Idle(300);
            Check(Disk.Contains("Cestino") && !Application.Current.Windows.OfType<Notice>().Any(), "Invio per sbaglio non elimina", Disk);
            await Click(Row("Cestino"), right: true); var clearing = Click(Menu("Svuota il cestino")); await Idle(700); await Key(System.Windows.Input.Key.Left, anyWindow: true); await Key(System.Windows.Input.Key.Enter, anyWindow: true); await clearing; await Idle(300);
            Check(!Disk.Contains("Cestino"), "svuota il cestino", Disk);
            File.WriteAllText(file, kept); await Idle(1800); await Click(Row("Tutte le note"));
        });
        await Group("colonne", async () =>
        {
            string big = Path.Combine(Settings.Home, "grande.md");
            File.WriteAllText(big, string.Concat(Enumerable.Range(1, 12).Select(f => $"# {(f == 3 ? "C2/Dentro" : "C" + f)}\n\n" + string.Concat(Enumerable.Range(1, 6).Select(n => $"## n{f}.{n}\n\ntesto {f}-{n}\n\n")))));
            var tabs = (StackPanel)w.FindName("FilesPanel");
            FrameworkElement Tab(string f) => tabs.Children.Cast<FrameworkElement>().First(t => (string)t.ToolTip == f);
            string Order() => string.Join(",", App.Settings.Tabs.Select(Path.GetFileNameWithoutExtension));
            FrameworkElement Named(string name) => (FrameworkElement)w.FindName(name);
            FrameworkElement Arrow(string name) { DependencyObject d = Item(name); while (d is not TreeViewItem) d = VisualTreeHelper.GetParent(d); return All<System.Windows.Controls.Primitives.ToggleButton>(d).First(); }
            string List() => string.Join(",", Listed);
            Files.Switch(big); await Idle(400);
            Check(title.Text == "n1.1" && List() == "n1.1,n1.2,n1.3,n1.4,n1.5,n1.6", "un file si apre sulla cartella della sua nota", List());
            await Click(Item("C2")); Check(title.Text == "n2.1" && Listed.Length == 6, "un clic su una cartella mostra le sue note", title.Text + " " + List());
            await Click(Item("n2.4")); Check(title.Text == "n2.4", "un clic su una nota la apre", title.Text);
            await Drag(Item("n2.4"), Item("n2.1"), .1); Check(List() == "n2.4,n2.1,n2.2,n2.3,n2.5,n2.6", "trascinare una nota nella sua cartella", List());
            await Drag(Item("n2.6"), Item("C5")); Check(App.Store.Book.FindFolder("C5")!.Notes[0].Title == "n2.6" && Listed.Length == 5, "trascinarla in un'altra", List());
            await Click(Item("Dentro")); Check(title.Text == "n3.1", "sottocartella", title.Text);
            await Click(Item("C2")); Check(title.Text == "n2.4", "tornando si ritrova l'ultima nota letta", title.Text);
            await Key(System.Windows.Input.Key.Down); Check(title.Text == "n3.1", "frecce tra le cartelle", title.Text);
            await Click(Arrow("C2")); Check(!App.Store.Book.FindFolder("C2")!.Expanded, "chiudere le sottocartelle");
            await Click(Named("SectionsToggle")); Shot("colonne-strette"); Check(((FrameworkElement)w.FindName("Tree")).ActualWidth < 50 && tree.Items.Count == 12, "cartelle strette, con le sottocartelle", tree.ActualWidth + "");
            Check(!Named("NotesHead").IsVisible && ((TextBlock)Named("NotesName")).Text == "C2", "con le iniziali, il nome della cartella è sopra le note", ((TextBlock)Named("NotesName")).Text);
            string Paint(object o) => ((SolidColorBrush)((Panel)o).Background).Color.ToString(); string c2 = Paint(Named("NotesPane"));
            await Click(Item("C7")); Check(title.Text == "n7.1", "clic su una casella", title.Text);
            Check(Paint(Named("NotesPane")) != c2, "la colonna delle note prende il colore della cartella");
            await Drag(Item("n7.2"), Item("C8")); Check(App.Store.Book.FindFolder("C8")!.Notes[0].Title == "n7.2", "trascinare una nota su una casella");
            await Click(Named("SectionsToggle")); await Click(Named("FilesToggle")); Shot("file-larghi"); Check(((Grid)w.Content).ColumnDefinitions[0].ActualWidth > 100, "file larghi"); await Click(Named("FilesToggle"));
            await Click(Item("C8")); await Click(Item("n8.3")); string before = Order(); await Click(Tab(file)); await Idle(400); Check(App.Settings.File == file && Order() == before, "una linguetta apre il suo file, senza cambiare posto", Order());
            await Drag(Tab(big), Tab(App.Settings.Tabs[0]) is var first && first != Tab(big) ? first : Tab(App.Settings.Tabs[1])); Check(Order() != before, "trascinare una linguetta", Order());
            await Click(Tab(big)); await Idle(400); Check(title.Text == "n8.3" && ((TreeViewItem)tree.SelectedItem).Tag == App.Store.Book.FindFolder("C8"), "tornando su un file si ritrova la nota lasciata", title.Text); Check(!App.Store.Book.FindFolder("C2")!.Expanded && App.Store.Book.FindFolder("C4")!.Expanded, "le cartelle chiuse si ricordano");
            await Key(System.Windows.Input.Key.F, Ctrl); await Type("testo 9-3"); Check(Listed is ["n9.3"] && Named("NotesHead").IsVisible, "la ricerca guarda in tutte le cartelle", List()); Shot("cerca-tutte");
            await Click(Item("C6")); await Idle(200); Check(search.Text == "" && title.Text == "n6.1", "scegliere una cartella chiude la ricerca", title.Text);
            // Two files with the same word: both are looked into, and going from one to the other keeps the search.
            string far = Path.Combine(Settings.Home, "lontano.md"); File.WriteAllText(far, "# Zona\n\n## vicina\n\nzufolo #lontana\n\n## altra\n\nniente\n\n# Zona/Sotto\n\n## profonda\n\nzufolo\n");
            Files.Switch(far); await Idle(300); Files.Switch(big); await Idle(300); App.Store.Book.FindFolder("C4")!.Notes[0].Body = "zufolo"; app.Touch(); w.BookChanged();
            await Key(System.Windows.Input.Key.F, Ctrl); await Type("zufolo"); await Idle(400); Shot("cerca-file"); Check(Listed.Order().SequenceEqual(["n4.1", "profonda", "vicina"]), "la ricerca guarda in tutti i file", List());
            Check(All<FileHead>(w).Count(h => h.IsVisible) == 2, "un titolo per ogni file"); string found = List();
            await Click(Item("profonda")); await Idle(500); Check(App.Settings.File == far && title.Text == "profonda" && search.Text == "zufolo" && List() == found, "aprire un risultato di un altro file lascia la ricerca", title.Text + " " + List());
            Check(File.ReadAllText(big).Contains("zufolo"), "il file lasciato è salvato");
            await Click(Item("n4.1")); await Idle(500); Check(App.Settings.File == big && title.Text == "n4.1" && List() == found, "e si torna", title.Text + " " + List());
            await Click(search); await Key(System.Windows.Input.Key.Down); await Idle(400); string one = title.Text; await Key(System.Windows.Input.Key.Down); await Idle(400); string two = title.Text; await Key(System.Windows.Input.Key.Down); await Idle(400);
            Check(string.Join(",", one, two, title.Text) == found, "le frecce passano da un file all'altro", string.Join(",", one, two, title.Text));
            await Click(Item("n4.1")); await Idle(400); await Drag(Item("vicina"), Item("C5")); await Idle(400); Check(File.ReadAllText(far).Contains("## vicina") && !App.Store.Book.Notes.Any(n => n.Title == "vicina") || App.Settings.File == far, "una nota di un altro file non si trascina nelle cartelle di questo");
            if (App.Settings.File != big) { await Click(Item("n4.1")); await Idle(400); }
            await Click(Item("vicina"), right: true); await Idle(300); Check(App.Settings.File == far && title.Text == "vicina" && Menu("Archivia") != null, "clic destro su un risultato di un altro file: prima lo apre", title.Text); await Key(System.Windows.Input.Key.Escape, anyWindow: true);
            await Click(Tab(big)); await Idle(400); Check(search.Text == "" && title.Text == "n4.1" && !Named("NotesClose").IsVisible, "una linguetta chiude la ricerca", title.Text);
            await Key(System.Windows.Input.Key.F, Ctrl); await Type("zufolo"); await Idle(300); Check(((TextBlock)Named("NotesWords")).Text == "zufolo", "sopra i risultati c'è quello che si cerca");
            await Click(Named("NotesClose")); Check(search.Text == "" && !Named("NotesHead").IsVisible && List().StartsWith("n4.1,n4.2"), "la × dei risultati torna alle note della cartella", List());
            App.Settings.Recent.Remove(far); File.Delete(far); w.BookChanged(); await Click(Item("C6")); await Idle(200);
            Check(((TextBlock)Named("NotesName")).Text == "C6", "sopra le note, il nome della cartella"); Shot("senza-testata");
            { double Y(FrameworkElement e) => e.TranslatePoint(default, w).Y; var top = All<TreeViewItem>((TreeView)Named("Tree")).First(); var line = All<ListBoxItem>((ListBox)Named("NoteList")).First(); Check(Math.Abs(Y(top) - Y(line)) < 2, "la prima nota è all'altezza della prima cartella", $"{Y(top)}, {Y(line)}"); Check(Math.Abs(Y(Named("SectionsLine")) - Y(Named("NotesLine"))) < 1, "le due linee sono alla stessa altezza"); }
            await Click(Named("NewNoteButton")); Check(Listed.Length == 7 && title.IsKeyboardFocused && App.Store.Book.FindFolder("C6")!.Notes.Count == 7, "il pulsante sopra le note ne crea una nella cartella", List()); await Click(Item("n6.1")); App.Store.Book.FindFolder("C6")!.Notes.RemoveAt(0); app.Touch(); w.BookChanged();
            await Click(Item("n6.3")); await Key(System.Windows.Input.Key.Delete); Check(List() == "n6.1,n6.2,n6.4,n6.5,n6.6" && title.Text.StartsWith("n6"), "eliminare una nota lascia nella cartella", title.Text + " " + List());
            await Click(Item("n6.4")); int active = App.Store.Book.NotesIn(Zone.Active).Count(); await Drag(Tab(file), (FrameworkElement)((StackPanel)Named("ViewsBottom")).Children[1]);
            Check(App.Store.Book.NotesIn(Zone.Active).Count() == active, "una linguetta lasciata sul cestino non elimina la nota aperta");
            await Drag(Tab(file), Item("C9")); Check(App.Store.Book.FindFolder("C9")!.Notes.Count == 6 && Listed.Length == 5, "né la sposta, se lasciata su una cartella", List());
            await Click((FrameworkElement)((Grid)Named("ViewsSwitch")).Children[1]); await Click(Item("C7")); Check(List() == "n7.1,n7.3,n7.4,n7.5,n7.6", "dai preferiti a una cartella: tutte le sue note", List());
            await Click(Item("C6")); await Key(System.Windows.Input.Key.F, Ctrl); await Type("testo 9-3"); await Click(Item("n9.3")); await Click(Named("SearchClear"));
            Check(((TreeViewItem)tree.SelectedItem).Tag == App.Store.Book.FindFolder("C9") && Listed.Length == 6, "chiusa la ricerca, è scelta la cartella della nota aperta", List());
            await Type("testo 9-4"); await Click(Item("C9")); Check(search.Text == "" && Listed.Length == 6, "un clic sulla cartella già scelta chiude la ricerca", search.Text);
            await Click(Item("C6"));
            app.SaveNow(); File.WriteAllText(big, File.ReadAllText(big) + "\n# Nuova\n\n## fuori\n\nx\n"); await Idle(1800); Check(Listed.Length == 5 && All<TextBlock>(tree).Any(t => t.Text == "Nuova"), "modifica da fuori: si resta dove si era", List());
            // All the files in one document; one that is not there is said.
            string out_ = Path.Combine(Settings.Home, "tutte.html"); App.Settings.Tabs.Add(Path.Combine(Settings.Home, "perso.md")); App.Settings.Recent.Add(App.Settings.Tabs[^1]);
            await Click(Named("ExportButton")); Shot("menu-esporta-tutti", (FrameworkElement)VisualTreeHelper.GetParent(Menu("Esporta tutto in PDF…"))); await Click(Menu("Esporta tutti i file in HTML…")); await Idle(1500); await Type(out_ + "\n"); await Idle(1200);
            string page = File.Exists(out_) ? File.ReadAllText(out_) : ""; Shot("esportati-tutti");
            Check(page.Contains(">grande</h1>") && page.Contains(">" + Path.GetFileNameWithoutExtension(file) + "</h1>") && page.Contains("testo 9-3") && ((TextBlock)Named("BarText")).Text.Contains("perso"), "esportare tutti i file in uno", ((TextBlock)Named("BarText")).Text);
            App.Settings.Recent.RemoveAt(App.Settings.Recent.Count - 1); w.HideBar(); w.BookChanged();
            // Another name for a file; the quick notes always in the same one.
            async Task Rename(string f, string to) { await Click(Tab(f), right: true); await Click(Menu("Rinomina")); await Idle(300); await Type(to); await Key(System.Windows.Input.Key.Enter); await Idle(300); }
            string kept = Order(), small = file, renamed = Path.Combine(Settings.Home, "grande due.md"), shown = title.Text;
            App.Settings.QuickFile = big; App.Settings.QuickFolder = "C5";
            await Rename(big, "grande due");
            Check(File.Exists(renamed) && !File.Exists(big) && App.Settings.File == renamed && App.Settings.QuickFile == renamed && Order() == kept.Replace("grande", "grande due") && title.Text == shown && ((TextBlock)Named("FileName")).Text == "grande due", "rinominare il file aperto", Order() + " " + title.Text);
            await Type("x"); app.SaveNow(); Check(!File.Exists(big) && App.Settings.Recent.Count(r => r == renamed) == 1, "dopo si salva col nome nuovo");
            await Click(Tab(small)); await Idle(400); int here = App.Store.Book.Notes.Count();
            app.ShowQuick(); await Idle(400); var q = Win<QuickWindow>(); Shot("rapida-file", q); Check(q.Title.EndsWith("grande due") && All<ComboBox>(q).First().Text == "C5", "la nota rapida dice in che file va", q.Title);
            await Type("Rapida altrove"); await Key(System.Windows.Input.Key.Enter, Ctrl); await Idle(300);
            Check(!q.IsVisible && Store.Peek(renamed).FindFolder("C5")!.Notes[0].Title == "Rapida altrove" && App.Store.Book.Notes.Count() == here && App.Settings.File == small, "e ci va, qualunque file sia aperto");
            await Rename(renamed, "grande"); Check(File.Exists(big) && App.Settings.Recent.Contains(big) && App.Settings.QuickFile == big && App.Settings.File == small, "rinominare un file non aperto", Order());
            App.Settings.QuickFile = Path.Combine(Settings.Home, "sparito.md"); app.ShowQuick(); await Idle(300); Check(All<TextBlock>(q).Any(t => t.Text.Contains("sparito")) && !q.Title.Contains("grande"), "file delle note rapide sparito: lo dice", q.Title); await Key(System.Windows.Input.Key.Escape);
            await Click(All<Button>(w).First(b => (string?)b.ToolTip == L.T("Impostazioni"))); var set = Win<SettingsWindow>(); var into = All<ComboBox>(set).ElementAt(2);
            into.SelectedIndex = App.Settings.Recent.IndexOf(big) + 1; await Idle(200); Check(App.Settings.QuickFile == big && All<ComboBox>(set).ElementAt(3).Items.Contains("C5"), "impostazioni: file e sue cartelle"); Shot("impostazioni-file", set);
            into.SelectedIndex = 0; await Idle(100); Check(App.Settings.QuickFile == "" && !All<ComboBox>(set).ElementAt(3).Items.Contains("C5"), "impostazioni: quello aperto"); await Key(System.Windows.Input.Key.Escape);
            await Click(Tab(big)); await Idle(400); await Click(Item("C6")); await Idle(200);
            // To another file.
            Notebook There() => Store.Peek(file); string bar() => ((TextBlock)Named("BarText")).Text;
            Button BarButton(string t) => All<Button>(Named("BarButtons")).First(b => (string)b.Content == t);
            int there = There().Notes.Count();
            await Drag(Item("n6.2"), Tab(file)); await Idle(300); Shot("altro-file");
            Check(There().FindFolder("C6")?.Notes is [{ Title: "n6.2", Body: "testo 6-2" }] && !File.ReadAllText(big).Contains("n6.2") && List() == "n6.1,n6.4,n6.5,n6.6" && App.Settings.File == big, "trascinare una nota su una linguetta la sposta in quel file", bar() + " " + List());
            await Click(BarButton("Annulla")); await Idle(300); Check(List() == "n6.1,n6.2,n6.4,n6.5,n6.6" && File.ReadAllText(big).Contains("n6.2") && There().Notes.Count() == there && There().FindFolder("C6") == null, "annulla: torna al suo posto e di là non resta nulla", List());
            string goal = There().In(Zone.Active).First(f => f.Name != "" && There().Parent(f) == null).Name;
            await Click(Item("n6.4"), right: true); await Click(Menu("Sposta in")); await Click(Menu("Altro file")); await Click(Menu(Path.GetFileNameWithoutExtension(file))); await Idle(300); await Click(Menu(goal)); await Idle(300);
            Check(There().FindFolder(goal)!.Notes[0].Title == "n6.4" && !Listed.Contains("n6.4"), "dal menu, nella cartella scelta", bar() + " " + goal);
            await Click(BarButton("Apri")); await Idle(400); Check(App.Settings.File == file && title.Text == "n6.4", "Apri porta alla nota spostata", title.Text); await Click(Tab(big)); await Idle(400);
            await Drag(Item("C2"), Tab(file)); await Idle(300); Check(There().FindFolder("C2/Dentro")?.Notes.Count == 6 && App.Store.Book.FindFolder("C2/Dentro") == null && App.Store.Book.FindFolder("C2") == null, "una cartella va via con le sottocartelle", bar());
            await Click(BarButton("Annulla")); await Idle(300); Check(There().FindFolder("C2") == null && App.Store.Book.FindFolder("C2/Dentro")?.Notes.Count == 6, "e torna intera", bar());
            await Click(Tab(file)); await Idle(400); await Click(Tab(big), right: true); await Click(Menu("Togli dall'elenco")); Check(tabs.Children.Count == App.Settings.Recent.Count && !App.Settings.Recent.Contains(big) && File.Exists(big), "togliere una linguetta", Order());
        });
        await Group("guida e lingue", async () =>
        {
            // Any text that is still in Italian although the table has a different translation. File names are left out: they are not translated.
            string Italian(DependencyObject o) => string.Join(", ", All<TextBlock>(o).Where(t => t.IsVisible && t.Name != "FileName" && !((StackPanel)w.FindName("FilesPanel")).IsAncestorOf(t)).Select(t => t.Text).Concat(All<FrameworkElement>(o).Select(e => e.ToolTip as string ?? ""))
                .Where(t => t != "Appunti" && L.Texts.ContainsKey(t) && !L.Texts[t].Contains(t)).Distinct()); // "Appunti": the folder of the guide, a name in the file
            await Click(Item("Bollette")); await Click(ed, .5, .5);
            foreach (var (index, code) in new[] { (1, "it"), (2, "en"), (3, "fr"), (4, "es") })
            {
                if (code != "it")
                {
                    var before = Text;
                    await Click(All<Button>(w).First(b => (string?)b.ToolTip == L.T("Impostazioni")));
                    var s = Win<SettingsWindow>();
                    Shot("impostazioni-" + L.Code, s);
                    Check(L.Code == "it" || Italian(s) == "", "impostazioni tradotte: " + L.Code, Italian(s));
                    var box = All<ComboBox>(s).ElementAt(1);
                    await Click(box); await Key(System.Windows.Input.Key.Down); await Key(System.Windows.Input.Key.Enter); await Idle(600);
                    Bind(); await Idle(300);
                    Check(L.Code == code && App.Settings.Language == code && app.Windows.OfType<MainWindow>().Count() == 1, "lingua cambiata: " + code, L.Code);
                    Check(title.Text == "Bollette" && Text == before, "stessa nota aperta: " + code, title.Text);
                    Check(Italian(w) == "", "finestra tradotta: " + code, Italian(w));
                }
                Shot("finestra-" + code);
                // The guide is one note, in the language of the interface; deleted, the button makes a new one.
                var help = (FrameworkElement)w.FindName("HelpButton"); int notes = App.Store.Book.Notes.Count();
                await Click(help); await Idle(300); var guide = w.CurrentNote!; string name = title.Text;
                Check(guide.Locked && ed.Locked && name.Contains("PlainLeaf") && Listed.Contains(name) && Disk.Contains("## " + name + " 🔒"), "guida: " + code, name);
                Check(App.Store.Book.Notes.Count() == notes + (code == "it" ? 1 : 0), "una guida sola: " + code, App.Store.Book.Notes.Count() + "");
                Shot("guida-" + code);
                if (code == "en")
                {
                    App.Store.Book.Send(guide, Zone.Trash); w.BookChanged(); await Click(Item("Bollette")); await Click(help); await Idle(300);
                    Check(w.CurrentNote != guide && title.Text == name && App.Store.Book.NotesIn(Zone.Active).Contains(w.CurrentNote!) && App.Store.Book.NotesIn(Zone.Trash).Contains(guide), "eliminata, il ? ne fa una nuova e lascia quella nel cestino", title.Text);
                }
                await Click(Item("Bollette")); await Click(ed, .5, .5);
            }
            await Click(ed, .5, .5); await Type("\n/tabl\n"); Check(Cell(0, 0).Text == "Columna 1", "menu / in spagnolo", Text);
            await Key(System.Windows.Input.Key.Z, Ctrl); await Key(System.Windows.Input.Key.Escape); await Fresh("#urgente luce da fuori MIOx");
            App.Settings.Language = "it"; app.ChangeLanguage(); await Idle(400); Bind(); await Idle(300);
            Check(title.Text == "Bollette" && L.Code == "it", "ritorno all'italiano", title.Text);
        });
        await Group("chiusura", async () =>
        {
            App.Settings.Theme = "chiaro"; Theme.Apply("chiaro"); await Idle(500);
            await Click(Item("Bollette")); await Click(ed, .5, .9); await Type(" ultima frase"); w.WindowState = WindowState.Maximized; await Idle(300); // left unsaved: Quit must save it
        });
    }
}
