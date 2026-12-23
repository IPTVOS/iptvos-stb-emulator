using System.Reflection;
using IptvOs.StbEmulator.Core.Updates;

namespace IptvOs.StbEmulator.App;

internal static class AppInfo
{
    /// <summary>Version with suffix, e.g. 0.1.0-ci.42 (without the commit hash).</summary>
    public static string Version { get; } =
        (typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0")
            .Split('+')[0];

    /// <summary><see cref="Version"/> parsed; null when it is not a release version.</summary>
    public static ReleaseVersion? ReleaseVersion { get; } =
        Core.Updates.ReleaseVersion.TryParse(Version, out var v) ? v : null;
}
