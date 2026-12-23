using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;

namespace SimpleNotes;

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
        System.Windows.Automation.AutomationProperties.SetName(_box, title);
        var ok = new Button { Content = "OK", IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 8, 0) };
        ok.Click += (_, _) => DialogResult = true;
        Content = new StackPanel
        {
            Margin = new Thickness(18),
            Children = { _box, new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0), Children = { ok, new Button { Content = "Annulla", IsCancel = true, MinWidth = 80 } } } }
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
    readonly StackPanel _panel = new() { Margin = new Thickness(22, 16, 22, 20) };

    public SettingsWindow()
    {
        Title = "Impostazioni";
        Width = 500;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "Bg");
        Content = _panel;
        var s = App.Settings;

        Label("File delle note");
        var file = new TextBox { Text = s.File, IsReadOnly = true, ToolTip = s.File };
        _panel.Children.Add(file);
        var open = new Button { Content = "Apri un file esistente…", Margin = new Thickness(0, 8, 8, 0) };
        var create = new Button { Content = "Sposta o crea altrove…", Margin = new Thickness(0, 8, 0, 0), ToolTip = "Salva una copia delle note e delle immagini nel nuovo posto e usa quella. Il vecchio file resta dov'è." };
        _panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { open, create } });
        const string filter = "Markdown (*.md)|*.md";
        open.Click += (_, _) =>
        {
            var d = new OpenFileDialog { Filter = filter, InitialDirectory = Dir(s.File) };
            if (d.ShowDialog(this) == true && App.Current.SaveNow() && App.Current.OpenStore(d.FileName, false)) DialogResult = true;
        };
        create.Click += (_, _) =>
        {
            var d = new SaveFileDialog { Filter = filter, InitialDirectory = Dir(s.File), FileName = "Note.md", OverwritePrompt = false };
            if (d.ShowDialog(this) != true || !App.Current.SaveNow()) return;
            try
            {
                if (File.Exists(d.FileName))
                {
                    if (MessageBox.Show(this, "Il file esiste già. Lo apro così com'è, senza sovrascriverlo?", Title, MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                }
                else if (App.Store.Available)
                {
                    Images.CopyFolder(App.Store.FilePath, d.FileName);
                    File.Copy(App.Store.FilePath, d.FileName);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { MessageBox.Show(this, e.Message, Title); return; }
            if (App.Current.OpenStore(d.FileName, true)) DialogResult = true;
        };

        Label("Scorciatoie, valide in tutto Windows");
        KeyRow("Nota rapida", () => s.QuickKey, v => s.QuickKey = v);
        KeyRow("Apri SimpleNotes", () => s.OpenKey, v => s.OpenKey = v);

        Label("Aspetto");
        var theme = new ComboBox { ItemsSource = Theme.Names, SelectedItem = Theme.Names.Contains(s.Theme) ? s.Theme : "auto", MinWidth = 140, HorizontalAlignment = HorizontalAlignment.Left };
        theme.SelectionChanged += (_, _) => { s.Theme = (string)theme.SelectedItem; s.Save(); Theme.Apply(s.Theme); };
        _panel.Children.Add(theme);

        Label("Avvio");
        var auto = new CheckBox { Content = "Avvia con Windows, nascosto vicino all'orologio", IsChecked = Settings.AutoStart };
        auto.Click += (_, _) => Settings.AutoStart = auto.IsChecked == true;
        _panel.Children.Add(auto);
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }

    static string Dir(string file) => Path.GetDirectoryName(file) is { } d && Directory.Exists(d) ? d : "";

    void Label(string text)
    {
        var t = new TextBlock { Text = text, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, _panel.Children.Count == 0 ? 0 : 20, 0, 7) };
        t.SetResourceReference(TextBlock.ForegroundProperty, "Fg");
        _panel.Children.Add(t);
    }

    void KeyRow(string text, Func<string> get, Action<string> set)
    {
        var label = new TextBlock { Text = text, Width = 150, VerticalAlignment = VerticalAlignment.Center };
        label.SetResourceReference(TextBlock.ForegroundProperty, "Fg");
        var box = new TextBox { Text = get(), Width = 180, IsReadOnly = true, ToolTip = "Clicca e premi la nuova combinazione. Canc per disattivarla." };
        var note = new TextBlock { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        note.SetResourceReference(TextBlock.ForegroundProperty, "Num");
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
                if ((mod & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) == 0) { note.Text = "Serve Ctrl, Alt o Win"; return; }
                value = (mod.HasFlag(ModifierKeys.Control) ? "Ctrl+" : "") + (mod.HasFlag(ModifierKeys.Alt) ? "Alt+" : "") + (mod.HasFlag(ModifierKeys.Shift) ? "Shift+" : "") + (mod.HasFlag(ModifierKeys.Windows) ? "Win+" : "") + key;
            }
            set(value);
            bool ok = !App.Current.RegisterKeys().Split(", ").Contains(value) || value == "";
            if (!ok) { set(old); App.Current.RegisterKeys(); }
            note.Text = ok ? "" : "Già usata";
            box.Text = get();
            App.Settings.Save();
        };
        _panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6), Children = { label, box, note } });
    }
}

