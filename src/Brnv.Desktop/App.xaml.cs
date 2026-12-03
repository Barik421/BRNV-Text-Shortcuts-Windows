using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Brnv.Core;
using Brnv.Storage;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace Brnv.Desktop;

public partial class App : System.Windows.Application
{
    public static string DataDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BRNV", "TextShortcuts");
    private Mutex? mutex;
    private bool ownsMutex;
    private InstanceActivation? activation;
    private static string ActivationPipe => "BRNV.TextShortcuts.Activate." + System.Diagnostics.Process.GetCurrentProcess().SessionId;
    private Repository? repository;
    private Settings settings = new();
    private MainViewModel? vm;
    private WindowsExpansionEngine? engine;
    private Forms.NotifyIcon? tray;
    private System.Windows.Controls.ContextMenu? trayMenu;
    private HwndSource? source;
    private readonly uint taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private MainWindow? window;
    public bool Exiting { get; private set; }
    public bool IsDarkTheme { get; private set; }
    public void SetTheme(string theme)
    {
        var previous = settings.Theme;
        try { settings.Theme = theme; repository!.SaveSettings(settings); ApplyTheme(); }
        catch { settings.Theme = previous; throw; }
    }
    public IAnalyticsService Analytics { get; } = new PrivateAnalytics();
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e); Motion.Initialize(); Localization.Current.SetLanguage("System");
        DispatcherUnhandledException += (_, args) =>
        {
            if (args.Exception is OutOfMemoryException) return;
            settings.Enabled = false; engine?.Reset(); vm?.Notify(nameof(MainViewModel.Status)); Notify("Error"); args.Handled = true;
        };
        mutex = new Mutex(false, "Local\\BRNV.TextShortcuts");
        try { ownsMutex = mutex.WaitOne(0); } catch (AbandonedMutexException) { ownsMutex = true; }
        if (!ownsMutex)
        {
            if (!e.Args.Contains("--startup") && !await InstanceActivation.RequestAsync(ActivationPipe, pid => AllowSetForegroundWindow((uint)pid)))
                MessageBox.Show(Localization.Current["ActivationFailed"], "BRNV Text Shortcuts");
            Shutdown(); return;
        }
        activation = new InstanceActivation(ActivationPipe, () => Dispatcher.BeginInvoke(new Action(() => { if (!Exiting) { Open(); UpdateTray(); } })));
        try
        {
            repository = new Repository(Path.Combine(DataDirectory, "library.db")); settings = repository.LoadSettings(); repository.SaveSettings(settings);
            Localization.Current.SetLanguage(settings.Language); ApplyTheme();
            vm = new MainViewModel(repository, settings); window = new MainWindow(vm, repository, this); MainWindow = window;
            source = HwndSource.FromHwnd(new WindowInteropHelper(window).EnsureHandle()); source.AddHook(WindowMessage);
            ApplyTheme();
            var pauseRegistered = RegisterPause();
            engine = new WindowsExpansionEngine(settings, Dispatcher); ReloadEngine(); vm.Changed += ReloadEngine;
            engine.Expanded += id => { try { repository.RecordUsage(id, settings.DeviceId, DateTimeOffset.Now); vm.Refresh(); window.RefreshStatistics(); } catch { Notify("Error"); } };
            engine.Failed += () => Notify("InsertFailed");
            Analytics.SetConsent(settings.AnalyticsConsent); UpdateTray();
            if (!pauseRegistered) Notify("HotkeyFailed");
            SystemEvents.UserPreferenceChanged += SystemPreferenceChanged;
            window.ShowPage("All"); if (!e.Args.Contains("--startup")) window.Show(); StartBackups();
        }
        catch { MessageBox.Show(Localization.Current["StorageFailed"], "BRNV Text Shortcuts", MessageBoxButton.OK, MessageBoxImage.Error); ExitApplication(); }
    }
    private void ReloadEngine()
    {
        if (repository == null) return;
        var values = repository.Shortcuts();
        if (!settings.DelimiterMode && TriggerMatcher.HasOverlap(values)) { settings.Enabled = false; Notify("Overlap"); }
        engine?.Configure(values); vm?.Notify(nameof(MainViewModel.Status));
    }
    public void Toggle()
    {
        settings.Enabled = !settings.Enabled; ReloadEngine();
        try { repository?.SaveSettings(settings); } catch { Notify("Error"); }
        UpdateTray(); vm?.Notify(nameof(MainViewModel.Status));
    }
    public void PauseForRestore() { settings.Enabled = false; engine?.Reset(); UpdateTray(); }
    public void SaveSettings(Settings proposed)
    {
        var previous = System.Text.Json.JsonSerializer.Deserialize<Settings>(System.Text.Json.JsonSerializer.Serialize(settings))!;
        settings.CopyFrom(proposed);
        try
        {
        if (!int.TryParse(settings.PauseKey.TrimStart('F', 'f'), out var key) || key is < 1 or > 12 || !settings.PauseKey.StartsWith('F') || settings.CharactersPerMinute is < 1 or > 2000 || (settings.DelimiterMode && string.IsNullOrEmpty(settings.Delimiters))) throw new ValidationException("SettingsInvalid");
        if (!settings.DelimiterMode && TriggerMatcher.HasOverlap(repository!.Shortcuts())) throw new ValidationException("Overlap");
        if (!RegisterPause()) throw new ValidationException("HotkeyFailed");
        try
        {
            using var run = Registry.CurrentUser.CreateSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run");
            if (settings.Startup) run.SetValue("BRNV Text Shortcuts", "\"" + Environment.ProcessPath + "\" --startup"); else run.DeleteValue("BRNV Text Shortcuts", false);
        }
        catch { throw new ValidationException("StartupFailed"); }
        repository!.SaveSettings(settings); Analytics.SetConsent(settings.AnalyticsConsent);
        Localization.Current.SetLanguage(settings.Language); ApplyTheme(); ReloadEngine(); UpdateTray(); vm!.Refresh(); _ = CheckBackupsAsync();
        }
        catch { settings.CopyFrom(previous); RegisterPause(); throw; }
    }
    private bool RegisterPause()
    {
        if (source == null || !int.TryParse(settings.PauseKey.TrimStart('F', 'f'), out var key) || key is < 1 or > 12) return false;
        UnregisterHotKey(source.Handle, 1); return RegisterHotKey(source.Handle, 1, 0x4003, (uint)(0x70 + key - 1));
    }
    private nint WindowMessage(nint hwnd, int msg, nint wparam, nint lparam, ref bool handled)
    {
        if (msg == 0x312 && wparam == 1) { Toggle(); handled = true; }
        if (taskbarCreated != 0 && (uint)msg == taskbarCreated)
            Dispatcher.BeginInvoke(new Action(() => { if (!Exiting && tray != null) { tray.Visible = false; tray.Visible = true; UpdateTray(); } }));
        return 0;
    }
    private void UpdateTray()
    {
        var l = Localization.Current;
        if (tray == null)
        {
            tray = new Forms.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? System.Drawing.SystemIcons.Application, Visible = true };
            tray.DoubleClick += (_, _) => Open();
        }
        tray.Text = "BRNV · " + l[settings.Enabled ? "Active" : "Paused"];
        var menu = new TrayMenu();
        foreach (var action in QuickActions())
        {
            if (action.Key == "-") { menu.Items.Add(new Forms.ToolStripSeparator()); continue; }
            menu.AddAction(l[action.Key], action.Glyph, () => { try { action.Run(); } catch { Notify("Error"); } });
        }
        var old = tray.ContextMenuStrip; tray.ContextMenuStrip = menu; old?.Dispose();
    }
    private IEnumerable<(string Key, string Glyph, Action Run)> QuickActions() => new (string, string, Action)[]
    {
        ("Open", "Library", Open), ("New", "Plus", () => { Open(); window?.CreateShortcut(); }),
        ("Statistics", "Chart", () => { Open(); window?.ShowPage("Statistics"); }), ("-", "", () => { }),
        (settings.Enabled ? "Pause" : "Resume", settings.Enabled ? "Pause" : "Play", Toggle),
        ("Settings", "Settings", () => { Open(); window?.ShowPage("Settings"); }),
        ("ChromeExtension", "Globe", OpenExtension), ("-", "", () => { }), ("Exit", "Close", ExitApplication)
    };
    public void ShowQuickMenu(FrameworkElement? target = null)
    {
        if (trayMenu != null) trayMenu.IsOpen = false;
        var menu = new System.Windows.Controls.ContextMenu { MinWidth = 280, PlacementTarget = target, Placement = target == null ? System.Windows.Controls.Primitives.PlacementMode.MousePoint : System.Windows.Controls.Primitives.PlacementMode.Bottom };
        if (target != null) menu.HorizontalOffset = target.ActualWidth - menu.MinWidth;
        trayMenu = menu;
        void Item(string key, string glyph, Action action)
        {
            var item = new System.Windows.Controls.MenuItem { Header = Localization.Current[key], Icon = Icon.Create(glyph, 18) };
            item.Click += (_, _) => { try { action(); } catch { Notify("Error"); } }; menu.Items.Add(item);
        }
        foreach (var action in QuickActions())
            if (action.Key == "-") menu.Items.Add(new System.Windows.Controls.Separator());
            else Item(action.Key, action.Glyph, action.Run);
        menu.Opened += (_, _) =>
        {
            ((System.Windows.Controls.MenuItem)menu.Items[0]).Focus();
        };
        menu.IsOpen = true;
    }
    public static void OpenExtension() => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://chromewebstore.google.com/detail/brnv-text-shortcuts/gknleebgchfajpjiijjmbbikfpdabmon") { UseShellExecute = true });
    public void StyleWindow(Window target) { var value = IsDarkTheme ? 1 : 0; DwmSetWindowAttribute(new WindowInteropHelper(target).EnsureHandle(), 20, ref value, sizeof(int)); }
    private void Open()
    {
        if (window == null || Exiting) return;
        window.Show();
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Activate();
        if (source != null) SetForegroundWindow(source.Handle);
    }
    private void Notify(string key) => tray?.ShowBalloonTip(3000, "BRNV Text Shortcuts", Localization.Current[key], Forms.ToolTipIcon.Info);
    private void SystemPreferenceChanged(object sender, UserPreferenceChangedEventArgs e) => Dispatcher.BeginInvoke(new Action(ApplyTheme));
    private void ApplyTheme()
    {
        var dark = settings.Theme == "Dark";
        if (settings.Theme == "System") { using var key = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize"); dark = key?.GetValue("AppsUseLightTheme") is int value && value == 0; }
        IsDarkTheme = dark;
        foreach (var (name, value) in new[] {
            ("BackgroundBrush", dark ? "#13171D" : "#F4F4F6"),
            ("SurfaceBrush", dark ? "#1E242D" : "#FFFFFF"),
            ("MutedBrush", dark ? "#2B323E" : "#ECEEF2"),
            ("TextBrush", dark ? "#F2F5F8" : "#21242B"),
            ("SecondaryBrush", dark ? "#AAB3BF" : "#707681"),
            ("BorderBrush", dark ? "#353D49" : "#E3E5EA"),
            ("AccentBrush", dark ? "#F04B4F" : "#D93036"),
            ("AccentSoftBrush", dark ? "#39272F" : "#FBE8E9"),
            ("SuccessBrush", dark ? "#69C9A5" : "#258462")
        }) Resources[name] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
        if (source != null) { var value = dark ? 1 : 0; DwmSetWindowAttribute(source.Handle, 20, ref value, sizeof(int)); }
        if (tray != null) UpdateTray();
    }
    public async void ExitApplication() { if (Exiting) return; Exiting = true; backupTimer?.Stop(); engine?.Dispose(); if (backupJob != null) await backupJob; Shutdown(); }
    protected override void OnExit(ExitEventArgs e)
    {
        Exiting = true; activation?.Dispose(); SystemEvents.UserPreferenceChanged -= SystemPreferenceChanged;
        engine?.Dispose(); if (source != null) { UnregisterHotKey(source.Handle, 1); source.RemoveHook(WindowMessage); }
        if (trayMenu != null) trayMenu.IsOpen = false;
        tray?.ContextMenuStrip?.Dispose(); tray?.Dispose(); repository?.Dispose(); if (ownsMutex) mutex?.ReleaseMutex(); mutex?.Dispose(); base.OnExit(e);
    }
    [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(uint processId);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string message);
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(nint hwnd, int id);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);
}

