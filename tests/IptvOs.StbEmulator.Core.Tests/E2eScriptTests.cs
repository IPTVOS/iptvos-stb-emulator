using IptvOs.StbEmulator.Core.Automation;
using IptvOs.StbEmulator.Core.Input;

namespace IptvOs.StbEmulator.Core.Tests;

/// <summary>The scripts the CI end-to-end jobs run must at least parse.</summary>
public class E2eScriptTests
{
    private static string RepoFile(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "IptvOsStbEmulator.sln")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return Path.Combine([dir!.FullName, .. parts]);
    }

    [Theory]
    [InlineData("fixture.json", "fixture")]
    [InlineData("portal.json", "iptvos-portal")]
    public void Script_parses(string file, string name)
    {
        var script = AutomationScript.Parse(File.ReadAllText(RepoFile("tests", "e2e", file)));

        Assert.Equal(name, script.Name);
        Assert.Contains(script.Steps, s => s.Kind == StepKind.WaitPlayback);
    }

    [Fact]
    public void Portal_script_keeps_no_screenshots()
    {
        var script = AutomationScript.Parse(File.ReadAllText(RepoFile("tests", "e2e", "portal.json")));

        Assert.DoesNotContain(script.Steps, s => s.Kind == StepKind.Screenshot);
    }

    [Fact]
    public void Fixture_portal_exists()
    {
        Assert.True(File.Exists(RepoFile("tests", "fixtures", "portal", "index.html")));
        Assert.True(File.Exists(RepoFile("tests", "fixtures", "portal", "frame.html")));
    }

    [Fact]
    public void Fixture_checks_the_cover_check_both_ways()
    {
        var script = AutomationScript.Parse(File.ReadAllText(RepoFile("tests", "e2e", "fixture.json")));

        Assert.Contains(script.Steps, s => s.Kind == StepKind.VideoVisible && s.Expected && !s.WarnOnly);
        Assert.Contains(script.Steps, s => s.Kind == StepKind.VideoVisible && !s.Expected && !s.WarnOnly);
    }

    [Fact]
    public void Portal_script_checks_that_the_video_shows()
    {
        var script = AutomationScript.Parse(File.ReadAllText(RepoFile("tests", "e2e", "portal.json")));

        Assert.Contains(script.Steps, s => s.Kind == StepKind.VideoVisible && s.Expected);
    }

    [Fact]
    public void Portal_script_waits_out_the_previous_runs_session()
    {
        var script = AutomationScript.Parse(File.ReadAllText(RepoFile("tests", "e2e", "portal.json")));

        var signIn = script.Steps.Single(s => s.Retry is not null);
        Assert.Equal(StepKind.WaitFor, signIn.Kind);
        Assert.Equal(RemoteButton.Ok, signIn.Retry!.Button);
        Assert.Contains("in use", signIn.Retry.When, StringComparison.Ordinal);

        // The panel ends a box session 3 minutes after its last ping.
        Assert.True(signIn.TimeoutSeconds >= 210);
        var waits = script.Steps.Where(s => s.Kind is StepKind.WaitFor or StepKind.WaitPlayback or StepKind.VideoVisible).Sum(s => s.TimeoutSeconds);
        Assert.True(script.TimeoutSeconds >= waits, $"script timeout {script.TimeoutSeconds}s < {waits}s of step timeouts");
    }
}
