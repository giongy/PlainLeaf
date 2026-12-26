using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace PlainLeaf;

/// <summary>Creating, opening and moving the notes file. Every command returns true when the open file has changed.</summary>
public static class Files
{
    const string Filter = "Markdown (*.md)|*.md";
    static string Current => App.Settings.File;
    static string Folder => FolderOf(Current);
    static string FolderOf(string file) => Path.GetDirectoryName(file) is { } d && Directory.Exists(d) ? d : "";

    public static bool New(Window owner)
    {
        var d = new SaveFileDialog { Title = L.T("Nuovo file di note"), Filter = Filter, InitialDirectory = Folder, FileName = L.T("Nuove note") + ".md", OverwritePrompt = false };
        if (d.ShowDialog(owner) != true) return false;
        return File.Exists(d.FileName) ? AskToOpen(owner, d.FileName) : Create(d.FileName);
    }

    public static bool Create(string path) => App.Current.SaveNow() && App.Current.OpenStore(path, true, $"# {L.T("Appunti")}\n\n## {L.T("Nuova nota")}\n");

    public static bool Open(Window owner)
    {
        var d = new OpenFileDialog { Title = L.T("Apri un file di note"), Filter = Filter, InitialDirectory = Folder };
        return d.ShowDialog(owner) == true && Switch(d.FileName);
    }

    public static bool Switch(string path)
    {
        if (!App.Current.SaveNow()) return false;
        if (File.Exists(path)) return App.Current.OpenStore(path, false);
        Ui.Say(L.T("Non trovo più questo file:") + "\n" + path);
        App.Settings.Recent.Remove(path);
        App.Settings.Save();
        App.Current.NotebookChanged(); // its tab goes too
        return false;
    }

    /// <summary>Copies notes and pictures to a new place and goes on from there; the old file stays where it is.</summary>
    public static bool CopyTo(Window owner, string file)
    {
        var d = new SaveFileDialog { Title = L.T("Copia le note in un altro posto"), Filter = Filter, InitialDirectory = FolderOf(file), FileName = Path.GetFileName(file), OverwritePrompt = false };
        if (d.ShowDialog(owner) != true || !App.Current.SaveNow()) return false;
        if (File.Exists(d.FileName)) return AskToOpen(owner, d.FileName);
        try
        {
            Images.CopyFolder(file, d.FileName);
            File.Copy(file, d.FileName);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Ui.Say(e.Message, owner); return false; }
        return App.Current.OpenStore(d.FileName, false);
    }

    /// <summary>Another name, in the same folder.</summary>
    public static void Rename(Window owner, string file)
    {
        string old = Path.GetFileNameWithoutExtension(file);
        if (Prompt.Ask(owner, L.T("Rinomina file"), old) is not { Length: > 0 } name) return;
        if (name.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) name = name[..^3].TrimEnd();
        if (name == old || name == "") return;
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) { Ui.Say(L.T("Questo nome contiene segni che Windows non accetta."), owner); return; }
        string to = Path.Combine(Path.GetDirectoryName(file)!, name + ".md");
        if (File.Exists(to) && !to.Equals(file, StringComparison.OrdinalIgnoreCase)) { Ui.Say(L.T("“{0}” esiste già.", name + ".md"), owner); return; }
        bool open = file == Current;
        if (open && !App.Current.SaveNow()) return;
        try { if (open) App.Store.Rename(to); else File.Move(file, to); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Ui.Say(e.Message, owner); return; }
        App.Settings.Renamed(file, to);
        App.Settings.Save();
        App.Current.NotebookChanged();
    }

    static bool AskToOpen(Window owner, string path) =>
        MessageBox.Show(owner, L.T("“{0}” esiste già. Lo apro così com'è, senza sovrascriverlo?", Path.GetFileName(path)), "PlainLeaf", MessageBoxButton.YesNo) == MessageBoxResult.Yes && Switch(path);

    public static void Show(string file)
    {
        if (File.Exists(file)) Process.Start("explorer.exe", $"/select,\"{file}\"");
    }
}
