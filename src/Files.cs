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
    static string Folder => Path.GetDirectoryName(Current) is { } d && Directory.Exists(d) ? d : "";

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
    public static bool CopyTo(Window owner)
    {
        var d = new SaveFileDialog { Title = L.T("Copia le note in un altro posto"), Filter = Filter, InitialDirectory = Folder, FileName = Path.GetFileName(Current), OverwritePrompt = false };
        if (d.ShowDialog(owner) != true || !App.Current.SaveNow()) return false;
        if (File.Exists(d.FileName)) return AskToOpen(owner, d.FileName);
        try
        {
            Images.CopyFolder(Current, d.FileName);
            File.Copy(Current, d.FileName);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Ui.Say(e.Message, owner); return false; }
        return App.Current.OpenStore(d.FileName, false);
    }

    static bool AskToOpen(Window owner, string path) =>
        MessageBox.Show(owner, L.T("“{0}” esiste già. Lo apro così com'è, senza sovrascriverlo?", Path.GetFileName(path)), "PlainLeaf", MessageBoxButton.YesNo) == MessageBoxResult.Yes && Switch(path);

    public static void ShowInFolder() => Show(Current);

    public static void Show(string file)
    {
        if (File.Exists(file)) Process.Start("explorer.exe", $"/select,\"{file}\"");
    }
}
