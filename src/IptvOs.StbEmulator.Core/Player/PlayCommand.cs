using System.Globalization;

namespace IptvOs.StbEmulator.Core.Player;

/// <summary>
/// The argument of <c>gSTB.Play</c>: <c>"[solution] url [atrack:n] [vtrack:n]
/// [strack:n] [position:seconds]"</c>, as described in Infomir's "Media
/// content formats" tutorial. Portals usually send <c>"ffmpeg http://…"</c>
/// or <c>"auto http://…"</c>.
/// </summary>
public sealed record PlayCommand(string Solution, string Url, double StartPosition, int? AudioTrack, int? VideoTrack, int? SubtitleTrack)
{
    private static readonly HashSet<string> Solutions = new(StringComparer.OrdinalIgnoreCase)
    {
        "auto", "rtp", "rtsp", "rtpac3", "rtsp_ac3", "mpegts", "mpegps", "file", "fm",
        "ffmpeg", "ffrt", "ffrt2", "ffrt3", "mp4", "rtpmpeg4", "rtpmpeg4_aac", "mp4_mpa", "rtpmpeg4_ac3",
    };

    public static bool TryParse(string? playString, out PlayCommand command)
    {
        command = new PlayCommand("auto", string.Empty, 0, null, null, null);
        if (string.IsNullOrWhiteSpace(playString))
        {
            return false;
        }

        var tokens = playString.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 1 && Solutions.Contains(tokens[0]))
        {
            return false;
        }

        var i = 0;
        var solution = "auto";
        if (tokens.Length > 1 && Solutions.Contains(tokens[0]))
        {
            solution = tokens[0].ToLowerInvariant();
            i = 1;
        }
        else if (tokens.Length > 1 && !LooksLikeUrl(tokens[0]) && LooksLikeUrl(tokens[1]))
        {
            // An unknown solution name: keep it, play the URL anyway.
            solution = tokens[0].ToLowerInvariant();
            i = 1;
        }

        // The URL is everything up to the first known option (URLs may in
        // theory contain spaces, so join the rest back).
        var urlParts = new List<string>();
        double position = 0;
        int? atrack = null, vtrack = null, strack = null;
        for (; i < tokens.Length; i++)
        {
            var t = tokens[i];
            if (urlParts.Count > 0 && TryOption(t, "position:", out var pos) && double.TryParse(pos, NumberStyles.Float, CultureInfo.InvariantCulture, out var p))
            {
                position = Math.Max(0, p);
            }
            else if (urlParts.Count > 0 && TryIntOption(t, "atrack:", out var a))
            {
                atrack = a;
            }
            else if (urlParts.Count > 0 && TryIntOption(t, "vtrack:", out var v))
            {
                vtrack = v;
            }
            else if (urlParts.Count > 0 && TryIntOption(t, "strack:", out var s))
            {
                strack = s;
            }
            else
            {
                urlParts.Add(t);
            }
        }

        if (urlParts.Count == 0)
        {
            return false;
        }

        var url = NormaliseUrl(solution, string.Join(' ', urlParts));
        command = new PlayCommand(solution, url, position, atrack, vtrack, strack);
        return true;
    }

    /// <summary>True for content that does not end by itself (live channels, multicast).</summary>
    public bool IsRealtime =>
        Solution is "ffrt" or "ffrt2" or "rtp" or "rtpac3" or "rtpmpeg4" or "rtpmpeg4_aac" or "rtpmpeg4_ac3" or "fm"
        || Url.StartsWith("udp://", StringComparison.OrdinalIgnoreCase)
        || Url.StartsWith("rtp://", StringComparison.OrdinalIgnoreCase);

    private static string NormaliseUrl(string solution, string url)
    {
        // "rtp 224.10.0.30:5004": multicast address without a scheme.
        if (solution.StartsWith("rtp", StringComparison.Ordinal) && !url.Contains("://", StringComparison.Ordinal) && !url.StartsWith('/'))
        {
            return "udp://" + url;
        }

        return url;
    }

    private static bool LooksLikeUrl(string token) =>
        token.Contains("://", StringComparison.Ordinal) || token.StartsWith('/');

    private static bool TryOption(string token, string name, out string value)
    {
        value = string.Empty;
        if (!token.StartsWith(name, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        value = token[name.Length..];
        return true;
    }

    private static bool TryIntOption(string token, string name, out int value)
    {
        value = 0;
        return TryOption(token, name, out var s) && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }
}
