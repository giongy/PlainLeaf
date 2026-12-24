using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace SimpleNotes;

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
    public string QuickFolder { get; set; } = "";
    public string LastFolder { get; set; } = "";
    public string LastNote { get; set; } = "";
    public double[]? Window { get; set; }

    /// <summary>Per-device data. SIMPLENOTES_HOME lets tests run without touching the real settings.</summary>
    public static readonly string? TestHome = Environment.GetEnvironmentVariable("SIMPLENOTES_HOME");
    public static readonly string Home = TestHome ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SimpleNotes");
    static string FilePath => Path.Combine(Home, "settings.json");

    public static string DefaultFile
    {
        get
        {
            var cloud = Environment.GetEnvironmentVariable("OneDrive");
            var root = TestHome ?? (Directory.Exists(cloud) ? cloud : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            return Path.Combine(root!, "SimpleNotes", "Note.md");
        }
    }

    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize(System.IO.File.ReadAllText(FilePath), SettingsJson.Default.Settings) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Home);
            System.IO.File.WriteAllText(FilePath, JsonSerializer.Serialize(this, SettingsJson.Default.Settings));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>The exe that is running; started through dotnet.exe (VS Code), the one next to the dll.</summary>
    static string? Exe => Path.GetFileNameWithoutExtension(Environment.ProcessPath) == "dotnet" ? Path.Combine(AppContext.BaseDirectory, "SimpleNotes.exe") : Environment.ProcessPath;

    public static bool AutoStart
    {
        get { using var k = Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue("SimpleNotes") != null; }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) k.SetValue("SimpleNotes", $"\"{Exe}\" --tray");
            else k.DeleteValue("SimpleNotes", false);
        }
    }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(Settings))]
partial class SettingsJson : JsonSerializerContext;
