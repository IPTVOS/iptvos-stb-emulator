using IptvOs.StbEmulator.Core.Automation;
using IptvOs.StbEmulator.Core.Input;

namespace IptvOs.StbEmulator.Core.Tests;

public class AutomationScriptTests
{
    [Fact]
    public void Parses_all_step_kinds()
    {
        var s = AutomationScript.Parse("""
            {
              "name": "portal",
              "timeoutSeconds": 200,
              "steps": [
                { "waitFor": "document.querySelector('.tiles')", "label": "home", "timeoutSeconds": 90 },
                { "key": "ok" },
                { "waitPlayback": 5 },
                { "assert": "true" },
                { "run": "gSTB.Stop()" },
                { "screenshot": "channel-list" },
                { "sleep": 1.5 }, // trailing comma and comment allowed
              ]
            }
            """);

        Assert.Equal("portal", s.Name);
        Assert.Equal(200, s.TimeoutSeconds);
        Assert.Equal([StepKind.WaitFor, StepKind.Key, StepKind.WaitPlayback, StepKind.Assert, StepKind.Run, StepKind.Screenshot, StepKind.Sleep], s.Steps.Select(x => x.Kind));
        Assert.Equal("home", s.Steps[0].Label);
        Assert.Equal(90, s.Steps[0].TimeoutSeconds);
        Assert.Equal(RemoteButton.Ok, s.Steps[1].Button);
        Assert.Equal("step 2: Key", s.Steps[1].Label);
        Assert.Equal(5, s.Steps[2].Seconds);
        Assert.Equal("gSTB.Stop()", s.Steps[4].Expression);
        Assert.Equal("channel-list", s.Steps[5].Name);
    }

    [Theory]
    [InlineData("""{"steps":[{"key":"Teleport"}]}""")]
    [InlineData("""{"steps":[{"waitFor":""}]}""")]
    [InlineData("""{"steps":[{"run":""}]}""")]
    [InlineData("""{"steps":[{"screenshot":"../x"}]}""")]
    [InlineData("""{"steps":[{"dance":1}]}""")]
    [InlineData("""{"name":"x"}""")]
    public void Rejects_bad_scripts(string json)
    {
        Assert.Throws<FormatException>(() => AutomationScript.Parse(json));
    }

    [Fact]
    public void Result_serialises_to_camel_case_json()
    {
        var json = new AutomationResult("x", false, [new StepResult(1, "home", true, 1.5, "")], "boom").ToJson();

        Assert.Contains("\"passed\": false", json, StringComparison.Ordinal);
        Assert.Contains("\"failure\": \"boom\"", json, StringComparison.Ordinal);
    }
}
