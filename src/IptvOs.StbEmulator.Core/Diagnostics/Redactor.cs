using System.Text.RegularExpressions;

namespace IptvOs.StbEmulator.Core.Diagnostics;

/// <summary>
/// Removes portal keys, line credentials and MAC addresses from text before it
/// goes into a log, a test result or an issue report. Thread-safe.
/// </summary>
public sealed partial class Redactor
{
    public const string Mask = "<redacted>";

    private readonly object _gate = new();
    private string[] _secrets = [];

    /// <param name="secrets">Exact values to hide as well (e.g. the test line's portal URL).</param>
    public Redactor(IEnumerable<string?>? secrets = null) => AddSecrets(secrets ?? []);

    /// <summary>Hides these exact values from now on (e.g. the active profile's portal URL, MAC and serial).</summary>
    public void AddSecrets(IEnumerable<string?> secrets)
    {
        lock (_gate)
        {
            _secrets = _secrets
                .Concat(secrets.Where(s => !string.IsNullOrWhiteSpace(s) && s!.Trim().Length >= 4).Select(s => s!.Trim()))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(s => s.Length)
                .ToArray();
        }
    }

    public string Redact(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        foreach (var s in Volatile.Read(ref _secrets))
        {
            text = text.Replace(s, Mask, StringComparison.OrdinalIgnoreCase);
        }

        text = UserInfo().Replace(text, m => m.Groups[1].Value + Mask + "@");
        text = PortalKey().Replace(text, "/s/" + Mask);
        text = StreamPath().Replace(text, m => "/" + m.Groups[1].Value + "/" + Mask + "/" + Mask + "/");
        text = XtreamPath().Replace(text, m => m.Groups[1].Value + "/" + Mask + "/" + Mask + "/" + m.Groups[2].Value);
        text = SecretQuery().Replace(text, m => m.Groups[1].Value + "=" + Mask);
        text = Mac().Replace(text, m => m.Groups[1].Value + ":XX:XX:XX");
        return text;
    }

    // scheme://user:password@host
    [GeneratedRegex(@"([a-z][a-z0-9+.\-]*://)[^/\s""'@]+@", RegexOptions.IgnoreCase)]
    private static partial Regex UserInfo();

    // /s/<token> – the line's own portal URL, followed by anything that is not part of the token.
    [GeneratedRegex(@"/s/[0-9A-Za-z_\-]{4,}(?![0-9A-Za-z_\-])")]
    private static partial Regex PortalKey();

    // /live/<user>/<password-or-session>/<id>.ts and friends.
    [GeneratedRegex(@"/(live|movie|series|timeshift|hls)/[^/\s?#""']+/[^/\s?#""']+/", RegexOptions.IgnoreCase)]
    private static partial Regex StreamPath();

    // The short Xtream form http://host[:port]/<user>/<password>/<id>[.ext].
    [GeneratedRegex(@"(https?://[^/\s""']+)/[^/\s?#""']+/[^/\s?#""']+/(\d+(?:\.[A-Za-z0-9]+)?)(?![^\s?#""'])", RegexOptions.IgnoreCase)]
    private static partial Regex XtreamPath();

    // username=, password=, token=, play_token=, stb_mac=, signature= …
    [GeneratedRegex(@"(?<![0-9A-Za-z])((?:[0-9A-Za-z]+_)?(?:username|user|password|passwd|pass|token|mac|sn|serial|device_id|key|auth|signature|sig))=[^&\s""'#]*", RegexOptions.IgnoreCase)]
    private static partial Regex SecretQuery();

    [GeneratedRegex(@"\b([0-9A-Fa-f]{2}[:-][0-9A-Fa-f]{2}[:-][0-9A-Fa-f]{2})[:-][0-9A-Fa-f]{2}[:-][0-9A-Fa-f]{2}[:-][0-9A-Fa-f]{2}\b")]
    private static partial Regex Mac();
}
