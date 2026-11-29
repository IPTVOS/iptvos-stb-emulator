using System.Diagnostics;
using System.Globalization;
using IptvOs.StbEmulator.Core.Automation;
using IptvOs.StbEmulator.Core.Player;

namespace IptvOs.StbEmulator.Core.Tests;

public class VideoCoverCheckTests
{
    private static readonly VideoRect Hole = new(0, 120 / 720.0, 1, 480 / 720.0);

    [Fact]
    public void Samples_inside_the_video_rectangle_with_invariant_numbers()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE"); // decimal comma
            var script = VideoCoverCheck.Script(new VideoRect(0.5, 0.25, 0.5, 0.5));

            Assert.Contains("[0.75,0.5]", script, StringComparison.Ordinal); // centre
            Assert.Contains("[0.625,0.375]", script, StringComparison.Ordinal); // top-left quarter
            Assert.Contains("[0.875,0.625]", script, StringComparison.Ordinal); // bottom-right quarter
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void A_transparent_page_leaves_the_video_clear()
    {
        var result = RunInNode("""
            var html = el('HTML', '', '', 'rgba(0, 0, 0, 0)'), body = el('BODY', '', 'playing', 'transparent');
            var stage = el('DIV', 'stage', '', 'rgba(0, 0, 0, 0)'), modern = el('DIV', '', 'preview', 'rgb(0 0 0 / 0)');
            stack = [modern, stage, body, html]; root = html;
            """);

        if (result is not null)
        {
            Assert.Equal(string.Empty, result);
        }
    }

    [Fact]
    public void An_opaque_root_background_covers_the_video()
    {
        // The IPT-517 case: body is transparent while playing, html is not.
        var result = RunInNode("""
            var html = el('HTML', '', '', 'rgb(11, 15, 23)'), body = el('BODY', '', 'playing', 'rgba(0, 0, 0, 0)');
            stack = [body]; root = html; // elementsFromPoint may leave html out; the check adds it
            """);

        if (result is not null)
        {
            Assert.StartsWith("html at ", result, StringComparison.Ordinal);
            Assert.Contains("background rgb(11, 15, 23)", result, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Images_and_half_transparent_panels_cover_the_video()
    {
        var image = RunInNode("""
            var html = el('HTML', '', '', 'transparent'), img = el('IMG', 'poster', 'big wide', 'transparent');
            stack = [img, html]; root = html;
            """);
        var panel = RunInNode("""
            var html = el('HTML', '', '', 'transparent'), osd = el('DIV', '', 'osd', 'rgba(20, 26, 38, 0.92)');
            stack = [osd, html]; root = html;
            """);
        var hidden = RunInNode("""
            var html = el('HTML', '', '', 'transparent'), gone = el('DIV', '', 'osd', 'rgb(1, 2, 3)');
            gone.style.display = 'none';
            stack = [gone, html]; root = html;
            """);

        if (image is not null)
        {
            Assert.StartsWith("img#poster.big.wide at ", image, StringComparison.Ordinal);
            Assert.EndsWith("img element", image, StringComparison.Ordinal);
            Assert.StartsWith("div.osd at ", panel, StringComparison.Ordinal);
            Assert.Equal(string.Empty, hidden);
        }
    }

    /// <summary>
    /// Runs the check in Node against a fake DOM; null when Node is not
    /// installed (CI has it on both runners).
    /// </summary>
    private static string? RunInNode(string setup)
    {
        var prelude = """
            var stack = [], root = null;
            function el(tag, id, cls, bg) {
              return { tagName: tag, id: id, className: cls,
                style: { display: 'block', visibility: 'visible', opacity: '1', backgroundColor: bg, backgroundImage: 'none' } };
            }
            """;
        var harness = """
            globalThis.window = { innerWidth: 1280, innerHeight: 720 };
            globalThis.document = { documentElement: root, elementsFromPoint: function () { return stack.slice(); } };
            globalThis.getComputedStyle = function (e) { return e.style; };
            process.stdout.write(JSON.stringify(
            """ + VideoCoverCheck.Script(Hole) + "));";

        var file = Path.Combine(Path.GetTempPath(), "iptvos-cover-" + Guid.NewGuid().ToString("N") + ".js");
        File.WriteAllText(file, prelude + "\n" + setup + "\n" + harness);
        try
        {
            using var p = Process.Start(new ProcessStartInfo("node", [file])
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            });
            if (p is null)
            {
                return null;
            }

            var output = p.StandardOutput.ReadToEnd();
            var error = p.StandardError.ReadToEnd();
            p.WaitForExit();
            Assert.True(p.ExitCode == 0, error);
            return System.Text.Json.JsonSerializer.Deserialize<string>(output);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null; // no node on this machine
        }
        finally
        {
            File.Delete(file);
        }
    }
}
