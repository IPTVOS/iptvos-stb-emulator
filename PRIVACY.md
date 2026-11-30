# Privacy policy

IPTV OS STB Emulator does not send any information to other networked systems
unless the user asks for it: it connects to the portal the user enters. The
only connection it makes on its own is the update check of a copy installed
with Setup.exe, which asks GitHub whether there is a new release of this
project; it sends nothing about the user and can be turned off.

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

**To GitHub, to look for updates (installed copies only).** A copy installed
with `IptvOsStbEmulator-win-Setup.exe` asks GitHub for the list of releases of
<https://github.com/k1meister/iptvos-stb-emulator> when it starts and when you
choose **Check for updates** in Settings → Updates or in the title bar menu
(right-click the title bar). If there is a newer release, it downloads the
update package from GitHub's download servers. These are plain HTTPS requests to
`api.github.com` and GitHub's file servers, without an account or token;
like any web request they show GitHub your IP address. No profile data
(portal URL, MAC, serial), no usage data and no identifier is sent.
GitHub's handling of these requests is described in the
[GitHub Privacy Statement](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement).
**Check for updates when the app starts** in Settings → Updates turns the
automatic check off. The portable zip, the plain zip from CI and automation
runs (`--automation`) never check for updates.

**Nothing else.** The app has no telemetry, no analytics, no crash reporting
and no accounts. It sends no data to IPTV OS or to the developers of this
project.

The **Made with IPTV OS** link in the window and the links in Settings →
About and Updates (iptv-os.com, this project on GitHub) open in your default
browser, and only when you click them.

## What is stored on your PC

Everything stays in your Windows user profile. Settings are in
`%APPDATA%\IPTV OS\STB Emulator` (0.1.x kept `profiles.json` in the
`%LOCALAPPDATA%` folder below; it is moved on the first start):

| Path | Contents |
|---|---|
| `profiles.json` | your profiles: name, portal URL, MAC, serial, model, resolution, language, time zone, user agent |
| `settings.json` | whether to check for updates on start, whether to include pre-releases, whether to start in full screen |

Browser data and logs are in `%LOCALAPPDATA%\IPTV OS\STB Emulator`:

| Path | Contents |
|---|---|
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
- **Velopack** installs, updates and uninstalls the app. It has no telemetry;
  it only makes the update requests to GitHub described above, and writes a
  local log of its install and update steps.

Other components are listed in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

## Contact

Questions about this policy: open an issue at
<https://github.com/k1meister/iptvos-stb-emulator/issues>.
