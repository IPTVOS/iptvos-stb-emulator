using IptvOs.StbEmulator.Core.Security;

namespace IptvOs.StbEmulator.Core.Tests;

public class SourcePolicyTests
{
    private readonly SourcePolicy _policy = new("https://portal.example/s/abcd1234/c/");

    [Theory]
    [InlineData("https://portal.example/s/abcd1234/c/", "https://portal.example/s/abcd1234/c/", true)]
    [InlineData("https://portal.example/other.html", "https://portal.example/c/", true)]
    [InlineData("https://ads.example/frame.html", "https://portal.example/c/", false)]
    [InlineData("https://portal.example/c/", "https://elsewhere.example/", false)]
    [InlineData("https://elsewhere.example/", "https://elsewhere.example/", false)]
    [InlineData("http://portal.example/c/", "http://portal.example/c/", false)]
    [InlineData("https://portal.example:8443/c/", "https://portal.example:8443/c/", false)]
    [InlineData("about:blank", "https://portal.example/c/", false)]
    [InlineData(null, "https://portal.example/c/", false)]
    public void Accepts_messages_only_from_the_portal_origin(string? source, string? top, bool accepted)
    {
        Assert.Equal(accepted, _policy.AcceptsMessage(source, top));
    }

    [Fact]
    public void A_trusted_LoadURL_target_may_use_the_box()
    {
        _policy.Trust("https://second.example/app/");

        Assert.True(_policy.AcceptsMessage("https://second.example/app/", "https://second.example/app/"));
        Assert.Contains("https://second.example", _policy.TrustedOrigins);
    }

    [Theory]
    [InlineData("https://portal.example/next", true)]
    [InlineData("http://portal.example/next", true)]
    [InlineData("file:///C:/Windows/win.ini", false)]
    [InlineData(@"\\host\share", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("ms-settings:", false)]
    [InlineData("relative/page.html", false)]
    [InlineData("", false)]
    public void Navigates_to_web_pages_only(string url, bool allowed)
    {
        Assert.Equal(allowed, SourcePolicy.IsNavigable(url));
    }

    [Theory]
    [InlineData("http://portal.example/live/u/p/1.ts", true)]
    [InlineData("https://cdn.example/x.m3u8", true)]
    [InlineData("udp://239.0.0.1:1234", true)]
    [InlineData("rtp://239.0.0.1:1234", true)]
    [InlineData("rtsp://cam.example/stream", true)]
    [InlineData(@"\\host\share\a.ts", false)]
    [InlineData("//host/share/a.ts", false)]
    [InlineData("file://host/share/a.ts", false)]
    [InlineData("file:///C:/a.ts", false)]
    [InlineData("C:/a.ts", false)]
    [InlineData("/media/1.mpg", false)]
    [InlineData("av://lavfi:testsrc", false)]
    [InlineData("av://dshow:video=cam", false)]
    [InlineData("edl://a.ts", false)]
    [InlineData("memory://abc", false)]
    [InlineData("ytdl://x", false)]
    public void Plays_network_streams_only(string url, bool allowed)
    {
        Assert.Equal(allowed, _policy.IsPlayable(url));
    }

    [Theory]
    [InlineData("av://lavfi:testsrc2=size=640x360", true)]
    [InlineData("file:///C:/fixture/a.ts", true)]
    [InlineData("av://dshow:video=cam", false)]
    [InlineData(@"\\host\share\a.ts", false)]
    public void Test_mode_adds_generated_and_local_files(string url, bool allowed)
    {
        Assert.Equal(allowed, new SourcePolicy("https://fixture.example/", allowLocalSources: true).IsPlayable(url));
    }
}
