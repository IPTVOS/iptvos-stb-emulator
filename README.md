# IPTV OS STB Emulator

A free, open-source, **MAG-compatible** set-top box emulator for Windows.

It opens a Stalker/MAG-style IPTV portal the way a set-top box does: the portal
page runs in an embedded browser, it gets the JavaScript API a box provides
(`gSTB`, `stbStorage`, `stbEvent`, remote-control key codes), and video plays in
a layer underneath the page.

Made by [IPTV OS](https://iptv-os.com).

> **Not affiliated with Infomir.** "MAG" is a trademark of Infomir. This project
> is an independent, clean-room implementation written from Infomir's public
> API documentation and observed portal behaviour. It contains no Infomir
> firmware, portal files or images.

## Status

Test build (v0.1.1, unsigned; see [Code signing policy](#code-signing-policy)). See
[docs/release-notes/v0.1.1.md](docs/release-notes/v0.1.1.md) for what works,
how to start it past SmartScreen and the known limits.

| Area | State |
|---|---|
| Solution, CI, licence | in place |
| Portal page (WebView2), box API (`gSTB`, `stbEvent`, `stbStorage`, …) | v0.1 |
| Profiles: portal URL, MAC, serial, model, resolution | v0.1 |
| Video (libmpv) under the page, `SetViewport` / `SetPIG` | v0.1 |
| Remote: keyboard map and on-screen remote, F12 DevTools (developer mode) | v0.1 |
| Box screen only; toolbar in developer mode, full screen | v0.1.1 |
| Track selection, timeshift, more model profiles | planned (Phase 2) |
| Signed builds, Microsoft Store | planned (later) |

## Using it

1. Extract the zip and start `IptvOsStbEmulator.exe`.
2. In **Settings**, enter the portal URL your provider gave you. A random MAC
   address (`00:1A:79:…`) is filled in; change it to the one your provider
   registered. Choose the model.
3. **Save and open**. The keyboard is the remote control.

Keys: arrows, Enter = OK, Backspace = Back, Esc = Exit, digits,
PageUp/PageDown, Tab / Shift+Tab = channel +/−, F1–F4 = red/green/yellow/blue,
F11 = Menu, Alt+R = play/pause, Alt+S = stop, Alt+Y = info, Alt+B / Alt+F =
rewind / forward.

The window shows only the box screen. Its own commands are in the title bar
menu (right-click the title bar) and on these keys:

| Key | Command |
|---|---|
| Ctrl+Shift+S | Settings (portal URL, MAC, model) |
| Ctrl+Shift+K | On-screen remote |
| Ctrl+Shift+R | Reload the portal |
| Ctrl+Shift+F | Full screen on / off |
| Ctrl+Shift+D | Developer mode on / off: toolbar with status line, F12 = developer tools |

`IptvOsStbEmulator.exe --dev` starts in developer mode.

## Requirements

- Windows 10 (1809) or later, x64
- [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)
  (already installed on current Windows 10/11)

Build artefacts from CI are self-contained: no separate .NET install is needed
to run them. They are **unsigned**; Windows SmartScreen may warn on first start
("More info" → "Run anyway").

## Building

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
(version pinned in `global.json`).

```sh
dotnet restore --locked-mode
dotnet build -c Release --no-restore
dotnet test -c Release --no-build
```

The solution also builds on Linux and macOS (`EnableWindowsTargeting` is set),
and the tests run there, but the app itself only runs on Windows.

Video needs `libmpv-2.dll` next to the executable. On Windows, fetch the
pinned LGPL build (SHA-256 checked, needs 7-Zip) before building:

```powershell
./build/fetch-libmpv.ps1
```

Without it the app runs, but `gSTB.Play` reports an error (event 5).

To produce the same folder that CI zips:

```sh
dotnet publish src/IptvOs.StbEmulator.App -c Release -r win-x64 --self-contained -o out/app
```

Tests of the box API script run with Node (no packages needed):

```sh
node --test tests/shim/stb-shim.test.mjs
```

Official builds come only from the GitHub Actions workflow in
`.github/workflows/ci.yml`; every run uploads an unsigned zip as an artefact.
A `v*` tag builds that version without a suffix (the tag must match
`VersionPrefix` in `Directory.Build.props`), and CI checks that our files carry
the product name and version.

## Uninstalling

The zip build is not installed; it changes nothing outside its folder except
your settings:

1. Close the emulator.
2. Delete the folder you extracted it to.
3. To remove your profiles, browser data (cookies, portal storage) and logs as
   well, delete `%LOCALAPPDATA%\IPTV OS\STB Emulator` (paste the path into the
   Explorer address bar). Delete `%LOCALAPPDATA%\IPTV OS` if nothing else is
   in it.

The app writes nothing to the registry and adds no services, scheduled tasks or
start-up entries. When an installer is published, it is removed in Windows
**Settings → Apps → Installed apps**; step 3 still applies to your settings.

## Privacy

The app connects only to the portal you enter (and the servers that portal
loads content and streams from), sending the MAC, serial and model of your
profile the way a MAG box does. No telemetry, no data to IPTV OS. Details:
[PRIVACY.md](PRIVACY.md).

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io),
certificate by [SignPath Foundation](https://signpath.org).

Signing is being set up; the builds published so far are unsigned.

- **What is signed:** only files built from this repository's source code by
  the GitHub Actions workflow in `.github/workflows/ci.yml`: `IptvOsStbEmulator.exe`,
  `IptvOsStbEmulator.dll` and `IptvOs.StbEmulator.Core.dll`, and the release
  package that contains them. Nothing built on a developer's machine is signed.
- **What is not signed by us:** the third-party files listed in
  [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). The .NET runtime and the
  WebView2 files (`Microsoft.Web.WebView2.*.dll`, `WebView2Loader.dll`) keep
  Microsoft's own signatures. `libmpv-2.dll` is the unmodified, unsigned
  upstream LGPL build pinned in `build/libmpv.json`; we do not sign it, it is
  only shipped inside our package.
- **Committers and reviewers:** the repository owner
  [k1meister](https://github.com/k1meister) and collaborators with write access
  to [this repository](https://github.com/k1meister/iptvos-stb-emulator). Some
  changes are prepared by coding agents run by the owner. Every change reaches
  `main` through a pull request that is reviewed before it is merged; changes
  from others come as pull requests from forks.
- **Approvers:** the project owner, [k1meister](https://github.com/k1meister).
  Each signing request is approved by hand.

Privacy policy: [PRIVACY.md](PRIVACY.md).

## Repository layout

```
src/IptvOs.StbEmulator.Core   platform-independent logic: profiles, box API shim
                              (Shim/stb-shim.js), play strings, video layout,
                              remote keys, automation scripts
src/IptvOs.StbEmulator.App    WPF desktop app (Windows only): WebView2, libmpv
tests/IptvOs.StbEmulator.Core.Tests   unit tests (any OS)
tests/shim                    Node tests of the box API script (any OS)
tests/fixtures, tests/e2e     local test portal and end-to-end scripts (CI, Windows)
build/                        pinned libmpv build and its download script
docs/adr/                     architecture decision records
```

See [docs/adr/0001-stack.md](docs/adr/0001-stack.md) for the technical design.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). Please remove or anonymise portal URLs,
MAC addresses and account keys before you attach logs or screenshots.

## Licence

[MIT](LICENSE). Third-party components and their licences are listed in
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
