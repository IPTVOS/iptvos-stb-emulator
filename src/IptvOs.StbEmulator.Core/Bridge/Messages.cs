using System.Globalization;
using System.Text.Json;
using IptvOs.StbEmulator.Core.Input;

namespace IptvOs.StbEmulator.Core.Bridge;

public enum PageMessageKind
{
    /// <summary>A box API command (<c>Play</c>, <c>SetViewport</c>, …).</summary>
    Call,

    /// <summary>The page called a documented method that is only a stub.</summary>
    Stub,

    /// <summary>The document finished parsing (DOMContentLoaded).</summary>
    Ready,

    /// <summary><c>gSTB.Debug</c> text.</summary>
    Log,

    /// <summary>A portal handler threw while the shim called it.</summary>
    Error,
}

/// <summary>A message from <c>stb-shim.js</c> (<c>chrome.webview.postMessage</c>).</summary>
public sealed record PageMessage(PageMessageKind Kind, string Name, IReadOnlyList<JsonElement> Args, string Text)
{
    public static bool TryParse(string json, out PageMessage message)
    {
        message = new PageMessage(PageMessageKind.Log, string.Empty, [], string.Empty);
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("t", out var t) || t.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            switch (t.GetString())
            {
                case "call":
                    var name = Str(root, "m");
                    if (name.Length == 0)
                    {
                        return false;
                    }

                    var args = root.TryGetProperty("a", out var a) && a.ValueKind == JsonValueKind.Array
                        ? a.EnumerateArray().Select(e => e.Clone()).ToArray()
                        : [];
                    message = new PageMessage(PageMessageKind.Call, name, args, string.Empty);
                    return true;
                case "stub":
                    message = new PageMessage(PageMessageKind.Stub, Str(root, "ns") + "." + Str(root, "m"), [], string.Empty);
                    return true;
                case "ready":
                    message = new PageMessage(PageMessageKind.Ready, Str(root, "title"), [], Str(root, "url"));
                    return true;
                case "log":
                    message = new PageMessage(PageMessageKind.Log, string.Empty, [], Str(root, "text"));
                    return true;
                case "error":
                    message = new PageMessage(PageMessageKind.Error, Str(root, "where"), [], Str(root, "message"));
                    return true;
                default:
                    return false;
            }
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public string StringArg(int index, string fallback = "")
    {
        if (index >= Args.Count)
        {
            return fallback;
        }

        var e = Args[index];
        return e.ValueKind switch
        {
            JsonValueKind.String => e.GetString() ?? fallback,
            JsonValueKind.Number => e.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => fallback,
        };
    }

    public double NumberArg(int index, double fallback = 0)
    {
        if (index >= Args.Count)
        {
            return fallback;
        }

        var e = Args[index];
        if (e.ValueKind == JsonValueKind.Number && e.TryGetDouble(out var d))
        {
            return d;
        }

        if (e.ValueKind == JsonValueKind.String && double.TryParse(e.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out d))
        {
            return d;
        }

        return e.ValueKind == JsonValueKind.True ? 1 : fallback;
    }

    public int IntArg(int index, int fallback = 0)
    {
        var d = NumberArg(index, double.NaN);
        return double.IsNaN(d) || double.IsInfinity(d) ? fallback : (int)Math.Clamp(Math.Truncate(d), int.MinValue, int.MaxValue);
    }

    private static string Str(JsonElement root, string name) =>
        root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? string.Empty : string.Empty;
}

/// <summary>Messages to the shim (<c>PostWebMessageAsJson</c>).</summary>
public static class HostMessage
{
    public static string Event(int code, string info = "{}") => Write(w =>
    {
        w.WriteString("t", "event");
        w.WriteNumber("code", code);
        w.WriteString("info", info);
    });

    public static string Key(KeyStroke k) => Write(w =>
    {
        w.WriteString("t", "key");
        w.WriteNumber("keyCode", k.KeyCode);
        w.WriteString("key", k.Key);
        w.WriteString("code", k.Code);
        w.WriteBoolean("ctrl", k.Ctrl);
        w.WriteBoolean("alt", k.Alt);
        w.WriteBoolean("shift", k.Shift);
    });

    public static string State(PlayerState s) => Write(w =>
    {
        w.WriteString("t", "state");
        w.WriteBoolean("playing", s.Playing);
        w.WriteBoolean("paused", s.Paused);
        w.WriteNumber("position", Math.Round(s.Position, 3));
        w.WriteNumber("duration", Math.Round(s.Duration, 3));
        w.WriteNumber("volume", s.Volume);
        w.WriteNumber("mute", s.Mute ? 1 : 0);
        w.WriteString("videoInfo", s.VideoInfo);
    });

    private static string Write(Action<Utf8JsonWriter> body)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            body(w);
            w.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(ms.ToArray());
    }
}

/// <summary>What the page sees about the player.</summary>
public sealed record PlayerState
{
    public bool Playing { get; init; }
    public bool Paused { get; init; }
    public double Position { get; init; }
    public double Duration { get; init; }
    public int Volume { get; init; } = 100;
    public bool Mute { get; init; }
    public string VideoInfo { get; init; } = string.Empty;
}
