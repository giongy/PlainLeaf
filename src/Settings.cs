using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace PlainLeaf;

public class Settings
{
    public string File { get; set; } = "";
    /// <summary>Notes files opened on this device, latest first.</summary>
    public List<string> Recent { get; set; } = [];
    public string Theme { get; set; } = "auto";
    /// <summary>Lines on the sheet of the theme "carta".</summary>
    public bool Ruled { get; set; } = true;
    /// <summary>Last colour of the highlighter: one of the dots of Markdown.Markers.</summary>
    public string Marker { get; set; } = "";
    /// <summary>"auto" or one of L.Codes.</summary>
    public string Language { get; set; } = "auto";
    public string QuickKey { get; set; } = "Ctrl+Alt+N";
    public string OpenKey { get; set; } = "Ctrl+Alt+M";
    /// <summary>File of the quick notes, chosen in the settings; "" = the open one.</summary>
    public string QuickFile { get; set; } = "";
    /// <summary>Folder proposed for quick notes, chosen in the settings; "" = the first one.</summary>
    public string QuickFolder { get; set; } = "";
    public string LastFolder { get; set; } = "";
    public string LastNote { get; set; } = "";
    /// <summary>The folders left closed in each notes file, by its path in lower case.</summary>
    public Dictionary<string, List<string>> Closed { get; set; } = [];
    /// <summary>The folder and the title of the note left open in each notes file, by its path in lower case.</summary>
    public Dictionary<string, string[]> Left { get; set; } = [];
    /// <summary>The tabs of the files, in the order chosen.</summary>
    public List<string> Tabs { get; set; } = [];
    public bool FilesWide { get; set; }
    public bool SectionsNarrow { get; set; }
    public double SectionsWidth { get; set; } = 190;
    public double[]? Window { get; set; }
    public bool Maximized { get; set; }
    /// <summary>The X hides the window and the program stays next to the clock, ready for its shortcuts; otherwise the X closes it.</summary>
    public bool StayInTray { get; set; }

    /// <summary>Per-device data. PLAINLEAF_HOME lets tests run without touching the real settings.</summary>
    public static readonly string? TestHome = Environment.GetEnvironmentVariable("PLAINLEAF_HOME");
    static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    public static readonly string Home = TestHome ?? (Packaged.Family != null ? Packaged.DataFolder : Path.Combine(Local, "PlainLeaf"));
    public static string BackupFolder => Path.Combine(Home, "backup");
    static string FilePath => Path.Combine(Home, "settings.json");

    public static string DefaultFile
    {
        get
        {
            var cloud = Environment.GetEnvironmentVariable("OneDrive");
            var root = TestHome ?? (Directory.Exists(cloud) ? cloud : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            return Path.Combine(root!, "PlainLeaf", "Note.md");
        }
    }

    /// <summary>First start from the Store: copies settings and backups of the exe used before; the old ones stay where they are.</summary>
    static void TakeOver()
    {
        string old = Path.Combine(Local, "PlainLeaf");
        if (TestHome != null || Packaged.Family == null || System.IO.File.Exists(FilePath) || !System.IO.File.Exists(Path.Combine(old, "settings.json"))) return;
        try
        {
            string from = Path.Combine(old, "backup"), to = Path.Combine(Home, "backup");
            Directory.CreateDirectory(to);
            if (Directory.Exists(from))
                foreach (var f in Directory.GetFiles(from)) System.IO.File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
            System.IO.File.Copy(Path.Combine(old, "settings.json"), FilePath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public static Settings Load()
    {
        TakeOver();
        try
        {
            var s = JsonSerializer.Deserialize(System.IO.File.ReadAllText(FilePath), SettingsJson.Default.Settings) ?? new();
            if (s.Theme == "seppia") s.Theme = "chiaro"; // a theme of the versions up to 1.5.0
            return s;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Home);
            // Through a second file: an interrupted write must not lose which notes file was open.
            System.IO.File.WriteAllText(FilePath + ".tmp", JsonSerializer.Serialize(this, SettingsJson.Default.Settings));
            System.IO.File.Move(FilePath + ".tmp", FilePath, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>A notes file has another name: everything that is remembered of it goes on under the new one.</summary>
    public void Renamed(string from, string to)
    {
        bool Is(string f) => f.Equals(from, StringComparison.OrdinalIgnoreCase);
        Recent = Recent.Select(f => Is(f) ? to : f).ToList();
        Tabs = Tabs.Select(f => Is(f) ? to : f).ToList();
        if (Is(File)) File = to;
        if (Is(QuickFile)) QuickFile = to;
        if (Closed.Remove(from.ToLowerInvariant(), out var closed)) Closed[to.ToLowerInvariant()] = closed;
        if (Left.Remove(from.ToLowerInvariant(), out var left)) Left[to.ToLowerInvariant()] = left;
    }

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>The exe that is running; started through dotnet.exe (VS Code), the one next to the dll.</summary>
    public static string? Exe => Path.GetFileNameWithoutExtension(Environment.ProcessPath) == "dotnet" ? Path.Combine(AppContext.BaseDirectory, "PlainLeaf.exe") : Environment.ProcessPath;

    public static bool AutoStart
    {
        get
        {
            if (Packaged.Family != null) return Packaged.AutoStart;
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue("PlainLeaf") != null;
        }
        set
        {
            if (Packaged.Family != null) { Packaged.AutoStart = value; return; }
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) k.SetValue("PlainLeaf", $"\"{Exe}\" --tray");
            else k.DeleteValue("PlainLeaf", false);
        }
    }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(Settings))]
partial class SettingsJson : JsonSerializerContext;
