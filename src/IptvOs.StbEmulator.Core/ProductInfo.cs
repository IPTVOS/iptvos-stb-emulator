namespace IptvOs.StbEmulator.Core;

/// <summary>Fixed product strings shown in the UI and the about box.</summary>
public static class ProductInfo
{
    public const string Name = "IPTV OS STB Emulator";

    public const string Tagline = "MAG-compatible set-top box emulator";

    public const string Disclaimer = "Not affiliated with Infomir. MAG is a trademark of Infomir.";

    public static readonly Uri Website = new("https://iptv-os.com");

    public static readonly Uri SourceCode = new("https://github.com/k1meister/iptvos-stb-emulator");
}
