using System.Windows;
using System.Windows.Media.Animation;

namespace PlainLeaf;

/// <summary>The padlock of a note: to change it one takes the padlock away, and confirms.</summary>
public partial class MainWindow
{
    void LockClick(object sender, RoutedEventArgs e) { if (_note != null) ToggleLock(_note); }

    void ToggleLock(Note n)
    {
        if (n.Locked) { Unlock(n); return; }
        n.Locked = true;
        LockChanged();
    }

    /// <summary>True when the note can be changed: it had no padlock, or it has just been taken away.</summary>
    bool Unlock(Note n)
    {
        if (!n.Locked) return true;
        if (!Notice.Ask(this, L.T("Vuoi modificare questa nota?"), L.T("“{0}” è bloccata. Togliendo il lucchetto si potrà modificare.", OrElse(n.Title, L.T("Senza titolo"))), L.T("Togli il lucchetto"), "\uE785")) return false;
        n.Locked = false;
        LockChanged();
        return true;
    }

    void LockChanged()
    {
        App.Current.Touch();
        RefreshTree();
    }

    void StarClick(object sender, RoutedEventArgs e) { if (_note != null) Star(_note); }

    /// <summary>The star and the padlock of the open note; title and text can be changed or not.</summary>
    void ShowMarks()
    {
        bool locked = _note?.Locked == true;
        Editor.Locked = TitleBox.IsReadOnly = locked;
        LockButton.Content = locked ? "\uE72E" : "\uE785";
        LockButton.Tag = locked ? "on" : null;
        LockButton.ToolTip = locked ? L.T("Nota bloccata: clic per togliere il lucchetto") : L.T("Blocca la nota, per non modificarla per sbaglio");
        LockButton.Named(L.T("Lucchetto"));
        bool star = _note?.Favorite == true;
        (StarButton.Content, StarButton.Tag) = (star ? "\uE735" : "\uE734", star ? "on" : null);
        StarButton.ToolTip = star ? L.T("Togli dai preferiti") : L.T("Aggiungi ai preferiti");
        StarButton.Named((string)StarButton.ToolTip);
        // The favourites are among the notes in use, not in archive and trash.
        StarButton.Visibility = _note != null && Book.FolderOf(_note) is { } f && Notebook.ZoneOf(f.Name) == Zone.Active ? Visibility.Visible : Visibility.Collapsed;
        if (_refusing && (!locked || _refused != _note)) HideBar();
    }

    Note? _refused;
    /// <summary>The message bar is saying that the note is locked.</summary>
    bool _refusing;

    void Refused()
    {
        if (_note is not { Locked: true } n || _refusing && _refused == n && Bar.IsVisible) return;
        ShowBar(true, L.T("Questa nota è bloccata."), (L.T("Togli il lucchetto"), () => { if (Unlock(n)) Editor.TextArea.Focus(); }));
        _refused = n;
        Blink();
    }

    /// <summary>The bar blinks three times, slowly enough not to bother the eyes, and stays. Not when Windows is set to have no animations.</summary>
    void Blink()
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        Bar.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.25, TimeSpan.FromMilliseconds(250)) { AutoReverse = true, RepeatBehavior = new(3), FillBehavior = FillBehavior.Stop });
    }
}
