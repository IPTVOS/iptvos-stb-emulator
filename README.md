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

Test builds, unsigned (see [Code signing policy](#code-signing-policy)). See
[docs/release-notes](docs/release-notes) for what works, how to start it past
SmartScreen and the known limits.

| Area | State |
|---|---|
| Solution, CI, licence | in place |
| Portal page (WebView2), box API (`gSTB`, `stbEvent`, `stbStorage`, …) | v0.1 |
| Profiles: portal URL, MAC, serial, model, resolution | v0.1 |
| Video (libmpv) under the page, `SetViewport` / `SetPIG` | v0.1 |
| Remote: keyboard map and on-screen remote, F12 DevTools (developer mode) | v0.1 |
| Box screen only; toolbar in developer mode, full screen | v0.1.1 |
| Installer (Setup.exe), updates from GitHub Releases | v0.2 |
| Settings window: several profiles, device (MAG) settings, updates, app icon | v0.2 |
| Track selection, timeshift, more model profiles | planned (Phase 2) |
| Signed builds, Microsoft Store | planned (later) |

## Install

Download from [Releases](https://github.com/IPTVOS/iptvos-stb-emulator/releases):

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
when you choose **Settings → Updates → Check for updates** (also in the title
bar menu), downloads in the background and offers **Restart and update**
(in the settings) or "Update ready – Restart now / Later" above the box screen
("Later" installs it at the next start). Only stable releases are offered
unless you turn on **Get pre-releases** in Settings → Updates. No token or
account is used, and nothing about you or your portal is sent. There is no
update check in `--automation` runs, in the portable copy or in builds that
were not installed with Setup.exe.

**Where your data is.** Profiles: `%APPDATA%\IPTV OS\STB Emulator`
(`profiles.json`, `settings.json`). Browser data and logs:
`%LOCALAPPDATA%\IPTV OS\STB Emulator`. Updates and uninstalling leave both
alone; delete them by hand to remove everything.

## Using it

1. Start **IPTV OS STB Emulator** from the Start menu (or
   `IptvOsStbEmulator.exe` from the portable folder). The first start opens
   the **Settings**.
2. On **Portal**, enter the portal URL your provider gave you. On **Device**,
   a random MAC address (`00:1A:79:…`) is filled in; change it to the one your
   provider registered, and choose the model.
3. **Save and open**. The keyboard is the remote control.

**Settings** (Ctrl+Shift+S, or right-click the title bar → Settings):

| Page | What you set |
|---|---|
| Profiles | several boxes, each with its own portal, MAC and portal data; new, duplicate, delete, switch |
| Portal | profile name, portal URL |
| Device | model, MAC address (random, copy), serial number, language, time zone, user agent |
| Video and screen | the box screen resolution; start in full screen |
| Remote control | the keyboard keys of the remote and the window's own keys |
| Updates | version, check for updates, restart and update, check on start, pre-releases |
| About | version, licence, links |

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

The installer is made with [Velopack](https://github.com/velopack/velopack)
(`vpk`, pinned in `.config/dotnet-tools.json`) from that folder:

```powershell
./build/pack-velopack.ps1 -Version 0.2.0-dev -PackDir out/app -OutputDir artifacts/velopack -ReleaseNotes docs/release-notes/v0.2.0.md
```

The CI runs in GitHub Actions and is two scripts that also run on any
machine ([docs/ci.md](docs/ci.md)): `build/ci.sh` (Linux: restore, build, unit
and shim tests) and `build/ci.ps1` (Windows: also publish, the end-to-end
tests, the unsigned zip, `IptvOsStbEmulator-win-Setup.exe`, the check that our
files carry the product name and version, and a silent install, start and
uninstall of the Setup.exe with `build/smoke-install.ps1`).
`.github/workflows/ci.yml` runs both and uploads the zip and Setup.exe as
artefacts. A `v*` tag builds that version without the CI suffix; the tag must
match `VersionPrefix` in `Directory.Build.props`. Release builds come only
from GitHub Actions.
`.github/workflows/release.yml` runs when a maintainer pushes a tag `vX.Y.Z`
(draft release) or `vX.Y.Z-beta.N` (pre-release): `docs/release-notes/vX.Y.Z.md`
must exist (start from `docs/release-notes/TEMPLATE.md`). It uploads Setup.exe,
the portable zip, the update packages (`*-full.nupkg`, `*-delta.nupkg`),
`releases.win.json` and `SHA256SUMS.txt` to the GitHub Release.

## Uninstalling

**Installed with Setup.exe:** Windows **Settings → Apps → Installed apps →
IPTV OS STB Emulator → Uninstall**. This removes the app from
`%LOCALAPPDATA%\IptvOsStbEmulator`, its shortcuts and its uninstall entry.

**Portable zip or the plain CI zip:** close the emulator and delete the
folder you extracted it to.

Either way your settings stay, so a reinstall finds them again. To remove them
as well, delete `%APPDATA%\IPTV OS\STB Emulator` (profiles, settings) and
`%LOCALAPPDATA%\IPTV OS\STB Emulator` (browser data such as cookies and
portal storage, logs; also where 0.1.x kept the profiles). Paste the path into
the Explorer address bar. Delete the `IPTV OS` folders if nothing else is in
them.

Apart from the per-user uninstall entry that Setup.exe adds (and removes), the
app writes nothing to the registry and adds no services, scheduled tasks or
start-up entries.

## Privacy

The app connects to the portal you enter (and the servers that portal loads
content and streams from), sending the MAC, serial and model of your profile
the way a MAG box does. A copy installed with Setup.exe also asks GitHub
(`api.github.com`, and GitHub's download servers when there is an update) for
new releases of this project, at start and when you choose Check for updates
in Settings → Updates; it sends no account, token or data about you or your
portal, and you can turn it off (Settings → Updates → Check for updates when
the app starts). No telemetry, no data to IPTV OS. Details:
[PRIVACY.md](PRIVACY.md).

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io),
certificate by [SignPath Foundation](https://signpath.org).

Signing is being set up; the builds published so far are unsigned.

- **What is signed:** only files built from this repository's source code by
  the GitHub Actions workflows in `.github/workflows/` (`ci.yml`,
  `release.yml`): `IptvOsStbEmulator.exe`, `IptvOsStbEmulator.dll` and
  `IptvOs.StbEmulator.Core.dll`, and the release package that contains them.
  Nothing built on a developer's machine is signed.
- **What is not signed by us:** the third-party files listed in
  [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). The .NET runtime and the
  WebView2 files (`Microsoft.Web.WebView2.*.dll`, `WebView2Loader.dll`) keep
  Microsoft's own signatures. `libmpv-2.dll` is the unmodified, unsigned
  upstream LGPL build pinned in `build/libmpv.json`; we do not sign it, it is
  only shipped inside our package. `Update.exe` and the Setup.exe stub are
  Velopack's (MIT); whether the installer is signed is decided when signing
  is set up.
- **Committers and reviewers:** the project owner
  [k1meister](https://github.com/k1meister), owner of the
  [IPTVOS](https://github.com/IPTVOS) organization, and collaborators with write access
  to [this repository](https://github.com/IPTVOS/iptvos-stb-emulator). Some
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
build/                        CI scripts (ci.sh, ci.ps1, e2e.ps1), pinned libmpv build,
                              Velopack packing, install test,
                              app icon (BrandIcon.cs, drawn at build time)
docs/adr/                     architecture decision records
docs/ci.md                    the CI: scripts, GitHub Actions, our CI server
```

See [docs/adr/0001-stack.md](docs/adr/0001-stack.md) for the technical design.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). Please remove or anonymise portal URLs,
MAC addresses and account keys before you attach logs or screenshots.

## Licence

[MIT](LICENSE). Third-party components and their licences are listed in
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

The IPTV OS name and logo (the app icon, drawn by `build/BrandIcon.cs`, and the
mark in the settings window) belong to IPTV OS and are not covered by the MIT
licence. Forks should use their own name and icon.
