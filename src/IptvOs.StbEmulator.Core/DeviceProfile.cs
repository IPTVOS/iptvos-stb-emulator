using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace IptvOs.StbEmulator.Core;

/// <summary>
/// One emulated box: which portal it opens and how it identifies itself.
/// Stored as JSON (see <see cref="ProfileStore"/>).
/// </summary>
public sealed record DeviceProfile
{
    /// <summary>
    /// Infomir's registered prefix. Many portals accept only MACs that start
    /// with it, so a new profile gets a random MAC inside it.
    /// </summary>
    public const string DefaultMacPrefix = "00:1A:79";

    public string Name { get; init; } = "Default";

    /// <summary>The portal page, e.g. <c>https://portal.example/s/&lt;key&gt;/c/</c>.</summary>
    public string PortalUrl { get; init; } = string.Empty;

    public string Mac { get; init; } = string.Empty;

    /// <summary>Empty means "derived from the MAC" (stable for the same MAC).</summary>
    public string SerialNumber { get; init; } = string.Empty;

    public string Model { get; init; } = DeviceModels.Default.Id;

    /// <summary><c>WIDTHxHEIGHT</c>; empty means the model's default.</summary>
    public string Resolution { get; init; } = string.Empty;

    /// <summary>Two-letter language code sent as <c>stb_lang</c>.</summary>
    public string Language { get; init; } = "en";

    /// <summary>IANA time zone sent as the <c>timezone</c> cookie.</summary>
    public string TimeZone { get; init; } = "Europe/Berlin";

    /// <summary>Empty means the model's user agent.</summary>
    public string UserAgent { get; init; } = string.Empty;

    public static DeviceProfile CreateNew(string? portalUrl = null)
    {
        Span<byte> tail = stackalloc byte[3];
        RandomNumberGenerator.Fill(tail);
        var mac = MacAddress.FromBytes([0x00, 0x1A, 0x79, tail[0], tail[1], tail[2]]);
        return new DeviceProfile { PortalUrl = portalUrl ?? string.Empty, Mac = mac.ToString() };
    }

    [JsonIgnore]
    public DeviceModel DeviceModel => DeviceModels.Find(Model) ?? DeviceModels.Default;

    [JsonIgnore]
    public Resolution ScreenResolution =>
        Core.Resolution.TryParse(Resolution, out var r) ? r : DeviceModel.DefaultResolution;

    [JsonIgnore]
    public string EffectiveUserAgent => string.IsNullOrWhiteSpace(UserAgent) ? DeviceModel.UserAgent : UserAgent.Trim();

    [JsonIgnore]
    public MacAddress MacAddress => MacAddress.Parse(Mac);

    /// <summary>The serial number reported by <c>GetDeviceSerialNumber</c>.</summary>
    [JsonIgnore]
    public string EffectiveSerialNumber =>
        string.IsNullOrWhiteSpace(SerialNumber) ? DeriveSerialNumber(MacAddress) : SerialNumber.Trim();

    /// <summary>
    /// Seed of <c>gSTB.GetUID</c>: stable for the same MAC and serial number,
    /// so a portal that binds the hardware ID sees the same box every time.
    /// </summary>
    [JsonIgnore]
    public string DeviceIdSeed => Hex(SHA256.HashData(Encoding.UTF8.GetBytes(
        "iptvos-stb-emulator/uid/" + MacAddress + "/" + EffectiveSerialNumber)));

    /// <summary>13 upper-case hex digits, the length of a box serial number.</summary>
    public static string DeriveSerialNumber(MacAddress mac) =>
        Hex(SHA256.HashData(Encoding.UTF8.GetBytes("iptvos-stb-emulator/serial/" + mac)))[..13].ToUpperInvariant();

    /// <summary>
    /// Values of this profile that must not appear in logs: the portal URL,
    /// the MAC in its usual spellings and the serial number.
    /// </summary>
    public IReadOnlyList<string> SecretValues()
    {
        var values = new List<string>();
        if (!string.IsNullOrWhiteSpace(PortalUrl))
        {
            values.Add(PortalUrl.Trim());
        }

        if (MacAddress.TryParse(Mac, out var mac))
        {
            var text = mac.ToString();
            values.Add(text);
            values.Add(text.Replace(":", "%3A", StringComparison.Ordinal));
            values.Add(text.Replace(':', '-'));
            values.Add(text.Replace(":", string.Empty, StringComparison.Ordinal));
            values.Add(EffectiveSerialNumber);
        }
        else if (!string.IsNullOrWhiteSpace(SerialNumber))
        {
            values.Add(SerialNumber.Trim());
        }

        return values;
    }

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (!Uri.TryCreate(PortalUrl?.Trim(), UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            errors.Add("Portal URL must be an absolute http:// or https:// address.");
        }

        if (!MacAddress.TryParse(Mac, out _))
        {
            errors.Add("MAC address must be six hex pairs, e.g. 00:1A:79:12:34:56.");
        }

        if (!string.IsNullOrWhiteSpace(SerialNumber)
            && (SerialNumber.Trim().Length > 32 || !SerialNumber.Trim().All(char.IsAsciiLetterOrDigit)))
        {
            errors.Add("Serial number may contain only letters and digits (at most 32).");
        }

        if (DeviceModels.Find(Model) is null)
        {
            errors.Add("Unknown model. Choose one of: " + string.Join(", ", DeviceModels.All.Select(m => m.Id)) + ".");
        }

        if (!string.IsNullOrWhiteSpace(Resolution) && !Core.Resolution.TryParse(Resolution, out _))
        {
            errors.Add("Resolution must look like 1280x720.");
        }

        if (Language is null || Language.Length != 2 || !Language.All(char.IsAsciiLetterLower))
        {
            errors.Add("Language must be a two-letter lower-case code, e.g. en.");
        }

        if (string.IsNullOrWhiteSpace(TimeZone) || TimeZone.Any(c => char.IsWhiteSpace(c) || c == ';' || c == ','))
        {
            errors.Add("Time zone must be an IANA name, e.g. Europe/Berlin.");
        }

        if (UserAgent is not null && UserAgent.Any(char.IsControl))
        {
            errors.Add("User agent must be a single line.");
        }

        return errors;
    }

    private static string Hex(byte[] bytes) => Convert.ToHexString(bytes).ToLowerInvariant();
}
