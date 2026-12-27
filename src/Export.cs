using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace PlainLeaf;

/// <summary>The notes in one file to read or send: a web page, or a PDF that Edge prints from it. One note alone goes to a PDF, or to the printer.</summary>
public static class Export
{
    static bool _busy;

    /// <summary>all: every file of the tabs, in their order, in one document.</summary>
    public static async Task Ask(MainWindow owner, bool pdf, bool all = false)
    {
        if (_busy || !all && !App.Store.Available) return;
        string open = App.Store.FilePath, root = Path.GetDirectoryName(open)!, name = all ? L.T("Tutte le note") : Path.GetFileNameWithoutExtension(open);
        // A copy: writing goes on meanwhile. The other files are read as they are on disk.
        var book = App.Store.Available ? Notebook.Parse(App.Store.Book.Serialize()) : null;
        var files = (all ? App.Settings.Tabs.ToList() : [open]).Select(f => (Path: f, Name: MainWindow.RecentName(f))).ToList();
        await Save(owner, all ? pdf ? L.T("Esporta tutti i file in PDF…") : L.T("Esporta tutti i file in HTML…") : pdf ? L.T("Esporta tutto in PDF…") : L.T("Esporta tutto in HTML…"), pdf, root, name, L.T("Esporto le note…"), to =>
        {
            var sources = Read(files, open, book, out var missing);
            if (pdf) Pdf(w => HtmlPage.Write(w, name, sources, true), to); else Html(w => HtmlPage.Write(w, name, sources), to);
            return missing;
        });
    }

    /// <summary>One note alone, in a PDF.</summary>
    public static async Task Ask(MainWindow owner, Note note)
    {
        if (_busy) return;
        string root = Path.GetDirectoryName(App.Store.FilePath)!;
        var copy = new Note { Title = note.Title, Body = note.Body }; // writing goes on meanwhile
        await Save(owner, L.T("Esporta in PDF…"), true, root, FileName(note.Title), L.T("Esporto la nota…"), to => { Pdf(copy, root, to); return []; });
    }

