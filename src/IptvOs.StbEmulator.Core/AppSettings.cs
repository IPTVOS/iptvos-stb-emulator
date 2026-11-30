using System.Text.Json;
using System.Text.Json.Serialization;

namespace IptvOs.StbEmulator.Core;

/// <summary>App-wide settings (not tied to a box profile).</summary>
public sealed record AppSettings
{
    public int Version { get; init; } = 1;

    /// <summary>Look for a new release when the app starts.</summary>
    public bool CheckForUpdatesOnStart { get; init; } = true;

    /// <summary>Also offer pre-releases (betas, release candidates).</summary>
    public bool IncludePreReleases { get; init; }

    /// <summary>Open the window in full screen, like a TV.</summary>
    public bool StartFullScreen { get; init; }

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static AppSettings Parse(string json) =>
        JsonSerializer.Deserialize<AppSettings>(json, Options) ?? new AppSettings();

    public static string Serialize(AppSettings settings) => JsonSerializer.Serialize(settings, Options);

    /// <summary>Loads the file; a missing or unreadable file gives the defaults.</summary>
    public static AppSettings Load(string path)
    {
        try
        {
            return File.Exists(path) ? Parse(File.ReadAllText(path)) : new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new AppSettings();
        }
    }

    public static void Save(string path, AppSettings settings)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var tmp = path + ".tmp";
        File.WriteAllText(tmp, Serialize(settings));
        File.Move(tmp, path, overwrite: true);
    }
}
