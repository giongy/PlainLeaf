using System.Windows.Input;

namespace PlainLeaf;

/// <summary>A note with the padlock: one reads, copies and follows its links, but nothing writes in it.</summary>
public sealed partial class NoteEditor
{
    bool _locked;
    public bool Locked
    {
        get => _locked;
        set
        {
            if (_locked == value) return;
            _locked = IsReadOnly = value;
            foreach (var t in _tables) t.View.Locked = value;
            CloseMenu();
            StateChanged?.Invoke();
        }
    }

    /// <summary>Something would have written in a locked note.</summary>
    public event Action? Refused;

    /// <summary>To call before writing: true, and it says so, when the note is locked.</summary>
    public bool Refuse()
    {
        if (_locked) Refused?.Invoke();
        return _locked;
    }

    /// <summary>The keys that change the text without typing in it. In a cell Tab and Enter only move.</summary>
    public static bool Writes(Key key, bool cell)
    {
        var mod = Keyboard.Modifiers;
        if (mod is ModifierKeys.Control or (ModifierKeys.Control | ModifierKeys.Shift))
            return key is Key.X or Key.V or Key.Z or Key.Y or Key.B or Key.I or Key.K or Key.E or Key.H or Key.D or Key.U or Key.L or Key.Back or Key.Delete or Key.Enter or >= Key.D0 and <= Key.D4;
        if (mod is not (ModifierKeys.None or ModifierKeys.Shift)) return false;
        return key is Key.Back or Key.Delete || key == Key.Insert && mod == ModifierKeys.Shift || key == Key.Enter && !(cell && mod == ModifierKeys.None) || key == Key.Tab && !cell;
    }
}
