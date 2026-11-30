using System.Text.Json;
using System.Text.Json.Serialization;

namespace IptvOs.StbEmulator.Core;

/// <summary>Reads and writes the profile list (one JSON file per user).</summary>
public static class ProfileStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static ProfileFile Parse(string json) =>
        JsonSerializer.Deserialize<ProfileFile>(json, Options) ?? new ProfileFile();

    public static string Serialize(ProfileFile file) => JsonSerializer.Serialize(file, Options);

    /// <summary>Loads the file, or returns an empty list when it does not exist.</summary>
    public static ProfileFile Load(string path) =>
        File.Exists(path) ? Parse(File.ReadAllText(path)) : new ProfileFile();

    /// <summary>
    /// Moves the profile file from where an older version kept it to
    /// <paramref name="path"/>, once. Nothing happens when the new file
    /// already exists or there is no old file.
    /// </summary>
    /// <returns>True when a file was moved.</returns>
    public static bool MoveFromOldLocation(string oldPath, string path)
    {
        if (File.Exists(path) || !File.Exists(oldPath))
        {
            return false;
        }

        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        // Copy first, delete after: a failure half-way leaves the old file in place.
        File.Copy(oldPath, path);
        File.Delete(oldPath);
        return true;
    }

    /// <summary>Writes through a temporary file so a crash never leaves half a file.</summary>
    public static void Save(string path, ProfileFile file)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var tmp = path + ".tmp";
        File.WriteAllText(tmp, Serialize(file));
        File.Move(tmp, path, overwrite: true);
    }
}

public sealed record ProfileFile
{
    public int Version { get; init; } = 1;

    public string? ActiveProfile { get; init; }

    public IReadOnlyList<DeviceProfile> Profiles { get; init; } = [];

    [JsonIgnore]
    public DeviceProfile? Active =>
        Profiles.FirstOrDefault(p => p.Name == ActiveProfile) ?? (Profiles.Count > 0 ? Profiles[0] : null);

    /// <summary>Replaces the profile with the same name (or adds it) and makes it active.</summary>
    public ProfileFile WithActive(DeviceProfile profile) => this with
    {
        ActiveProfile = profile.Name,
        Profiles = [.. Profiles.Where(p => p.Name != profile.Name), profile],
    };
}
