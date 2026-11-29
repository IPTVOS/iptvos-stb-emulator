using System.IO;

namespace IptvOs.StbEmulator.App;

/// <summary>Where the app keeps its settings and browser data (per user).</summary>
internal static class AppPaths
{
    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IPTV OS", "STB Emulator");

    public static string ProfilesFile => Path.Combine(Root, "profiles.json");

    public static string LogFile => Path.Combine(Root, "logs", "app.log");

    /// <summary>One browser data folder per profile, so boxes do not share cookies or storage.</summary>
    public static string BrowserData(string profileName)
    {
        var safe = string.Concat(profileName.Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '_'));
        return Path.Combine(Root, "browser", safe.Length > 0 ? safe : "default");
    }
}