    /// <summary>The title of a note as the name of a file, without the signs Windows does not accept.</summary>
    public static string FileName(string title)
    {
        string name = Notebook.OneLine(string.Concat(title.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? ' ' : c)));
        name = (name.Length > 100 ? name[..100] : name).Trim(' ', '.');
        return name == "" ? L.T("Senza titolo") : name;
    }

    /// <summary>Asks where, writes there and says how it went. write: gives back the files it could not read.</summary>
    static async Task Save(MainWindow owner, string title, bool pdf, string root, string name, string doing, Func<string, List<string>> write)
    {
        var d = new SaveFileDialog
        {
            Title = title.TrimEnd('…'), Filter = pdf ? "PDF (*.pdf)|*.pdf" : "HTML (*.html)|*.html",
            InitialDirectory = root, FileName = name + (pdf ? ".pdf" : ".html")
        };
        if (d.ShowDialog(owner) != true) return;
        _busy = true;
        owner.ShowBar(doing);
        try
        {
            var lost = await Task.Run(() => write(d.FileName));
            string done = L.T("Esportato: {0}", Path.GetFileName(d.FileName));
            if (lost.Count > 0) done += " " + L.T("Mancano questi file, che non riesco a leggere: {0}.", string.Join(", ", lost));
            owner.ShowBar(done, (L.T("Apri"), () => { if (!Ui.Launch(d.FileName)) Files.Show(d.FileName); }), (L.T("Mostra nella cartella"), () => Files.Show(d.FileName)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { owner.ShowBar(L.T("Esportazione non riuscita: {0}", e.Message)); }
        finally { _busy = false; }
    }

    /// <summary>Opens the print window of Edge on this note: preview, printer, copies, pages. The app goes on meanwhile.</summary>
    public static async Task Print(MainWindow owner, Note note)
    {
        if (_busy) return;
        string root = Path.GetDirectoryName(App.Store.FilePath)!;
        var copy = new Note { Title = note.Title, Body = note.Body };
        _busy = true;
        try { await Task.Run(() => Print(copy, root)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { owner.ShowBar(L.T("Stampa non riuscita: {0}", e.Message)); }
        finally { _busy = false; }
    }

    /// <summary>Returns when the window is there; the temporary copy goes when the window is closed.</summary>
    public static Process Print(Note note, string root)
    {
        string browser = Browser ?? throw new IOException(L.T("serve Microsoft Edge."));
        string work = Work();
        Process? p = null;
        try
        {
            string page = Path.Combine(work, "page.html"), profile = Path.Combine(work, "profile", "Default");
            Html(w => HtmlPage.WriteNote(w, note, link => Picture(link, root), true), page);
            // Without the lines Edge adds by itself at the top and bottom of the sheet: date, and address of the temporary page.
            Directory.CreateDirectory(profile);
            File.WriteAllText(Path.Combine(profile, "Preferences"), """{"printing":{"print_preview_sticky_settings":{"appState":"{\"version\":2,\"isHeaderFooterEnabled\":false}"}}}""");
            p = Start(browser, work, "--disable-background-mode", "--window-size=1100,850", "--app=" + new Uri(page).AbsoluteUri);
            for (var clock = Stopwatch.StartNew(); p.MainWindowHandle == 0; p.Refresh())
            {
                if (p.HasExited || clock.Elapsed > TimeSpan.FromSeconds(20)) throw new IOException(L.T("la finestra di stampa non si è aperta."));
                Thread.Sleep(50);
            }
            _ = Task.Run(() => { p.WaitForExit(); Clean(work); });
            return p;
        }
        catch
        {
            try { p?.Kill(true); } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            Clean(work);
            throw;
        }
    }

    /// <summary>The files as they are now. One that cannot be read does not stop the others: it is among the missing.</summary>
    static List<HtmlPage.Source> Read(List<(string Path, string Name)> files, string open, Notebook? book, out List<string> missing)
    {
        var sources = new List<HtmlPage.Source>();
        missing = [];
        foreach (var (path, name) in files)
            try
            {
                string root = Path.GetDirectoryName(path)!;
                sources.Add(new(name, path == open && book != null ? book : Store.Peek(path), link => Picture(link, root)));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { missing.Add(name); }
        if (sources.Count == 0) throw new IOException(L.T("Non trovo più questo file:") + " " + string.Join(", ", missing));
        return sources;
    }

    public static void Html(Notebook book, string title, string root, string to) => Html(w => HtmlPage.Write(w, title, [new(title, book, link => Picture(link, root))]), to);
    public static void Pdf(Notebook book, string title, string root, string to) => Pdf(w => HtmlPage.Write(w, title, [new(title, book, link => Picture(link, root))], true), to);
    public static void Pdf(Note note, string root, string to) => Pdf(w => HtmlPage.WriteNote(w, note, link => Picture(link, root)), to);

    static void Html(Action<TextWriter> write, string to)
    {
        // Through a second file: an export that fails must not ruin the one before.
        string part = to + ".tmp";
        try
        {
            using (var w = new StreamWriter(part, false, new UTF8Encoding(false))) write(w);
            File.Move(part, to, true);
        }
        catch { File.Delete(part); throw; }
    }

    static string? Picture(string link, string root)
    {
        if (Images.Resolve(link, root) is not { } file) return null;
        try
        {
            string ext = Path.GetExtension(file).ToLowerInvariant();
            byte[] bytes = File.ReadAllBytes(file);
            if (ext is ".tif" or ".tiff") // no browser shows it
            {
                using var from = new MemoryStream(bytes);
                using var to = new MemoryStream();
                new PngBitmapEncoder { Frames = { BitmapFrame.Create(from, BitmapCreateOptions.None, BitmapCacheOption.OnLoad) } }.Save(to);
                (bytes, ext) = (to.ToArray(), ".png");
            }
            return $"data:image/{(ext == ".jpg" ? "jpeg" : ext[1..])};base64,{Convert.ToBase64String(bytes)}";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException or System.Runtime.InteropServices.COMException) { return null; }
    }

    /// <summary>Edge comes with Windows; Chrome does the same where it is missing.</summary>
    static string? Browser => new[] { "msedge.exe", "chrome.exe" }
        .SelectMany(exe => new[] { "HKEY_CURRENT_USER", "HKEY_LOCAL_MACHINE" }.Select(k => Registry.GetValue($@"{k}\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\{exe}", "", null) as string))
        .Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\Edge\Application\msedge.exe"))
        .Select(p => p?.Trim('"')).FirstOrDefault(File.Exists);

    /// <summary>The browser with a profile of its own, empty: nothing to do with the one used every day.</summary>
    static Process Start(string browser, string work, params string[] arguments)
    {
        var start = new ProcessStartInfo(browser) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var a in new[] { "--no-first-run", "--disable-extensions", "--disable-sync", "--disable-background-networking", "--user-data-dir=" + Path.Combine(work, "profile") }.Concat(arguments)) start.ArgumentList.Add(a);
        return Process.Start(start)!;
    }

    static void Pdf(Action<TextWriter> write, string to)
    {
        string browser = Browser ?? throw new IOException(L.T("per il PDF serve Microsoft Edge. Esporta in HTML e stampa la pagina in PDF."));
        string work = Work();
        try
        {
            string page = Path.Combine(work, "page.html"), pdf = Path.Combine(work, "page.pdf");
            Html(write, page);
            using var p = Start(browser, work, "--headless", "--disable-gpu", "--no-pdf-header-footer", "--generate-pdf-document-outline", "--print-to-pdf=" + pdf, new Uri(page).AbsoluteUri);
            if (!p.WaitForExit(TimeSpan.FromMinutes(5))) p.Kill(true);
            if (!File.Exists(pdf) || new FileInfo(pdf).Length == 0) throw new IOException(L.T("Edge non ha creato il PDF. Esporta in HTML e stampa la pagina in PDF."));
            File.Copy(pdf, to, true);
        }
        finally { Clean(work); }
    }

    // In the data folder of the app and not in the temporary one: the Store version sees another in its place.
    static string Works => Path.Combine(Settings.Home, "export");

    static string Work() => Directory.CreateDirectory(Path.Combine(Works, Guid.NewGuid().ToString("N"))).FullName;

    /// <summary>At the start of the app: copies of notes left by an export cut short, or by a print window still open when the app was closed.</summary>
    public static void Sweep()
    {
        if (!Directory.Exists(Works)) return;
        var old = Directory.GetDirectories(Works); // now: not those made from here on
        Task.Run(() => { foreach (var f in old) Clean(f); });
    }

    static void Clean(string folder)
    {
        for (int i = 0; i < 5 && Directory.Exists(folder); i++)
            try { Directory.Delete(folder, true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Thread.Sleep(300); } // the browser is still closing
        try { Directory.Delete(Works); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // only when empty
    }
}
