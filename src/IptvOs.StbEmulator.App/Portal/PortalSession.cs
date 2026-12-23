using System.IO;
using System.Runtime.InteropServices;
using IptvOs.StbEmulator.App.Native;
using IptvOs.StbEmulator.App.Player;
using IptvOs.StbEmulator.Core;
using IptvOs.StbEmulator.Core.Bridge;
using IptvOs.StbEmulator.Core.Input;
using IptvOs.StbEmulator.Core.Player;
using IptvOs.StbEmulator.Core.Security;
using IptvOs.StbEmulator.Core.Shim;
using Microsoft.Web.WebView2.Core;

namespace IptvOs.StbEmulator.App.Portal;

/// <summary>
/// One running box: the portal page in the surface, the box API shim, the
/// player and the remote. Lives on the UI thread.
/// </summary>
internal sealed class PortalSession : IBoxHost, IDisposable
{
    private readonly DeviceProfile _profile;
    private readonly CommandLineOptions _options;
    private readonly PortalSurface _surface;
    private readonly AppLog _log;
    // Frames and the URL of their document (last NavigationStarting or
    // message); a CoreWebView2Frame has no URL of its own.
    private readonly Dictionary<CoreWebView2Frame, string?> _frames = [];
    private readonly SourcePolicy _policy;
    private readonly List<(int Version, string Id)> _shimScripts = [];
    private bool _disposed;
    private int _shimVersion;
    private Task _shimInstall = Task.CompletedTask;

    // The navigation the box asked for (portal URL, LoadURL): its origin until
    // its NavigationStarting, then its id. A redirect of that navigation is
    // where the portal lives; a navigation the page starts is not.
    private string? _ownNavigationOrigin;
    private ulong? _ownNavigationId;
    private ulong? _replacedNavigationId;
    private MpvEngine? _engine;
    private BoxController? _box;
    private CoreWebView2? _web;

    public PortalSession(DeviceProfile profile, CommandLineOptions options, PortalSurface surface, AppLog log)
    {
        _profile = profile;
        _options = options;
        _surface = surface;
        _log = log;
        _policy = new SourcePolicy(profile.PortalUrl, allowLocalSources: options.FixtureFolder is not null);
    }

    /// <summary>Short status for the title bar ("Loading…", "Playing", errors).</summary>
    public event Action<string>? StatusChanged;

    /// <summary>A navigation finished (true = success).</summary>
    public event Action<bool>? NavigationCompleted;

    /// <summary>A window command (Ctrl+Shift+letter) was pressed while the page had focus.</summary>
    public event Action<HostShortcut>? ShortcutPressed;

    /// <summary>F12 opens the developer tools only in developer mode.</summary>
    public bool DeveloperMode { get; set; }

    public CoreWebView2? WebView => _web;

    public BoxController? Box => _box;

    public MpvEngine? Engine => _engine;

    /// <summary>Number of gSTB.Play calls since start (for automation).</summary>
    public int PlayCalls { get; private set; }

    /// <summary>stbEvent codes sent to the page since the last Play.</summary>
    public List<int> EventsSinceLastPlay { get; } = [];

