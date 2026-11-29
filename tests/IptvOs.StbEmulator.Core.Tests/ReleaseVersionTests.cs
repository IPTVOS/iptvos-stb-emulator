using IptvOs.StbEmulator.Core.Updates;

namespace IptvOs.StbEmulator.Core.Tests;

public sealed class ReleaseVersionTests
{
    [Theory]
    [InlineData("0.1.0", 0, 1, 0, "")]
    [InlineData("1.12.300", 1, 12, 300, "")]
    [InlineData("0.2.0-beta.1", 0, 2, 0, "beta.1")]
    [InlineData("0.1.0-ci.42", 0, 1, 0, "ci.42")]
    [InlineData("0.1.0-rc-2", 0, 1, 0, "rc-2")]
    public void Parses_release_versions(string text, int major, int minor, int patch, string pre)
    {
        var v = ReleaseVersion.Parse(text);

        Assert.Equal(new ReleaseVersion(major, minor, patch, pre), v);
        Assert.Equal(text, v.ToString());
        Assert.Equal(pre.Length > 0, v.IsPreRelease);
    }

    [Fact]
    public void Build_metadata_is_ignored()
    {
        // The informational version carries the commit hash after '+'.
        Assert.Equal("0.1.0-ci.42", ReleaseVersion.Parse("0.1.0-ci.42+9ae4da8c").ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("0.1")]
    [InlineData("0.1.0.0")]
    [InlineData("v0.1.0")]
    [InlineData("01.1.0")]
    [InlineData("0.1.0-")]
    [InlineData("0.1.0-beta..1")]
    [InlineData("0.1.0-beta.01")]
    [InlineData("0.1.0-beta_1")]
    [InlineData(" 0.1.0")]
    [InlineData("1234567890.0.0")]
    public void Rejects_other_strings(string text)
    {
        Assert.False(ReleaseVersion.TryParse(text, out _));
        Assert.Throws<FormatException>(() => ReleaseVersion.Parse(text));
    }

    [Theory]
    [InlineData("v0.2.0", "0.2.0", false)]
    [InlineData("v0.2.0-beta.1", "0.2.0-beta.1", true)]
    [InlineData("v1.0.0-rc.2", "1.0.0-rc.2", true)]
    public void Parses_release_tags(string tag, string version, bool pre)
    {
        Assert.True(ReleaseVersion.TryParseTag(tag, out var v));
        Assert.Equal(version, v.ToString());
        Assert.Equal(pre, v.IsPreRelease);
        Assert.Equal(tag, v.Tag);
        Assert.Equal(version.Split('-')[0], v.Base);
    }

    [Theory]
    [InlineData("0.2.0")]
    [InlineData("V0.2.0")]
    [InlineData("v")]
    [InlineData("v0.2")]
    [InlineData("v0.2.0+abc")]
    [InlineData("release-0.2.0")]
    public void Rejects_other_tags(string tag)
    {
        Assert.False(ReleaseVersion.TryParseTag(tag, out _));
    }

    [Theory]
    [InlineData("0.1.0-dev", true)]
    [InlineData("0.1.0-dev.3", true)]
    [InlineData("0.1.0-ci.42", false)]
    [InlineData("0.1.0-devices", false)]
    [InlineData("0.1.0", false)]
    public void Recognises_development_builds(string text, bool dev)
    {
        Assert.Equal(dev, ReleaseVersion.Parse(text).IsDevBuild);
    }
}