/// <summary>Small window opened by the global shortcut: write, Ctrl+Enter, done.</summary>
public class QuickWindow : Window
{
    readonly NoteEditor _editor = new() { FontSize = 14, Margin = new Thickness(14, 12, 8, 8) };
    readonly ComboBox _folder = new() { IsEditable = true, MinWidth = 170, ToolTip = "Cartella: scegline una o scrivi un nome nuovo" };
    readonly TextBlock _hint = new() { Text = "Ctrl+Invio salva  ·  Esc chiude", FontSize = 12, VerticalAlignment = VerticalAlignment.Center };

    public QuickWindow()
    {
        Title = "Nota rapida";
        Width = 460;
        Height = 280;
        Topmost = true;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.CanResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SetResourceReference(BackgroundProperty, "Bg");
        _hint.SetResourceReference(TextBlock.ForegroundProperty, "Dim");
        System.Windows.Automation.AutomationProperties.SetName(_folder, "Cartella");
        System.Windows.Automation.AutomationProperties.SetName(_editor, "Nota rapida: la prima riga è il titolo");
        var bottom = new DockPanel { Margin = new Thickness(14, 6, 14, 12) };
        DockPanel.SetDock(_folder, Dock.Right);
        DockPanel.SetDock(bottom, Dock.Bottom);
        bottom.Children.Add(_folder);
        bottom.Children.Add(_hint);
        Content = new DockPanel { Children = { bottom, _editor } };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control) { Commit(); e.Handled = true; }
            else if (e.Key == Key.Escape && !_editor.SlashOpen && !_folder.IsDropDownOpen) { Hide(); e.Handled = true; }
        };
        Closing += (_, e) => { e.Cancel = true; Hide(); };
    }

    public NoteEditor Editor => _editor;

    public void Open()
    {
        _folder.ItemsSource = App.Store.Book.Folders.Select(f => f.Name).Where(n => n != "").Distinct().ToList();
        if (!IsVisible) _folder.Text = App.Settings.QuickFolder != "" ? App.Settings.QuickFolder : App.Store.Book.Folders.FirstOrDefault(f => f.Name != "")?.Name ?? "Appunti";
        _hint.Text = "Ctrl+Invio salva  ·  Esc chiude";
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
        if (title.Length is > 0 and <= 80 && !first.StartsWith('|') && !first.StartsWith("```") && !first.StartsWith("- "))
            return new Note { Title = title, Body = nl < 0 ? "" : text[(nl + 1)..].Trim('\n') };
        return new Note { Title = "Nota del " + DateTime.Now.ToString("dd/MM/yyyy HH:mm"), Body = text };
    }

    public void Commit()
    {
        if (string.IsNullOrWhiteSpace(_editor.Text)) { Hide(); return; }
        if (!App.Store.Available) { _hint.Text = "File delle note non trovato: non posso salvare"; return; }
        string name = Notebook.OneLine(_folder.Text);
        if (name == "") name = "Appunti";
        var book = App.Store.Book;
        var folder = book.Folders.Find(f => f.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase));
        if (folder == null) book.Folders.Add(folder = new Folder { Name = name });
        folder.Notes.Insert(0, Make(_editor.Text));
        App.Settings.QuickFolder = folder.Name;
        App.Settings.Save();
        App.Current.Touch();
        App.Current.SaveNow();
        App.Current.NotebookChanged();
        _editor.SetText("");
        Hide();
    }
}
