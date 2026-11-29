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

Early development. Nothing is released yet. The current code is a project
skeleton (Phase 0): the window opens, but no portal or video support is in
place. The first test build (v0.1) is planned next.

| Area | State |
|---|---|
| Solution, CI, licence | in place |
| Portal page (WebView2), box API | planned (v0.1) |
| Video (libmpv) | planned (v0.1) |
| Signed builds, Microsoft Store | planned (later) |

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

To produce the same zip that CI uploads:

```sh
dotnet publish src/IptvOs.StbEmulator.App -c Release -r win-x64 --self-contained -o out/app
```

Official builds come only from the GitHub Actions workflow in
`.github/workflows/ci.yml`; every run uploads an unsigned zip as an artefact.

## Repository layout

```
src/IptvOs.StbEmulator.Core   platform-independent logic (device profile, MAC, …)
src/IptvOs.StbEmulator.App    WPF desktop app (Windows only)
tests/                        unit tests (run on any OS)
docs/adr/                     architecture decision records
```

See [docs/adr/0001-stack.md](docs/adr/0001-stack.md) for the technical design.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). Please remove or anonymise portal URLs,
MAC addresses and account keys before you attach logs or screenshots.

## Licence

[MIT](LICENSE). Third-party components and their licences are listed in
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
