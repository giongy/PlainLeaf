using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace PlainLeaf;

/// <summary>Asks for one line of text.</summary>
public class Prompt : Window
{
    readonly TextBox _box = new();

    Prompt(string title, string value)
    {
        Title = title;
        Width = 360;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "Bg");
        _box.Text = value;
        _box.Named(title);
        var ok = new Button { Content = "OK", IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 8, 0) };
        ok.Click += (_, _) => DialogResult = true;
        Content = new StackPanel
        {
            Margin = new Thickness(18),
            Children = { _box, new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0), Children = { ok, new Button { Content = L.Cancel, IsCancel = true, MinWidth = 80 } } } }
        };
        Loaded += (_, _) => { _box.Focus(); _box.SelectAll(); };
    }

    public static string? Ask(Window owner, string title, string value)
    {
        var p = new Prompt(title, value) { Owner = owner };
        return p.ShowDialog() == true ? Notebook.OneLine(p._box.Text) : null;
    }
}

public class SettingsWindow : Window
{
    readonly StackPanel _panel = new() { Margin = new Thickness(22, 16, 22, 16) };
    /// <summary>The group the next rows go into.</summary>
    StackPanel _group = null!;

    /// <summary>Closed by the choice of a language: the windows must be made again.</summary>
    public bool LanguageChanged { get; private set; }

    public SettingsWindow()
    {
        Title = L.T("Impostazioni");
        Width = 520;
        SizeToContent = SizeToContent.Height;
        MaxHeight = SystemParameters.WorkArea.Height;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "Bg");
        Content = new ScrollViewer { Content = _panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };

