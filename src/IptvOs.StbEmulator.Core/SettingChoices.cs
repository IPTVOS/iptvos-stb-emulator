using System.Globalization;

namespace IptvOs.StbEmulator.Core;

/// <summary>A value offered in a settings list, shown as <see cref="Label"/>.</summary>
public sealed record Choice(string Value, string Label)
{
    public override string ToString() => Label;
}

/// <summary>
/// Lists for the settings window. The lists are suggestions: the fields stay
/// editable, and <see cref="LanguageValue"/> / <see cref="TimeZoneValue"/> turn
/// either a picked label or typed text back into the stored value.
/// </summary>
public static class SettingChoices
{
    /// <summary>Languages a portal commonly offers, sent as <c>stb_lang</c>.</summary>
    public static IReadOnlyList<Choice> Languages { get; } =
    [
        Lang("en", "English"),
        Lang("de", "Deutsch"),
        Lang("tr", "Türkçe"),
        Lang("fr", "Français"),
        Lang("es", "Español"),
        Lang("it", "Italiano"),
        Lang("pt", "Português"),
        Lang("nl", "Nederlands"),
        Lang("pl", "Polski"),
        Lang("cs", "Čeština"),
        Lang("hu", "Magyar"),
        Lang("ro", "Română"),
        Lang("bg", "Български"),
        Lang("el", "Ελληνικά"),
        Lang("ru", "Русский"),
        Lang("uk", "Українська"),
        Lang("sr", "Srpski"),
        Lang("hr", "Hrvatski"),
        Lang("sq", "Shqip"),
        Lang("sv", "Svenska"),
        Lang("da", "Dansk"),
        Lang("no", "Norsk"),
        Lang("fi", "Suomi"),
        Lang("ar", "العربية"),
        Lang("fa", "فارسی"),
        Lang("he", "עברית"),
        Lang("ku", "Kurdî"),
        Lang("az", "Azərbaycan"),
    ];

    /// <summary>The two-letter code in a language label ("tr – Türkçe") or in typed text.</summary>
    public static string LanguageValue(string? text)
    {
        var t = (text ?? string.Empty).Trim();
        var end = t.IndexOf(' ', StringComparison.Ordinal);
        return (end < 0 ? t : t[..end]).ToLowerInvariant();
    }

    /// <summary>The label for a stored language code, or the code itself when it is not in the list.</summary>
    public static string LanguageLabel(string? code) =>
        Languages.FirstOrDefault(c => c.Value == code)?.Label ?? code ?? string.Empty;

    /// <summary>
    /// IANA time zones of this computer, labelled "(UTC+01:00) Europe/Berlin"
    /// and ordered by offset. On Windows the system zones have Windows IDs;
    /// they are turned into IANA names, the form a portal expects.
    /// </summary>
    public static IReadOnlyList<Choice> TimeZones(IEnumerable<TimeZoneInfo>? zones = null, DateTime? at = null)
    {
        var when = at ?? DateTime.UtcNow;
        var result = new Dictionary<string, (TimeSpan Offset, Choice Choice)>(StringComparer.Ordinal);
        foreach (var zone in zones ?? TimeZoneInfo.GetSystemTimeZones())
        {
            var iana = IanaId(zone);
            if (iana is null || !iana.Contains('/', StringComparison.Ordinal) || iana.StartsWith("Etc/", StringComparison.Ordinal))
            {
                continue;
            }

            var offset = zone.GetUtcOffset(when);
            result.TryAdd(iana, (offset, new Choice(iana, $"({FormatOffset(offset)}) {iana}")));
        }

        return [.. result.Values.OrderBy(v => v.Offset).ThenBy(v => v.Choice.Value, StringComparer.Ordinal).Select(v => v.Choice)];
    }

    /// <summary>The IANA name of this computer's time zone, when it has one.</summary>
    public static string? LocalTimeZone() => IanaId(TimeZoneInfo.Local);

    /// <summary>The IANA name in a time zone label ("(UTC+01:00) Europe/Berlin") or in typed text.</summary>
    public static string TimeZoneValue(string? text)
    {
        var t = (text ?? string.Empty).Trim();
        if (t.StartsWith("(UTC", StringComparison.Ordinal))
        {
            var close = t.IndexOf(')', StringComparison.Ordinal);
            if (close > 0)
            {
                t = t[(close + 1)..].Trim();
            }
        }

        return t;
    }

    private static string? IanaId(TimeZoneInfo zone)
    {
        if (zone.HasIanaId)
        {
            return zone.Id;
        }

        return TimeZoneInfo.TryConvertWindowsIdToIanaId(zone.Id, out var iana) ? iana : null;
    }

    private static string FormatOffset(TimeSpan offset) =>
        "UTC" + (offset < TimeSpan.Zero ? "-" : "+") + offset.Duration().ToString(@"hh\:mm", CultureInfo.InvariantCulture);

    private static Choice Lang(string code, string name) => new(code, code + " – " + name);
}
