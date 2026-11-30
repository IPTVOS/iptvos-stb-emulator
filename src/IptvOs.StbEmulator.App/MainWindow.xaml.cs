using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using IptvOs.StbEmulator.App.Automation;
using IptvOs.StbEmulator.App.Native;
using IptvOs.StbEmulator.App.Portal;
using IptvOs.StbEmulator.Core;
using IptvOs.StbEmulator.Core.Automation;
using IptvOs.StbEmulator.Core.Input;
using IptvOs.StbEmulator.Core.Updates;

namespace IptvOs.StbEmulator.App;

public partial class MainWindow : Window
{
    // Title bar menu commands; the system uses the low four bits of the ID.
    private const uint CmdSettings = 0x0110;
    private const uint CmdRemote = 0x0120;
    private const uint CmdReload = 0x0130;
    private const uint CmdFullScreen = 0x0140;
    private const uint CmdDeveloperMode = 0x0150;
    private const uint CmdDevTools = 0x0160;
    private const uint CmdWebsite = 0x0170;
    private const uint CmdCheckForUpdates = 0x0180;
    private const uint CmdAbout = 0x01B0;

    // Without the toolbar, the title bar says how to reach the settings.
    private const string SettingsHint = "   ·   Settings: Ctrl+Shift+S";

    private readonly CommandLineOptions _options;
    private readonly AppLog _log;
    private readonly bool _persist;
    private readonly AutomationScript? _automation;
    private readonly Updater _updater;
    private AppSettings _settings;
    private ProfileFile _file;
    private DeviceProfile? _profile;
    private PortalSurface? _surface;
    private PortalSession? _session;
    private RemoteWindow? _remote;
    private int _sessionGeneration;
    private bool _developerMode;
    private bool _fullScreen;
    private WindowState _windowedState = WindowState.Normal;
    private string _status = string.Empty;
    private string _baseTitle = $"{ProductInfo.Name} {AppInfo.Version}";
    private nint _systemMenu;

    internal MainWindow(ProfileFile file, DeviceProfile? profile, CommandLineOptions options, AppLog log, bool persist, AutomationScript? automation, AppSettings settings)
    {
        InitializeComponent();
        _file = file;
        _profile = profile;
        _options = options;
        _log = log;
        _persist = persist;
        _automation = automation;
        _settings = settings;
        _updater = new Updater(log, automation is not null);
        _developerMode = options.DeveloperMode;
        Title = _baseTitle;
        Dwm.UseDarkTitleBar(this, System.Windows.Media.Color.FromRgb(0x0B, 0x0F, 0x17));
        TitleText.Text = ProductInfo.Name;
        TaglineText.Text = ProductInfo.Tagline;
        DisclaimerText.Text = ProductInfo.Disclaimer;
        FitToWorkArea();
        ApplyDeveloperMode();
        SourceInitialized += (_, _) => AddTitleBarMenu();
        Loaded += OnLoaded;
        Closed += (_, _) => StopSession();
        PreviewKeyDown += OnPreviewKeyDown;
    }

    internal PortalSession? Session => _session;

    /// <summary>On screens smaller than the default size, shrink the window so all of it is visible.</summary>
    private void FitToWorkArea()
    {
        var area = SystemParameters.WorkArea;
        var scale = Math.Min(area.Width * 0.95 / Width, area.Height * 0.95 / Height);
        if (scale < 1)
        {
            Width = Math.Max(MinWidth, Width * scale);
            Height = Math.Max(MinHeight, Height * scale);
        }
    }

    internal PortalSurface? Surface => _surface;

