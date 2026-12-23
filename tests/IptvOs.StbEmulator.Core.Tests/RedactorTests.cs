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
    [InlineData("gSTB.LoadURL([\"https://h.example/s/AbCd1234\"])", "gSTB.LoadURL([\"https://h.example/s/<redacted>\"])")]
    [InlineData("key /s/AbCd1234, next", "key /s/<redacted>, next")]
    [InlineData("a?play_token=xyz&stb_mac=00%3A1A&signature=abc&x=1", "a?play_token=<redacted>&stb_mac=<redacted>&signature=<redacted>&x=1")]
    [InlineData("http://h.example:8080/user1/pass1/123.ts", "http://h.example:8080/<redacted>/<redacted>/123.ts")]
    [InlineData("http://h.example/user1/pass1/123", "http://h.example/<redacted>/<redacted>/123")]
    [InlineData("rtsp://admin:secret@cam.example/live", "rtsp://<redacted>@cam.example/live")]
    [InlineData("https://h.example/stb/api/login", "https://h.example/stb/api/login")]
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
    public void Secrets_can_be_added_later()
    {
        var r = new Redactor();
        r.AddSecrets(["SERIAL0123456"]);

        Assert.Equal("sn <redacted>", r.Redact("sn serial0123456"));
    }

    [Fact]
    public void Truncating_after_redaction_keeps_keys_hidden()
    {
        var text = new string('x', 495) + " https://h.example/s/AbCd1234/c/";

        var shortened = _r.Redact(text)[..500];

        Assert.DoesNotContain("AbCd", shortened, StringComparison.Ordinal);
    }

    [Fact]
    public void Ignores_empty_secrets()
    {
        Assert.Equal("abc", new Redactor(["", null, " "]).Redact("abc"));
        Assert.Equal(string.Empty, _r.Redact(null));
    }
}