    public async Task StartAsync()
    {
        var userData = _options.UserDataFolder ?? AppPaths.BrowserData(_profile.Name);
        Directory.CreateDirectory(userData);
        var envOptions = new CoreWebView2EnvironmentOptions
        {
            // Autoplay as on a box; no first-run or sign-in prompts.
            AdditionalBrowserArguments = "--autoplay-policy=no-user-gesture-required --no-first-run",
        };
        var environment = await CoreWebView2Environment.CreateAsync(null, userData, envOptions);
        ThrowIfDisposed();
        _log.Write("app", "WebView2 runtime " + environment.BrowserVersionString);

        var web = await _surface.CreateWebViewAsync(environment);
        ThrowIfDisposed();
        _web = web;

        var s = web.Settings;
        s.UserAgent = _profile.EffectiveUserAgent;
        s.AreBrowserAcceleratorKeysEnabled = false; // F5, Ctrl+R … go to the portal like on a box
        s.AreDevToolsEnabled = true;
        s.AreDefaultContextMenusEnabled = false;
        s.IsStatusBarEnabled = false;
        s.IsZoomControlEnabled = false;
        s.IsPinchZoomEnabled = false;
        s.IsSwipeNavigationEnabled = false;
        s.IsGeneralAutofillEnabled = false;
        s.IsPasswordAutosaveEnabled = false;

        if (_options.FixtureFolder is not null)
        {
            web.SetVirtualHostNameToFolderMapping(CommandLineOptions.FixtureHost, Path.GetFullPath(_options.FixtureFolder), CoreWebView2HostResourceAccessKind.Allow);
            web.SetVirtualHostNameToFolderMapping(CommandLineOptions.FixtureForeignHost, Path.GetFullPath(_options.FixtureFolder), CoreWebView2HostResourceAccessKind.Allow);
        }

        _shimInstall = InstallShimAsync(web);
        await _shimInstall;
        ThrowIfDisposed();
        SetCookies(web);

        web.WebMessageReceived += (_, e) => OnPageMessage(e.WebMessageAsJson, e.Source);
        web.FrameCreated += (_, e) => TrackFrame(e.Frame);
        web.NavigationStarting += OnNavigationStarting;
        web.NavigationCompleted += (_, e) =>
        {
            if (e.NavigationId == _replacedNavigationId)
            {
                // A redirect cancelled in OnNavigationStarting; it is opened again.
                _replacedNavigationId = null;
                return;
            }

            if (e.NavigationId == _ownNavigationId)
            {
                _ownNavigationId = null;
            }

            _log.Write("web", e.IsSuccess ? "navigation completed" : "navigation failed: " + e.WebErrorStatus);
            Status(e.IsSuccess ? string.Empty : "Portal did not load: " + e.WebErrorStatus);
            if (!e.IsSuccess)
            {
                // A box reports no video until the next Play.
                _box?.Handle(StopCall);
            }

            NavigationCompleted?.Invoke(e.IsSuccess);
        };
        web.NewWindowRequested += (_, e) =>
        {
            // A box has a single browser window; only web pages open in it.
            e.Handled = true;
            if (SourcePolicy.IsNavigable(e.Uri))
            {
                web.Navigate(e.Uri);
            }
            else
            {
                _log.Write("web", "refused to open a new window for " + e.Uri);
            }
        };
        web.ProcessFailed += (_, e) => _log.Write("web", "browser process failed: " + e.ProcessFailedKind + " " + e.Reason);
        web.WindowCloseRequested += (_, _) => _log.Write("web", "window.close() ignored");
        _surface.Controller!.AcceleratorKeyPressed += OnAcceleratorKey;

        _engine = new MpvEngine(_surface.VideoWindow,
            new MpvSettings(_options.MpvVideoOutput ?? "gpu", 100, _profile.EffectiveUserAgent),
            e =>
            {
                _box?.OnEngineEvent(e);
                if (e.Kind == EngineEventKind.PlaybackStarted)
                {
                    _surface.DisableVideoChildren();
                }
            },
            line => _log.Write("player", line));
        _box = new BoxController(_engine, this, _profile.ScreenResolution, _policy);
        _box.EventSent += code =>
        {
            EventsSinceLastPlay.Add(code);
            _log.Write("event", "stbEvent " + code);
            if (code == BoxController.EventPlaybackStarted)
            {
                Status("Playing");
            }
            else if (code == BoxController.EventOpenError)
            {
                Status("Stream could not be opened");
            }
        };

        _log.Write("app", $"profile '{_profile.Name}': model {_profile.DeviceModel.Id}, {_profile.ScreenResolution}, MAC {_profile.Mac}");
        _log.Write("app", "opening " + _profile.PortalUrl);
        await NavigateOwnAsync(_profile.PortalUrl);
        _surface.FocusPage();
    }

    public void PressButton(RemoteButton button)
    {
        if (_web is null)
        {
            return;
        }

        if (!TopIsPortal)
        {
            // A page that is not the portal has no box API and gets no host
            // messages; Back still leaves it, as a box browser would.
            _log.Write("key", button + " (not sent: the page is not the portal)");
            if (button == RemoteButton.Back && _web.CanGoBack)
            {
                _web.GoBack();
            }

            return;
        }

        // Keys go to the top document only; its shim dispatches them.
        _log.Write("key", button.ToString());
        _web.PostWebMessageAsJson(HostMessage.Key(RemoteKeys.For(button)));
        _surface.FocusPage();
    }

    public void Reload()
    {
        _box?.Handle(StopCall);
        _web?.Reload();
    }

    public void OpenDevTools() => _web?.OpenDevToolsWindow();

    public void SetVideoRect(VideoRect rect) => _surface.SetVideoRect(rect);

