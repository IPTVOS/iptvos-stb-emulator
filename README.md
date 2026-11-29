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

Test build (v0.1, unsigned). See
[docs/release-notes/v0.1.0.md](docs/release-notes/v0.1.0.md) for what works,
how to start it past SmartScreen and the known limits.

| Area | State |
|---|---|
| Solution, CI, licence | in place |
| Portal page (WebView2), box API (`gSTB`, `stbEvent`, `stbStorage`, …) | v0.1 |
| Profiles: portal URL, MAC, serial, model, resolution | v0.1 |
| Video (libmpv) under the page, `SetViewport` / `SetPIG` | v0.1 |
| Remote: keyboard map and on-screen remote, F12 DevTools | v0.1 |
| Track selection, timeshift, more model profiles | planned (Phase 2) |
| Signed builds, Microsoft Store | planned (later) |

## Using it

1. Extract the zip and start `IptvOsStbEmulator.exe`.
2. In **Settings**, enter the portal URL your provider gave you. A random MAC
   address (`00:1A:79:…`) is filled in; change it to the one your provider
   registered. Choose the model.
3. **Save and open**. Use the keyboard or **Remote** like a remote control.

Keys: arrows, Enter = OK, Backspace = Back, Esc = Exit, digits,
PageUp/PageDown, Tab / Shift+Tab = channel +/−, F1–F4 = red/green/yellow/blue,
F11 = Menu, Alt+R = play/pause, Alt+S = stop, Alt+Y = info, Alt+B / Alt+F =
rewind / forward, F12 = developer tools.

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
