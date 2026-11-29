# Third-party notices

IPTV OS STB Emulator is licensed under the MIT licence (see `LICENSE`). It
ships with, or will ship with, the components below. Each keeps its own
licence.

## Included in current builds

### .NET runtime and Windows Desktop (WPF)

- Used for: the application runtime. CI builds are self-contained, so the
  runtime is copied next to the executable.
- Licence: MIT, with further notices for components inside the runtime.
- Source and notices: <https://github.com/dotnet/runtime>,
  <https://github.com/dotnet/wpf>,
  <https://github.com/dotnet/runtime/blob/main/THIRD-PARTY-NOTICES.TXT>

## Planned (not yet included)

These are listed now so the licensing model is clear before they are added.
When a component is added, this file is updated in the same pull request with
the exact version, licence text and source link.

### libmpv (mpv)

- Used for: video playback.
- Licence: **LGPL-2.1-or-later**. Only an LGPL build of mpv is shipped (mpv
  built with `-Dgpl=false`). GPL builds of libmpv are not distributed with
  this project.
- How it is shipped: as an unmodified, separate dynamic library
  (`libmpv-2.dll`) next to the executable, loaded at run time. You may replace
  it with your own build of the same API version.
- Source: <https://github.com/mpv-player/mpv>. Each release will name the
  exact mpv commit/version and link the corresponding source archive.

### FFmpeg (inside libmpv)

- Used for: demuxing and decoding, as part of libmpv.
- Licence: **LGPL-2.1-or-later** (built without `--enable-gpl` and
  `--enable-nonfree`).
- Source: <https://ffmpeg.org/download.html>. Each release will name the exact
  version and link the corresponding source archive.

### Microsoft Edge WebView2

- Used for: rendering the portal page.
- The WebView2 SDK (`Microsoft.Web.WebView2` NuGet package) is referenced at
  build time; its licence is copied here when the package is added. The
  WebView2 Runtime itself is part of Windows (or installed by Microsoft's
  installer) and is not redistributed by this project.
