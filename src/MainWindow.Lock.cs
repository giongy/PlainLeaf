using System.Windows;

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
        ShowLock();
        RefreshTree();
    }

    /// <summary>Title, text and button as the padlock of the open note says.</summary>
    void ShowLock()
    {
        bool locked = _note?.Locked == true;
        Editor.Locked = TitleBox.IsReadOnly = locked;
        LockButton.Content = locked ? "\uE72E" : "\uE785";
        LockButton.ToolTip = locked ? L.T("Nota bloccata: clic per togliere il lucchetto") : L.T("Blocca la nota, per non modificarla per sbaglio");
        LockButton.Named(L.T("Lucchetto"));
        if (_refusing && (!locked || _refused != _note)) HideBar();
    }

    Note? _refused;
    /// <summary>The message bar is saying that the note is locked.</summary>
    bool _refusing;

    void Refused()
    {
        if (_note is not { Locked: true } n || _refusing && _refused == n && Bar.IsVisible) return;
        ShowBar(L.T("Questa nota è bloccata."), (L.T("Togli il lucchetto"), () => { if (Unlock(n)) Editor.TextArea.Focus(); }));
        (_refused, _refusing) = (n, true);
    }
}