        LookGroup();
        KeysGroup();
        StartGroup();
        FileGroup();
        _panel.Children.Add(new TextBlock { Text = "PlainLeaf " + Version, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 0) }.Ink("Dim"));
    }

    /// <summary>The version in use, such as 1.4.0.</summary>
    public static string Version => typeof(SettingsWindow).Assembly.GetName().Version!.ToString(3);

    static Settings Saved => App.Settings;

    void LookGroup()
    {
        Group(L.T("Aspetto"));
        var theme = new ComboBox { ItemsSource = Theme.Names.Select(L.T).ToList(), SelectedIndex = Math.Max(0, Array.IndexOf(Theme.Names, Saved.Theme)) };
        Row(L.T("Tema"), theme);
        var ruled = Check(L.T("Righe sul foglio"), Saved.Ruled, on => { Saved.Ruled = on; Theme.Apply(Saved.Theme); });
        void ShowRuled() => ruled.Visibility = Theme.Paper ? Visibility.Visible : Visibility.Collapsed;
        theme.SelectionChanged += (_, _) => { Saved.Theme = Theme.Names[theme.SelectedIndex]; Saved.Save(); Theme.Apply(Saved.Theme); ShowRuled(); };
        ShowRuled();

        var language = new ComboBox { ItemsSource = L.Names.Prepend(L.T("auto")).ToList(), SelectedIndex = Array.IndexOf(L.Codes, Saved.Language) + 1 };
        language.SelectionChanged += (_, _) =>
        {
            Saved.Language = language.SelectedIndex > 0 ? L.Codes[language.SelectedIndex - 1] : "auto";
            Saved.Save();
            LanguageChanged = true;
            Close();
        };
        Row(L.T("Lingua"), language);
    }

    void KeysGroup()
    {
        Group(L.T("Scorciatoie e nota rapida"));
        KeyRow(L.T("Apri PlainLeaf"), () => Saved.OpenKey, v => Saved.OpenKey = v);
        KeyRow(L.T("Nota rapida"), () => Saved.QuickKey, v => Saved.QuickKey = v);
        var folders = QuickWindow.Folders();
        var folder = new ComboBox { ItemsSource = folders, SelectedItem = QuickWindow.DefaultFolder(folders), ToolTip = L.T("Proposta a ogni nota rapida; lì puoi sceglierne un'altra") };
        folder.SelectionChanged += (_, _) => { Saved.QuickFolder = (string)folder.SelectedItem; Saved.Save(); };
        Row(L.T("Cartella delle note rapide"), folder);
    }

    void StartGroup()
    {
        Group(L.T("Avvio e chiusura"));
        CheckBox auto = null!;
        auto = Check(L.T("Avvia con Windows, nascosto vicino all'orologio"), Settings.AutoStart, on => auto.IsChecked = Ui.SetAutoStart(on, this));
        Check(L.T("Quando chiudo la finestra, resta attivo vicino all'orologio"), Saved.StayInTray, on => Saved.StayInTray = on)
            .ToolTip = L.T("Così le scorciatoie, come la nota rapida, funzionano sempre");
    }

    void FileGroup()
    {
        Group(L.T("File delle note"));
        _group.Children.Add(new TextBox { Text = Saved.File, IsReadOnly = true, ToolTip = Saved.File, Margin = new Thickness(0, 5, 0, 5) }.Named(L.T("File delle note")));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 5) };
        foreach (var (text, act) in new (string, Func<Window, bool>)[] { (L.T("Nuovo…"), Files.New), (L.T("Apri…"), Files.Open), (L.T("Copia altrove…"), Files.CopyTo) })
        {
            var b = new Button { Content = text, Margin = new Thickness(0, 0, 8, 0) };
            b.Click += (_, _) => { if (act(this)) DialogResult = true; };
            buttons.Children.Add(b);
        }
        _group.Children.Add(buttons);
    }

    /// <summary>A title, and below it a box for the rows that follow.</summary>
    void Group(string title)
    {
        _panel.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, _panel.Children.Count == 0 ? 0 : 16, 0, 6) }.Ink("Fg"));
        _group = new StackPanel();
        var box = new Border { Child = _group, CornerRadius = Ui.PopupCorner, Padding = new Thickness(14, 6, 14, 6) };
        box.SetResourceReference(Border.BackgroundProperty, "Side");
        _panel.Children.Add(box);
    }

    /// <summary>What it is on the left, the control on the right, all of the same width.</summary>
    void Row(string text, Control control, TextBlock? note = null)
    {
        control.Width = 200;
        control.Named(text);
        DockPanel.SetDock(control, Dock.Right);
        var row = new DockPanel { Margin = new Thickness(0, 5, 0, 5), Children = { control } };
        if (note != null)
        {
            DockPanel.SetDock(note, Dock.Right);
            row.Children.Add(note);
        }
        row.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap }.Ink("Fg"));
        _group.Children.Add(row);
    }

    CheckBox Check(string text, bool on, Action<bool> set)
    {
        var box = new CheckBox { Content = text, IsChecked = on, Margin = new Thickness(0, 2, 0, 2) };
        box.Click += (_, _) => { set(box.IsChecked == true); Saved.Save(); };
        _group.Children.Add(box);
        return box;
    }

    void KeyRow(string text, Func<string> get, Action<string> set)
    {
        var box = new TextBox { Text = get(), IsReadOnly = true, ToolTip = L.T("Funziona in tutto Windows. Clicca e premi la nuova combinazione; Canc per disattivarla.") };
        var note = new TextBlock { Margin = new Thickness(10, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center }.Ink("Num");
        box.PreviewKeyDown += (_, e) =>
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key is Key.Tab or Key.Escape) return;
            e.Handled = true;
            if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;
            var mod = Keyboard.Modifiers;
            string old = get(), value = "";
            if (key is not (Key.Delete or Key.Back))
            {
                if ((mod & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) == 0) { note.Text = L.T("Serve Ctrl, Alt o Win"); return; }
                value = (mod.HasFlag(ModifierKeys.Control) ? "Ctrl+" : "") + (mod.HasFlag(ModifierKeys.Alt) ? "Alt+" : "") + (mod.HasFlag(ModifierKeys.Shift) ? "Shift+" : "") + (mod.HasFlag(ModifierKeys.Windows) ? "Win+" : "") + key;
            }
            set(value);
            bool ok = !App.Current.RegisterKeys().Split(", ").Contains(value) || value == "";
            if (!ok) { set(old); App.Current.RegisterKeys(); }
            note.Text = ok ? "" : L.T("Già usata");
            box.Text = get();
            App.Settings.Save();
        };
        Row(text, box, note);
    }
}

