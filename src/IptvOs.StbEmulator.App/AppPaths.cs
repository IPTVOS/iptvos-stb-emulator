using System.IO;

namespace IptvOs.StbEmulator.App;

/// <summary>
/// Where the app keeps its data (per user). Nothing lives in the install
/// folder, so updates, uninstall and reinstall keep the settings.
/// </summary>
internal static class AppPaths
{
    /// <summary>Small settings that may roam with the user: %AppData%\IPTV OS\STB Emulator.</summary>
    public static string SettingsRoot { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "IPTV OS", "STB Emulator");

    /// <summary>Logs and browser data, which stay on this machine: %LocalAppData%\IPTV OS\STB Emulator.</summary>
    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IPTV OS", "STB Emulator");

    public static string ProfilesFile => Path.Combine(SettingsRoot, "profiles.json");

    /// <summary>Where v0.1.0 kept the profiles; moved to <see cref="ProfilesFile"/> on start.</summary>
    public static string OldProfilesFile => Path.Combine(Root, "profiles.json");

    public static string SettingsFile => Path.Combine(SettingsRoot, "settings.json");

    public static string LogFile => Path.Combine(Root, "logs", "app.log");

    /// <summary>One browser data folder per profile, so boxes do not share cookies or storage.</summary>
    public static string BrowserData(string profileName)
    {
        var safe = string.Concat(profileName.Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '_'));
        return Path.Combine(Root, "browser", safe.Length > 0 ? safe : "default");
    }
}
