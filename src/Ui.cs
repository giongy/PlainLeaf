using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace PlainLeaf;

/// <summary>Small pieces used by every window.</summary>
static class Ui
{
    public static readonly FontFamily Icons = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    /// <summary>Corners of buttons and rows, and of what floats over the window.</summary>
    public static readonly CornerRadius Corner = new(6), PopupCorner = new(8);

    /// <summary>The same letters with more room between the lines: <paramref name="height"/> times their size.</summary>
    public static FontFamily Spaced(string name, double height)
    {
        var plain = new FontFamily(name);
        var spaced = new FontFamily { LineSpacing = height, Baseline = plain.Baseline + (height - plain.LineSpacing) / 2 };
        spaced.FamilyMaps.Add(new FontFamilyMap { Target = name });
        return spaced;
    }

    public static void Say(string text, Window? owner = null)
    {
        if (owner != null) MessageBox.Show(owner, text, "PlainLeaf"); else MessageBox.Show(text, "PlainLeaf");
    }

    /// <summary>The colour of a text, by its name in the theme.</summary>
    public static TextBlock Ink(this TextBlock t, string key)
    {
        t.SetResourceReference(TextBlock.ForegroundProperty, key);
        return t;
    }

    /// <summary>What a screen reader says of a control.</summary>
    public static T Named<T>(this T control, string name) where T : DependencyObject
    {
        AutomationProperties.SetName(control, name);
        return control;
    }

    /// <summary>Opens a file or an address with its program. Returns false when there is none.</summary>
    public static bool Launch(string target)
    {
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); return true; }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    /// <summary>Adds a command to a menu, or to a submenu.</summary>
    public static MenuItem Add(this ItemsControl menu, string text, string key, Action act)
    {
        var i = new MenuItem { Header = text.Replace("_", "__"), InputGestureText = key }; // a single "_" would mark an access key
        i.Click += (_, _) => act();
        menu.Items.Add(i);
        return i;
    }

    /// <summary>Turns the start with Windows on or off; says so when Windows does not allow it. Returns how it is now.</summary>
    public static bool SetAutoStart(bool on, Window? owner = null)
    {
        Settings.AutoStart = on;
        bool now = Settings.AutoStart;
        if (on && !now) Say(L.T("Windows lo ha disattivato. Riattivalo da Impostazioni di Windows → App → Avvio."), owner);
        return now;
    }
}
