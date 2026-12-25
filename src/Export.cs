using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace PlainLeaf;

/// <summary>All the notes in one file to read or send: a web page, or a PDF that Edge prints from it.</summary>
public static class Export
{
    static bool _busy;

    public static async Task Ask(MainWindow owner, bool pdf)
    {
        if (_busy || !App.Store.Available) return;
        string name = Path.GetFileNameWithoutExtension(App.Store.FilePath), root = Path.GetDirectoryName(App.Store.FilePath)!;
        var d = new SaveFileDialog
        {
            Title = (pdf ? L.T("Esporta tutto in PDF…") : L.T("Esporta tutto in HTML…")).TrimEnd('…'), Filter = pdf ? "PDF (*.pdf)|*.pdf" : "HTML (*.html)|*.html",
            InitialDirectory = root, FileName = name + (pdf ? ".pdf" : ".html")
        };
        if (d.ShowDialog(owner) != true) return;
        // A copy: writing goes on meanwhile.
        var book = Notebook.Parse(App.Store.Book.Serialize());
        _busy = true;
        owner.ShowBar(L.T("Esporto le note…"));
        try
        {
            await Task.Run(() => { if (pdf) Pdf(book, name, root, d.FileName); else Html(book, name, root, d.FileName); });
            owner.ShowBar(L.T("Esportato: {0}", Path.GetFileName(d.FileName)), (L.T("Apri"), () => Open(d.FileName)), (L.T("Mostra nella cartella"), () => Files.Show(d.FileName)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { owner.ShowBar(L.T("Esportazione non riuscita: {0}", e.Message)); }
        finally { _busy = false; }
    }

    static void Open(string file)
    {
        try { Process.Start(new ProcessStartInfo(file) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception) { Files.Show(file); } // no program for it
    }

    public static void Html(Notebook book, string title, string root, string to)
    {
        // Through a second file: an export that fails must not ruin the one before.
        string part = to + ".tmp";
        try
        {
            using (var w = new StreamWriter(part, false, new UTF8Encoding(false))) HtmlPage.Write(w, book, title, link => Picture(link, root));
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

    public static void Pdf(Notebook book, string title, string root, string to)
    {
        string browser = Browser ?? throw new IOException(L.T("per il PDF serve Microsoft Edge. Esporta in HTML e stampa la pagina in PDF."));
        // In the data folder of the app and not in the temporary one: the Store version sees another in its place.
        string all = Path.Combine(Settings.Home, "export"), work = Path.Combine(all, Guid.NewGuid().ToString("N"));
        Clean(all); // what an interrupted export left
        Directory.CreateDirectory(work);
        try
        {
            string page = Path.Combine(work, "page.html"), pdf = Path.Combine(work, "page.pdf");
            Html(book, title, root, page);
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
