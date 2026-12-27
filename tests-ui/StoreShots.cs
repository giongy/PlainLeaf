// The pictures of the Microsoft Store: the real app on made-up notes, beside a few words, in the four languages.
// Run with: dotnet run --project tests-ui -c Release -- store [guide]        (writes store\images, or just the picture of the guide; do not touch the PC meanwhile)
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PlainLeaf;

static class StoreShots
{
    record Words(string Notes, string First, string Recipe, string Cheat, string Quick, string[] Features, string[] Heads);

    static MainWindow w = null!;
    static string file = "";

    public static async Task Run(App app, string notesFile, string images, bool onlyGuide)
    {
        file = notesFile;
        foreach (var code in L.Codes)
        {
            var t = Texts[code];
            var x = Others[code];
            string dir = Path.Combine(images, code);
            Directory.CreateDirectory(dir);
            void Save(string name, int head, params (ImageSource Image, Point At)[] pictures) => Compose(Path.Combine(dir, name + ".png"), t, head < 0 ? x.Head : t.Heads[head], head == 0, pictures);
            // The folder at the top gets some more notes, and the file some more folders.
            string notes = t.Notes.ReplaceLineEndings("\n").Trim();
            notes = notes.Insert(notes.IndexOf("\n# ") + 1, x.More) + "\n\n" + x.Folders;

            void Fresh(string folder) // a file of its own each time: nothing left from the picture before
            {
                string at = Path.Combine(Path.GetDirectoryName(file)!, code + folder);
                Directory.CreateDirectory(at);
                string[] files = [.. new[] { x.Name, x.Second, x.Third }.Select(n => Path.Combine(at, n + ".md"))];
                foreach (var (f, text) in files.Zip([notes + "\n", x.SecondNotes, x.ThirdNotes])) File.WriteAllText(f, text);
                (App.Settings.Recent, App.Settings.Tabs) = ([.. files], [.. files]);
                Files.Switch(files[0]);
            }

            App.Settings.Language = code;
            App.Settings.Theme = "chiaro"; // the main one of the listing
            Theme.Apply("chiaro");
            Fresh("");
            app.ChangeLanguage();
            await UiTests.Idle(500);
            w = app.Windows.OfType<MainWindow>().First(x => x.IsVisible);
            (w.Left, w.Top, w.Width, w.Height, w.Topmost) = (120, 60, 1130, 720, true);
            var ed = (NoteEditor)w.FindName("Editor");

            if (onlyGuide) { await ShowGuide(); continue; }
            await Show(t.First);
            var first = Grab(w);
            Save("1-overview", 0, (first, Right(first)));

            await Show(t.Cheat);
            var cheat = Grab(w);
            Save("2-formatting", 1, (cheat, Right(cheat)));

            w.NewNote(App.Store.Book.Folders[0], L.T("Nuova nota"));
            await UiTests.Idle(300);
            ed.TextArea.Focus();
            await Input.Type("/");
            await UiTests.Idle(500);
            if (!ed.SlashOpen) throw new Exception("il menu / non si è aperto");
            var slash = Grab(w);
            Save("3-slash-menu", 2, (slash, Right(slash)));
            await Input.Key(Key.Escape);
            Fresh("-2");

            await Show(t.Recipe);
            var tree = Grab(w);
            Save("4-folders", 3, (tree, Right(tree)));

            await Show(t.First);
            var search = (TextBox)w.FindName("Search");
            search.Text = x.Find;
            await UiTests.Idle(900);
            if (((ListBox)w.FindName("NoteList")).Items.Count < 3) throw new Exception("la ricerca non trova niente negli altri file");
            var found = Grab(w);
            Save("5-search", -1, (found, Right(found)));
            search.Text = "";

            await Show(t.First);
            app.ShowQuick();
            var q = app.Windows.OfType<QuickWindow>().First(x => x.IsVisible);
            q.Editor.SetText(t.Quick);
            q.Editor.CaretOffset = q.Editor.Text.Length;
            (q.Left, q.Top) = (w.Left + 560, w.Top + 330);
            await UiTests.Idle(500);
            var quick = Grab(w);
            Save("6-quick-note", 4, (quick, Right(quick)));
            q.Editor.SetText("");
            q.Hide();

            var plain = PlainText(x.Name + ".md", string.Join("\n", notes.Split('\n').Take(25)));
            await Show(t.First);
            var again = Grab(w);
            Save("7-one-file", 5, (again, new Point(690, 90)), (plain, new Point(1130, 400)));

            var themes = new List<ImageSource>();
            foreach (var name in new[] { "neutro", "scuro", "carta" }) { Theme.Apply(name); await UiTests.Idle(400); themes.Add(Grab(w)); }
            Save("8-themes", 6, (themes[0], new Point(684, 50)), (themes[1], new Point(724, 180)), (themes[2], new Point(764, 310)));
            Theme.Apply("chiaro");
            Fresh("-3");
            await ShowGuide();

            async Task ShowGuide()
            {
                await Show(Guide.In(App.Store.Book, App.Store.Book.Folders[0].Name, out _).Title);
                if (!w.CurrentNote!.Locked) throw new Exception("la guida non ha il lucchetto");
                var guide = Grab(w);
                Compose(Path.Combine(dir, "9-guide.png"), t, GuideHeads[code], false, [(guide, Right(guide))]);
                Console.WriteLine("ok    " + code);
            }
        }
    }

