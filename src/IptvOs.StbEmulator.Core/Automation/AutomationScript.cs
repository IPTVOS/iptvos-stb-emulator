using System.Text.Json;
using IptvOs.StbEmulator.Core.Input;

namespace IptvOs.StbEmulator.Core.Automation;

public enum StepKind
{
    /// <summary>Wait until a JavaScript expression in the portal page is truthy.</summary>
    WaitFor,

    /// <summary>Press a remote button.</summary>
    Key,

    /// <summary>Wait until the player has played at least N seconds of the current stream.</summary>
    WaitPlayback,

    /// <summary>Fail unless a JavaScript expression is truthy now.</summary>
    Assert,

    /// <summary>Run a JavaScript statement in the page (e.g. call gSTB directly).</summary>
    Run,

    /// <summary>Save a picture of the window.</summary>
    Screenshot,

    Sleep,

    /// <summary>
    /// Check that nothing in the page covers the playing video (or, with
    /// <c>false</c>, that something does). Reads styles, keeps no picture.
    /// </summary>
    VideoVisible,
}

public sealed record AutomationStep(StepKind Kind, string Label)
{
    public string Expression { get; init; } = string.Empty;

    public RemoteButton Button { get; init; }

    public double Seconds { get; init; }

    public double TimeoutSeconds { get; init; } = 30;

    public string Name { get; init; } = string.Empty;

    /// <summary>For <see cref="StepKind.VideoVisible"/>: true = the video must show.</summary>
    public bool Expected { get; init; }

    /// <summary>A failure is reported as a warning and the script goes on.</summary>
    public bool WarnOnly { get; init; }
}

/// <summary>
/// A scripted run of the app, used by the end-to-end tests on CI:
/// <c>IptvOsStbEmulator --automation script.json --output dir</c>.
/// </summary>
public sealed record AutomationScript(string Name, double TimeoutSeconds, IReadOnlyList<AutomationStep> Steps)
{
    public static AutomationScript Parse(string json)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var root = doc.RootElement;
        var name = root.TryGetProperty("name", out var n) ? n.GetString() ?? "automation" : "automation";
        var timeout = root.TryGetProperty("timeoutSeconds", out var t) ? t.GetDouble() : 300;
        if (!root.TryGetProperty("steps", out var stepsEl) || stepsEl.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException("An automation script needs a \"steps\" array.");
        }

        var steps = new List<AutomationStep>();
        var index = 0;
        foreach (var s in stepsEl.EnumerateArray())
        {
            index++;
            steps.Add(ParseStep(s, index));
        }

        return new AutomationScript(name, timeout, steps);
    }

    private static AutomationStep ParseStep(JsonElement s, int index)
    {
        var label = s.TryGetProperty("label", out var l) ? l.GetString() ?? string.Empty : string.Empty;
        var timeout = s.TryGetProperty("timeoutSeconds", out var to) ? to.GetDouble() : 30;
        AutomationStep step;
        if (s.TryGetProperty("waitFor", out var w))
        {
            step = new AutomationStep(StepKind.WaitFor, label) { Expression = w.GetString() ?? string.Empty };
        }
        else if (s.TryGetProperty("key", out var k))
        {
            if (!Enum.TryParse<RemoteButton>(k.GetString(), ignoreCase: true, out var button))
            {
                throw new FormatException($"Step {index}: unknown remote button '{k.GetString()}'.");
            }

            step = new AutomationStep(StepKind.Key, label) { Button = button };
        }
        else if (s.TryGetProperty("waitPlayback", out var p))
        {
            step = new AutomationStep(StepKind.WaitPlayback, label) { Seconds = p.GetDouble() };
        }
        else if (s.TryGetProperty("assert", out var a))
        {
            step = new AutomationStep(StepKind.Assert, label) { Expression = a.GetString() ?? string.Empty };
        }
        else if (s.TryGetProperty("run", out var r))
        {
            step = new AutomationStep(StepKind.Run, label) { Expression = r.GetString() ?? string.Empty };
        }
        else if (s.TryGetProperty("screenshot", out var sc))
        {
            var name = sc.GetString() ?? string.Empty;
            if (name.Length == 0 || name.Any(c => !(char.IsAsciiLetterOrDigit(c) || c == '-' || c == '_')))
            {
                throw new FormatException($"Step {index}: screenshot names use letters, digits, '-' and '_'.");
            }

            step = new AutomationStep(StepKind.Screenshot, label) { Name = name };
        }
        else if (s.TryGetProperty("sleep", out var sl))
        {
            step = new AutomationStep(StepKind.Sleep, label) { Seconds = sl.GetDouble() };
        }
        else if (s.TryGetProperty("videoVisible", out var vv))
        {
            if (vv.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                throw new FormatException($"Step {index}: videoVisible is true or false.");
            }

            step = new AutomationStep(StepKind.VideoVisible, label) { Expected = vv.GetBoolean() };
        }
        else
        {
            throw new FormatException($"Step {index}: no known action (waitFor, key, waitPlayback, assert, run, screenshot, sleep, videoVisible).");
        }

        if (step.Kind is StepKind.WaitFor or StepKind.Assert or StepKind.Run && step.Expression.Length == 0)
        {
            throw new FormatException($"Step {index}: empty expression.");
        }

        return step with
        {
            Label = step.Label.Length > 0 ? step.Label : $"step {index}: {step.Kind}",
            TimeoutSeconds = timeout,
            WarnOnly = s.TryGetProperty("warnOnly", out var wo) && wo.ValueKind == JsonValueKind.True,
        };
    }
}

/// <summary>Outcome of one step, written to <c>result.json</c>.</summary>
public sealed record StepResult(int Index, string Label, bool Passed, double Seconds, string Detail)
{
    /// <summary>The step failed but is marked warnOnly; the script went on.</summary>
    public bool Warned { get; init; }
}

public sealed record AutomationResult(string Name, bool Passed, IReadOnlyList<StepResult> Steps, string Failure)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public string ToJson() => JsonSerializer.Serialize(this, Options);
}
