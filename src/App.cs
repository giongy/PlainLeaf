using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Microsoft.Win32;

namespace PlainLeaf;

public class App : Application
{
    public static Settings Settings { get; private set; } = new();
    public static Store Store { get; private set; } = null!;
    public static new App Current => (App)Application.Current;

    MainWindow? _main;
    QuickWindow? _quick;
    Native? _native;
    bool _retrying;
    readonly DispatcherTimer _save = new() { Interval = TimeSpan.FromMilliseconds(800) };
    readonly DispatcherTimer _pull = new() { Interval = TimeSpan.FromMilliseconds(400) };

    [STAThread]
    public static void Main(string[] args)
    {
        string id = "PlainLeaf." + (Settings.TestHome == null ? "app" : Settings.Home.Replace('\\', '_'));
        using var signal = new EventWaitHandle(false, EventResetMode.AutoReset, id, out bool first);
        if (!first) { signal.Set(); return; } // already running: just show it
        Warm.Start();
        var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        ThreadPool.RegisterWaitForSingleObject(signal, (_, _) => app.Dispatcher.BeginInvoke(app.ShowMain), null, -1, false);
        app.Startup += (_, _) => app.Begin(args.Contains("--tray") || (Packaged.Family != null && Packaged.StartedAtSignIn));
        app.Run();
    }

