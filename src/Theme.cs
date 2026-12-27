using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace PlainLeaf;

/// <summary>App colours, exposed both to code and as DynamicResources.</summary>
public static class Theme
{
    public static bool Dark { get; private set; }
    /// <summary>The theme that looks like a copybook: see Sheet.</summary>
    public static bool Paper { get; private set; }
    /// <summary>The letters of the headings.</summary>
    public static FontFamily Titles { get; private set; } = Ui.Spaced(PlainTitles, 1.45);
    const string PlainTitles = "Segoe UI Variable Display, Segoe UI", PaperTitles = "Georgia";
    public static event Action? Changed;

    /// <summary>Names shown in the settings. "auto" follows Windows with the first light and dark themes.</summary>
    public static readonly string[] Names = ["auto", "chiaro", "neutro", "carta", "menta", "scuro", "grafite"];

    // What each variant changes with respect to the light or dark palette.
    static readonly Dictionary<string, Dictionary<string, string>> Variants = new()
    {
        // Ivory sheet, blue-black ink, cardboard at the side; its lines are a fifth of the ink.
        ["carta"] = new() { ["Bg"] = "#FDF9EE", ["Side"] = "#EBE0CB", ["Fg"] = "#1F2A44", ["Dim"] = "#6A6253", ["Accent"] = "#2C4F94", ["Line"] = "#CDBFA3", ["CodeBg"] = "#F2EAD8", ["Popup"] = "#FFFDF6", ["Hover"] = "#DFD2B8", ["Sel"] = "#D9CDB4", ["Mark"] = "#FFE64D", ["MarkGreen"] = "#ABE86F", ["MarkBlue"] = "#94D5FF", ["MarkPink"] = "#FFA9C0", ["MarkViolet"] = "#D2B4FF", ["Rule"] = "#331F5AA8", ["Margin"] = "#99D0454C" },
        ["neutro"] = new() { ["Bg"] = "#FFFFFF", ["Side"] = "#F3F3F3", ["Fg"] = "#1F1F1F", ["Dim"] = "#616161", ["Accent"] = "#005FB8", ["Line"] = "#D1D1D1", ["CodeBg"] = "#F5F5F5", ["Popup"] = "#FFFFFF", ["Hover"] = "#E8E8E8", ["Sel"] = "#DEDEDE" },
        ["menta"] = new() { ["Bg"] = "#F7FCF9", ["Side"] = "#E9F5EE", ["Fg"] = "#23382E", ["Dim"] = "#7C978A", ["Accent"] = "#1F7A54", ["Line"] = "#CFE3D8", ["CodeBg"] = "#EAF4EE", ["Hover"] = "#D8ECE1" },
        ["grafite"] = new() { ["Bg"] = "#1E1E1E", ["Side"] = "#181818", ["Fg"] = "#DDDDDD", ["Dim"] = "#858585", ["Accent"] = "#E0A458", ["Line"] = "#3A3A3A", ["CodeBg"] = "#262626", ["Popup"] = "#252526", ["Hover"] = "#343434" },
    };

    // Light and dark are those of SmartClip: warm greys and an orange accent.
    static readonly (string Key, string Light, string Dark)[] Palette =
    [
        ("Bg", "#FEFDFC", "#23211F"), ("Side", "#F4EFEA", "#191715"), ("Fg", "#26211C", "#EDEBE7"),
        ("Dim", "#665F58", "#B1ADA8"), ("Accent", "#B64E00", "#FD8204"), ("Line", "#D3CFC8", "#504C48"),
        ("CodeBg", "#F4EFEA", "#2D2B28"), ("Popup", "#FFFFFE", "#2D2B28"), ("Hover", "#E9E4DE", "#393633"),
        ("Sel", "#F7E2CF", "#443224"), ("Link", "#005FB8", "#60CDFF"),
        ("Str", "#4F7A28", "#A3BE8C"), ("Kw", "#8A4B9E", "#B48EAD"), ("Num", "#B3541E", "#D08770"),
        ("Hit", "#FFC46B", "#8A5A1E"), ("Mark", "#FFF08A", "#6B6220"), ("Bar", "#FFF4D6", "#4A4431"), ("BarLock", "#F2C1B8", "#70332C"),
        ("MarkGreen", "#C9EFB4", "#35602B"), ("MarkBlue", "#BFE3FF", "#1F5277"), ("MarkPink", "#FFC9D6", "#7A3148"), ("MarkViolet", "#E2D0FF", "#573C82"),
        ("Rule", "#00000000", "#00000000"), ("Margin", "#00000000", "#00000000"), // only on paper
    ];

