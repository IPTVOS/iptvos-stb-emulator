using IptvOs.StbEmulator.Core;
using IptvOs.StbEmulator.Core.Updates;
using Velopack;
using Velopack.Sources;

namespace IptvOs.StbEmulator.App;

/// <summary>
/// Updates from GitHub Releases through Velopack: check, download in the
/// background, and apply on "Restart now" or at the next start.
/// </summary>
internal sealed class Updater
{
    private readonly AppLog _log;
    private readonly bool _automation;
    private UpdateInfo? _ready;
    private bool _busy;

    public Updater(AppLog log, bool automation)
    {
        _log = log;
        _automation = automation;
    }

    /// <summary>Whether this copy updates itself, and if not, why.</summary>
    public UpdateMode Mode
    {
        get
        {
            var mgr = CreateManager(includePreReleases: false);
            return UpdatePolicy.Mode(new UpdateContext(AppInfo.ReleaseVersion, mgr?.IsInstalled == true, mgr?.IsPortable == true, _automation));
        }
    }

    public string? ReadyVersion => _ready?.TargetFullRelease.Version.ToString();

    /// <summary>
    /// Checks for a newer release and downloads it. Never throws: network and
    /// GitHub errors come back as text.
    /// </summary>
    public async Task<UpdateResult> CheckAndDownloadAsync(AppSettings settings)
    {
        var mode = Mode;
        if (mode != UpdateMode.Enabled)
        {
            return new UpdateResult(UpdateState.Off, UpdatePolicy.Explain(mode));
        }

        if (_ready is not null)
        {
            return new UpdateResult(UpdateState.Ready, ReadyText(_ready));
        }

        if (_busy)
        {
            return new UpdateResult(UpdateState.Busy, "Already checking for updates.");
        }

        _busy = true;
        try
        {
            var pre = UpdatePolicy.IncludePreReleases(AppInfo.ReleaseVersion, settings);
            var mgr = CreateManager(pre)!;
            _log.Write("update", $"checking GitHub Releases (current {AppInfo.Version}, pre-releases {(pre ? "on" : "off")})");
            var info = await mgr.CheckForUpdatesAsync().ConfigureAwait(true);
            if (info is null)
            {
                _log.Write("update", "no newer release");
                return new UpdateResult(UpdateState.UpToDate, $"You have the latest version ({AppInfo.Version}).");
            }

            var version = info.TargetFullRelease.Version.ToString();
            _log.Write("update", $"downloading {version}");
            await mgr.DownloadUpdatesAsync(info).ConfigureAwait(true);
            _log.Write("update", $"{version} is ready");
            _ready = info;
            return new UpdateResult(UpdateState.Ready, ReadyText(info));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Write("update", "update check failed: " + ex.Message);
            return new UpdateResult(UpdateState.Failed, "Could not check for updates: " + ex.Message);
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>
    /// Starts Velopack's updater, which waits for this process to exit,
    /// installs the update and starts the new version. The caller then closes
    /// the app normally (so the portal session and the player shut down cleanly).
    /// </summary>
    public bool StartApplyOnExit()
    {
        if (_ready is null)
        {
            return false;
        }

        var mgr = CreateManager(includePreReleases: false);
        if (mgr is null)
        {
            return false;
        }

        _log.Write("update", $"restarting into {_ready.TargetFullRelease.Version}");
        mgr.WaitExitThenApplyUpdates(_ready.TargetFullRelease, silent: false, restart: true, []);
        return true;
    }

    private static string ReadyText(UpdateInfo info) =>
        $"Version {info.TargetFullRelease.Version} is ready. It is installed when you restart the app.";

    private UpdateManager? CreateManager(bool includePreReleases)
    {
        try
        {
            // Public repository: no token (GitHub allows 60 unauthenticated requests per hour per address).
            var source = new GithubSource(ProductInfo.SourceCode.AbsoluteUri, accessToken: null, prerelease: includePreReleases);
            return new UpdateManager(source);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Write("update", "updater unavailable: " + ex.Message);
            return null;
        }
    }
}

internal enum UpdateState
{
    Off,
    Busy,
    UpToDate,
    Ready,
    Failed,
}

internal sealed record UpdateResult(UpdateState State, string Message);