    public void Begin(bool tray)
    {
        Settings = Warm.Settings;
        UseLanguage();
        Theme.Apply(Settings.Theme);
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category == UserPreferenceCategory.General) Dispatcher.BeginInvoke(() => { if (Settings.Theme == "auto") Theme.Apply("auto"); });
        };
        _save.Tick += (_, _) => { _save.Stop(); SaveNow(); };
        _pull.Tick += (_, _) => { _pull.Stop(); PullNow(); };

        bool firstRun = Settings.File == "";
        if (firstRun) { Settings.File = Settings.DefaultFile; Settings.Save(); }
        OpenStore(Settings.File, firstRun);
        Export.Sweep();

        _native = new Native();
        _native.ShowTray();
        _native.TrayClick += ShowMain;
        _native.TrayMenu += TrayMenu;
        _native.HotKey += k => { if (k == 1) ShowQuick(); else ShowMain(); };
        string bad = RegisterKeys();
        SessionEnding += (_, _) => { SaveNow(); RememberState(); };
        DispatcherUnhandledException += (_, e) =>
        {
            e.Handled = true;
            Ui.Say((SaveNow() ? L.T("Si è verificato un errore, ma le note sono state salvate.") + "\n\n" : "") + e.Exception.Message);
        };

        if (!tray) ShowMain();
        // Started with Windows: prepare the window while the PC is idle, so the first click is instant.
        else Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => { Main_(); Quick(); });
        if (bad != "") Main_().ShowBar(L.T("Scorciatoia già usata da un altro programma: {0}. Puoi cambiarla nelle impostazioni.", bad));
    }

    MainWindow Main_() => _main ??= new MainWindow();
    QuickWindow Quick() => _quick ??= new QuickWindow();

    public void ShowMain()
    {
        var w = Main_();
        w.Show();
        if (w.WindowState == WindowState.Minimized) w.WindowState = Settings.Maximized ? WindowState.Maximized : WindowState.Normal;
        w.Activate();
    }

    static void UseLanguage()
    {
        L.Use(Settings.Language);
        Store.ConflictLabel = L.T("conflitto");
    }

    /// <summary>Another language: the windows are made again, on the same note.</summary>
    public void ChangeLanguage()
    {
        SaveNow();
        UseLanguage();
        string draft = _quick?.Editor.Text ?? "";
        _quick?.Discard();
        _quick = null;
        if (draft != "") Quick().Editor.SetText(draft);
        if (_main is not { } old) return;
        old.RememberState();
        _main = null;
        ShowMain();
        old.Discard();
    }

    public void ShowQuick() => Quick().Open();

    public string RegisterKeys() => string.Join(", ", new[] { (1, Settings.QuickKey), (2, Settings.OpenKey) }.Where(k => _native?.Register(k.Item1, k.Item2) == false).Select(k => k.Item2));

    void TrayMenu()
    {
        var menu = new ContextMenu { Placement = PlacementMode.MousePoint };
        menu.Add(L.T("Apri"), Settings.OpenKey, ShowMain);
        menu.Add(L.T("Nota rapida"), Settings.QuickKey, ShowQuick);
        var auto = new MenuItem { Header = L.T("Avvia con Windows"), IsCheckable = true, IsChecked = Settings.AutoStart };
        auto.Click += (_, _) => Ui.SetAutoStart(auto.IsChecked);
        menu.Items.Add(auto);
        menu.Items.Add(Ui.Divider());
        menu.Add(L.T("Esci"), "", Quit);
        _native!.Focus(); // otherwise the menu would not close when clicking elsewhere
        menu.IsOpen = true;
    }

    public void Quit()
    {
        if (!SaveNow() && !Notice.Ask(null, L.T("Uscire senza salvare?"), L.T("Non riesco a salvare le ultime modifiche: uscendo si perdono."), L.T("Esci"), "\uE7BA", true)) return;
        RememberState();
        _native?.Dispose();
        Store.Dispose();
        Shutdown();
    }

    void RememberState()
    {
        _main?.RememberState();
        Settings.Save();
    }

    // ---------- storage ----------

    /// <summary>Opens a notes file. When it cannot be read the current one stays; quiet: without a message.</summary>
    public bool OpenStore(string path, bool create, bool quiet = false)
    {
        bool made = create && !File.Exists(path);
        var next = new Store(path, Settings.BackupFolder);
        try { next.Open(create, Guide.NewFile); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (Store != null) { if (!quiet) Ui.Say(e.Message); return false; }
        }
        _main?.RememberState();
        Store?.Dispose();
        Store = next;
        next.DiskChanged += () => Dispatcher.BeginInvoke(() => { _pull.Stop(); _pull.Start(); });
        if (made) Settings.LastNote = ""; // a new file opens on its guide
        Settings.File = path;
        Settings.Recent.RemoveAll(f => f.Equals(path, StringComparison.OrdinalIgnoreCase));
        Settings.Recent.Insert(0, path);
        if (Settings.Recent.Count > 20) Settings.Recent.RemoveRange(20, Settings.Recent.Count - 20);
        Settings.Save();
        _main?.FileChanged();
        return true;
    }

    public void Touch()
    {
        Store.MarkDirty();
        _save.Interval = TimeSpan.FromMilliseconds(800);
        _save.Stop();
        _save.Start();
    }

    public bool SaveNow()
    {
        if (Store is not { Dirty: true }) return true;
        try
        {
            bool merged = Store.Save(out int conflicts);
            if (_retrying) { _retrying = false; _main?.HideBar(); }
            if (merged) _main?.BookChanged();
            Report(conflicts);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _retrying = true;
            _main?.ShowBar(L.T("Non riesco a salvare, riprovo tra poco: {0}", e.Message));
            _save.Interval = TimeSpan.FromSeconds(3);
            _save.Start();
            return false;
        }
    }

    public void PullNow()
    {
        try
        {
            // Quiet: closing a message activates the window, which would come back here without end.
            if (!Store.Available) { if (File.Exists(Store.FilePath)) OpenStore(Store.FilePath, false, quiet: true); return; }
            bool changed = Store.Pull(out int conflicts);
            if (changed) _main?.BookChanged();
            Report(conflicts);
            if (Store.Dirty) _save.Start();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _pull.Start(); return; }
        _main?.CheckCopies();
    }

    public void NotebookChanged() => _main?.BookChanged();

    void Report(int conflicts)
    {
        if (conflicts > 0) _main?.ShowBar(L.T("Una nota era stata modificata anche su un altro dispositivo: ho tenuto entrambe le versioni (cerca “{0}”).", L.T("conflitto")));
    }
}
