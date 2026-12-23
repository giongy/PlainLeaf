using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace SimpleNotes;

/// <summary>App colours, exposed both to code and as DynamicResources.</summary>
public static class Theme
{
    public static bool Dark { get; private set; }
    public static event Action? Changed;

    /// <summary>Names shown in the settings. "auto" follows Windows with the first light and dark themes.</summary>
    public static readonly string[] Names = ["auto", "chiaro", "seppia", "menta", "scuro", "grafite", "blu notte", "foresta"];

    // What each variant changes with respect to the light or dark palette.
    static readonly Dictionary<string, Dictionary<string, string>> Variants = new()
    {
        ["seppia"] = new() { ["Bg"] = "#FBF3E4", ["Side"] = "#F2E7D3", ["Fg"] = "#4A3B2A", ["Dim"] = "#9C8A72", ["Accent"] = "#A0522D", ["Line"] = "#DFD0B8", ["CodeBg"] = "#F3E8D5", ["Popup"] = "#FFFAF0", ["Hover"] = "#E9DBC3" },
        ["menta"] = new() { ["Bg"] = "#F7FCF9", ["Side"] = "#E9F5EE", ["Fg"] = "#23382E", ["Dim"] = "#7C978A", ["Accent"] = "#1F7A54", ["Line"] = "#CFE3D8", ["CodeBg"] = "#EAF4EE", ["Hover"] = "#D8ECE1" },
        ["grafite"] = new() { ["Bg"] = "#1E1E1E", ["Side"] = "#181818", ["Fg"] = "#DDDDDD", ["Dim"] = "#858585", ["Accent"] = "#E0A458", ["Line"] = "#3A3A3A", ["CodeBg"] = "#262626", ["Popup"] = "#252526", ["Hover"] = "#343434" },
        ["blu notte"] = new() { ["Bg"] = "#0F172A", ["Side"] = "#0B1120", ["Fg"] = "#E2E8F0", ["Dim"] = "#7285A5", ["Accent"] = "#7AA2F7", ["Line"] = "#2A3650", ["CodeBg"] = "#16203A", ["Popup"] = "#16203A", ["Hover"] = "#22304F" },
        ["foresta"] = new() { ["Bg"] = "#1F2A25", ["Side"] = "#19221E", ["Fg"] = "#DCE7DF", ["Dim"] = "#7F9A8B", ["Accent"] = "#8FCB9B", ["Line"] = "#35463D", ["CodeBg"] = "#26332D", ["Popup"] = "#24312B", ["Hover"] = "#31433A" },
    };

    static readonly (string Key, string Light, string Dark)[] Palette =
    [
        ("Bg", "#FFFFFF", "#2E3440"), ("Side", "#F3F5F8", "#292E39"), ("Fg", "#2B303B", "#E1E6EE"),
        ("Dim", "#8A93A3", "#7F8BA1"), ("Accent", "#3B6EA8", "#88C0D0"), ("Line", "#D9DEE6", "#434C5E"),
        ("CodeBg", "#F1F3F6", "#272C36"), ("Popup", "#FFFFFF", "#1F2937"), ("Hover", "#E4EAF2", "#3B4456"),
        ("Str", "#4F7A28", "#A3BE8C"), ("Kw", "#8A4B9E", "#B48EAD"), ("Num", "#B3541E", "#D08770"),
        ("Hit", "#FFC46B", "#8A5A1E"), ("Mark", "#FFF08A", "#6B6220"), ("Bar", "#FFF4D6", "#4A4431"),
    ];

    public static Brush Get(string key) => (Brush)Application.Current.Resources[key];

    public static void Apply(string mode)
    {
        Dark = mode switch
        {
            "chiaro" or "seppia" or "menta" => false,
            "scuro" or "grafite" or "blu notte" or "foresta" => true,
            _ => Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0
        };
        var app = Application.Current;
        app.ThemeMode = Dark ? ThemeMode.Dark : ThemeMode.Light;
        foreach (var (key, light, dark) in Palette)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(Variants.GetValueOrDefault(mode)?.GetValueOrDefault(key) ?? (Dark ? dark : light)));
            brush.Freeze();
            app.Resources[key] = brush;
        }
        Changed?.Invoke();
    }
}
