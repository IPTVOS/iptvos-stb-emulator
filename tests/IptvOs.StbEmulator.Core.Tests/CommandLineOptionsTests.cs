using IptvOs.StbEmulator.Core;

namespace IptvOs.StbEmulator.Core.Tests;

public class CommandLineOptionsTests
{
    [Fact]
    public void Empty_command_line_changes_nothing()
    {
        var o = CommandLineOptions.Parse([]);
        var p = new DeviceProfile { PortalUrl = "https://p.example/c/", Mac = "00:1A:79:00:00:01" };

        Assert.Equal(p, o.Apply(p));
    }

    [Fact]
    public void Reads_secrets_from_the_environment()
    {
        var env = new Dictionary<string, string> { ["E2E_PORTAL_URL"] = " https://p.example/s/key/c/ ", ["E2E_MAC"] = "00:1A:79:00:00:09" };
        var o = CommandLineOptions.Parse(["--portal-env", "E2E_PORTAL_URL", "--mac-env", "E2E_MAC", "--model", "MAG324"], n => env.GetValueOrDefault(n));
        var p = o.Apply(new DeviceProfile());

        Assert.Equal("https://p.example/s/key/c/", p.PortalUrl);
        Assert.Equal("00:1A:79:00:00:09", p.Mac);
        Assert.Equal("MAG324", p.Model);
    }

    [Fact]
    public void Fixture_replaces_the_portal()
    {
        var o = CommandLineOptions.Parse(["--fixture", "tests/fixtures/portal", "--automation", "a.json", "--output", "out", "--mpv-vo", "gpu,null"]);

        Assert.Equal(CommandLineOptions.FixtureUrl, o.Apply(new DeviceProfile { PortalUrl = "https://other.example/" }).PortalUrl);
        Assert.Equal("a.json", o.AutomationScript);
        Assert.Equal("out", o.OutputFolder);
        Assert.Equal("gpu,null", o.MpvVideoOutput);
    }

    [Theory]
    [InlineData("--portal")]
    [InlineData("--bogus")]
    [InlineData("--portal-env", "UNSET_VARIABLE_FOR_TEST")]
    public void Rejects_bad_arguments(params string[] args)
    {
        Assert.Throws<ArgumentException>(() => CommandLineOptions.Parse(args, _ => null));
    }

    [Fact]
    public void Dev_switches_on_developer_mode()
    {
        Assert.False(CommandLineOptions.Parse([], _ => null).DeveloperMode);
        Assert.True(CommandLineOptions.Parse(["--dev"], _ => null).DeveloperMode);
        Assert.Equal("x", CommandLineOptions.Parse(["--dev", "--portal", "x"], _ => null).PortalUrl);
    }
}
