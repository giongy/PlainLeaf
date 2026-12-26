using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace PlainLeaf;

/// <summary>All the notes in one file to read or send: a web page, or a PDF that Edge prints from it.</summary>
public static class Export
{
    static bool _busy;

    /// <summary>all: every file of the tabs, in their order, in one document.</summary>
    public static async Task Ask(MainWindow owner, bool pdf, bool all = false)
    {
        if (_busy || !all && !App.Store.Available) return;
        string open = App.Store.FilePath, root = Path.GetDirectoryName(open)!, name = all ? L.T("Tutte le note") : Path.GetFileNameWithoutExtension(open);
        var d = new SaveFileDialog
        {
            Title = (all ? pdf ? L.T("Esporta tutti i file in PDF…") : L.T("Esporta tutti i file in HTML…") : pdf ? L.T("Esporta tutto in PDF…") : L.T("Esporta tutto in HTML…")).TrimEnd('…'), Filter = pdf ? "PDF (*.pdf)|*.pdf" : "HTML (*.html)|*.html",
            InitialDirectory = root, FileName = name + (pdf ? ".pdf" : ".html")
        };
        if (d.ShowDialog(owner) != true) return;
        // A copy: writing goes on meanwhile. The other files are read as they are on disk.
        var book = App.Store.Available ? Notebook.Parse(App.Store.Book.Serialize()) : null;
        var files = (all ? App.Settings.Tabs.ToList() : [open]).Select(f => (Path: f, Name: MainWindow.RecentName(f))).ToList();
        _busy = true;
        owner.ShowBar(L.T("Esporto le note…"));
        try
        {
            var lost = await Task.Run(() =>
            {
                var sources = Read(files, open, book, out var missing);
                if (pdf) Pdf(sources, name, d.FileName); else Html(sources, name, d.FileName);
                return missing;
            });
            string done = L.T("Esportato: {0}", Path.GetFileName(d.FileName));
            if (lost.Count > 0) done += " " + L.T("Mancano questi file, che non riesco a leggere: {0}.", string.Join(", ", lost));
            owner.ShowBar(done, (L.T("Apri"), () => { if (!Ui.Launch(d.FileName)) Files.Show(d.FileName); }), (L.T("Mostra nella cartella"), () => Files.Show(d.FileName)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { owner.ShowBar(L.T("Esportazione non riuscita: {0}", e.Message)); }
        finally { _busy = false; }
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

    public static void Html(Notebook book, string title, string root, string to) => Html([new(title, book, link => Picture(link, root))], title, to);
    public static void Pdf(Notebook book, string title, string root, string to) => Pdf([new(title, book, link => Picture(link, root))], title, to);

    static void Html(List<HtmlPage.Source> files, string title, string to, bool print = false)
    {
        // Through a second file: an export that fails must not ruin the one before.
        string part = to + ".tmp";
        try
        {
            using (var w = new StreamWriter(part, false, new UTF8Encoding(false))) HtmlPage.Write(w, title, files, print);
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

    static void Pdf(List<HtmlPage.Source> files, string title, string to)
    {
        string browser = Browser ?? throw new IOException(L.T("per il PDF serve Microsoft Edge. Esporta in HTML e stampa la pagina in PDF."));
        // In the data folder of the app and not in the temporary one: the Store version sees another in its place.
        string all = Path.Combine(Settings.Home, "export"), work = Path.Combine(all, Guid.NewGuid().ToString("N"));
        Clean(all); // what an interrupted export left
        Directory.CreateDirectory(work);
        try
        {
            string page = Path.Combine(work, "page.html"), pdf = Path.Combine(work, "page.pdf");
            Html(files, title, page, print: true);
            var start = new ProcessStartInfo(browser) { UseShellExecute = false, CreateNoWindow = true };
            foreach (var a in new[] { "--headless", "--disable-gpu", "--no-first-run", "--disable-extensions", "--disable-sync", "--disable-background-networking", "--user-data-dir=" + Path.Combine(work, "profile"),
                "--no-pdf-header-footer", "--generate-pdf-document-outline", "--print-to-pdf=" + pdf, new Uri(page).AbsoluteUri }) start.ArgumentList.Add(a);
            using var p = Process.Start(start)!;
            if (!p.WaitForExit(TimeSpan.FromMinutes(5))) p.Kill(true);
            if (!File.Exists(pdf) || new FileInfo(pdf).Length == 0) throw new IOException(L.T("Edge non ha creato il PDF. Esporta in HTML e stampa la pagina in PDF."));
            File.Copy(pdf, to, true);
        }
        finally { Clean(all); }
    }

    static void Clean(string folder)
    {
        for (int i = 0; i < 5 && Directory.Exists(folder); i++)
            try { Directory.Delete(folder, true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Thread.Sleep(300); } // the browser is still closing
    }
}
