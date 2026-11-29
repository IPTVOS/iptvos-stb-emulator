using System.Reflection;

namespace IptvOs.StbEmulator.App;

internal static class AppInfo
{
    /// <summary>Version with suffix, e.g. 0.1.0-ci.42 (without the commit hash).</summary>
    public static string Version { get; } =
        (typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0")
            .Split('+')[0];
}
