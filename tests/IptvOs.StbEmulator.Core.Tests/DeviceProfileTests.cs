using IptvOs.StbEmulator.Core;

namespace IptvOs.StbEmulator.Core.Tests;

public class DeviceProfileTests
{
    // Example values only; no real device or line.
    private static DeviceProfile Valid() => new()
    {
        PortalUrl = "https://portal.example/s/abcdef123/c/",
        Mac = "00:1A:79:00:00:01",
    };

    [Fact]
    public void New_profile_gets_a_random_mac_in_the_default_prefix()
    {
        var a = DeviceProfile.CreateNew();
        var b = DeviceProfile.CreateNew();

        Assert.StartsWith(DeviceProfile.DefaultMacPrefix + ":", a.Mac, StringComparison.Ordinal);
        Assert.True(MacAddress.TryParse(a.Mac, out _));
        Assert.NotEqual(a.Mac, b.Mac); // 1 in 16 million chance of a false failure
    }

    [Fact]
    public void Valid_profile_has_no_errors()
    {
        Assert.Empty(Valid().Validate());
    }

    [Theory]
    [InlineData("")]
    [InlineData("portal.example/c/")]
    [InlineData("ftp://portal.example/c/")]
    [InlineData("javascript:alert(1)")]
    public void Portal_url_must_be_http_or_https(string url)
    {
        Assert.Single((Valid() with { PortalUrl = url }).Validate());
    }

    [Fact]
    public void Reports_every_invalid_field()
    {
        var p = new DeviceProfile
        {
            PortalUrl = "x",
            Mac = "nope",
            SerialNumber = "has space",
            Model = "MAG999",
            Resolution = "big",
            Language = "EN",
            TimeZone = "",
            UserAgent = "two\nlines",
        };

        Assert.Equal(8, p.Validate().Count);
    }

    [Fact]
    public void Serial_number_is_derived_from_the_mac_when_empty()
    {
        var p = Valid();
        var serial = p.EffectiveSerialNumber;

        Assert.Equal(13, serial.Length);
        Assert.True(serial.All(c => char.IsAsciiHexDigitUpper(c) || char.IsAsciiDigit(c)));
        Assert.Equal(serial, Valid().EffectiveSerialNumber);
        Assert.NotEqual(serial, (p with { Mac = "00:1A:79:00:00:02" }).EffectiveSerialNumber);
        Assert.Equal("ABC123", (p with { SerialNumber = " ABC123 " }).EffectiveSerialNumber);
    }

    [Fact]
    public void Device_id_seed_is_stable_and_depends_on_mac_and_serial()
    {
        var p = Valid();

        Assert.Equal(64, p.DeviceIdSeed.Length);
        Assert.Equal(p.DeviceIdSeed, Valid().DeviceIdSeed);
        Assert.NotEqual(p.DeviceIdSeed, (p with { SerialNumber = "OTHER1" }).DeviceIdSeed);
        Assert.Equal(p.DeviceIdSeed, (p with { Mac = "00-1a-79-00-00-01" }).DeviceIdSeed);
    }

    [Fact]
    public void Model_resolution_and_user_agent_fall_back_to_model_defaults()
    {
        var p = Valid() with { Model = "mag324" };

        Assert.Equal("MAG324", p.DeviceModel.Id);
        Assert.Equal(Resolution.Hd1080, p.ScreenResolution);
        Assert.Contains("MAG200 stbapp", p.EffectiveUserAgent, StringComparison.Ordinal);
        Assert.Equal(new Resolution(1280, 720), (p with { Resolution = "1280x720" }).ScreenResolution);
        Assert.Equal("Custom/1.0", (p with { UserAgent = " Custom/1.0 " }).EffectiveUserAgent);
    }

    [Fact]
    public void Secret_values_cover_url_mac_spellings_and_serial()
    {
        var p = Valid();

        var secrets = p.SecretValues();

        Assert.Contains("https://portal.example/s/abcdef123/c/", secrets);
        Assert.Contains("00:1A:79:00:00:01", secrets);
        Assert.Contains("00%3A1A%3A79%3A00%3A00%3A01", secrets);
        Assert.Contains("00-1A-79-00-00-01", secrets);
        Assert.Contains("001A79000001", secrets);
        Assert.Contains(p.EffectiveSerialNumber, secrets);
        Assert.Empty(new DeviceProfile().SecretValues());
    }

    [Fact]
    public void Mag250_user_agent_names_the_box()
    {
        var ua = DeviceModels.Mag250.UserAgent;

        Assert.Contains("MAG200", ua, StringComparison.Ordinal);
        Assert.Contains("stbapp", ua, StringComparison.Ordinal);
        Assert.Contains("rev: 250", ua, StringComparison.Ordinal);
    }

    [Fact]
    public void Offers_the_planned_models()
    {
        Assert.Equal(["MAG250", "MAG322", "MAG324", "MAG420", "MAG424", "MAG524"], DeviceModels.All.Select(m => m.Id));
        Assert.Equal(DeviceModels.Mag250, DeviceModels.Default);
    }

    [Theory]
    [InlineData("1280x720", 1280, 720)]
    [InlineData("1920X1080", 1920, 1080)]
    public void Resolution_parses(string text, int w, int h)
    {
        Assert.True(Resolution.TryParse(text, out var r));
        Assert.Equal(new Resolution(w, h), r);
        Assert.Equal($"{w}x{h}", r.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1280")]
    [InlineData("-1x720")]
    [InlineData("100x100")]
    [InlineData("99999x720")]
    public void Resolution_rejects_nonsense(string? text)
    {
        Assert.False(Resolution.TryParse(text, out _));
    }
}
