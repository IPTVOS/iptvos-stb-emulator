using System.Text.RegularExpressions;

namespace IptvOs.StbEmulator.Core.Diagnostics;

/// <summary>
/// Removes portal keys, line credentials and MAC addresses from text before it
/// goes into a log, a test result or an issue report.
/// </summary>
public sealed partial class Redactor
{
    public const string Mask = "<redacted>";

    private readonly string[] _secrets;

    /// <param name="secrets">Exact values to hide as well (e.g. the test line's portal URL).</param>
    public Redactor(IEnumerable<string?>? secrets = null)
    {
        _secrets = (secrets ?? [])
            .Where(s => !string.IsNullOrWhiteSpace(s) && s!.Length >= 4)
            .Select(s => s!)
            .Distinct(StringComparer.Ordinal)
            .OrderByDescending(s => s.Length)
            .ToArray();
    }

    public string Redact(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        foreach (var s in _secrets)
        {
            text = text.Replace(s, Mask, StringComparison.OrdinalIgnoreCase);
        }

        text = PortalKey().Replace(text, "/s/" + Mask);
        text = StreamPath().Replace(text, m => "/" + m.Groups[1].Value + "/" + Mask + "/" + Mask + "/");
        text = SecretQuery().Replace(text, m => m.Groups[1].Value + "=" + Mask);
        text = Mac().Replace(text, m => m.Groups[1].Value + ":XX:XX:XX");
        return text;
    }

    // /s/<token>/ – the line's own portal URL.
    [GeneratedRegex(@"/s/[0-9A-Za-z_\-]{4,}(?=/|$|\?|#)")]
    private static partial Regex PortalKey();

    // /live/<user>/<password-or-session>/<id>.ts and friends.
    [GeneratedRegex(@"/(live|movie|series|timeshift|hls)/[^/\s?#]+/[^/\s?#]+/", RegexOptions.IgnoreCase)]
    private static partial Regex StreamPath();

    [GeneratedRegex(@"\b(username|password|token|mac|sn|device_id|key|auth)=[^&\s""'#]*", RegexOptions.IgnoreCase)]
    private static partial Regex SecretQuery();

    [GeneratedRegex(@"\b([0-9A-Fa-f]{2}[:-][0-9A-Fa-f]{2}[:-][0-9A-Fa-f]{2})[:-][0-9A-Fa-f]{2}[:-][0-9A-Fa-f]{2}[:-][0-9A-Fa-f]{2}\b")]
    private static partial Regex Mac();
}