    internal void PressButton(RemoteButton button) => _session?.PressButton(button);

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_settings.StartFullScreen && _automation is null)
        {
            SetFullScreen(true);
        }

        if (_settings.CheckForUpdatesOnStart && _updater.Mode == UpdateMode.Enabled)
        {
            _ = CheckForUpdatesAsync(userAsked: false); // in the background; the portal starts meanwhile
        }

        if (_profile is not null && _profile.Validate().Count == 0)
        {
            await StartSessionAsync(_profile);
        }
        else if (_automation is not null)
        {
            var problems = _profile?.Validate() ?? ["no profile"];
            _log.Write("automation", "invalid profile: " + string.Join(" ", problems));
            AutomationRunner.Finish(this, _options, new AutomationResult(_automation.Name, false, [], "invalid profile: " + string.Join(" ", problems)), _log);
        }
        else
        {
            OpenSettings(SettingsPage.Portal);
        }
    }

    private async Task StartSessionAsync(DeviceProfile profile)
    {
        StopSession();
        var generation = ++_sessionGeneration;
        _profile = profile;
        _log.Redactor.AddSecrets(profile.SecretValues());
        _baseTitle = $"{ProductInfo.Name} {AppInfo.Version} – {profile.Name} ({profile.DeviceModel.Id})";
        Placeholder.Visibility = Visibility.Collapsed;
        SetStatus(string.Empty);

        var res = profile.ScreenResolution;
        Screen.AspectRatio = (double)res.Width / res.Height;
        var surface = new PortalSurface(res);
        var shown = new TaskCompletionSource();
        surface.Loaded += (_, _) => shown.TrySetResult();
        Screen.Children.Add(surface);
        _surface = surface;
        await shown.Task;
        if (generation != _sessionGeneration)
        {
            return; // a newer start replaced this one
        }

        var session = new PortalSession(profile, _options, surface, _log) { DeveloperMode = _developerMode };
        session.StatusChanged += SetStatus;
        session.ShortcutPressed += RunShortcut;
        _session = session;
        try
        {
            await session.StartAsync();
        }
        catch (OperationCanceledException) when (generation != _sessionGeneration)
        {
            return; // closed by a newer start
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Write("app", "could not start the portal: " + ex);
            SetStatus("Could not start the portal: " + ex.Message);
            if (_automation is not null)
            {
                AutomationRunner.Finish(this, _options, new AutomationResult(_automation.Name, false, [], "start failed: " + ex.Message), _log);
            }

            return;
        }

        if (generation != _sessionGeneration)
        {
            return;
        }

        if (_automation is not null)
        {
            await new AutomationRunner(this, session, surface, _automation, _options, _log).RunAsync();
        }
    }

    private void StopSession()
    {
        _session?.Dispose();
        _session = null;
        if (_surface is not null)
        {
            Screen.Children.Remove(_surface);
            _surface.Dispose();
            _surface = null;
        }
    }

    internal SettingsWindow CreateSettingsWindow(SettingsPage page) =>
        new(_file, _profile, _settings, _updater, page) { Owner = this };

    private void OpenSettings(SettingsPage page = SettingsPage.Profiles)
    {
        var dialog = CreateSettingsWindow(page);
        if (dialog.ShowDialog() != true)
        {
            AfterSettings();
            return;
        }

        if (dialog.ResultSettings is { } settings)
        {
            SaveSettings(settings);
        }

        if (dialog.ResultFile is { } file)
        {
            _file = file;
            if (_persist)
            {
                try
                {
                    ProfileStore.Save(AppPaths.ProfilesFile, file);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    MessageBox.Show(this, "The settings could not be saved: " + ex.Message, ProductInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        if (dialog.RestartForUpdate)
        {
            OnRestartNow(this, new RoutedEventArgs());
            return;
        }

        // Open the chosen profile, unless it is the one already open unchanged.
        if (dialog.ResultFile?.Active is { } active && (_session is null || active != _profile))
        {
            _ = StartSessionAsync(active);
        }
        else
        {
            AfterSettings();
        }

        if (_updater.ReadyVersion is not null)
        {
            ShowUpdateBanner($"Version {_updater.ReadyVersion} is ready. It is installed when you restart the app.", canRestart: true);
        }
    }

    private void AfterSettings()
    {
        if (_session is null)
        {
            Placeholder.Visibility = Visibility.Visible;
        }

        _surface?.FocusPage();
    }

    private void OnSettings(object sender, RoutedEventArgs e) => OpenSettings(_session is null ? SettingsPage.Portal : SettingsPage.Profiles);

    private void OnRemote(object sender, RoutedEventArgs e) => ShowRemote();

    private void OnReload(object sender, RoutedEventArgs e) => Reload();

    private void OnDevTools(object sender, RoutedEventArgs e) => _session?.OpenDevTools();

    private void OnMadeWith(object sender, RoutedEventArgs e) => OpenWebsite();

    private void ShowRemote()
    {
        if (_remote is null)
        {
            _remote = new RemoteWindow(this) { Owner = this };
            _remote.Closed += (_, _) => _remote = null;
            _remote.Show();
        }
        else
        {
            _remote.Activate();
        }
    }

    private void Reload()
    {
        _session?.Reload();
        _surface?.FocusPage();
    }

    private static void OpenWebsite()
    {
        try
        {
            Process.Start(new ProcessStartInfo(ProductInfo.Website.AbsoluteUri) { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // no browser registered
        }
    }

    private void RunShortcut(HostShortcut shortcut)
    {
        switch (shortcut)
        {
            case HostShortcut.Settings:
                OpenSettings();
                break;
            case HostShortcut.Remote:
                ShowRemote();
                break;
            case HostShortcut.Reload:
                Reload();
                break;
            case HostShortcut.DeveloperMode:
                _developerMode = !_developerMode;
                ApplyDeveloperMode();
                break;
            case HostShortcut.FullScreen:
                SetFullScreen(!_fullScreen);
                break;
        }
    }

    /// <summary>
    /// Developer mode shows the toolbar with the status line and lets F12 open
    /// the developer tools. Without it the window is only the box screen.
    /// </summary>
    private void ApplyDeveloperMode()
    {
        Toolbar.Visibility = _developerMode && !_fullScreen ? Visibility.Visible : Visibility.Collapsed;
        if (_session is not null)
        {
            _session.DeveloperMode = _developerMode;
        }

        UpdateTitle();
        UpdateTitleBarMenu();
        _surface?.FocusPage();
    }

    private void SetFullScreen(bool on)
    {
        if (on == _fullScreen)
        {
            return;
        }

        _fullScreen = on;
        if (on)
        {
            _windowedState = WindowState;
            // Leave Maximized first, or the borderless window keeps the taskbar visible.
            WindowState = WindowState.Normal;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
        }
        else
        {
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode = ResizeMode.CanResize;
            WindowState = _windowedState;
        }

        ApplyDeveloperMode();
    }

    private void SetStatus(string text)
    {
        _status = text;
        StatusText.Text = text;
        UpdateTitle();
    }

    /// <summary>
    /// Without the toolbar, problems ("Portal did not load …") go to the
    /// title bar; "Loading" and "Playing" are left out there.
    /// </summary>
    private void UpdateTitle()
    {
        var problem = !_developerMode && _status.Length > 0 && _status != "Playing"
            && !_status.StartsWith("Loading", StringComparison.Ordinal);
        Title = (problem ? _baseTitle + " – " + _status : _baseTitle) + (_developerMode ? string.Empty : SettingsHint);
    }

    private void AddTitleBarMenu()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        _systemMenu = Win32.GetSystemMenu(hwnd, false);
        if (_systemMenu == 0)
        {
            return;
        }

        Win32.AppendMenu(_systemMenu, Win32.MF_SEPARATOR, 0, null);
        Win32.AppendMenu(_systemMenu, Win32.MF_STRING, CmdSettings, "Settings…\tCtrl+Shift+S");
        Win32.AppendMenu(_systemMenu, Win32.MF_STRING, CmdRemote, "On-screen remote\tCtrl+Shift+K");
        Win32.AppendMenu(_systemMenu, Win32.MF_STRING, CmdReload, "Reload portal\tCtrl+Shift+R");
        Win32.AppendMenu(_systemMenu, Win32.MF_STRING, CmdFullScreen, "Full screen\tCtrl+Shift+F");
        Win32.AppendMenu(_systemMenu, Win32.MF_SEPARATOR, 0, null);
        Win32.AppendMenu(_systemMenu, Win32.MF_STRING, CmdDeveloperMode, "Developer mode\tCtrl+Shift+D");
        Win32.AppendMenu(_systemMenu, Win32.MF_STRING, CmdDevTools, "Developer tools\tF12");
        Win32.AppendMenu(_systemMenu, Win32.MF_SEPARATOR, 0, null);
        Win32.AppendMenu(_systemMenu, Win32.MF_STRING, CmdCheckForUpdates, "Check for updates");
        Win32.AppendMenu(_systemMenu, Win32.MF_STRING, CmdAbout, "About");
        Win32.AppendMenu(_systemMenu, Win32.MF_STRING, CmdWebsite, "Made with IPTV OS – iptv-os.com");
        UpdateTitleBarMenu();
        HwndSource.FromHwnd(hwnd)?.AddHook(OnWindowMessage);
    }

    private void UpdateTitleBarMenu()
    {
        if (_systemMenu == 0)
        {
            return;
        }

        Win32.ModifyMenu(_systemMenu, CmdFullScreen, Win32.MF_STRING | (_fullScreen ? Win32.MF_CHECKED : 0), CmdFullScreen, "Full screen\tCtrl+Shift+F");
        Win32.ModifyMenu(_systemMenu, CmdDeveloperMode, Win32.MF_STRING | (_developerMode ? Win32.MF_CHECKED : 0), CmdDeveloperMode, "Developer mode\tCtrl+Shift+D");
        Win32.ModifyMenu(_systemMenu, CmdDevTools, Win32.MF_STRING | (_developerMode ? 0 : Win32.MF_GRAYED), CmdDevTools, "Developer tools\tF12");
    }

    private nint OnWindowMessage(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if ((uint)msg != Win32.WM_SYSCOMMAND)
        {
            return 0;
        }

        switch ((uint)(wParam.ToInt64() & 0xFFF0))
        {
            case CmdSettings: OpenSettings(); break;
            case CmdRemote: ShowRemote(); break;
            case CmdReload: Reload(); break;
            case CmdFullScreen: SetFullScreen(!_fullScreen); break;
            case CmdDeveloperMode: RunShortcut(HostShortcut.DeveloperMode); break;
            case CmdDevTools when _developerMode: _session?.OpenDevTools(); break;
            case CmdWebsite: OpenWebsite(); break;
            case CmdCheckForUpdates: _ = CheckForUpdatesAsync(userAsked: true); break;
            case CmdAbout: OpenSettings(SettingsPage.About); break;
            default: return 0;
        }

        handled = true;
        return 0;
    }

    private async Task CheckForUpdatesAsync(bool userAsked)
    {
        if (userAsked)
        {
            ShowUpdateBanner("Checking for updates…", canRestart: false);
        }

        var result = await _updater.CheckAndDownloadAsync(_settings);
        if (result.State == UpdateState.Ready)
        {
            ShowUpdateBanner(result.Message, canRestart: true);
        }
        else if (userAsked)
        {
            ShowUpdateBanner(result.Message, canRestart: false);
        }
    }

    private void ShowUpdateBanner(string text, bool canRestart)
    {
        UpdateText.Text = text;
        UpdateText.ToolTip = text;
        RestartNowButton.Visibility = canRestart ? Visibility.Visible : Visibility.Collapsed;
        LaterButton.Content = canRestart ? "Later" : "Close";
        UpdateBanner.Visibility = Visibility.Visible;
    }

    private void OnRestartNow(object sender, RoutedEventArgs e)
    {
        if (_updater.StartApplyOnExit())
        {
            Close(); // Velopack's updater waits for the process to exit, then installs and restarts
        }
        else
        {
            ShowUpdateBanner("The update could not be started. It is installed the next time you start the app.", canRestart: false);
        }
    }

    private void OnLater(object sender, RoutedEventArgs e)
    {
        UpdateBanner.Visibility = Visibility.Collapsed;
        _surface?.FocusPage();
    }

    private void SaveSettings(AppSettings settings)
    {
        _settings = settings;
        UpdateTitleBarMenu();
        if (!_persist)
        {
            return;
        }

        try
        {
            AppSettings.Save(AppPaths.SettingsFile, settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "The settings could not be saved: " + ex.Message, ProductInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Only seen while a WPF control (toolbar, placeholder) has focus;
        // inside the page the keys go through WebView2's AcceleratorKeyPressed.
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var vk = KeyInterop.VirtualKeyFromKey(key);
        var m = Keyboard.Modifiers;
        var ctrl = m.HasFlag(ModifierKeys.Control);
        var alt = m.HasFlag(ModifierKeys.Alt);
        var shift = m.HasFlag(ModifierKeys.Shift);
        if (KeyboardMap.TryHostShortcut(vk, ctrl, alt, shift, out var shortcut))
        {
            e.Handled = true;
            if (!e.IsRepeat)
            {
                RunShortcut(shortcut);
            }
        }
        else if (KeyboardMap.IsDevToolsKey(vk, ctrl, alt, shift))
        {
            e.Handled = true;
            if (_developerMode)
            {
                _session?.OpenDevTools();
            }
        }
    }
}
