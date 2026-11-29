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

Test builds, unsigned. See [docs/release-notes](docs/release-notes) for what
works, how to start it past SmartScreen and the known limits.

| Area | State |
|---|---|
| Solution, CI, licence | in place |
| Portal page (WebView2), box API (`gSTB`, `stbEvent`, `stbStorage`, …) | v0.1 |
| Profiles: portal URL, MAC, serial, model, resolution | v0.1 |
| Video (libmpv) under the page, `SetViewport` / `SetPIG` | v0.1 |
| Remote: keyboard map and on-screen remote, F12 DevTools | v0.1 |
| Installer (Setup.exe), updates from GitHub Releases | v0.2 |
| Track selection, timeshift, more model profiles | planned (Phase 2) |
| Signed builds, Microsoft Store | planned (later) |

## Install

Download from [Releases](https://github.com/k1meister/iptvos-stb-emulator/releases):

- **`IptvOsStbEmulator-win-Setup.exe`** (recommended). Installs for your
  Windows user only, into `%LOCALAPPDATA%\IptvOsStbEmulator`, with no
  administrator prompt; adds a desktop and a Start menu shortcut and an
  entry in Settings → Apps to uninstall it. The installed copy updates itself
  (see below).
- `IptvOsStbEmulator-win-Portable.zip`: extract anywhere and start
  `IptvOsStbEmulator.exe`. Does not update itself.
- `SHA256SUMS.txt`: checksums of the files above.

The builds are not code-signed yet, so SmartScreen may warn: **More info** →
**Run anyway**.

**Updates.** An installed copy checks GitHub Releases when it starts and
from Help → **Check for updates**, downloads in the background and shows
"Update ready – Restart now / Later" ("Later" installs it at the next start).
Only stable releases are offered unless you tick Help → **Include
pre-releases**. No token or account is used, and nothing about you or your
portal is sent. There is no update check in `--automation` runs, in the
portable copy or in builds that were not installed with Setup.exe.

**Where your data is.** Profiles: `%APPDATA%\IPTV OS\STB Emulator`
(`profiles.json`, `settings.json`). Browser data and logs:
`%LOCALAPPDATA%\IPTV OS\STB Emulator`. Updates and uninstalling leave both
alone; delete them by hand to remove everything.

## Using it

1. Start **IPTV OS STB Emulator** from the Start menu (or
   `IptvOsStbEmulator.exe` from the portable folder).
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

The installer is made with [Velopack](https://github.com/velopack/velopack)
(`vpk`, pinned in `.config/dotnet-tools.json`) from that folder:

```powershell
./build/pack-velopack.ps1 -Version 0.2.0-dev -PackDir out/app -OutputDir artifacts/velopack -ReleaseNotes docs/release-notes/v0.2.0.md
```

Official builds come only from GitHub Actions. `.github/workflows/ci.yml`
uploads an unsigned zip and `IptvOsStbEmulator-win-Setup.exe` as artefacts on
every run and tests a silent install, start and uninstall of the Setup.exe
(`build/smoke-install.ps1`). `.github/workflows/release.yml` runs when a
maintainer pushes a tag `vX.Y.Z` (draft release) or `vX.Y.Z-beta.N`
(pre-release): the tag must match `<VersionPrefix>` in `Directory.Build.props`
and `docs/release-notes/vX.Y.Z.md` must exist (start from
`docs/release-notes/TEMPLATE.md`). It uploads Setup.exe, the portable zip, the
update packages (`*-full.nupkg`, `*-delta.nupkg`), `releases.win.json` and
`SHA256SUMS.txt` to the GitHub Release.

## Repository layout

```
src/IptvOs.StbEmulator.Core   platform-independent logic: profiles, box API shim
                              (Shim/stb-shim.js), play strings, video layout,
                              remote keys, automation scripts
src/IptvOs.StbEmulator.App    WPF desktop app (Windows only): WebView2, libmpv
tests/IptvOs.StbEmulator.Core.Tests   unit tests (any OS)
tests/shim                    Node tests of the box API script (any OS)
tests/fixtures, tests/e2e     local test portal and end-to-end scripts (CI, Windows)
build/                        pinned libmpv build, Velopack packing, install test
docs/adr/                     architecture decision records
```

See [docs/adr/0001-stack.md](docs/adr/0001-stack.md) for the technical design.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). Please remove or anonymise portal URLs,
MAC addresses and account keys before you attach logs or screenshots.

## Licence

[MIT](LICENSE). Third-party components and their licences are listed in
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
