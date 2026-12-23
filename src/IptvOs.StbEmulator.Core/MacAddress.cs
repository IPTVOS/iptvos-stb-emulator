using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace IptvOs.StbEmulator.Core;

/// <summary>
/// A 48-bit MAC address as a portal sees it: six bytes, written as upper-case
/// hex pairs separated by colons (<c>00:1A:2B:3C:4D:5E</c>).
/// </summary>
public readonly record struct MacAddress
{
    private readonly ulong _value;

    private MacAddress(ulong value) => _value = value;

    public static MacAddress FromBytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != 6)
        {
            throw new ArgumentException("A MAC address has exactly 6 bytes.", nameof(bytes));
        }

        ulong value = 0;
        foreach (var b in bytes)
        {
            value = (value << 8) | b;
        }

        return new MacAddress(value);
    }

    /// <summary>
    /// Accepts six hex pairs separated by <c>:</c> or <c>-</c>, or twelve hex
    /// digits without separators. Case does not matter.
    /// </summary>
    public static bool TryParse([NotNullWhen(true)] string? text, out MacAddress mac)
    {
        mac = default;
        if (text is null)
        {
            return false;
        }

        var s = text.Trim();
        string digits;
        if (s.Length == 17)
        {
            var sep = s[2];
            if (sep != ':' && sep != '-')
            {
                return false;
            }

            for (var i = 2; i < 17; i += 3)
            {
                if (s[i] != sep)
                {
                    return false;
                }
            }

            digits = s.Replace(sep.ToString(), string.Empty, StringComparison.Ordinal);
        }
        else if (s.Length == 12)
        {
            digits = s;
        }
        else
        {
            return false;
        }

        foreach (var c in digits)
        {
            if (!char.IsAsciiHexDigit(c))
            {
                return false;
            }
        }

        mac = new MacAddress(ulong.Parse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture));
        return true;
    }

    public static MacAddress Parse(string text) =>
        TryParse(text, out var mac) ? mac : throw new FormatException($"'{text}' is not a MAC address.");

    public byte[] ToBytes()
    {
        var bytes = new byte[6];
        for (var i = 0; i < 6; i++)
        {
            bytes[i] = (byte)(_value >> (8 * (5 - i)));
        }

        return bytes;
    }

    public override string ToString() => string.Join(':', ToBytes().Select(b => b.ToString("X2", CultureInfo.InvariantCulture)));
}
