using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using IptvOs.StbEmulator.App.Automation;
using IptvOs.StbEmulator.App.Portal;
using IptvOs.StbEmulator.Core;
using IptvOs.StbEmulator.Core.Automation;
using IptvOs.StbEmulator.Core.Input;

namespace IptvOs.StbEmulator.App;

public partial class MainWindow : Window
{
    private readonly CommandLineOptions _options;
    private readonly AppLog _log;
    private readonly bool _persist;
    private readonly AutomationScript? _automation;
    private ProfileFile _file;
    private DeviceProfile? _profile;
    private PortalSurface? _surface;
    private PortalSession? _session;
    private RemoteWindow? _remote;
    private int _sessionGeneration;

    internal MainWindow(ProfileFile file, DeviceProfile? profile, CommandLineOptions options, AppLog log, bool persist, AutomationScript? automation)
    {
        InitializeComponent();
        _file = file;
        _profile = profile;
        _options = options;
        _log = log;
        _persist = persist;
        _automation = automation;
        Title = ProductInfo.Name;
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

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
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
        Title = $"{ProductInfo.Name} – {profile.Name} ({profile.DeviceModel.Id})";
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
