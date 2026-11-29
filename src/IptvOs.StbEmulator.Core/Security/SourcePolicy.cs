namespace IptvOs.StbEmulator.Core.Security;

/// <summary>
/// Which pages may talk to the box and what they may make the box open.
/// A portal page can embed third-party frames (ads, widgets); those must not
/// be able to play streams, navigate the box or reach local files.
/// </summary>
public sealed class SourcePolicy
{
    private readonly HashSet<string> _origins = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="portalUrl">The profile's portal URL; its origin is trusted.</param>
    /// <param name="allowLocalSources">Test mode only: lets gSTB.Play open generated (<c>av://lavfi:</c>) and local files.</param>
    public SourcePolicy(string portalUrl, bool allowLocalSources = false)
    {
        AllowLocalSources = allowLocalSources;
        Trust(portalUrl);
    }

    public bool AllowLocalSources { get; }

    /// <summary>Origins whose pages may call the box API.</summary>
    public IReadOnlyCollection<string> TrustedOrigins => _origins;

    /// <summary>Trusts the origin of <paramref name="url"/> (the portal, or a page the box was sent to by <c>LoadURL</c>).</summary>
    /// <returns>True if the origin was not trusted before.</returns>
    public bool Trust(string? url) => OriginOf(url) is { } origin && _origins.Add(origin);

    /// <summary>True if <paramref name="url"/> is a web page on a trusted origin.</summary>
    public bool IsTrusted(string? url) => OriginOf(url) is { } origin && _origins.Contains(origin);

    /// <summary>
    /// A message may drive the box only if the sending document and the top
    /// document both come from a trusted origin, and a frame has the same
    /// origin as the top document.
    /// </summary>
    public bool AcceptsMessage(string? sourceUrl, string? topUrl)
    {
        var source = OriginOf(sourceUrl);
        var top = OriginOf(topUrl);
        return source is not null && top is not null
            && string.Equals(source, top, StringComparison.OrdinalIgnoreCase)
            && _origins.Contains(source);
    }

    /// <summary>Pages the box may navigate to (<c>LoadURL</c>, new windows): http and https only.</summary>
    public static bool IsNavigable(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u)
        && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps)
        && !string.IsNullOrEmpty(u.Host);

    /// <summary>
    /// Streams gSTB.Play may open: network streams only (http, https, udp,
    /// rtp, rtsp, rtmp). No UNC paths, local files or mpv's special protocols,
    /// except generated test streams and files when <see cref="AllowLocalSources"/> is set.
    /// </summary>
    public bool IsPlayable(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || url.StartsWith(@"\\", StringComparison.Ordinal) || url.StartsWith("//", StringComparison.Ordinal))
        {
            return false;
        }

        if (AllowLocalSources && (url.StartsWith("av://lavfi:", StringComparison.OrdinalIgnoreCase) || url.StartsWith("file:///", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || string.IsNullOrEmpty(u.Host) || u.IsUnc)
        {
            return false;
        }

        return u.Scheme.ToLowerInvariant() is "http" or "https" or "udp" or "rtp" or "rtsp" or "rtmp";
    }

    /// <summary>
    /// The origin of an http or https URL in the form a browser gives as
    /// <c>location.origin</c>: lower case, ASCII (punycode) host, port only
    /// when it is not the default.
    /// </summary>
    public static string? OriginOf(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps) || string.IsNullOrEmpty(u.Host))
        {
            return null;
        }

        var host = u.HostNameType == UriHostNameType.IPv6 ? u.Host : u.IdnHost;
        var origin = u.Scheme + "://" + host + (u.IsDefaultPort ? string.Empty : ":" + u.Port.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return origin.ToLowerInvariant();
    }
}
