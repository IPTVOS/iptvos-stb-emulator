using System.Globalization;
using System.Text.Json;
using IptvOs.StbEmulator.Core.Security;

namespace IptvOs.StbEmulator.Core.Shim;

/// <summary>
/// Builds the script the host installs before any page script
/// (<c>AddScriptToExecuteOnDocumentCreated</c>): <c>stb-shim.js</c> with the
/// active profile embedded.
/// </summary>
/// <remarks>
/// WebView2 runs the script in the top document and in every frame, whatever
/// their origin. The script defines the box objects (and so hands out the MAC,
/// serial and device ID) only in documents whose origin is in
/// <see cref="ShimConfig.Origins"/> and, in a frame, whose top document has the
/// same origin – the rule <see cref="SourcePolicy.AcceptsMessage"/> applies to
/// messages. The host builds the script again whenever the policy trusts a new origin.
/// </remarks>
public static class ShimScript
{
    internal const string ConfigPlaceholder = "/*__IPTVOS_CONFIG__*/null";

    private static readonly Lazy<string> Template = new(LoadTemplate);

    public static string Build(DeviceProfile profile, string appVersion, SourcePolicy policy, int volume = 100) =>
        Build(ShimConfig.From(profile, appVersion, volume) with { Origins = [.. policy.TrustedOrigins.Order(StringComparer.Ordinal)] });

    public static string Build(ShimConfig config)
    {
        // The default encoder escapes <, >, &, quotes, U+2028/U+2029 and
        // non-ASCII, so the JSON is a safe JavaScript literal.
        var json = JsonSerializer.Serialize(config, ShimConfig.JsonOptions);
        return Template.Value.Replace(ConfigPlaceholder, json, StringComparison.Ordinal);
    }

    /// <summary>The script as shipped, with the placeholder still in it.</summary>
    public static string RawTemplate => Template.Value;

    private static string LoadTemplate()
    {
        using var stream = typeof(ShimScript).Assembly.GetManifestResourceStream("IptvOs.StbEmulator.Core.Shim.stb-shim.js")
            ?? throw new InvalidOperationException("stb-shim.js is not embedded in the assembly.");
        using var reader = new StreamReader(stream);
        var text = reader.ReadToEnd();
        if (!text.Contains(ConfigPlaceholder, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("stb-shim.js has no configuration placeholder.");
        }

        return text;
    }
}

/// <summary>Profile values the shim answers synchronously.</summary>
public sealed record ShimConfig
{
    internal static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public required string Mac { get; init; }
    public required string Serial { get; init; }
    public required string Model { get; init; }
    public required string ModelExt { get; init; }
    public required string ImageVersion { get; init; }
    public required string ImageVersionCurrent { get; init; }
    public required string ImageDesc { get; init; }
    public required string Vendor { get; init; }
    public required string HardwareVersion { get; init; }
    public required string Uid { get; init; }
    public required string ApiVersion { get; init; }
    public required string Lang { get; init; }
    public required string Timezone { get; init; }
    public required string Tvsystem { get; init; }
    public required string Graphicres { get; init; }
    public required int Width { get; init; }
    public required int Height { get; init; }
    public int Volume { get; init; } = 100;

    /// <summary>Origins (as in <c>location.origin</c>) whose documents get the box objects. Empty: no document does.</summary>
    public IReadOnlyList<string> Origins { get; init; } = [];

    public static ShimConfig From(DeviceProfile profile, string appVersion, int volume = 100)
    {
        var model = profile.DeviceModel;
        var res = profile.ScreenResolution;
        return new ShimConfig
        {
            Mac = profile.MacAddress.ToString(),
            Serial = profile.EffectiveSerialNumber,
            Model = model.ModelName,
            ModelExt = model.ModelExt,
            ImageVersion = model.ImageVersion,
            ImageVersionCurrent = model.ImageVersionCurrent,
            ImageDesc = ProductInfo.Name + " " + appVersion,
            Vendor = "IPTV OS",
            HardwareVersion = model.HardwareVersion,
            Uid = profile.DeviceIdSeed,
            ApiVersion = "JS API version: 343; STB API version: 343; Player Engine version: 0x0; " + ProductInfo.Name + " " + appVersion,
            Lang = profile.Language,
            Timezone = profile.TimeZone,
            Tvsystem = string.Create(CultureInfo.InvariantCulture, $"{res.Height}p-50"),
            Graphicres = res.Width.ToString(CultureInfo.InvariantCulture),
            Width = res.Width,
            Height = res.Height,
            Volume = Math.Clamp(volume, 0, 100),
        };
    }
}
