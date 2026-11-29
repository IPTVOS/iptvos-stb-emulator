using IptvOs.StbEmulator.Core;

namespace IptvOs.StbEmulator.Core.Tests;

public class ProductInfoTests
{
    [Fact]
    public void Product_name_does_not_use_the_MAG_trademark()
    {
        Assert.DoesNotContain("MAG", ProductInfo.Name, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Disclaimer_states_no_affiliation_with_Infomir()
    {
        Assert.Contains("Not affiliated with Infomir", ProductInfo.Disclaimer, StringComparison.Ordinal);
    }

    [Fact]
    public void Links_use_https()
    {
        Assert.Equal(Uri.UriSchemeHttps, ProductInfo.Website.Scheme);
        Assert.Equal(Uri.UriSchemeHttps, ProductInfo.SourceCode.Scheme);
    }
}
