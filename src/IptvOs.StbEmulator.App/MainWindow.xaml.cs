using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using IptvOs.StbEmulator.App.Automation;
using IptvOs.StbEmulator.App.Portal;
using IptvOs.StbEmulator.Core;
using IptvOs.StbEmulator.Core.Automation;
using IptvOs.StbEmulator.Core.Input;
using IptvOs.StbEmulator.Core.Updates;

namespace IptvOs.StbEmulator.App;

public partial class MainWindow : Window
{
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
        CheckOnStartItem.IsChecked = settings.CheckForUpdatesOnStart;
        PreReleasesItem.IsChecked = settings.IncludePreReleases;
        Title = WindowTitle(null);
        TitleText.Text = ProductInfo.Name;
        TaglineText.Text = ProductInfo.Tagline;
        DisclaimerText.Text = ProductInfo.Disclaimer;
        FitToWorkArea();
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

    private static string WindowTitle(DeviceProfile? profile) =>
        profile is null
            ? $"{ProductInfo.Name} {AppInfo.Version}"
            : $"{ProductInfo.Name} {AppInfo.Version} – {profile.Name} ({profile.DeviceModel.Id})";

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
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
            OpenSettings();
        }
    }

    private async Task StartSessionAsync(DeviceProfile profile)
    {
        StopSession();
        var generation = ++_sessionGeneration;
        _profile = profile;
        _log.Redactor.AddSecrets(profile.SecretValues());
        Title = WindowTitle(profile);
        Placeholder.Visibility = Visibility.Collapsed;
        StatusText.Text = string.Empty;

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

        var session = new PortalSession(profile, _options, surface, _log);
        session.StatusChanged += text => StatusText.Text = text;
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
            StatusText.Text = "Could not start the portal: " + ex.Message;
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

    private void OpenSettings()
    {
        var current = _profile ?? DeviceProfile.CreateNew();
        var dialog = new SettingsWindow(current) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Result is null)
        {
            if (_session is null)
            {
                Placeholder.Visibility = Visibility.Visible;
            }

            _surface?.FocusPage();
            return;
        }

        var profile = dialog.Result;
        if (_persist)
        {
            _file = _file.WithActive(profile);
            try
            {
                ProfileStore.Save(AppPaths.ProfilesFile, _file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(this, "The settings could not be saved: " + ex.Message, ProductInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        _ = StartSessionAsync(profile);
    }

    private void OnSettings(object sender, RoutedEventArgs e) => OpenSettings();

    private void OnRemote(object sender, RoutedEventArgs e)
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

    private void OnReload(object sender, RoutedEventArgs e)
    {
        _session?.Reload();
        _surface?.FocusPage();
    }

    private void OnDevTools(object sender, RoutedEventArgs e) => _session?.OpenDevTools();

    private void OnMadeWith(object sender, RoutedEventArgs e)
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

    private void OnHelp(object sender, RoutedEventArgs e)
    {
        var menu = HelpButton.ContextMenu;
        menu.PlacementTarget = HelpButton;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void OnCheckForUpdates(object sender, RoutedEventArgs e) => _ = CheckForUpdatesAsync(userAsked: true);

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

    private void OnCheckOnStartChanged(object sender, RoutedEventArgs e) =>
        SaveSettings(_settings with { CheckForUpdatesOnStart = CheckOnStartItem.IsChecked });

    private void OnPreReleasesChanged(object sender, RoutedEventArgs e) =>
        SaveSettings(_settings with { IncludePreReleases = PreReleasesItem.IsChecked });

    private void SaveSettings(AppSettings settings)
    {
        _settings = settings;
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

    private void OnAbout(object sender, RoutedEventArgs e)
    {
        var text = string.Join(Environment.NewLine, [
            $"{ProductInfo.Name} {AppInfo.Version}",
            ProductInfo.Tagline,
            string.Empty,
            "Source code (MIT): " + ProductInfo.SourceCode.AbsoluteUri,
            "Updates: " + UpdatePolicy.Explain(_updater.Mode),
            string.Empty,
            ProductInfo.Disclaimer,
        ]);
        MessageBox.Show(this, text, "About " + ProductInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Only seen while a WPF control (toolbar) has focus; inside the page
        // the keys go through WebView2's AcceleratorKeyPressed.
        if (e.Key == Key.F12)
        {
            _session?.OpenDevTools();
            e.Handled = true;
        }
    }
}
