using IptvOs.StbEmulator.Core.Updates;

namespace IptvOs.StbEmulator.Core.Tests;

public sealed class UpdatePolicyTests
{
    private static readonly ReleaseVersion Stable = ReleaseVersion.Parse("0.2.0");

    [Fact]
    public void An_installed_release_updates_itself()
    {
        Assert.Equal(UpdateMode.Enabled, UpdatePolicy.Mode(new UpdateContext(Stable, IsInstalled: true, IsPortable: false, IsAutomation: false)));
    }

    [Fact]
    public void A_ci_build_installed_from_its_setup_updates_itself()
    {
        var ci = ReleaseVersion.Parse("0.2.0-ci.42");

        Assert.Equal(UpdateMode.Enabled, UpdatePolicy.Mode(new UpdateContext(ci, true, false, false)));
    }

    [Fact]
    public void Automation_never_checks()
    {
        Assert.Equal(UpdateMode.Automation, UpdatePolicy.Mode(new UpdateContext(Stable, true, false, IsAutomation: true)));
    }

    [Fact]
    public void A_copy_not_installed_by_setup_never_checks()
    {
        // Build folder, the plain CI zip, a Store package: no Update.exe next to the app.
        Assert.Equal(UpdateMode.NotInstalled, UpdatePolicy.Mode(new UpdateContext(Stable, IsInstalled: false, false, false)));
    }

    [Fact]
    public void The_portable_zip_never_checks()
    {
        Assert.Equal(UpdateMode.Portable, UpdatePolicy.Mode(new UpdateContext(Stable, true, IsPortable: true, false)));
    }

    [Fact]
    public void A_dev_build_never_checks()
    {
        Assert.Equal(UpdateMode.DevBuild, UpdatePolicy.Mode(new UpdateContext(ReleaseVersion.Parse("0.2.0-dev"), true, false, false)));
        Assert.Equal(UpdateMode.DevBuild, UpdatePolicy.Mode(new UpdateContext(null, true, false, false)));
    }

    [Fact]
    public void Every_mode_has_an_explanation()
    {
        foreach (var mode in Enum.GetValues<UpdateMode>())
        {
            Assert.False(string.IsNullOrWhiteSpace(UpdatePolicy.Explain(mode)));
        }
    }

    [Fact]
    public void Stable_releases_only_by_default()
    {
        Assert.False(UpdatePolicy.IncludePreReleases(Stable, new AppSettings()));
    }

    [Fact]
    public void Pre_releases_when_the_user_opts_in()
    {
        Assert.True(UpdatePolicy.IncludePreReleases(Stable, new AppSettings { IncludePreReleases = true }));
    }

    [Theory]
    [InlineData("0.3.0-beta.1")]
    [InlineData("0.3.0-ci.7")]
    public void A_pre_release_keeps_following_pre_releases(string current)
    {
        Assert.True(UpdatePolicy.IncludePreReleases(ReleaseVersion.Parse(current), new AppSettings()));
    }

    [Fact]
    public void A_dev_build_does_not_count_as_a_pre_release()
    {
        Assert.False(UpdatePolicy.IncludePreReleases(ReleaseVersion.Parse("0.3.0-dev"), new AppSettings()));
    }
}
