using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace IptvOs.StbEmulator.Core;

/// <summary>
/// The screen size the box reports to the portal. Portal coordinates
/// (<c>SetViewport</c>, <c>SetPIG</c>) are in this space.
/// </summary>
public readonly record struct Resolution(int Width, int Height)
{
    public static readonly Resolution Sd576 = new(720, 576);
    public static readonly Resolution Hd720 = new(1280, 720);
    public static readonly Resolution Hd1080 = new(1920, 1080);

    public static IReadOnlyList<Resolution> Choices { get; } = [Hd720, Hd1080, Sd576];

    public static bool TryParse([NotNullWhen(true)] string? text, out Resolution resolution)
    {
        resolution = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var parts = text.Trim().Split('x', 'X');
        if (parts.Length != 2
            || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var w)
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var h)
            || w < 320 || h < 240 || w > 7680 || h > 4320)
        {
            return false;
        }

        resolution = new Resolution(w, h);
        return true;
    }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Width}x{Height}");
}