    static async Task Show(string note)
    {
        w.Open(App.Store.Book.Folders.SelectMany(f => f.Notes).First(n => n.Title == note));
        w.RefreshTree(w.CurrentNote);
        w.Activate();
        ((TextBox)w.FindName("TitleBox")).CaretIndex = 0;
        Keyboard.ClearFocus();
        await UiTests.Idle(500);
    }

    static Point Right(ImageSource i) => new(1840 - i.Width, (1080 - i.Height) / 2);

    /// <summary>The window as it is on the screen, title bar and open menus included.</summary>
    static ImageSource Grab(Window window)
    {
        DwmGetWindowAttribute(new WindowInteropHelper(window).Handle, 9, out RECT r, 16);
        r = new RECT { L = r.L + 1, T = r.T + 1, R = r.R - 1, B = r.B - 1 }; // without the border, half transparent
        IntPtr screen = GetDC(0), memory = CreateCompatibleDC(screen), bitmap = CreateCompatibleBitmap(screen, r.R - r.L, r.B - r.T), old = SelectObject(memory, bitmap);
        BitBlt(memory, 0, 0, r.R - r.L, r.B - r.T, screen, r.L, r.T, 0x00CC0020);
        SelectObject(memory, old);
        var image = Imaging.CreateBitmapSourceFromHBitmap(bitmap, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        image.Freeze();
        DeleteObject(bitmap); DeleteDC(memory); ReleaseDC(0, screen);
        return image;
    }

    // ---------- the page ----------

    static readonly FontFamily Ui = new("Segoe UI Variable Display, Segoe UI"), Icons = new("Segoe Fluent Icons, Segoe MDL2 Assets"), Mono = new("Cascadia Mono, Consolas");
    static readonly string[] Signs = ["\uE8A5", "\uE8B7", "\uE80A", "\uE765", "\uE70B", "\uE74E", "\uE790", "\uE72E"];

    static SolidColorBrush Colour(string c) => new((Color)ColorConverter.ConvertFromString(c));

    static FormattedText Line(string s, double size, string colour, bool bold = false, FontFamily? font = null, double width = 0)
    {
        var f = new FormattedText(s, L.Culture, FlowDirection.LeftToRight, new Typeface(font ?? Ui, FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, Colour(colour), 1);
        if (width > 0) f.MaxTextWidth = width;
        return f;
    }

    static ImageSource PlainText(string name, string text)
    {
        const int W = 700, H = 600;
        var v = new DrawingVisual();
        using (var d = v.RenderOpen())
        {
            d.DrawRectangle(Colour("#FBFBFB"), null, new Rect(0, 0, W, H));
            d.DrawRectangle(Colour("#E9EEF3"), null, new Rect(0, 0, W, 40));
            d.DrawText(Line(name, 14, "#222222"), new Point(18, 10));
            double y = 56;
            foreach (var l in text.Split('\n')) { d.DrawText(Line(l, 14.5, l.StartsWith('#') ? "#14593F" : "#222222", l.StartsWith('#'), Mono), new Point(18, y)); y += 21; }
        }
        var r = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32);
        r.Render(v);
        return r;
    }

    static void Compose(string path, Words t, string head, bool list, (ImageSource Image, Point At)[] pictures)
    {
        var page = new Grid { Width = 1920, Height = 1080, Background = new LinearGradientBrush(Colour("#0F3226").Color, Colour("#256B4F").Color, 45) };
        foreach (var (image, at) in pictures)
            page.Children.Add(new Border
            {
                Width = image.Width, Height = image.Height, CornerRadius = new CornerRadius(8), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(at.X, at.Y, 0, 0), Background = new ImageBrush(image), Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 50, ShadowDepth = 14, Direction = 270, Opacity = .55 }
            });

        var words = new DrawingVisual();
        using (var d = words.RenderOpen())
        {
            var icon = BitmapDecoder.Create(new Uri(Path.Combine(AppContext.BaseDirectory, "app.ico")), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.MaxBy(f => f.PixelWidth)!;
            var parts = head.Split('|');
            FormattedText big = Line(parts[0], 42, "#FFFFFF", true, null, 540), small = Line(parts[1], 21, "#C4DCD0", false, null, 540);
            double y = list ? 96 : (1080 - (90 + big.Height + 18 + small.Height)) / 2;
            d.DrawImage(icon, new Rect(84, y, 44, 44));
            d.DrawText(Line("PlainLeaf", 23, "#FFFFFF", true), new Point(142, y + 6));
            y += 90;
            d.DrawText(big, new Point(84, y));
            y += big.Height + 18;
            d.DrawText(small, new Point(84, y));
            y += small.Height + 34;
            if (list)
                for (int i = 0; i < t.Features.Length; i++, y += 78)
                {
                    var f = t.Features[i].Split('|');
                    d.DrawText(Line(Signs[i], 24, "#8FE3B8", false, Icons), new Point(86, y + 4));
                    d.DrawText(Line(f[0], 20, "#FFFFFF", true), new Point(130, y - 2));
                    d.DrawText(Line(f[1], 16, "#C4DCD0", false, null, 500), new Point(130, y + 26));
                }
            if (y > 1080) throw new Exception("testo troppo lungo: " + path);
        }
        var size = new Size(1920, 1080);
        page.Measure(size);
        page.Arrange(new Rect(size));
        page.UpdateLayout();
        var all = new RenderTargetBitmap(1920, 1080, 96, 96, PixelFormats.Pbgra32);
        all.Render(page);
        all.Render(words);
        // Without transparency, as the Store asks.
        var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(new FormatConvertedBitmap(all, PixelFormats.Bgr24, null, 0)) } };
        using var f2 = File.Create(path);
        png.Save(f2);
    }

    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h, int attribute, out RECT r, int size);
    [DllImport("user32")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);
    [DllImport("gdi32")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32")] static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32")] static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, uint op);

    // ---------- the words ----------

    static string Notes(string work, string first, string intro, string todo, string[] tasks, string who, string head, string[] rows, string see, string ideasLink,
        string cheat, string cheatBody, string clients, string client, string clientBody, string home, string shopping, string shoppingBody, string recipes, string recipe, string recipeBody, string ideas, string ideasBody) => $"""
        # {work}

        ## {first}

        {intro}

        ### {todo}

        - [x] {tasks[0]}
        - [x] {tasks[1]}
        - [ ] {tasks[2]}

        ### {who}

        | {head} |
        | --- | --- | --- |
        | {rows[0]} |
        | {rows[1]} |
        | {rows[2]} |

        {see} {ideasLink}.

        ## {cheat}

        {cheatBody}

        ## {ideas}

        {ideasBody}

        # {work}/{clients}

        ## {client}

        {clientBody}

        # {home}

        ## {shopping}

        {shoppingBody}

        # {home}/{recipes}

        ## {recipe}

        {recipeBody}

        """;

    /// <summary>What fills the other tabs and folders. Find: a word that is in all three files.</summary>
    record Extra(string Name, string More, string Folders, string Second, string SecondNotes, string Third, string ThirdNotes, string Find, string Head);

    static readonly Dictionary<string, Extra> Others = new()
    {
        ["en"] = new("Notes", "## Monday meeting\n\n- dates\n- budget\n\n## Suppliers\n\nTwo quotes to compare.\n\n## Holidays\n\nClosed from the 24th.\n\n",
            "## Lentil soup\n\nForty minutes.\n\n## Apple pie\n\nFour apples.\n\n# Books\n\n## To read\n\n- two novels\n\n## Quotes\n\n> Less, but better.\n\n# Car\n\n## Service\n\nOil in March.\n\n# Garden\n\n## Spring jobs\n\nPrune the roses.\n\n# Health\n\n## Appointments\n\nDentist on the 20th.\n",
            "Travel", "# Portugal\n\n## Lisbon in May\n\nPhotos from the viewpoint, at sunset.\n\n## Flights\n\nFrom Monday.\n", "Studies", "# Art\n\n## The Impressionists\n\nPaintings and photos of Paris.\n\n# English\n\n## Verbs\n\nTen a day.\n", "photos",
            "Search everywhere.|One box at the top looks through all the files at once. The results are grouped by file."),
        ["it"] = new("Note", "## Riunione del lunedì\n\n- date\n- spese\n\n## Fornitori\n\nDue preventivi da confrontare.\n\n## Ferie\n\nChiusi dal 24.\n\n",
            "## Zuppa di lenticchie\n\nQuaranta minuti.\n\n## Torta di mele\n\nQuattro mele.\n\n# Libri\n\n## Da leggere\n\n- due romanzi\n\n## Citazioni\n\n> Meno, ma meglio.\n\n# Auto\n\n## Tagliando\n\nOlio a marzo.\n\n# Giardino\n\n## Lavori di primavera\n\nPotare le rose.\n\n# Salute\n\n## Visite\n\nDentista il 20.\n",
            "Viaggi", "# Portogallo\n\n## Lisbona a maggio\n\nFoto dal belvedere, al tramonto.\n\n## Voli\n\nDa lunedì.\n", "Studio", "# Arte\n\n## Gli impressionisti\n\nQuadri e foto di Parigi.\n\n# Inglese\n\n## Verbi\n\nDieci al giorno.\n", "foto",
            "Cerca dappertutto.|Una sola casella in alto guarda in tutti i file insieme. I risultati sono divisi per file."),
        ["fr"] = new("Notes", "## Réunion du lundi\n\n- dates\n- budget\n\n## Fournisseurs\n\nDeux devis à comparer.\n\n## Congés\n\nFermé dès le 24.\n\n",
            "## Soupe de lentilles\n\nQuarante minutes.\n\n## Tarte aux pommes\n\nQuatre pommes.\n\n# Livres\n\n## À lire\n\n- deux romans\n\n## Citations\n\n> Moins, mais mieux.\n\n# Voiture\n\n## Révision\n\nVidange en mars.\n\n# Jardin\n\n## Au printemps\n\nTailler les rosiers.\n\n# Santé\n\n## Rendez-vous\n\nDentiste le 20.\n",
            "Voyages", "# Portugal\n\n## Lisbonne en mai\n\nPhotos du belvédère, au coucher du soleil.\n\n## Vols\n\nDès lundi.\n", "Études", "# Art\n\n## Les impressionnistes\n\nTableaux et photos de Paris.\n\n# Anglais\n\n## Verbes\n\nDix par jour.\n", "photos",
            "Cherchez partout.|Un seul champ, en haut, parcourt tous les fichiers à la fois. Les résultats sont classés par fichier."),
        ["es"] = new("Notas", "## Reunión del lunes\n\n- fechas\n- gastos\n\n## Proveedores\n\nDos presupuestos que comparar.\n\n## Vacaciones\n\nCerrado desde el 24.\n\n",
            "## Sopa de lentejas\n\nCuarenta minutos.\n\n## Tarta de manzana\n\nCuatro manzanas.\n\n# Libros\n\n## Para leer\n\n- dos novelas\n\n## Citas\n\n> Menos, pero mejor.\n\n# Coche\n\n## Revisión\n\nAceite en marzo.\n\n# Jardín\n\n## En primavera\n\nPodar los rosales.\n\n# Salud\n\n## Consultas\n\nDentista el 20.\n",
            "Viajes", "# Portugal\n\n## Lisboa en mayo\n\nFotos desde el mirador, al atardecer.\n\n## Vuelos\n\nDesde el lunes.\n", "Estudios", "# Arte\n\n## Los impresionistas\n\nCuadros y fotos de París.\n\n# Inglés\n\n## Verbos\n\nDiez al día.\n", "fotos",
            "Busca en todas partes.|Una sola casilla, arriba, mira en todos los archivos a la vez. Los resultados se agrupan por archivo."),
    };

    static readonly Dictionary<string, string> GuideHeads = new()
    {
        ["en"] = "The guide is a note.|Every new file starts with it: it shows what the app does, by using it. The padlock keeps it as it is.",
        ["it"] = "La guida è una nota.|Ogni file nuovo comincia da qui: mostra cosa fa l'app, usandola. Il lucchetto la lascia com'è.",
        ["fr"] = "Le guide est une note.|Chaque nouveau fichier commence par elle : elle montre ce que fait l'application, en l'utilisant. Le cadenas la garde telle quelle.",
        ["es"] = "La guía es una nota.|Cada archivo nuevo empieza por ella: muestra lo que hace la aplicación, usándola. El candado la deja como está.",
    };

    static readonly Dictionary<string, Words> Texts = new()
    {
        ["en"] = new(Notes("Work", "Website launch", "We go live on **Monday 12**, at <mark>9 in the morning</mark>. #work #urgent", "To do", ["Final texts", "Photos for the home page", "Try the contact form"],
                "Who does what", "Task | Who | By", ["Design | Anna | Wednesday", "Texts | Marco | Thursday", "Testing | Julia | Friday"], "See also", "[Ideas](#ideas)",
                "Server notes", "Restart the site after **every** update, *never* during the day. #work\n\n### Commands\n\n```\ncd /srv/site\ngit pull\nsystemctl restart site\n```\n\n> Before you start, <mark>🔴tell the team</mark>.\n\n### Addresses\n\n| Name | Port | Use |\n| --- | --- | --- |\n| web-01 | 443 | <mark>🟢public site</mark> |\n| web-02 | 8443 | tests |\n\nThe log is in `/var/log/site`, the ~~old~~ new one.",
                "Clients", "Green Garden", "They call back in January. #calls", "Home", "Shopping list", "- [ ] milk\n- [ ] bread\n- [x] apples\n\n#shopping",
                "Recipes", "Pancakes", "For **four people**, ready in twenty minutes. #breakfast\n\n### Ingredients\n\n- 200 g flour\n- 2 eggs\n- 300 ml milk\n- a pinch of salt\n\n### Method\n\n1. Mix the eggs with the milk.\n2. Add the flour a little at a time.\n3. Rest for ten minutes, then cook in a hot pan.\n\n> Better with maple syrup.",
                "Ideas", "- newsletter once a month\n- a page with the questions people ask most\n\n#ideas"),
            "Website launch", "Pancakes", "Server notes", "Call the plumber\n\nThursday after **5 pm**, the kitchen tap drips #home",
            ["One file, and it is yours|Markdown text that any editor can open", "Files, folders, tags|In color, to rearrange by dragging", "Tables and checklists|Filled in as you write, no symbols in the way", "The / menu|Headings, lists, tables, pictures", "Quick note|Ctrl+Alt+N from any program", "Saves by itself|With a backup every day", "Six themes|Light, dark or ruled paper", "Private|No account, no ads, no connection"],
            ["Your notes, plain and simple.|In text files that are yours, with the looks of a document.", "Formatted while you write.|Bold, highlights, tables, code and quotes: what you see is already a document.", "Type / and choose.|Headings, lists, checkboxes, tables and pictures, without leaving the keyboard.", "Everything in its place.|A tab for each file, folders in color, tags to find a note with one click. Drag them where you want.", "An idea? Two seconds.|Ctrl+Alt+N opens a quick note from any program. Ctrl+Enter, and it is saved.", "One file. Yours, forever.|Your notes are in a Markdown file: open it with any editor, keep it on OneDrive, take it anywhere.", "Light, dark, or like paper.|Six themes, or the one of Windows."]),
        ["it"] = new(Notes("Lavoro", "Lancio del sito", "Si va online **lunedì 12**, alle <mark>9 del mattino</mark>. #lavoro #urgente", "Da fare", ["Testi definitivi", "Foto per la pagina iniziale", "Provare il modulo dei contatti"],
                "Chi fa cosa", "Attività | Chi | Entro", ["Grafica | Anna | mercoledì", "Testi | Marco | giovedì", "Prove | Giulia | venerdì"], "Vedi anche", "[Idee](#idee)",
                "Appunti sul server", "Riavviare il sito dopo **ogni** aggiornamento, *mai* di giorno. #lavoro\n\n### Comandi\n\n```\ncd /srv/sito\ngit pull\nsystemctl restart sito\n```\n\n> Prima di iniziare, <mark>🔴avvisare gli altri</mark>.\n\n### Indirizzi\n\n| Nome | Porta | Uso |\n| --- | --- | --- |\n| web-01 | 443 | <mark>🟢sito pubblico</mark> |\n| web-02 | 8443 | prove |\n\nIl registro è in `/var/log/sito`, quello ~~vecchio~~ nuovo.",
                "Clienti", "Giardino Verde", "Richiamano a gennaio. #telefonate", "Casa", "Lista della spesa", "- [ ] latte\n- [ ] pane\n- [x] mele\n\n#spesa",
                "Ricette", "Pancake", "Per **quattro persone**, pronti in venti minuti. #colazione\n\n### Ingredienti\n\n- 200 g di farina\n- 2 uova\n- 300 ml di latte\n- un pizzico di sale\n\n### Preparazione\n\n1. Mescolare le uova con il latte.\n2. Aggiungere la farina poco alla volta.\n3. Far riposare dieci minuti, poi cuocere in padella calda.\n\n> Più buoni con lo sciroppo d'acero.",
                "Idee", "- una newsletter al mese\n- una pagina con le domande più frequenti\n\n#idee"),
            "Lancio del sito", "Pancake", "Appunti sul server", "Chiamare l'idraulico\n\nGiovedì dopo le **17**, il rubinetto della cucina perde #casa",
            ["Un solo file, ed è tuo|Testo Markdown, si apre con qualsiasi editor", "File, cartelle, etichette|A colori, da riordinare trascinando", "Tabelle e caselle|Si compilano scrivendo, senza simboli in mezzo", "Il menu /|Titoli, elenchi, tabelle, immagini", "Nota rapida|Ctrl+Alt+N da qualsiasi programma", "Si salva da sola|Con una copia di sicurezza al giorno", "Sei temi|Chiari, scuri o a righe", "Riservata|Nessun account, pubblicità o connessione"],
            ["Le tue note, semplici.|In file di testo che restano tuoi, belle come un documento.", "Formattato mentre scrivi.|Grassetto, evidenziato, tabelle, codice e citazioni: quello che vedi è già un documento.", "Scrivi / e scegli.|Titoli, elenchi, caselle, tabelle e immagini, senza lasciare la tastiera.", "Ogni cosa al suo posto.|Una linguetta per ogni file, cartelle a colori, etichette per ritrovare una nota con un clic. Trascini tutto dove vuoi.", "Un'idea? Due secondi.|Ctrl+Alt+N apre una nota rapida da qualsiasi programma. Ctrl+Invio, ed è salvata.", "Un solo file. Tuo, per sempre.|Le note stanno in un file Markdown: aprilo con qualsiasi editor, tienilo su OneDrive, portalo dove vuoi.", "Chiaro, scuro o di carta.|Sei temi, oppure quello di Windows."]),
        ["fr"] = new(Notes("Travail", "Lancement du site", "Mise en ligne **lundi 12**, à <mark>9 heures du matin</mark>. #travail #urgent", "À faire", ["Textes définitifs", "Photos de la page d'accueil", "Tester le formulaire de contact"],
                "Qui fait quoi", "Tâche | Qui | Pour", ["Graphisme | Anna | mercredi", "Textes | Marc | jeudi", "Tests | Julie | vendredi"], "Voir aussi", "[Idées](#idées)",
                "Notes du serveur", "Redémarrer le site après **chaque** mise à jour, *jamais* en journée. #travail\n\n### Commandes\n\n```\ncd /srv/site\ngit pull\nsystemctl restart site\n```\n\n> Avant de commencer, <mark>🔴prévenir l'équipe</mark>.\n\n### Adresses\n\n| Nom | Port | Usage |\n| --- | --- | --- |\n| web-01 | 443 | <mark>🟢site public</mark> |\n| web-02 | 8443 | tests |\n\nLe journal est dans `/var/log/site`, ~~l'ancien~~ le nouveau.",
                "Clients", "Jardin Vert", "Ils rappellent en janvier. #appels", "Maison", "Liste de courses", "- [ ] lait\n- [ ] pain\n- [x] pommes\n\n#courses",
                "Recettes", "Pancakes", "Pour **quatre personnes**, prêts en vingt minutes. #matin\n\n### Ingrédients\n\n- 200 g de farine\n- 2 œufs\n- 300 ml de lait\n- une pincée de sel\n\n### Préparation\n\n1. Mélanger les œufs et le lait.\n2. Ajouter la farine peu à peu.\n3. Laisser reposer dix minutes, puis cuire à la poêle chaude.\n\n> Encore meilleurs avec du sirop d'érable.",
                "Idées", "- une newsletter par mois\n- une page avec les questions les plus fréquentes\n\n#idées"),
            "Lancement du site", "Pancakes", "Notes du serveur", "Appeler le plombier\n\nJeudi après **17 h**, le robinet de la cuisine fuit #maison",
            ["Un seul fichier, le vôtre|Du texte Markdown, lisible par tout éditeur", "Fichiers, dossiers, étiquettes|En couleur, à ranger en les glissant", "Tableaux et cases à cocher|Remplis en écrivant, sans symboles", "Le menu /|Titres, listes, tableaux, images", "Note rapide|Ctrl+Alt+N depuis n'importe quel programme", "Enregistrement automatique|Avec une sauvegarde par jour", "Six thèmes|Clairs, sombres ou papier ligné", "Privée|Ni compte, ni publicité, ni connexion"],
            ["Vos notes, tout simplement.|Dans des fichiers texte qui restent les vôtres, belles comme un document.", "Mis en forme pendant que vous écrivez.|Gras, surligné, tableaux, code et citations : ce que vous voyez est déjà un document.", "Tapez / et choisissez.|Titres, listes, cases à cocher, tableaux et images, sans quitter le clavier.", "Chaque chose à sa place.|Un onglet par fichier, des dossiers en couleur, des étiquettes pour retrouver une note d'un clic. Glissez-les où vous voulez.", "Une idée ? Deux secondes.|Ctrl+Alt+N ouvre une note rapide depuis n'importe quel programme. Ctrl+Entrée, et c'est enregistré.", "Un seul fichier. À vous, pour toujours.|Vos notes sont dans un fichier Markdown : ouvrez-le avec n'importe quel éditeur, gardez-le sur OneDrive, emportez-le partout.", "Clair, sombre ou papier.|Six thèmes, ou celui de Windows."]),
        ["es"] = new(Notes("Trabajo", "Lanzamiento de la web", "Se publica el **lunes 12**, a las <mark>9 de la mañana</mark>. #trabajo #urgente", "Por hacer", ["Textos definitivos", "Fotos de la página de inicio", "Probar el formulario de contacto"],
                "Quién hace qué", "Tarea | Quién | Para", ["Diseño | Ana | miércoles", "Textos | Marcos | jueves", "Pruebas | Julia | viernes"], "Ver también", "[Ideas](#ideas)",
                "Notas del servidor", "Reiniciar la web tras **cada** actualización, *nunca* de día. #trabajo\n\n### Comandos\n\n```\ncd /srv/web\ngit pull\nsystemctl restart web\n```\n\n> Antes de empezar, <mark>🔴avisar al equipo</mark>.\n\n### Direcciones\n\n| Nombre | Puerto | Uso |\n| --- | --- | --- |\n| web-01 | 443 | <mark>🟢web pública</mark> |\n| web-02 | 8443 | pruebas |\n\nEl registro está en `/var/log/web`, el ~~viejo~~ nuevo.",
                "Clientes", "Jardín Verde", "Llaman en enero. #llamadas", "Casa", "Lista de la compra", "- [ ] leche\n- [ ] pan\n- [x] manzanas\n\n#compra",
                "Recetas", "Tortitas", "Para **cuatro personas**, listas en veinte minutos. #desayuno\n\n### Ingredientes\n\n- 200 g de harina\n- 2 huevos\n- 300 ml de leche\n- una pizca de sal\n\n### Preparación\n\n1. Mezclar los huevos con la leche.\n2. Añadir la harina poco a poco.\n3. Dejar reposar diez minutos y cocinar en una sartén caliente.\n\n> Mejor con sirope de arce.",
                "Ideas", "- un boletín al mes\n- una página con las preguntas más frecuentes\n\n#ideas"),
            "Lanzamiento de la web", "Tortitas", "Notas del servidor", "Llamar al fontanero\n\nEl jueves después de las **17**, el grifo de la cocina gotea #casa",
            ["Un solo archivo, y es tuyo|Texto Markdown que abre cualquier editor", "Archivos, carpetas, etiquetas|A color, para ordenar arrastrando", "Tablas y casillas|Se rellenan al escribir, sin símbolos", "El menú /|Títulos, listas, tablas, imágenes", "Nota rápida|Ctrl+Alt+N desde cualquier programa", "Se guarda sola|Con una copia de seguridad al día", "Seis temas|Claros, oscuros o papel rayado", "Privada|Sin cuenta, sin anuncios, sin conexión"],
            ["Tus notas, así de simple.|En archivos de texto que son tuyos, con el aspecto de un documento.", "Con formato mientras escribes.|Negrita, resaltado, tablas, código y citas: lo que ves ya es un documento.", "Escribe / y elige.|Títulos, listas, casillas, tablas e imágenes, sin soltar el teclado.", "Cada cosa en su sitio.|Una pestaña para cada archivo, carpetas a color, etiquetas para encontrar una nota con un clic. Arrástralas donde quieras.", "¿Una idea? Dos segundos.|Ctrl+Alt+N abre una nota rápida desde cualquier programa. Ctrl+Intro, y queda guardada.", "Un solo archivo. Tuyo, para siempre.|Tus notas están en un archivo Markdown: ábrelo con cualquier editor, guárdalo en OneDrive, llévalo donde quieras.", "Claro, oscuro o de papel.|Seis temas, o el de Windows."]),
    };
}
