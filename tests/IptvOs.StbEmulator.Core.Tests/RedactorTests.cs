using IptvOs.StbEmulator.Core.Diagnostics;

namespace IptvOs.StbEmulator.Core.Tests;

public class RedactorTests
{
    private readonly Redactor _r = new(["https://secret.example/s/abcd1234/c/"]);

    [Theory]
    [InlineData("open https://p.example/s/Xy12Ab34/c/ now", "open https://p.example/s/<redacted>/c/ now")]
    [InlineData("http://p.example/live/user1/stb.0123abcd/42.ts", "http://p.example/live/<redacted>/<redacted>/42.ts")]
    [InlineData("GET /player_api.php?username=u&password=p&action=x", "GET /player_api.php?username=<redacted>&password=<redacted>&action=x")]
    [InlineData("mac 00:1A:79:12:34:56 signed in", "mac 00:1A:79:XX:XX:XX signed in")]
    [InlineData("login mac=00%3A1A&sn=ABC", "login mac=<redacted>&sn=<redacted>")]
    [InlineData("nothing secret", "nothing secret")]
    public void Hides_keys_credentials_and_macs(string input, string expected)
    {
        Assert.Equal(expected, _r.Redact(input));
    }

    [Fact]
    public void Hides_explicit_secrets()
    {
        Assert.Equal("portal <redacted> loaded", _r.Redact("portal https://secret.example/s/abcd1234/c/ loaded"));
    }

    [Fact]
    public void Ignores_empty_secrets()
    {
        Assert.Equal("abc", new Redactor(["", null, " "]).Redact("abc"));
        Assert.Equal(string.Empty, _r.Redact(null));
    }
}
