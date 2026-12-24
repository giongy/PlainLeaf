using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PlainLeaf;

/// <summary>Small pieces used by every window.</summary>
static class Ui
{
    public static readonly FontFamily Icons = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    public static void Say(string text, Window? owner = null)
    {
        if (owner != null) MessageBox.Show(owner, text, "PlainLeaf"); else MessageBox.Show(text, "PlainLeaf");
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
