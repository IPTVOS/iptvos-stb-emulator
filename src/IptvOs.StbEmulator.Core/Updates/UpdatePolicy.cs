namespace IptvOs.StbEmulator.Core.Updates;

/// <summary>How this copy of the app was started, as far as updates are concerned.</summary>
/// <param name="IsInstalled">Installed by Setup.exe (Velopack's Update.exe is next to the app).</param>
/// <param name="IsPortable">Started from the portable zip.</param>
/// <param name="IsAutomation">An <c>--automation</c> run (CI, scripts).</param>
public sealed record UpdateContext(ReleaseVersion? CurrentVersion, bool IsInstalled, bool IsPortable, bool IsAutomation);

public enum UpdateMode
{
    /// <summary>Check GitHub Releases, download in the background, offer a restart.</summary>
    Enabled,

    /// <summary>Not installed with Setup.exe (build folder, plain zip, Store package).</summary>
    NotInstalled,

    Portable,

    DevBuild,

    Automation,
}

/// <summary>Decides whether and from which releases this copy updates itself.</summary>
public static class UpdatePolicy
{
    public static UpdateMode Mode(UpdateContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.IsAutomation)
        {
            return UpdateMode.Automation;
        }

        if (!context.IsInstalled)
        {
            return UpdateMode.NotInstalled;
        }

        if (context.IsPortable)
        {
            return UpdateMode.Portable;
        }

        if (context.CurrentVersion is null || context.CurrentVersion.IsDevBuild)
        {
            return UpdateMode.DevBuild;
        }

        return UpdateMode.Enabled;
    }

    /// <summary>
    /// Whether pre-releases are offered: when the user opted in, or when this
    /// copy is itself a pre-release (someone testing a beta gets the next
    /// beta, and the stable release once it is out).
    /// </summary>
    public static bool IncludePreReleases(ReleaseVersion? current, AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.IncludePreReleases || (current is not null && current.IsPreRelease && !current.IsDevBuild);
    }

    /// <summary>Text for "Check for updates" when updates are off.</summary>
    public static string Explain(UpdateMode mode) => mode switch
    {
        UpdateMode.Enabled => "Updates are on.",
        UpdateMode.NotInstalled => "This copy was not installed with Setup.exe, so it does not update itself. Download the latest release from GitHub.",
        UpdateMode.Portable => "The portable version does not update itself. Download the new zip from GitHub, or install with Setup.exe to get updates.",
        UpdateMode.DevBuild => "Development builds do not update themselves.",
        UpdateMode.Automation => "Updates are off during automation runs.",
        _ => throw new ArgumentOutOfRangeException(nameof(mode)),
    };
}
