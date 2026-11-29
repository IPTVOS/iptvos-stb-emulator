using IptvOs.StbEmulator.Core;

namespace IptvOs.StbEmulator.Core.Tests;

public class MacAddressTests
{
    // Example addresses only; none of them belongs to a real device.
    [Theory]
    [InlineData("00:1A:2B:3C:4D:5E")]
    [InlineData("00:1a:2b:3c:4d:5e")]
    [InlineData("00-1A-2B-3C-4D-5E")]
    [InlineData("001A2B3C4D5E")]
    [InlineData("  00:1A:2B:3C:4D:5E  ")]
    public void Parses_common_spellings_to_canonical_form(string text)
    {
        Assert.True(MacAddress.TryParse(text, out var mac));
        Assert.Equal("00:1A:2B:3C:4D:5E", mac.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("00:1A:2B:3C:4D")]
    [InlineData("00:1A:2B:3C:4D:5E:6F")]
    [InlineData("00:1A-2B:3C:4D:5E")]
    [InlineData("00.1A.2B.3C.4D.5E")]
    [InlineData("00:1A:2B:3C:4D:5G")]
    [InlineData("001A2B3C4D5")]
    [InlineData("+01A2B3C4D5E")]
    public void Rejects_malformed_input(string? text)
    {
        Assert.False(MacAddress.TryParse(text, out _));
    }

    [Fact]
    public void Parse_throws_on_malformed_input()
    {
        Assert.Throws<FormatException>(() => MacAddress.Parse("not a mac"));
    }

    [Fact]
    public void Round_trips_through_bytes()
    {
        byte[] bytes = [0x02, 0x00, 0x5E, 0x10, 0xFF, 0x01];
        var mac = MacAddress.FromBytes(bytes);

        Assert.Equal("02:00:5E:10:FF:01", mac.ToString());
        Assert.Equal(bytes, mac.ToBytes());
    }

    [Fact]
    public void FromBytes_requires_six_bytes()
    {
        Assert.Throws<ArgumentException>(() => MacAddress.FromBytes(new byte[5]));
    }

    [Fact]
    public void Equal_addresses_compare_equal_regardless_of_spelling()
    {
        Assert.Equal(MacAddress.Parse("00-1a-2b-3c-4d-5e"), MacAddress.Parse("00:1A:2B:3C:4D:5E"));
    }
}