    /// <summary>
    /// Sends state, player events and keys to the portal: the top document
    /// and frames, each only if it may also talk to the box (same rule as for
    /// its messages). Third-party frames and other pages get nothing.
    /// </summary>
    public void SendToPage(string json)
    {
        if (_web is null)
        {
            return;
        }

        var top = _web.Source;
        if (_policy.AcceptsMessage(top, top))
        {
            _web.PostWebMessageAsJson(json);
        }

        foreach (var (frame, url) in _frames.ToList())
        {
            if (!_policy.AcceptsMessage(url, top))
            {
                continue;
            }

            try
            {
                frame.PostWebMessageAsJson(json);
            }
            catch (Exception ex) when (ex is InvalidOperationException or COMException)
            {
                // frame already gone
            }
        }
    }

    public void Navigate(string url)
    {
        if (_web is null)
        {
            return;
        }

        var target = Uri.TryCreate(new Uri(_web.Source), url, out var abs) ? abs.AbsoluteUri : url;
        if (!SourcePolicy.IsNavigable(target))
        {
            _log.Write("web", "refused LoadURL " + target + " (only http and https pages)");
            return;
        }

        // The portal sent the box to this page: like on a box, that page may use the box API.
        _log.Write("web", "LoadURL " + target);
        _ = NavigateOwnAsync(target);
    }

    public void Log(string category, string text) => _log.Write(category, text);

    public void Dispose()
    {
        _disposed = true;
        _engine?.Dispose();
        _engine = null;
    }

