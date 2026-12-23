using System.IO;
using System.Windows;
using IptvOs.StbEmulator.Core;
using IptvOs.StbEmulator.Core.Automation;
using IptvOs.StbEmulator.Core.Diagnostics;

namespace IptvOs.StbEmulator.App;

// The log lives as long as the process; it is closed in OnExit.
#pragma warning disable CA1001
public partial class App : Application
#pragma warning restore CA1001
{
    private AppLog? _log;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        CommandLineOptions options;
        AutomationScript? automation = null;
        ProfileFile file;
        DeviceProfile? profile;
        try
        {
            options = CommandLineOptions.Parse(e.Args);
            if (options.AutomationScript is not null)
            {
                automation = AutomationScript.Parse(File.ReadAllText(options.AutomationScript));
            }

            if (options.ProfilePath is null)
            {
                // v0.1.0 kept the profiles under %LocalAppData%; they now live under %AppData%.
                ProfileStore.MoveFromOldLocation(AppPaths.OldProfilesFile, AppPaths.ProfilesFile);
            }

            file = options.ProfilePath is not null ? ProfileStore.Load(options.ProfilePath) : ProfileStore.Load(AppPaths.ProfilesFile);
            profile = file.Active;
            if (profile is null && (options.PortalUrl is not null || options.FixtureFolder is not null))
            {
                profile = DeviceProfile.CreateNew();
            }

            if (profile is not null)
            {
                profile = options.Apply(profile);
            }
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            MessageBox.Show(ex.Message + Environment.NewLine + Environment.NewLine + CommandLineOptions.Usage, ProductInfo.Name, MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(2);
            return;
        }

        // Secrets given on the command line or through the environment are
        // hidden in every log line, in addition to the generic patterns.
        var redactor = new Redactor([options.PortalUrl, options.Mac]);
        if (profile is not null)
        {
            redactor.AddSecrets(profile.SecretValues());
        }

        var logPath = options.OutputFolder is not null ? Path.Combine(options.OutputFolder, "app.log") : AppPaths.LogFile;
        _log = new AppLog(logPath, redactor);
        _log.Write("app", $"{ProductInfo.Name} {AppInfo.Version} on {Environment.OSVersion}");

        // Settings are saved only for a normal start; runs with overrides
        // (CI, --profile) never touch the user's profile file.
        var persist = options.ProfilePath is null && options.PortalUrl is null && options.Mac is null
            && options.Model is null && options.FixtureFolder is null && automation is null;

        DispatcherUnhandledException += (_, ex) =>
        {
            _log.Write("app", "unhandled: " + ex.Exception);
            if (automation is not null)
            {
                ex.Handled = true;
                Shutdown(3);
            }
        };

        var settings = persist ? AppSettings.Load(AppPaths.SettingsFile) : new AppSettings();
        var window = new MainWindow(file, profile, options, _log, persist, automation, settings);
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _log?.Dispose();
        base.OnExit(e);
    }
}
