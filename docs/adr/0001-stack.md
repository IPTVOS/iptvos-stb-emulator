# ADR 0001: Application stack and layer model

- Status: accepted for Phase 0; the video layering method is confirmed on
  Windows in Phase 1 (see "Validation")
- Date: 2026-11-29

## Context

The emulator has to behave like a MAG-compatible set-top box towards an IPTV
portal (Stalker/Ministra-style `/c/` pages):

1. load the portal page in a modern browser engine;
2. give the page the JavaScript objects a box provides (`gSTB`, `stbStorage`,
   `stbWebWindow`, `stbEvent`, …) **before any page script runs**, because
   portals read the MAC, model and firmware version in their first lines;
3. play live and VOD streams (HLS, MPEG-TS over HTTP/UDP, MP4) in a video
   plane that sits **under** the page, with the page drawn on top and
   transparent where the video should show;
4. map keyboard and on-screen remote buttons to the key codes portals expect.

Constraints: Windows desktop app, open source (MIT), distributed through the
Microsoft Store (MSIX) and GitHub Releases signed by SignPath Foundation. The
developers work on Linux; Windows builds and tests run on GitHub Actions
`windows-latest`.

The API surface is written only from Infomir's public documentation and from
behaviour observed against portals we run. No code, files or images from
other emulators, Infomir firmware or Ministra are used.

## Decision

| Part | Choice |
|---|---|
| Language / runtime | C# 12, .NET 8 (LTS) |
| Shell UI | WPF (settings, profiles, menus, dialogs) |
| Portal page | Microsoft Edge WebView2, visual (composition) hosting |
| Video | libmpv (LGPL build) loaded as a separate DLL via P/Invoke |
| Platform-independent logic | `IptvOs.StbEmulator.Core` (`net8.0`), unit-tested on Linux and Windows |

### Why these

- **WPF / .NET 8:** part of Windows, packs to a single folder or MSIX, builds on
  Linux with `EnableWindowsTargeting` so agents and CI can compile without a
  Windows machine.
- **WebView2:** current Chromium, ships with Windows 10/11, and has
  `CoreWebView2.AddScriptToExecuteOnDocumentCreated`, which is the piece that
  makes point 2 reliable (see below).
- **libmpv:** plays every format portals hand out, hardware decoding through
  D3D11, a small C API that is easy to bind, and LGPL licensing when built in
  its LGPL configuration.

Rejected: CefSharp (larger, own Chromium copy per release), Electron (not .NET,
heavier), LibVLCSharp (works, but libmpv's render and property API fits the
`gSTB` player calls more directly). These can be revisited if libmpv blocks us.

## Layer model: video under a transparent page

WPF draws with its own DirectX surface, and any native child window (an
`HwndHost`, which is what the stock WPF `WebView2` control is) always covers
WPF content ("airspace"). So the page and the video are **not** layered inside
WPF. Instead one native child window, `PortalSurface`, owns both:

```
WPF MainWindow
└── PortalSurface (HwndHost, fills the client area)
    ├── DirectComposition target, topmost = TRUE   ← top: portal page
    │     └── WebView2 root visual
    │           (CoreWebView2CompositionController,
    │            DefaultBackgroundColor = transparent)
    └── VideoWindow (child HWND)                   ← bottom: video
          libmpv renders here with --wid=<hwnd>, D3D11
```

- `IDCompositionDevice::CreateTargetForHwnd(surface, topmost: TRUE)` places the
  composition tree **above** the child windows of `PortalSurface`, so the page
  is composed over `VideoWindow` by DWM.
- WebView2 is created with `CreateCoreWebView2CompositionControllerAsync` and
  its `RootVisualTarget` is the composition target's root visual. With a
  transparent `DefaultBackgroundColor`, every pixel the portal leaves
  transparent shows the video below.