/// <summary>Small window opened by the global shortcut: write, Ctrl+Enter, done.</summary>
public class QuickWindow : Window
{
    readonly NoteEditor _editor = new() { FontSize = 14, Margin = new Thickness(14, 12, 8, 8) };
    readonly ComboBox _folder = new() { IsEditable = true, MinWidth = 170, ToolTip = L.T("Cartella: scegline una o scrivi un nome nuovo") };
    readonly TextBlock _hint = new() { Text = L.T("Ctrl+Invio salva  ·  Esc chiude"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center };

    public QuickWindow()
    {
        Title = L.T("Nota rapida");
        Width = 460;
        Height = 280;
        Topmost = true;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.CanResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SetResourceReference(BackgroundProperty, "Bg");
        _hint.Ink("Dim");
        _folder.Named(L.T("Cartella"));
        _editor.Named(L.T("Nota rapida: la prima riga è il titolo"));
        var bottom = new DockPanel { Margin = new Thickness(14, 6, 14, 12) };
        DockPanel.SetDock(_folder, Dock.Right);
        DockPanel.SetDock(bottom, Dock.Bottom);
        bottom.Children.Add(_folder);
        bottom.Children.Add(_hint);
        var sheet = new Sheet();
        sheet.Attach(_editor);
        Content = new DockPanel { Children = { bottom, new Grid { Children = { sheet, _editor } } } };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control) { Commit(); e.Handled = true; }
            else if (e.Key == Key.Escape && !_editor.SlashOpen && !_folder.IsDropDownOpen) { Hide(); e.Handled = true; }
        };
        Closing += (_, e) => { if (_discarded) return; e.Cancel = true; Hide(); };
    }

    public NoteEditor Editor => _editor;

    bool _discarded;
    public void Discard() { _discarded = true; Close(); }

    /// <summary>The folders to choose from; in an empty file, the one that would be created.</summary>
    public static List<string> Folders()
    {
        var names = App.Store.Book.In(Zone.Active).Select(f => f.Name).Where(n => n != "").Distinct().ToList();
        return names.Count > 0 ? names : [L.T("Appunti")];
    }

    /// <summary>The folder chosen in the settings; the first one if there is no choice or it is not in this file.</summary>
    public static string DefaultFolder(List<string> folders) =>
        folders.Find(n => n.Equals(App.Settings.QuickFolder, StringComparison.CurrentCultureIgnoreCase)) ?? folders[0];

    public void Open()
    {
        var folders = Folders();
        string text = IsVisible ? _folder.Text : DefaultFolder(folders);
        _folder.ItemsSource = folders;
        _folder.Text = text;
        _hint.Text = L.T("Ctrl+Invio salva  ·  Esc chiude");
        Show();
        Activate();
        Native.SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(this).Handle);
        // Text left by Esc is still there: selected, so typing replaces it.
        _editor.SelectAll();
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () => _editor.TextArea.Focus());
    }

    /// <summary>First line = title, the rest = body.</summary>
    public static Note Make(string text)
    {
        text = text.ReplaceLineEndings("\n").Trim();
        int nl = text.IndexOf('\n');
        string first = nl < 0 ? text : text[..nl];
        string title = Notebook.OneLine(first.TrimStart('#', ' '));
        if (title.Length is > 0 and <= 80 && !first.StartsWith('|') && !first.StartsWith("```", StringComparison.Ordinal) && !first.StartsWith("- ", StringComparison.Ordinal))
            return new Note { Title = title, Body = nl < 0 ? "" : text[(nl + 1)..].Trim('\n') };
        return new Note { Title = L.T("Nota del {0}", DateTime.Now.ToString("dd/MM/yyyy HH:mm")), Body = text };
    }

    public void Commit()
    {
        if (string.IsNullOrWhiteSpace(_editor.Text)) { Hide(); return; }
        if (!App.Store.Available) { _hint.Text = L.T("File delle note non trovato: non posso salvare"); return; }
        string name = Notebook.OneLine(_folder.Text);
        if (name == "") name = L.T("Appunti");
        var book = App.Store.Book;
        var folder = book.FindFolder(name) ?? book.Need(name);
        folder.Notes.Insert(0, Make(_editor.Text));
        App.Current.Touch();
        App.Current.SaveNow();
        App.Current.NotebookChanged();
        _editor.SetText("");
        Hide();
    }
}
