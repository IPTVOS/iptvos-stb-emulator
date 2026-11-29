using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace IptvOs.StbEmulator.Core.Updates;

/// <summary>
/// A release version as used by the installer and the update feed: SemVer 2
/// <c>MAJOR.MINOR.PATCH[-PRERELEASE]</c>, without build metadata. Release tags
/// are the same with a leading <c>v</c> (<c>v0.2.0</c>, <c>v0.2.0-beta.1</c>).
/// </summary>
public sealed partial record ReleaseVersion(int Major, int Minor, int Patch, string PreRelease)
{
    /// <summary>True for <c>0.2.0-beta.1</c>, <c>0.1.0-ci.42</c>, <c>0.1.0-dev</c>.</summary>
    public bool IsPreRelease => PreRelease.Length > 0;

    /// <summary>Builds made outside CI (<c>-dev</c>); they never update themselves.</summary>
    public bool IsDevBuild => PreRelease == "dev" || PreRelease.StartsWith("dev.", StringComparison.Ordinal);

    public static ReleaseVersion Parse(string text) =>
        TryParse(text, out var v) ? v : throw new FormatException($"'{text}' is not a release version (MAJOR.MINOR.PATCH[-PRERELEASE]).");

    /// <summary>
    /// Parses a version. Build metadata after <c>+</c> (the commit hash in the
    /// informational version) is ignored.
    /// </summary>
    public static bool TryParse(string? text, [NotNullWhen(true)] out ReleaseVersion? version)
    {
        version = null;
        if (text is null)
        {
            return false;
        }

        var plus = text.IndexOf('+', StringComparison.Ordinal);
        if (plus >= 0)
        {
            text = text[..plus];
        }

        var m = VersionPattern().Match(text);
        if (!m.Success
            || !int.TryParse(m.Groups[1].ValueSpan, out var major)
            || !int.TryParse(m.Groups[2].ValueSpan, out var minor)
            || !int.TryParse(m.Groups[3].ValueSpan, out var patch))
        {
            return false;
        }

        var pre = m.Groups[4].Success ? m.Groups[4].Value : string.Empty;
        if (pre.Split('.').Any(id => id.Length > 1 && id[0] == '0' && id.All(char.IsAsciiDigit)))
        {
            return false; // SemVer: numeric identifiers have no leading zeros
        }

        version = new ReleaseVersion(major, minor, patch, pre);
        return true;
    }

    /// <summary>Parses a release tag (<c>v0.2.0</c>, <c>v0.2.0-rc.1</c>).</summary>
    public static bool TryParseTag(string? tag, [NotNullWhen(true)] out ReleaseVersion? version)
    {
        version = null;
        return tag is { Length: > 1 } && tag[0] == 'v' && !tag.Contains('+', StringComparison.Ordinal)
            && TryParse(tag[1..], out version);
    }

    public string Tag => "v" + this;

    /// <summary><c>0.2.0</c> for <c>0.2.0-beta.1</c>.</summary>
    public string Base => $"{Major}.{Minor}.{Patch}";

    public override string ToString() => IsPreRelease ? Base + "-" + PreRelease : Base;

    [GeneratedRegex(@"^(0|[1-9][0-9]{0,8})\.(0|[1-9][0-9]{0,8})\.(0|[1-9][0-9]{0,8})(?:-([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?$", RegexOptions.CultureInvariant)]
    private static partial Regex VersionPattern();
}
