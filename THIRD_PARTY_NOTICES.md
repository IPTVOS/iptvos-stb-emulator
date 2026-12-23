# Third-party notices

IPTV OS STB Emulator is licensed under the MIT licence (see `LICENSE`). It
ships with the components below. Each keeps its own licence; licence texts
are in the `licenses` folder of the build.

None of these files is signed by this project (see "Code signing policy" in
`README.md`): Microsoft's files keep Microsoft's signatures, and
`libmpv-2.dll` is shipped unsigned, as published upstream.

## .NET runtime and Windows Desktop (WPF)

- Used for: the application runtime. CI builds are self-contained, so the
  runtime is copied next to the executable.
- Licence: MIT, with further notices for components inside the runtime.
- Source and notices: <https://github.com/dotnet/runtime>,
  <https://github.com/dotnet/wpf>,
  <https://github.com/dotnet/runtime/blob/main/THIRD-PARTY-NOTICES.TXT>

## Microsoft Edge WebView2 SDK

- Used for: rendering the portal page (`Microsoft.Web.WebView2` NuGet
  package, version 1.0.4370.26: `Microsoft.Web.WebView2.Core.dll`,
  `WebView2Loader.dll`).
- Licence: BSD-3-Clause-style licence by Microsoft, text in
  `licenses/Microsoft.Web.WebView2-LICENSE.txt`.
- The WebView2 Runtime itself is part of Windows (or installed by Microsoft's
  installer) and is not redistributed by this project.

## libmpv (mpv)

- Used for: video playback (`gSTB.Play`).
- Licence: **LGPL-2.1-or-later**, text in `licenses/LGPL-2.1.txt`. Only an LGPL
  build of mpv is shipped (mpv built with `-Dgpl=false`, FFmpeg without
  `--enable-gpl` / `--enable-nonfree`, as published by the builder below under
  the name `mpv-dev-lgpl-…`). GPL builds of libmpv are not distributed with
  this project.
- How it is shipped: as an unmodified, separate dynamic library
  (`libmpv-2.dll`) next to the executable, loaded at run time. You may replace
  it with your own build of the same API version (client API 2.x).
- Exact build: pinned in `build/libmpv.json` (archive URL and SHA-256). Current
  pin: `mpv-dev-lgpl-x86_64-20261129-git-6a98198312.7z` from
  <https://github.com/zhongfly/mpv-winbuild> (build scripts: MIT), mpv commit
  `6a98198312`.
- Source: mpv at that commit, <https://github.com/mpv-player/mpv/tree/6a98198312>;
  the build configuration and the versions of the bundled libraries are in the
  builder's repository and its release for that date. The mpv and FFmpeg
  versions in use are written to the log at start-up (`video engine: …`).
- The builder keeps nightly releases for about 30 days. Before a release is
  published, the archive, the builder's build configuration for it and the
  source archives of mpv and FFmpeg at the versions used are mirrored next to
  our release, so the source offer stays valid after the builder deletes the
  nightly.

## FFmpeg and other libraries inside libmpv

- Used for: demuxing and decoding, as part of `libmpv-2.dll`.
- Licence: **LGPL-2.1-or-later** (built without `--enable-gpl` and
  `--enable-nonfree`), plus the permissive licences of the other libraries
  linked into that build.
- Source: <https://ffmpeg.org/download.html> and the builder's repository
  above, which lists each library and version of the build.

## Velopack

- Used for: the installer (`IptvOsStbEmulator-win-Setup.exe`), updates from
  GitHub Releases and the uninstaller (`Velopack` NuGet package, version
  1.2.161: `Velopack.dll`; `Update.exe` and the Setup.exe stub added by the
  `vpk` tool of the same version).
- Licence: MIT, text in `licenses/Velopack-LICENSE.txt`.
- Source: <https://github.com/velopack/velopack> (the licences of the
  libraries built into `Update.exe` are listed in that repository).
