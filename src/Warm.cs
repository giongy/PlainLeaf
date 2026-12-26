using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Media;

namespace PlainLeaf;

/// <summary>Gets ready on other threads, while WPF starts, what the first window is about to need: it opens sooner.</summary>
static class Warm
{
    static Task<Settings>? _settings;

    /// <summary>The settings, already read when the program has just started.</summary>
    public static Settings Settings => _settings?.GetAwaiter().GetResult() ?? PlainLeaf.Settings.Load();

    public static void Start()
    {
        _settings = Task.Run(PlainLeaf.Settings.Load);
        Try(() =>
        {
            // The first reading of a notebook is the slow one, whatever is in it.
            foreach (var n in Notebook.Parse("# A\n\n## B\n\n**c** #d\n\n| e | f |\n| --- | --- |\n| 1 | 2 |\n").Notes) _ = Notebook.Tags(n.Body).Count();
        });
        Try(() =>
        {
            Assembly.Load("ICSharpCode.AvalonEdit");
            Assembly.Load("PresentationFramework.Fluent");
            // Only fonts, never controls: those would look for their style in the resources of the app while the theme is changing them.
            Measure("Segoe UI Variable Text, Segoe UI", "Ag 1");
            Measure("Segoe Fluent Icons, Segoe MDL2 Assets", "\uE700");
            Measure("Segoe UI Variable Display, Segoe UI", "Ag");
        });
    }

    /// <summary>Only a head start: what fails here is done again by the window, which says what is wrong.</summary>
    static void Try(Action act) => Task.Run(() => { try { act(); } catch (Exception) { } });

    static void Measure(string font, string text) =>
        _ = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(font), 15, Brushes.Black, 1).Width;
}
