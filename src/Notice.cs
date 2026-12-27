using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace PlainLeaf;

/// <summary>A message, a question or a line to write, in the colours of the app instead of those of the box of Windows.</summary>
public sealed class Notice : Window
{
    Notice(string title, string text, string glyph, string yes, string? no, bool danger, TextBox? box, TextBox? first)
    {
        Title = "PlainLeaf";
        (WindowStyle, AllowsTransparency, ResizeMode, Background) = (WindowStyle.None, true, ResizeMode.NoResize, Brushes.Transparent);
        (Width, SizeToContent, ShowInTaskbar) = (460, SizeToContent.Height, false);
        var red = new SolidColorBrush(Color.FromRgb(0xC4, 0x2B, 0x1C));

        var ok = new Button { Content = yes, IsDefault = !danger, MinWidth = 96, Padding = new Thickness(16, 6, 16, 7), Margin = new Thickness(0, 0, no == null ? 0 : 8, 0) };
        ok.SetResourceReference(StyleProperty, "AccentButtonStyle");
        if (danger)
        {
            foreach (string key in (string[])["", "PointerOver", "Pressed"])
            {
                ok.Resources["AccentButtonBackground" + key] = key == "" ? red : new SolidColorBrush(Color.FromRgb(0xA8, 0x22, 0x15));
                ok.Resources["AccentButtonForeground" + key] = Brushes.White;
            }
        }
        ok.Click += (_, _) => { if (box != null && box.Text.Trim() == "") box.Focus(); else DialogResult = true; }; // not switched off: it would be hardly seen
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0), Children = { ok } };
        var cancel = new Button { Content = no, IsCancel = true, MinWidth = 96, Padding = new Thickness(16, 6, 16, 7) };
        cancel.SetResourceReference(BackgroundProperty, "Hover"); // those of Windows are hardly seen on the card
        cancel.SetResourceReference(BorderBrushProperty, "Edge");
        if (no != null) buttons.Children.Add(cancel); else ok.IsCancel = true; // Esc closes a message too

        var sign = new Grid { Width = 40, Height = 40, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Top };
        var disc = new Ellipse { Opacity = .16 };
        var icon = new TextBlock { Text = glyph, FontFamily = Ui.Icons, FontSize = 18, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        if (danger) (disc.Fill, icon.Foreground) = (red, Theme.Dark ? new SolidColorBrush(Color.FromRgb(0xFF, 0x8A, 0x7A)) : red);
        else { disc.SetResourceReference(Shape.FillProperty, "Accent"); icon.Ink("Accent"); }
        sign.Children.Add(disc);
        sign.Children.Add(icon);

        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        if (title != "") words.Children.Add(new TextBlock { Text = title, FontSize = 17, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 5) }.Ink("Fg"));
        if (text != "") words.Children.Add(new TextBlock { Text = text, FontSize = 14, TextWrapping = TextWrapping.Wrap }.Ink(title == "" ? "Fg" : "Dim"));
        if (first != null) // two lines to write, each with its name
        {
            words.Children.Add(new TextBlock { Text = L.T("Testo"), FontSize = 12, Margin = new Thickness(0, 6, 0, 0) }.Ink("Dim"));
            words.Children.Add(first.Named(L.T("Testo")));
            first.Margin = new Thickness(0, 4, 0, 6);
            words.Children.Add(new TextBlock { Text = L.T("Indirizzo"), FontSize = 12 }.Ink("Dim"));
        }
        if (box != null)
        {
            words.Children.Add(first == null ? box.Named(title) : box);
            box.Margin = new Thickness(0, 6, 0, 0);
        }
        DockPanel.SetDock(sign, Dock.Left);
        DockPanel.SetDock(buttons, Dock.Bottom);
        var card = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(22, 22, 22, 20), Child = new DockPanel { Children = { buttons, sign, words } } };
        card.SetResourceReference(Border.BackgroundProperty, "Popup");
        card.SetResourceReference(Border.BorderBrushProperty, "Edge");
        // The shadow on its own shape: on the card it would blur the letters.
        var shade = new Border { CornerRadius = card.CornerRadius, Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 6, Direction = 270, Opacity = Theme.Dark ? .6 : .3 } };
        shade.SetResourceReference(Border.BackgroundProperty, "Popup");
        Content = new Grid { Margin = new Thickness(28), Children = { shade, card } };
        this.Named(string.Join(". ", new[] { title, text }.Where(t => t != ""))); // read as soon as it opens
        Loaded += (_, _) =>
        {
            Activate();
            if (first is { Text: "" }) first.Focus();
            else if (box != null) { box.Focus(); box.SelectAll(); }
            else (danger ? cancel : ok).Focus(); // Enter by mistake must not delete
        };
    }

    /// <summary>Asks before doing something. Yes: what the button does, not just "yes".</summary>
    public static bool Ask(Window? owner, string title, string text, string yes, string glyph = "\uE897", bool danger = false) => Show(owner, title, text, glyph, yes, L.Cancel, danger);

    public static void Say(Window? owner, string text) => Show(owner, "", text, "\uE946", "OK", null, false);

    /// <summary>Asks for one line of text. Null: never mind.</summary>
    public static string? Write(Window owner, string title, string value, string yes, string glyph)
    {
        var box = new TextBox { Text = value };
        return Show(owner, title, "", glyph, yes, L.Cancel, false, box) ? Notebook.OneLine(box.Text) : null;
    }

    /// <summary>Asks for the words and the address of a link. Null: never mind.</summary>
    public static (string Words, string Address)? Link(Window owner, string words, string address)
    {
        var text = new TextBox { Text = words };
        var to = new TextBox { Text = address };
        to.Named(L.T("Indirizzo"));
        return Show(owner, L.T("Link"), "", "\uE71B", "OK", L.Cancel, false, to, text) ? (Notebook.OneLine(text.Text), to.Text.Trim()) : null;
    }

    static bool Show(Window? owner, string title, string text, string glyph, string yes, string? no, bool danger, TextBox? box = null, TextBox? words = null)
    {
        owner ??= Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w.IsVisible);
        if (owner is not { IsVisible: true, WindowState: not WindowState.Minimized }) owner = null;
        Grid? under = owner?.Content as Grid;
        var veil = new Rectangle { Fill = Brushes.Black, Opacity = Theme.Dark ? .45 : .25 }; // what is below waits
        try
        {
            var n = new Notice(title, text, glyph, yes, no, danger, box, words) { Owner = owner, WindowStartupLocation = owner == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner };
            if (owner == null) (n.Topmost, n.ShowInTaskbar) = (true, true); // it could stay behind other programs
            if (under != null)
            {
                Grid.SetRowSpan(veil, Math.Max(1, under.RowDefinitions.Count));
                Grid.SetColumnSpan(veil, Math.Max(1, under.ColumnDefinitions.Count));
                Panel.SetZIndex(veil, 1000);
                under.Children.Add(veil);
            }
            return n.ShowDialog() == true;
        }
        catch (InvalidOperationException) // an error in the middle of the drawing: no window can open, but the box of Windows can
        {
            return box == null && MessageBox.Show(title == "" ? text : title + "\n\n" + text, "PlainLeaf", no == null ? MessageBoxButton.OK : MessageBoxButton.YesNo) is MessageBoxResult.Yes or MessageBoxResult.OK;
        }
        finally { under?.Children.Remove(veil); }
    }
}
