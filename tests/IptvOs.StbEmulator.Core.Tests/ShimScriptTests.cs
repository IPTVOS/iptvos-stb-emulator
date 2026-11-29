using IptvOs.StbEmulator.Core;
using IptvOs.StbEmulator.Core.Shim;

namespace IptvOs.StbEmulator.Core.Tests;

public class ShimScriptTests
{
    private static readonly DeviceProfile Profile = new()
    {
        PortalUrl = "https://portal.example/c/",
        Mac = "00:1a:79:00:00:01",
        TimeZone = "Europe/Berlin",
    };

    [Fact]
    public void Embeds_the_profile_as_a_json_literal()
    {
        var script = ShimScript.Build(Profile, "0.1.0");

        Assert.DoesNotContain("/*__IPTVOS_CONFIG__*/null", script, StringComparison.Ordinal);
        Assert.Contains("\"mac\":\"00:1A:79:00:00:01\"", script, StringComparison.Ordinal);
        Assert.Contains("\"model\":\"MAG250\"", script, StringComparison.Ordinal);
        Assert.Contains("\"width\":1280", script, StringComparison.Ordinal);
    }

    [Fact]
    public void Script_defines_the_box_objects()
    {
        var script = ShimScript.RawTemplate;

        foreach (var name in new[] { "window.gSTB = gSTB", "window.stbStorage", "window.stbEvent", "window.stbWebWindow" })
        {
            Assert.Contains(name, script, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Config_values_cannot_break_out_of_the_literal()
    {
        var lineSeparator = ((char)0x2028).ToString();
        var hostile = Profile with { TimeZone = "</script><script>alert(1)</script>" + lineSeparator };

        var script = ShimScript.Build(hostile, "0.1.0");

        Assert.DoesNotContain("</script>", script, StringComparison.Ordinal);
        Assert.DoesNotContain(lineSeparator, script, StringComparison.Ordinal);
    }

    [Fact]
    public void Config_describes_the_model_and_screen()
    {
        var c = ShimConfig.From(Profile with { Model = "MAG324", Resolution = "1920x1080" }, "0.1.0", volume: 300);

        Assert.Equal("MAG324", c.Model);
        Assert.Equal("1080p-50", c.Tvsystem);
        Assert.Equal(1920, c.Width);
        Assert.Equal(100, c.Volume);
        Assert.Equal(Profile.DeviceIdSeed, ShimConfig.From(Profile, "0.1.0").Uid);
        Assert.Contains("IPTV OS STB Emulator 0.1.0", c.ImageDesc, StringComparison.Ordinal);
    }
}