    /// <summary>The session was closed (e.g. new settings) while it was still starting.</summary>
    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new OperationCanceledException("The portal session was closed while it was starting.");
        }
    }

    /// <summary>
    /// Opens a page the box itself was sent to. Its origin is trusted and the
    /// shim is built again with it before the navigation starts, so the page
    /// has the box API from its first script.
    /// </summary>
    private async Task NavigateOwnAsync(string url)
    {
        var web = _web;
        if (web is null)
        {
            return;
        }

        try
        {
            if (_policy.Trust(url))
            {
                _shimInstall = InstallShimAsync(web);
            }

            await _shimInstall;
            if (_disposed || _web != web)
            {
                return;
            }

            _ownNavigationOrigin = SourcePolicy.OriginOf(url);
            _ownNavigationId = null;
            web.Navigate(url);
        }
        catch (Exception ex) when (ex is InvalidOperationException or COMException or ArgumentException)
        {
            _log.Write("web", "could not open " + url + ": " + ex.Message);
        }
    }

    /// <summary>
    /// (Re)installs the document-created shim with the origins the policy
    /// trusts now. Only documents on those origins get the box objects.
    /// </summary>
    private async Task InstallShimAsync(CoreWebView2 web)
    {
        var version = ++_shimVersion;
        var id = await web.AddScriptToExecuteOnDocumentCreatedAsync(ShimScript.Build(_profile, AppInfo.Version, _policy));
        _shimScripts.Add((version, id));

        // Keep only the script built from the newest policy; installs may finish in any order.
        var newest = _shimScripts.MaxBy(x => x.Version);
        foreach (var old in _shimScripts.Where(x => x != newest).ToList())
        {
            web.RemoveScriptToExecuteOnDocumentCreated(old.Id);
            _shimScripts.Remove(old);
        }
    }

    private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (!e.IsRedirected && _ownNavigationOrigin is not null
            && string.Equals(SourcePolicy.OriginOf(e.Uri), _ownNavigationOrigin, StringComparison.Ordinal))
        {
            // Matched by origin, not by flag: a navigation the page starts
            // meanwhile cannot take the place of the box's own one. (One the
            // page starts to the same, already trusted origin changes nothing.)
            _ownNavigationId = e.NavigationId;
            _ownNavigationOrigin = null;
        }
        else if (e.IsRedirected && e.NavigationId == _ownNavigationId && SourcePolicy.IsNavigable(e.Uri) && !_policy.IsTrusted(e.Uri))
        {
            // The portal URL (or a LoadURL target) redirects to another host:
            // the page it ends on is the portal. Stop here, trust that origin
            // and install the shim for it, then open the page again, so it
            // has the box API from its first script.
            e.Cancel = true;
            _replacedNavigationId = e.NavigationId;
            _ownNavigationId = null;
            _log.Write("web", "redirected to " + e.Uri + "; it is the portal");
            _ = NavigateOwnAsync(e.Uri);
            return;
        }

        Status("Loading " + e.Uri);
    }

    private static readonly PageMessage StopCall = new(PageMessageKind.Call, "Stop", [], string.Empty);

    private void OnPageMessage(string json, string source)
    {
        if (!_policy.AcceptsMessage(source, _web?.Source))
        {
            _log.Write("api", "ignored a message from " + (SourcePolicy.OriginOf(source) ?? "an untrusted page") + " (not the portal's origin)");
            return;
        }

        if (!PageMessage.TryParse(json, out var m))
        {
            _log.Write("api", "ignored message from page");
            return;
        }

        switch (m.Kind)
        {
            case PageMessageKind.Call:
                if (m.Name == "Play")
                {
                    PlayCalls++;
                    EventsSinceLastPlay.Clear();
                    _log.Write("api", "gSTB.Play " + m.StringArg(0));
                }
                else if (m.Name is not ("SetVolume" or "SetPosTime"))
                {
                    _log.Write("api", "gSTB." + m.Name + "(" + string.Join(", ", m.Args.Select(a => a.GetRawText())) + ")");
                }

                _box?.Handle(m);
                break;
            case PageMessageKind.Stub:
                _log.Write("api", "stub called: " + m.Name);
                break;
            case PageMessageKind.Ready:
                _log.Write("web", "page ready: " + m.Text);
                break;
            case PageMessageKind.Log:
                _log.Write("portal", m.Text);
                break;
            case PageMessageKind.Error:
                _log.Write("portal", "error in " + m.Name + ": " + m.Text);
                break;
        }
    }

    private bool TopIsPortal => _web is { } web && _policy.AcceptsMessage(web.Source, web.Source);

    private void TrackFrame(CoreWebView2Frame frame)
    {
        _frames[frame] = null;
        frame.NavigationStarting += (_, e) => SetFrameUrl(frame, e.Uri);
        frame.WebMessageReceived += (_, e) =>
        {
            SetFrameUrl(frame, e.Source);
            OnPageMessage(e.WebMessageAsJson, e.Source);
        };
        frame.Destroyed += (_, _) => _frames.Remove(frame);
    }

    private void SetFrameUrl(CoreWebView2Frame frame, string? url)
    {
        if (_frames.ContainsKey(frame))
        {
            _frames[frame] = url;
        }
    }

    private void OnAcceleratorKey(object? sender, CoreWebView2AcceleratorKeyPressedEventArgs e)
    {
        if (e.KeyEventKind is not (CoreWebView2KeyEventKind.KeyDown or CoreWebView2KeyEventKind.SystemKeyDown))
        {
            return;
        }

        var vk = (int)e.VirtualKey;
        var ctrl = Win32.IsKeyDown(Win32.VK_CONTROL);
        var alt = Win32.IsKeyDown(Win32.VK_MENU);
        var shift = Win32.IsKeyDown(Win32.VK_SHIFT);
        if (KeyboardMap.TryHostShortcut(vk, ctrl, alt, shift, out var shortcut))
        {
            e.Handled = true;
            if (e.PhysicalKeyStatus.WasKeyDown == 0) // not an auto-repeat
            {
                ShortcutPressed?.Invoke(shortcut);
            }

            return;
        }

        if (KeyboardMap.IsDevToolsKey(vk, ctrl, alt, shift))
        {
            e.Handled = true;
            if (DeveloperMode)
            {
                OpenDevTools();
            }

            return;
        }

        // On a page that is not the portal the keys stay ordinary keys.
        if (TopIsPortal && KeyboardMap.TryMap(vk, ctrl, alt, shift, out var button))
        {
            e.Handled = true;
            PressButton(button);
        }
    }

    private void SetCookies(CoreWebView2 web)
    {
        if (!Uri.TryCreate(_profile.PortalUrl, UriKind.Absolute, out var uri))
        {
            return;
        }

        var cookies = web.CookieManager;
        foreach (var (name, value) in new[]
        {
            ("mac", _profile.MacAddress.ToString()),
            ("stb_lang", _profile.Language),
            ("timezone", _profile.TimeZone),
        })
        {
            var c = cookies.CreateCookie(name, value, uri.Host, "/");
            cookies.AddOrUpdateCookie(c);
        }
    }

    private void Status(string text) => StatusChanged?.Invoke(_log.Redactor.Redact(text));
}
