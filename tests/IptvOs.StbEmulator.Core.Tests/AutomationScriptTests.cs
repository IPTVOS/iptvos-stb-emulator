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

    [Fact]
    public void Parses_a_retry_on_a_wait()
    {
        var s = AutomationScript.Parse("""
            {
              "steps": [
                { "waitFor": "home()", "retry": { "when": "dialog()", "key": "ok", "everySeconds": 15 } },
                { "waitFor": "home()", "retry": { "when": "dialog()", "key": "Ok" } },
                { "waitFor": "home()" }
              ]
            }
            """);

        Assert.Equal(new StepRetry("dialog()", RemoteButton.Ok, 15), s.Steps[0].Retry);
        Assert.Equal(20, s.Steps[1].Retry!.EverySeconds);
        Assert.Null(s.Steps[2].Retry);
    }

    [Theory]
    [InlineData("""{"steps":[{"key":"Teleport"}]}""")]
    [InlineData("""{"steps":[{"waitFor":""}]}""")]
    [InlineData("""{"steps":[{"run":""}]}""")]
    [InlineData("""{"steps":[{"screenshot":"../x"}]}""")]
    [InlineData("""{"steps":[{"dance":1}]}""")]
    [InlineData("""{"name":"x"}""")]
    [InlineData("""{"steps":[{"key":"Ok","retry":{"when":"true","key":"Ok"}}]}""")]
    [InlineData("""{"steps":[{"waitFor":"x","retry":{"key":"Ok"}}]}""")]
    [InlineData("""{"steps":[{"waitFor":"x","retry":{"when":"true","key":"Teleport"}}]}""")]
    [InlineData("""{"steps":[{"waitFor":"x","retry":{"when":"true","key":"Ok","everySeconds":0}}]}""")]
    [InlineData("""{"steps":[{"waitFor":"x","retry":"Ok"}]}""")]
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

    [Fact]
    public void Parses_video_visible_and_warn_only()
    {
        var s = AutomationScript.Parse("""
            { "steps": [
              { "videoVisible": true, "warnOnly": true },
              { "videoVisible": false },
              { "assert": "true", "warnOnly": false }
            ] }
            """);

        Assert.Equal(StepKind.VideoVisible, s.Steps[0].Kind);
        Assert.True(s.Steps[0].Expected);
        Assert.True(s.Steps[0].WarnOnly);
        Assert.False(s.Steps[1].Expected);
        Assert.False(s.Steps[1].WarnOnly);
        Assert.False(s.Steps[2].WarnOnly);
    }

    [Fact]
    public void Video_visible_needs_a_boolean()
    {
        Assert.Throws<FormatException>(() => AutomationScript.Parse("""{"steps":[{"videoVisible":"yes"}]}"""));
    }

    [Fact]
    public void A_warning_is_in_the_result_and_does_not_fail_it()
    {
        var json = new AutomationResult("x", true, [new StepResult(1, "video", false, 0.1, "covered") { Warned = true }], "").ToJson();

        Assert.Contains("\"warned\": true", json, StringComparison.Ordinal);
        Assert.Contains("\"passed\": true", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Settings_window_step_takes_a_picture_name()
    {
        var s = AutomationScript.Parse("""{"steps":[{"label":"settings","settingsWindow":"settings"}]}""");

        Assert.Equal(StepKind.SettingsWindow, s.Steps[0].Kind);
        Assert.Equal("settings", s.Steps[0].Name);
    }

    [Theory]
    [InlineData("""{"steps":[{"settingsWindow":"../x"}]}""")]
    [InlineData("""{"steps":[{"settingsWindow":true}]}""")]
    [InlineData("""{"steps":[{"settingsWindow":""}]}""")]
    public void Settings_window_step_rejects_bad_names(string json)
    {
        Assert.Throws<FormatException>(() => AutomationScript.Parse(json));
    }
}