    // Brushes of the standard controls that would otherwise follow the accent colour of Windows.
    static readonly (string Key, string[] Brushes)[] Controls =
    [
        ("Accent", ["TreeViewItemSelectionIndicatorForeground", "TextControlBorderBrushFocused", "TextControlElevationBorderFocusedBrush", "TextControlFocusedBorderBrush", "TextControlSelectionHighlightColor",
            "ComboBoxBorderBrushFocused", "ComboBoxItemPillFillBrush", "AccentButtonBackground", "AccentButtonBackgroundPointerOver", "AccentButtonBackgroundPressed",
            "CheckBoxCheckBackgroundFillChecked", "CheckBoxCheckBackgroundFillCheckedPointerOver", "CheckBoxCheckBackgroundFillCheckedPressed",
            "CheckBoxCheckBackgroundStrokeChecked", "CheckBoxCheckBackgroundStrokeCheckedPointerOver", "CheckBoxCheckBackgroundStrokeCheckedPressed"]),
        ("Bg", ["CheckBoxCheckGlyphForeground", "AccentButtonForeground", "AccentButtonForegroundPointerOver", "AccentButtonForegroundPressed"]),
        ("Sel", ["TreeViewItemBackgroundSelected"]), ("Hover", ["TreeViewItemBackgroundPointerOver", "MenuBarItemBackgroundSelected"]),
        ("Popup", ["ContextMenuBackground", "FlyoutBackground"]), ("Edge", ["ContextMenuBorderBrush", "FlyoutBorderBrush"]), ("Line", ["SeparatorBorderBrush"]),
    ];

    static Theme() => EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((w, _) => Caption((Window)w)));

    /// <summary>Title bar in the colour of the side panel.</summary>
    static void Caption(Window w) => Native.Caption(new System.Windows.Interop.WindowInteropHelper(w).Handle, ((SolidColorBrush)Get("Side")).Color, ((SolidColorBrush)Get("Fg")).Color);

    public static Brush Get(string key) => (Brush)Application.Current.Resources[key];

    public static void Apply(string mode)
    {
        Dark = mode switch
        {
            "chiaro" or "neutro" or "carta" or "menta" => false,
            "scuro" or "grafite" => true,
            _ => Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0
        };
        Paper = mode == "carta";
        Titles = Ui.Spaced(Paper ? PaperTitles : PlainTitles, 1.45);
        var app = Application.Current;
        app.Resources["TitleFont"] = new FontFamily(Paper ? PaperTitles : PlainTitles);
        app.ThemeMode = Dark ? ThemeMode.Dark : ThemeMode.Light;
        var own = Variants.GetValueOrDefault(mode);
        foreach (var (key, light, dark) in Palette)
        {
            string? changed = own?.GetValueOrDefault(key) ?? (key == "Sel" ? own?["Hover"] : key == "Link" ? own?["Accent"] : null);
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(changed ?? (Dark ? dark : light)));
            brush.Freeze();
            app.Resources[key] = brush;
        }
        // The border of the menus: a line that shows also where their background is close to the one below.
        var edge = new SolidColorBrush(((SolidColorBrush)Get("Line")).Color * .6f + ((SolidColorBrush)Get("Dim")).Color * .4f);
        edge.Freeze();
        app.Resources["Edge"] = edge;
        foreach (var (key, brushes) in Controls)
            foreach (var b in brushes) app.Resources[b] = app.Resources[key];
        foreach (Window w in app.Windows) Caption(w);
        Changed?.Invoke();
    }
}
