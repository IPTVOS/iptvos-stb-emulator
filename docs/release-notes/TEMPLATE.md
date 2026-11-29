<!--
Release notes template. Copy to docs/release-notes/v<version>.md for a new
release (<version> = VersionPrefix in Directory.Build.props; pre-release tags
such as v<version>-beta.1 use the same file), fill in the sections and keep
the closing part unchanged. The release workflow puts the same text into the
installer, the update feed (shown before users update) and the GitHub
release. No real portal URLs, MAC addresses or customer data.
-->
# IPTV OS STB Emulator <version>

<One or two sentences: who this build is for.>

## Install or update

- New install: download `IptvOsStbEmulator-win-Setup.exe` and run it (no
  administrator rights needed).
- Installed copies update themselves: "Update ready – Restart now / Later".
- Portable: `IptvOsStbEmulator-win-Portable.zip` (does not update itself).
- SHA-256 checksums: `SHA256SUMS.txt`.

## What is new

- …

## Tested

- Automatically on Windows (GitHub Actions): …
- **Not tested yet, please try on your PC:** …

## Known limits

- …

## Requirements

Windows 10 1809 or later (x64) with the Microsoft Edge WebView2 Runtime
(already part of current Windows 10/11).

## Privacy, code signing, uninstalling

- Free code signing provided by [SignPath.io](https://about.signpath.io),
  certificate by [SignPath Foundation](https://signpath.org). See the
  [code signing policy](https://github.com/k1meister/iptvos-stb-emulator#code-signing-policy).
  <Remove this item while the build is still unsigned.>
- Privacy policy: [PRIVACY.md](https://github.com/k1meister/iptvos-stb-emulator/blob/main/PRIVACY.md)
  (no telemetry; the app connects to the portal you enter and, when installed
  with Setup.exe, to GitHub to look for updates).
- To remove the app, see
  [Uninstalling](https://github.com/k1meister/iptvos-stb-emulator#uninstalling).

Not affiliated with Infomir. MAG is a trademark of Infomir.
