using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using IptvOs.StbEmulator.App.Native;
using IptvOs.StbEmulator.App.Portal;
using IptvOs.StbEmulator.Core;
using IptvOs.StbEmulator.Core.Automation;
using IptvOs.StbEmulator.Core.Bridge;
using Microsoft.Web.WebView2.Core;

namespace IptvOs.StbEmulator.App.Automation;

/// <summary>
/// Runs an <see cref="AutomationScript"/> against the live app and exits
/// with 0 (all steps passed) or 1. Writes result.json, app.log and
/// screenshots to the output folder. Used by the end-to-end jobs on CI.
/// </summary>
internal sealed class AutomationRunner
{
    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(250);

    private readonly Window _window;
    private readonly PortalSession _session;
    private readonly PortalSurface _surface;
    private readonly AutomationScript _script;
    private readonly CommandLineOptions _options;
    private readonly AppLog _log;

    public AutomationRunner(Window window, PortalSession session, PortalSurface surface, AutomationScript script, CommandLineOptions options, AppLog log)
    {
        _window = window;
        _session = session;
        _surface = surface;
        _script = script;
        _options = options;
        _log = log;
    }

    private string Output => _options.OutputFolder ?? Path.Combine(Path.GetTempPath(), "iptvos-stb-automation");

    public async Task RunAsync()
    {
        Directory.CreateDirectory(Output);
        _window.Topmost = true; // screenshots of the screen need the window in front
        await ForwardConsoleAsync();

        var results = new List<StepResult>();
        var failure = string.Empty;
        var deadline = Stopwatch.StartNew();
        for (var i = 0; i < _script.Steps.Count; i++)
        {
            var step = _script.Steps[i];
            var sw = Stopwatch.StartNew();
            _log.Write("automation", $"step {i + 1}: {step.Label}");
            string detail;
            bool passed;
            try
            {
                var remaining = TimeSpan.FromSeconds(_script.TimeoutSeconds) - deadline.Elapsed;
                if (remaining <= TimeSpan.Zero)
                {
                    throw new TimeoutException("the whole script ran out of time");
                }

                (passed, detail) = await RunStepAsync(step, remaining);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                passed = false;
                detail = ex.GetType().Name + ": " + ex.Message;
            }

            detail = _log.Redactor.Redact(detail);
            var warned = !passed && step.WarnOnly;
            results.Add(new StepResult(i + 1, step.Label, passed, Math.Round(sw.Elapsed.TotalSeconds, 2), detail) { Warned = warned });
            _log.Write("automation", (passed ? "PASS " : warned ? "WARN " : "FAIL ") + step.Label + (detail.Length > 0 ? " – " + detail : string.Empty));
            if (!passed && !warned)
            {
                failure = $"step {i + 1} ({step.Label}): {detail}";
                if (!IsSecretPortal)
                {
                    await TryScreenshotAsync("failure");
                }

                break;
            }
        }

        Finish(_window, _options, new AutomationResult(_script.Name, failure.Length == 0, results, failure), _log);
    }

