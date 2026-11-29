using IptvOs.StbEmulator.Core;

namespace IptvOs.StbEmulator.Core.Tests;

public sealed class ProfileStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "iptvos-stb-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Missing_file_loads_as_empty()
    {
        var file = ProfileStore.Load(Path.Combine(_dir, "none.json"));

        Assert.Empty(file.Profiles);
        Assert.Null(file.Active);
    }

    [Fact]
    public void Saves_and_loads_profiles()
    {
        var path = Path.Combine(_dir, "sub", "profiles.json");
        var profile = new DeviceProfile { Name = "Living room", PortalUrl = "https://portal.example/c/", Mac = "00:1A:79:00:00:01", Model = "MAG322" };

        ProfileStore.Save(path, new ProfileFile().WithActive(profile));
        var loaded = ProfileStore.Load(path);

        Assert.Equal("Living room", loaded.ActiveProfile);
        Assert.Equal(profile, loaded.Active);
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public void Json_contains_only_stored_fields()
    {
        var json = ProfileStore.Serialize(new ProfileFile().WithActive(new DeviceProfile { Mac = "invalid" }));

        Assert.Contains("\"mac\": \"invalid\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("effectiveSerialNumber", json, StringComparison.Ordinal);
        Assert.DoesNotContain("deviceIdSeed", json, StringComparison.Ordinal);
    }

    [Fact]
    public void WithActive_replaces_a_profile_of_the_same_name()
    {
        var file = new ProfileFile()
            .WithActive(new DeviceProfile { Name = "A", Mac = "00:1A:79:00:00:01" })
            .WithActive(new DeviceProfile { Name = "B" })
            .WithActive(new DeviceProfile { Name = "A", Mac = "00:1A:79:00:00:02" });

        Assert.Equal(2, file.Profiles.Count);
        Assert.Equal("00:1A:79:00:00:02", file.Active!.Mac);
    }

    [Fact]
    public void Reads_files_with_comments_and_unknown_fields()
    {
        var file = ProfileStore.Parse("""
            {
              // written by hand
              "activeProfile": "x",
              "future": 1,
              "profiles": [ { "name": "x", "portalUrl": "https://p.example/c/", "mac": "00:1A:79:00:00:03", }, ],
            }
            """);

        Assert.Equal("https://p.example/c/", file.Active!.PortalUrl);
        Assert.Equal("MAG250", file.Active.Model);
    }
}
