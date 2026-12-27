using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace PlainLeaf;

/// <summary>A text of the interface in XAML: {l:T 'Annulla'}.</summary>
public class T(string text) : System.Windows.Markup.MarkupExtension
{
    public override object ProvideValue(IServiceProvider services) => L.T(text);
}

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

    public static void Say(string text, Window? owner = null) => Notice.Say(owner, text);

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
    public static MenuItem Add(this ItemsControl menu, string text, string key, Action act, string glyph = "")
    {
        var i = new MenuItem { Header = text.Replace("_", "__"), InputGestureText = key }; // a single "_" would mark an access key
        i.Resources["TextFillColorDisabledBrush"] = Theme.Get("Dim"); // the shortcut, which Windows writes too pale to read
        if (glyph != "") i.Icon = Sign(glyph);
        i.Click += (_, _) => act();
        menu.Items.Add(i);
        return i;
    }

    public static TextBlock Sign(string glyph) => new TextBlock { Text = glyph, FontFamily = Icons, FontSize = 14, Width = 18, VerticalAlignment = VerticalAlignment.Center }.Ink("Accent");

    /// <summary>The line between two groups of commands: the one of Windows is too pale to see.</summary>
    public static Separator Divider()
    {
        var line = new FrameworkElementFactory(typeof(Border));
        line.SetValue(FrameworkElement.HeightProperty, 1.0);
        line.SetResourceReference(Border.BackgroundProperty, "Edge");
        return new Separator { Margin = new Thickness(0, 4, 0, 4), Template = new ControlTemplate(typeof(Separator)) { VisualTree = line } };
    }

    /// <summary>The title of a group of commands, with a line above when it is not the first.</summary>
    public static void Section(this ContextMenu menu, string title)
    {
        if (menu.Items.Count > 0) menu.Items.Add(Divider());
        var text = new FrameworkElementFactory(typeof(TextBlock));
        text.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Header") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        text.SetResourceReference(TextBlock.ForegroundProperty, "Dim");
        text.SetValue(TextBlock.FontSizeProperty, 12.0);
        text.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
        text.SetValue(FrameworkElement.MarginProperty, new Thickness(14, 8, 14, 3));
        menu.Items.Add(new MenuItem { Header = title, IsEnabled = false, Focusable = false, Template = new ControlTemplate(typeof(MenuItem)) { VisualTree = text } });
    }

    /// <summary>The first row of a menu on a locked note, in the colour of the message about the padlock. It is not a command.</summary>
    public static MenuItem LockedSign(string text)
    {
        FrameworkElementFactory Words(string shown, double size)
        {
            var t = new FrameworkElementFactory(typeof(TextBlock));
            t.SetValue(TextBlock.TextProperty, shown);
            t.SetValue(TextBlock.FontSizeProperty, size);
            t.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            t.SetResourceReference(TextBlock.ForegroundProperty, "Fg");
            return t;
        }
        var sign = Words("\uE72E", 13);
        sign.SetValue(TextBlock.FontFamilyProperty, Icons);
        sign.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 8, 0));
        var row = new FrameworkElementFactory(typeof(StackPanel));
        row.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        row.AppendChild(sign);
        row.AppendChild(Words(text, 13));
        var back = new FrameworkElementFactory(typeof(Border));
        back.SetValue(Border.PaddingProperty, new Thickness(10, 7, 10, 8));
        back.SetValue(Border.CornerRadiusProperty, Corner);
        back.SetValue(FrameworkElement.MarginProperty, new Thickness(4, 2, 4, 4));
        back.SetResourceReference(Border.BackgroundProperty, "BarLock");
        back.AppendChild(row);
        return new MenuItem { Header = text, IsEnabled = false, Focusable = false, Template = new ControlTemplate(typeof(MenuItem)) { VisualTree = back } };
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