    /// <summary>Writes result.json and ends the app with the exit code.</summary>
    public static void Finish(Window window, CommandLineOptions options, AutomationResult result, AppLog log)
    {
        var dir = options.OutputFolder ?? Path.Combine(Path.GetTempPath(), "iptvos-stb-automation");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "result.json"), log.Redactor.Redact(result.ToJson()));
        log.Write("automation", result.Passed ? "PASSED" : "FAILED: " + result.Failure);

        // With ShutdownMode.OnMainWindowClose, closing the window first would
        // end the app with exit code 0 even when the script failed.
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        Application.Current.Shutdown(result.Passed ? 0 : 1);
        window.Close();
    }

    // Pictures of a real portal can show line details; only fixture runs keep them.
    private bool IsSecretPortal => _options.FixtureFolder is null;

    private async Task<(bool, string)> RunStepAsync(AutomationStep step, TimeSpan remaining)
    {
        var timeout = TimeSpan.FromSeconds(Math.Min(step.TimeoutSeconds, remaining.TotalSeconds));
        switch (step.Kind)
        {
            case StepKind.WaitFor:
                if (step.Retry is { } retry)
                {
                    return await WaitWithRetryAsync(step, retry, timeout);
                }

                return await WaitAsync(timeout, async () => await EvalBoolAsync(step.Expression))
                    ? (true, string.Empty)
                    : (false, $"not true after {timeout.TotalSeconds:0}s: {step.Expression}");
            case StepKind.Assert:
                return await EvalBoolAsync(step.Expression) ? (true, string.Empty) : (false, "false: " + step.Expression);
            case StepKind.Run:
                var r = await _session.WebView!.ExecuteScriptAsync(step.Expression);
                return (true, Short(r));
            case StepKind.Key:
                _session.PressButton(step.Button);
                await Task.Delay(300);
                return (true, string.Empty);
            case StepKind.WaitPlayback:
                var ok = await WaitAsync(timeout, () =>
                {
                    var box = _session.Box;
                    var playing = box is { Current: not null } && box.State.Playing
                        && _session.EventsSinceLastPlay.Contains(BoxController.EventPlaybackStarted)
                        && box.State.Position >= step.Seconds;
                    return Task.FromResult(playing);
                });
                var b = _session.Box;
                var state = b is null ? "no player" :
                    $"Play calls {_session.PlayCalls}, events [{string.Join(",", _session.EventsSinceLastPlay)}], position {b.State.Position:0.0}s, engine {(_session.Engine?.IsAvailable == true ? "libmpv " + _session.Engine.Version : "missing: " + _session.Engine?.Problem)}";
                return ok ? (true, state) : (false, $"no {step.Seconds:0.#}s of playback within {timeout.TotalSeconds:0}s; {state}");
            case StepKind.Screenshot:
                if (IsSecretPortal)
                {
                    return (true, "skipped: screenshots of a real portal are not kept");
                }

                await TryScreenshotAsync(step.Name);
                return (true, step.Name + ".png");
            case StepKind.Sleep:
                await Task.Delay(TimeSpan.FromSeconds(step.Seconds));
                return (true, string.Empty);
            case StepKind.VideoVisible:
                return await VideoVisibleAsync(step.Expected, timeout);
            case StepKind.SettingsWindow:
                return await SettingsWindowAsync(step.Name, timeout);
            default:
                return (false, "unknown step");
        }
    }

    /// <summary>
    /// Whether the page leaves the playing video visible. With
    /// <paramref name="expected"/> true it waits up to the timeout for the page
    /// to clear the video (portals switch styles after Play); with false it
    /// checks once that something covers it.
    /// </summary>
    private async Task<(bool, string)> VideoVisibleAsync(bool expected, TimeSpan timeout)
    {
        var box = _session.Box;
        if (box?.Current is null)
        {
            return (false, "nothing is playing");
        }

        if (box.VideoRect.IsEmpty)
        {
            return (false, "the video rectangle is empty");
        }

        var cover = string.Empty;
        var clear = await WaitAsync(expected ? timeout : TimeSpan.Zero, async () =>
        {
            var json = await _session.WebView!.ExecuteScriptAsync(VideoCoverCheck.Script(box.VideoRect));
            cover = JsonSerializer.Deserialize<string>(json) ?? "the check returned nothing";
            return cover.Length == 0;
        });
        var where = FormattableString.Invariant($"video at {box.VideoRect.X:0.##},{box.VideoRect.Y:0.##} size {box.VideoRect.Width:0.##}x{box.VideoRect.Height:0.##} of the screen");
        return expected
            ? (clear, clear ? where : "covered by " + cover + "; " + where)
            : (!clear, clear ? "nothing covers the video; " + where : "covered by " + cover);
    }

    /// <summary>
    /// A <see cref="StepKind.WaitFor"/> that presses the retry button while
    /// the page shows the retry condition, at most once per interval.
    /// </summary>
    private async Task<(bool, string)> WaitWithRetryAsync(AutomationStep step, StepRetry retry, TimeSpan timeout)
    {
        var presses = 0;
        var sinceStart = Stopwatch.StartNew();
        var lastPress = TimeSpan.Zero;
        var ok = await WaitAsync(timeout, async () =>
        {
            if (await EvalBoolAsync(step.Expression))
            {
                return true;
            }

            if (sinceStart.Elapsed - lastPress >= TimeSpan.FromSeconds(retry.EverySeconds) && await EvalBoolAsync(retry.When))
            {
                presses++;
                lastPress = sinceStart.Elapsed;
                _log.Write("automation", $"retry {presses}: {retry.When} – pressing {retry.Button}");
                _session.PressButton(retry.Button);
            }

            return false;
        });
        var retried = presses == 0 ? string.Empty : $"{presses} retries ({retry.Button} while {retry.When})";
        return ok
            ? (true, retried)
            : (false, $"not true after {timeout.TotalSeconds:0}s: {step.Expression}" + (retried.Length > 0 ? "; " + retried : string.Empty));
    }

    private static async Task<bool> WaitAsync(TimeSpan timeout, Func<Task<bool>> condition)
    {
        var sw = Stopwatch.StartNew();
        while (true)
        {
            if (await condition())
            {
                return true;
            }

            if (sw.Elapsed >= timeout)
            {
                return false;
            }

            await Task.Delay(Poll);
        }
    }

    private async Task<bool> EvalBoolAsync(string expression)
    {
        var web = _session.WebView;
        if (web is null)
        {
            return false;
        }

        var js = "(function(){try{return !!(" + expression + ");}catch(e){return false;}})()";
        var result = await web.ExecuteScriptAsync(js);
        return result == "true";
    }

    /// <summary>
    /// Opens the settings window (not modal), shows every page and closes it
    /// without saving. A page that fails to build or lay out fails the step.
    /// The pictures are WPF renderings of the settings window alone; they are
    /// kept only for the fixture portal, as a real portal's URL and MAC would show.
    /// </summary>
    private async Task<(bool, string)> SettingsWindowAsync(string name, TimeSpan timeout)
    {
        if (_window is not MainWindow main)
        {
            return (false, "no main window");
        }

        var dialog = main.CreateSettingsWindow(SettingsPage.Profiles);
        var rendered = new TaskCompletionSource();
        dialog.ContentRendered += (_, _) => rendered.TrySetResult();
        dialog.Show();
        try
        {
            await rendered.Task.WaitAsync(timeout);
            var pages = new List<string>();
            foreach (var page in SettingsWindow.AllPages)
            {
                dialog.ShowPage(page);
                dialog.UpdateLayout();
                await Dispatcher.Yield(DispatcherPriority.Background);
                var pageName = page.ToString().ToLowerInvariant();
                if (!IsSecretPortal)
                {
                    SavePicture((FrameworkElement)dialog.Content, Path.Combine(Output, $"{name}-{pageName}.png"));
                }

                pages.Add(pageName);
            }

            return (true, (IsSecretPortal ? "no pictures (real portal); " : string.Empty) + "pages: " + string.Join(", ", pages));
        }
        finally
        {
            dialog.Close();
            _surface.FocusPage();
        }
    }

    private static void SavePicture(FrameworkElement element, string path)
    {
        var dpi = VisualTreeHelper.GetDpi(element);
        var bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(element.ActualWidth * dpi.DpiScaleX),
            (int)Math.Ceiling(element.ActualHeight * dpi.DpiScaleY),
            dpi.PixelsPerInchX,
            dpi.PixelsPerInchY,
            PixelFormats.Pbgra32);
        bitmap.Render(element);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var fs = File.Create(path);
        encoder.Save(fs);
    }

    private async Task TryScreenshotAsync(string name)
    {
        try
        {
            // The page alone (what WebView2 rendered) …
            var web = _session.WebView;
            if (web is not null)
            {
                await using var fs = File.Create(Path.Combine(Output, name + "-page.png"));
                await web.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, fs);
            }

            // … and the screen area of the surface, page composed over the video.
            CaptureScreen(Path.Combine(Output, name + "-screen.png"));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Write("automation", "screenshot failed: " + ex.Message);
        }
    }

    private void CaptureScreen(string path)
    {
        var r = _surface.ScreenRect();
        var w = r.Right - r.Left;
        var h = r.Bottom - r.Top;
        if (w <= 0 || h <= 0)
        {
            return;
        }

        var screen = Win32.GetDC(0);
        var mem = Win32.CreateCompatibleDC(screen);
        var bmp = Win32.CreateCompatibleBitmap(screen, w, h);
        var old = Win32.SelectObject(mem, bmp);
        try
        {
            Win32.BitBlt(mem, 0, 0, w, h, screen, r.Left, r.Top, Win32.SRCCOPY | Win32.CAPTUREBLT);
            Win32.SelectObject(mem, old);
            var source = Imaging.CreateBitmapSourceFromHBitmap(bmp, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(source));
            using var fs = File.Create(path);
            encoder.Save(fs);
        }
        finally
        {
            Win32.DeleteObject(bmp);
            Win32.DeleteDC(mem);
            _ = Win32.ReleaseDC(0, screen);
        }
    }

    /// <summary>Copies the page's console output into the log (redacted).</summary>
    private async Task ForwardConsoleAsync()
    {
        var web = _session.WebView;
        if (web is null)
        {
            return;
        }

        try
        {
            web.GetDevToolsProtocolEventReceiver("Runtime.consoleAPICalled").DevToolsProtocolEventReceived += (_, e) =>
            {
                using var doc = JsonDocument.Parse(e.ParameterObjectAsJson);
                var root = doc.RootElement;
                var type = root.TryGetProperty("type", out var t) ? t.GetString() : "log";
                var parts = root.TryGetProperty("args", out var a)
                    ? a.EnumerateArray().Select(x => x.TryGetProperty("value", out var v) ? v.ToString() : x.TryGetProperty("description", out var d) ? d.GetString() : "?")
                    : [];
                _log.Write("console", type + ": " + Short(string.Join(" ", parts)));
            };
            web.GetDevToolsProtocolEventReceiver("Runtime.exceptionThrown").DevToolsProtocolEventReceived += (_, e) =>
                _log.Write("console", "exception: " + Short(e.ParameterObjectAsJson));
            await web.CallDevToolsProtocolMethodAsync("Runtime.enable", "{}");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Write("automation", "console capture unavailable: " + ex.Message);
        }
    }

    /// <summary>Redacts first, then shortens, so a cut never splits a key and leaves it readable.</summary>
    private string Short(string s)
    {
        s = _log.Redactor.Redact(s);
        return s.Length > 500 ? s[..500] + "…" : s;
    }
}
