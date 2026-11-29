# Privacy policy

IPTV OS STB Emulator does not send any information to other networked systems
unless the user asks for it: it connects to the portal the user enters, and to
nothing else on its own.

This file describes the app as built from this repository. If a change makes
the app send something new, this file is updated in the same pull request.

## What the app sends, and to whom

**To the portal you enter, and the servers that portal sends the box to.**
When you open a profile, the app loads the portal URL from that profile in an
embedded browser (Microsoft Edge WebView2), the way a MAG set-top box does.
Like a box, it identifies itself to the portal with the values in the profile:

- the `mac`, `stb_lang` (language) and `timezone` cookies, set for the portal's
  host;
- a box user agent (model and firmware string of the chosen model, or the one
  you entered);
- the MAC address, serial number, model, firmware strings, language, time zone
  and screen resolution, which the portal page can read through the box API
  (`gSTB`) and usually sends in its own requests.

The portal page then decides what else is loaded: its scripts, images and
other web content, and the streams it asks the box to play. Streams are
opened by the video engine (libmpv) with the same user agent. Which servers
these are, and what they do with the requests, is up to the portal and your
provider; their privacy policies apply.

**Nothing else.** The app has no telemetry, no analytics, no crash reporting
and no accounts. It sends no data to IPTV OS or to the developers of this
project. It does not check for updates (there is no update check in this
version).

The **Made with IPTV OS** link in the window opens <https://iptv-os.com> in
your default browser, and only when you click it.

## What is stored on your PC

Everything stays in your Windows user profile, in
`%LOCALAPPDATA%\IPTV OS\STB Emulator`:

| Path | Contents |
|---|---|
| `profiles.json` | your profiles: name, portal URL, MAC, serial, model, resolution, language, time zone, user agent |
| `browser\<profile>` | the embedded browser's data for that profile: cookies, local storage (including `stbStorage`), cache |
| `logs\app.log` | log of the last run; the profile's portal URL and serial, portal keys, stream credentials and the last three bytes of MAC addresses are masked |

Nothing from these files is uploaded. If you attach a log to a bug report,
check it first; see [CONTRIBUTING.md](CONTRIBUTING.md). To delete all of it,
see [Uninstalling](README.md#uninstalling).

## Third-party components

- **Microsoft Edge WebView2 Runtime** (part of Windows) renders the portal.
  It is a Microsoft component. The app does not turn off Microsoft Defender
  SmartScreen, which WebView2 uses by default to check the pages it opens.
  Microsoft's handling of this data is described in the
  [Microsoft Privacy Statement](https://privacy.microsoft.com/privacystatement)
  and the [WebView2 data and privacy](https://learn.microsoft.com/microsoft-edge/webview2/concepts/data-privacy)
  page, and follows your Windows diagnostic data settings.
- **libmpv** plays the streams the portal asks for. It has no telemetry; it
  only connects to the stream addresses it is given.

Other components are listed in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

## Contact

Questions about this policy: open an issue at
<https://github.com/k1meister/iptvos-stb-emulator/issues>.