- `gSTB.SetViewport(sizeX, sizeY, offsetX, offsetY)` (size first, as in
  Infomir's documentation) and `SetPIG` move and resize `VideoWindow`
  inside `PortalSurface`; full-screen video is the whole surface.
- In visual hosting the host must forward mouse input itself
  (`CompositionController.SendMouseInput` / `SendPointerInput`) and set the
  cursor from `CursorChanged`. Keyboard input reaches WebView2 when it has
  focus; remote-key mapping is done before that (below).
- WPF overlays (settings, the on-screen remote) are separate WPF windows owned
  by `MainWindow`, so they never fight the native surface for airspace.

### Fallbacks, in order, if validation fails

1. **WPF composition control:** `WebView2CompositionControl` over a WPF image
   that libmpv fills through its render API (`mpv_render_context`). Pure WPF
   layering, but each frame is copied, so it costs CPU/GPU at 1080p and above.
2. **Two windows:** a borderless top-level video window and an owned,
   per-pixel transparent overlay window holding WebView2, kept in sync on
   move/resize. Most robust, but window management is fiddly (snap, minimise,
   multi-monitor DPI).

## Injecting the box API before page scripts

WebView2 runs scripts added with
`CoreWebView2.AddScriptToExecuteOnDocumentCreated(script)` after the global
object is created and **before any script of the document**, for the top
document and for child frames, on every navigation. The emulator uses that
single hook:

1. Before the first navigation the host builds one script, `stb-shim.js`
   (written in this repo), with the active profile embedded as JSON: MAC, serial
   number, model, firmware/image version, resolution, language.
2. The shim defines `window.gSTB`, `window.stbStorage`, `window.stbWebWindow`,
   `window.stbEvent`, … as plain JavaScript objects. Getters that portals call
   synchronously (`GetDeviceMacAddress`, `GetDeviceModel`, `GetPosTime`, …)
   read from a state object inside the shim, so they never wait on the host.
3. Commands (`Play`, `Stop`, `Pause`, `SetVolume`, `SetViewport`, …) are sent to
   the host with `window.chrome.webview.postMessage({ method, args })`. The host
   applies them to libmpv.
4. The host pushes state and player events back with
   `CoreWebView2.PostWebMessageAsJson`. The shim updates its state (position,
   duration, volume, …) and calls the portal's `stbEvent.onEvent(code, info)`
   handler. Event codes follow Infomir's public documentation.
5. Calls that truly need a synchronous answer from the host and cannot be
   cached are rare; if one appears, it goes through
   `AddHostObjectToScript` + `chrome.webview.hostObjects.sync`, and is listed in
   the code with the reason.

Around this, before navigation the host also sets the profile's user agent
(`CoreWebView2Settings.UserAgent`) and the `mac` cookie (plus any other
cookie we observe portals reading) for the portal origin through
`CoreWebView2.CookieManager`.

Because the shim is installed by the browser itself before the document
exists, there is no window in which a portal can run without the box API, and
no dependence on a script tag or file that the portal would have to load.

## Remote keys

Keyboard and on-screen remote buttons are mapped in the host to the key codes a
box produces (arrows, OK, Back, digits, colour keys, channel and volume keys,
Menu, Info, …). The host intercepts them through
`CoreWebView2Controller.AcceleratorKeyPressed` / its own input handling and
dispatches the corresponding `keydown` event in the page from the shim, so the
portal sees the same `keyCode`/`which` values as on a box. The table lives in
`Core` and is unit-tested.

## Licensing and distribution

- Our code: MIT.
- libmpv: shipped as an **unmodified, separate** `libmpv-2.dll` next to the
  executable, loaded at run time, replaceable by the user. Only an LGPL
  configuration of mpv/FFmpeg is shipped (mpv built with `-Dgpl=false`, FFmpeg
  without `--enable-gpl`/`--enable-nonfree`); a GPL build is never bundled.
  Which LGPL build we use (a pinned third-party build or one built in our CI)
  is decided in Phase 1 and recorded in `THIRD_PARTY_NOTICES.md` with the exact
  version and source link. The DLL is downloaded by the build and checked
  against a pinned SHA-256; it is never committed.
- Builds that are released come only from GitHub Actions on a clean checkout,
  with the SDK pinned in `global.json`, NuGet lock files in locked mode, and
  deterministic compilation. This is what SignPath Foundation requires before
  it signs anything. No signing secret exists in the repository or the
  workflow at this stage.

## Validation (Phase 1, on `windows-latest` and the owner's PC)

The layer model above is the plan, not yet something we have run. Phase 1
starts with a spike that must show, on Windows:

1. a test page with a transparent rectangle over a playing libmpv stream, page
   drawn above the video, video visible through the hole;
2. `SetViewport` moving the video while the page stays put;
3. mouse clicks and key presses reaching the page;
4. `AddScriptToExecuteOnDocumentCreated` defining `gSTB` before an inline
   `<script>` in `<head>` reads it, in the top document and in an iframe.

Automated checks run on `windows-latest`; visual checks that need a real GPU
and display are done on the owner's PC. If step 1–3 fails, we move to fallback
1 and record that in a new ADR.

## Consequences

- WPF is only the shell; the portal surface is native Win32 + DirectComposition
  code behind a small `HwndHost`. That part needs Windows to run and is covered
  by CI integration tests and manual checks, not by Linux unit tests.
- Everything that does not touch Windows (profiles, MAC handling, key tables,
  the message protocol between shim and host) lives in `Core` and is tested on
  every push on both Linux and Windows.

## Implementation notes (Phase 1, v0.1)

- `PortalSurface` (an `HwndHost`) is the window above; `IDCompositionDevice`
  is created with `DCompositionCreateDevice2(NULL, …)` and only the calls
  needed (`CreateTargetForHwnd` topmost, `CreateVisual`, `SetRoot`,
  `Commit`) are bound through the vtable. The video window is created
  disabled, and libmpv's own child window inside it is disabled after
  playback starts, so mouse input over the video reaches the surface, which
  forwards it to the page.
- The box screen keeps the profile's aspect ratio: a small WPF panel
  letterboxes the surface, and the WebView's `RasterizationScale` is
  `surface width / profile width`, so the page sees
  `window.innerWidth == 1280` (or 1920) like on a box and portal
  coordinates map 1:1 to the video rectangle.
- The page talks to the host only through web messages (no host objects):
  every getter a portal calls synchronously is answered from the shim's
  state, which the host keeps current.
- Remote keys: keys the browser already produces with the box's key code
  (arrows, Enter, Backspace, Esc, digits, Tab, PageUp/Down, Alt+letter,
  numpad +/−) pass through. The host maps F1–F11, Ctrl+F12 and media keys to
  remote buttons and dispatches them in the page with the documented code and
  modifier (colour keys 112–115 with Ctrl). F12 opens DevTools.
- libmpv: a pinned LGPL Windows build (`build/libmpv.json`), fetched and
  SHA-256 checked by CI, never committed.

### Validation status

Phase 1 adds an automated check on `windows-latest`
(`tests/e2e/fixture.json` against `tests/fixtures/portal`): box API defined
before the first script of the page and of a frame, user agent and cookies,
key codes, `gSTB.Play` through libmpv with stbEvent 2/4/1/5, position and
video info, `SetViewport`. It saves screenshots of the page and of the
composed screen as a CI artefact. GitHub's runners have no GPU, so CI runs
mpv with `vo=gpu,null`; the log records which output was used. Whether the
page is drawn above the video on a real display, and mouse input over the
video, are checked by looking at the screenshots and on the owner's PC.
