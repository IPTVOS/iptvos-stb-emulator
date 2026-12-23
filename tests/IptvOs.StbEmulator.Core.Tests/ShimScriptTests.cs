using IptvOs.StbEmulator.Core;
using IptvOs.StbEmulator.Core.Security;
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
        var script = ShimScript.Build(Profile, "0.1.0", new SourcePolicy(Profile.PortalUrl));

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

        var script = ShimScript.Build(hostile, "0.1.0", new SourcePolicy(hostile.PortalUrl));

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

    [Fact]
    public void The_box_objects_are_offered_only_to_the_trusted_origins()
    {
        var policy = new SourcePolicy(Profile.PortalUrl);

        var script = ShimScript.Build(Profile, "0.1.0", policy);

        Assert.Contains("\"origins\":[\"https://portal.example\"]", script, StringComparison.Ordinal);
    }

    [Fact]
    public void A_newly_trusted_origin_is_in_the_next_script()
    {
        var policy = new SourcePolicy(Profile.PortalUrl);
        Assert.True(policy.Trust("https://second.example:8443/app/"));

        var script = ShimScript.Build(Profile, "0.1.0", policy);

        Assert.Contains("\"origins\":[\"https://portal.example\",\"https://second.example:8443\"]", script, StringComparison.Ordinal);
    }

    [Fact]
    public void A_config_without_origins_offers_the_box_to_no_one()
    {
        Assert.Empty(ShimConfig.From(Profile, "0.1.0").Origins);
    }

    [Fact]
    public void The_script_checks_the_origin_before_it_defines_anything()
    {
        var script = ShimScript.RawTemplate;

        var gate = script.IndexOf("if (!trustedDocument()) return;", StringComparison.Ordinal);
        Assert.True(gate > 0);
        Assert.True(gate < script.IndexOf("CONFIG.mac", StringComparison.Ordinal));
        Assert.True(gate < script.IndexOf("window.gSTB = gSTB", StringComparison.Ordinal));
        Assert.True(gate < script.IndexOf("window[n] = topWin[n]", StringComparison.Ordinal));
    }
}
