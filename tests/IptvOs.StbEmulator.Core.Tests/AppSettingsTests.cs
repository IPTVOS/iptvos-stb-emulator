namespace IptvOs.StbEmulator.Core.Tests;

public sealed class AppSettingsTests : IDisposable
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
    public void Defaults_check_on_start_and_stable_only()
    {
        var s = AppSettings.Load(Path.Combine(_dir, "none.json"));

        Assert.True(s.CheckForUpdatesOnStart);
        Assert.False(s.IncludePreReleases);
    }

    [Fact]
    public void Saves_and_loads()
    {
        var path = Path.Combine(_dir, "sub", "settings.json");

        AppSettings.Save(path, new AppSettings { IncludePreReleases = true, CheckForUpdatesOnStart = false });
        var loaded = AppSettings.Load(path);

        Assert.True(loaded.IncludePreReleases);
        Assert.False(loaded.CheckForUpdatesOnStart);
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public void A_broken_file_gives_the_defaults()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, "{ not json");

        Assert.Equal(new AppSettings(), AppSettings.Load(path));
    }

    [Fact]
    public void Missing_fields_keep_their_defaults()
    {
        Assert.True(AppSettings.Parse("{ \"includePreReleases\": true }").CheckForUpdatesOnStart);
    }
}
