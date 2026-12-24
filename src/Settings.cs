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
    /// <summary>"auto" or one of L.Codes.</summary>
    public string Language { get; set; } = "auto";
    public string QuickKey { get; set; } = "Ctrl+Alt+N";
    public string OpenKey { get; set; } = "Ctrl+Alt+M";
    /// <summary>Folder proposed for quick notes, chosen in the settings; "" = the first one.</summary>
    public string QuickFolder { get; set; } = "";
    public string LastFolder { get; set; } = "";
    public string LastNote { get; set; } = "";
    public double[]? Window { get; set; }
    public bool Maximized { get; set; }
    /// <summary>The X hides the window and the program stays next to the clock, ready for its shortcuts; otherwise the X closes it.</summary>
    public bool StayInTray { get; set; }

    /// <summary>Per-device data. PLAINLEAF_HOME lets tests run without touching the real settings.</summary>
    public static readonly string? TestHome = Environment.GetEnvironmentVariable("PLAINLEAF_HOME");
    static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    public static readonly string Home = TestHome ?? (Packaged.Family != null ? Packaged.DataFolder : Path.Combine(Local, "PlainLeaf"));
    /// <summary>The name of the app until version 1.0.</summary>
    const string OldName = "SimpleNotes";
    /// <summary>Where settings may already be: those of the exe outside the Store, those under the old name.</summary>
    static string[] Before => TestHome != null ? [Path.Combine(TestHome, "prima")] : [Path.Combine(Local, "PlainLeaf"), Path.Combine(Local, OldName)];
    static string FilePath => Path.Combine(Home, "settings.json");

    public static string DefaultFile
    {
        get
        {
            var cloud = Environment.GetEnvironmentVariable("OneDrive");
            var root = TestHome ?? (Directory.Exists(cloud) ? cloud : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            string old = Path.Combine(root!, OldName, "Note.md"); // another PC may already keep the notes there
            return System.IO.File.Exists(old) ? old : Path.Combine(root!, "PlainLeaf", "Note.md");
        }
    }

    /// <summary>First start under the new name, or from the Store: copies settings and backups; the old ones stay where they are.</summary>
    static void TakeOver()
    {
        if (System.IO.File.Exists(FilePath) || Before.FirstOrDefault(d => d != Home && System.IO.File.Exists(Path.Combine(d, "settings.json"))) is not { } old) return;
        try
        {
            string from = Path.Combine(old, "backup"), to = Path.Combine(Home, "backup");
            Directory.CreateDirectory(to);
            if (Directory.Exists(from))
                foreach (var f in Directory.GetFiles(from)) System.IO.File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
            System.IO.File.Copy(Path.Combine(old, "settings.json"), FilePath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        if (TestHome != null || Packaged.Family != null) return;
        using var k = Registry.CurrentUser.CreateSubKey(RunKey);
        if (k.GetValue(OldName) == null) return;
        AutoStart = true;
        k.DeleteValue(OldName, false);
    }

    public static Settings Load()
    {
        TakeOver();
        try { return JsonSerializer.Deserialize(System.IO.File.ReadAllText(FilePath), SettingsJson.Default.Settings) ?? new(); }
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

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>The exe that is running; started through dotnet.exe (VS Code), the one next to the dll.</summary>
    static string? Exe => Path.GetFileNameWithoutExtension(Environment.ProcessPath) == "dotnet" ? Path.Combine(AppContext.BaseDirectory, "PlainLeaf.exe") : Environment.ProcessPath;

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
