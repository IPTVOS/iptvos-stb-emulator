# CI outside GitHub Actions

The owner's decision of 30 November 2026 (IPT-603): the CI does not depend on
GitHub Actions; it runs on our own machines. The checks are two scripts in
this repository, so the same steps run on our machines, on a contributor's
machine and in GitHub Actions:

| script | where | steps |
|---|---|---|
| `build/ci.sh` | Linux (the agent server), any OS with bash | `sdk` (global.json's SDK is there), `restore` (locked), `build` (Release, `EnableWindowsTargeting`), `test` (.NET unit tests), `shim` (Node tests of the box API script) |
| `build/ci.ps1` | Windows build machine | `tools`, `version`, `libmpv` (pinned, SHA-256 checked), `restore`, `build`, `test`, `shim`, `publish` (win-x64, self-contained), `files` (licences, release notes), `metadata` (product name and version of our files), `fixture` (end-to-end test with the local fixture portal: WebView2 and libmpv), `zip` (unsigned), `installer` (Velopack Setup.exe), `install` (install -> start -> uninstall), `portal` (end-to-end test against the IPTV OS portal, when the machine has a test line) |

Both print one line per step and end with `PASSED in <n>s: ...` or
`FAILED in <n>s: ...`; exit code 0 = all passed, 1 = a step failed. A step
after a failed one is not run (`skip`). The full output of every step goes to
the log (`--log FILE` / `-Log FILE`, default `ci-logs/ci-<time>.log`). This is
the interface of the iptvos repository's local CI (its `docs/local-ci.md`), so
its runner needs only the few changes listed below.

```sh
bash build/ci.sh                     # Linux: about 15 s on the agent server once packages are cached
bash build/ci.sh --log /tmp/ci.log
```

```powershell
./build/ci.ps1                       # Windows: version <VersionPrefix>-local.<commits>
./build/ci.ps1 -Version 0.2.0-beta.3 # the build of a release tag (unsigned, nothing uploaded)
./build/ci.ps1 -NoInstall -NoPortal  # on a developer's PC: without the install test and the portal test
```

`build/ci.ps1` leaves `out\app` (the app), `artifacts\` (the zip,
`velopack\` with Setup.exe and the update packages, `ci-summary.md`,
`ci-result.json`), `e2e\` (fixture and portal test output, redacted),
`smoke\` (install test) and `TestResults\`.

**The install test changes the user profile it runs in:** it installs the app
into `%LocalAppData%\IptvOsStbEmulator`, moves a made-up profile file into
`%AppData%\IPTV OS\STB Emulator` and uninstalls again. It refuses to run when
the app is installed for that user. On your own PC use `-NoInstall`.

## Where it runs

**Linux part – the agent server, status `local-ci`.** The poller of the
iptvos repository (`scripts/ci/poll.sh`, cron every 2 minutes) checks the
head commits of the open pull requests and of `main`, runs `build/ci.sh` in a
worktree of the commit and sets the `local-ci` commit status on GitHub. That
poller lives in the iptvos repository and is changed there, not here. For this
repository it needs:

- the repository `IPTVOS/iptvos-stb-emulator` (it is public: cloning needs no
  token), the branch `main` instead of `rc-prep`;
- the script `bash build/ci.sh` instead of `scripts/ci.sh` (the runner today
  fetches `rc-prep` and runs `scripts/ci.sh`; both are fixed names; start it
  with `bash`, the file is not marked executable in git);
- its own state, logs and lock (another `IPTVOS_CI_HOME`), so the two
  repositories do not share the "one check at a time" slot or the commit list;
- the owner's GitHub token with **Commit statuses: read and write** and
  **Pull requests: read** on this repository as well (the owner enters it; the
  agents never do);
- the .NET SDK of `global.json` (8.0.4xx) and Node.js 20+ on the server.
  Today the SDK is at `/home/paperclip/.dotnet` (not on PATH; `build/ci.sh`
  finds it there, in `$DOTNET_ROOT`, or on PATH).

**Windows part – a Windows build machine, status `local-ci/windows`.** Not
there yet; see below. Until it is, the Windows steps run only in GitHub
Actions.

**GitHub Actions.** `.github/workflows/ci.yml` runs the same two scripts
(`ubuntu-latest`: `build/ci.sh`; `windows-latest`: `build/ci.ps1 -NoPortal`,
then the portal test with `build/e2e.ps1` in its own job). It stays on for
pull requests until the Windows build machine checks every pull request; then
its triggers become `workflow_dispatch` only, as in the iptvos repository.
Actions minutes on GitHub's standard runners cost nothing for a public
repository.

**Release builds stay in GitHub Actions for now.** `.github/workflows/release.yml`
builds, packs and uploads a release from a `v*` tag. Signing with SignPath
Foundation (IPT-561) accepts only builds made on GitHub-hosted runners (its
origin verification). Whether the signed release build may stay there is the
owner's decision (asked by Atlas). Until then `release.yml` is not changed.
`./build/ci.ps1 -Version X.Y.Z[-pre]` makes the same unsigned files on our
machine (without the delta package against the previous release, and without
uploading anything), for example to check a release before the tag.

## The Windows build machine

What it must have. The sizes are a recommendation based on GitHub's standard
Windows runner for public repositories (4 vCPU, 16 GB RAM), on which these
steps run today; they have not been measured on our own machine yet.

| | |
|---|---|
| OS | Windows Server 2022 or 2025 **with Desktop Experience** (not Server Core), or Windows 11 Pro; x64. WPF, WebView2 and the installer's shortcuts need the desktop shell. |
| CPU, memory | 4 vCPU x64, 16 GB RAM (x64 is required: win-x64 app, x86_64 libmpv) |
| Disk | SSD, 100 GB recommended (Windows itself, the SDK, the NuGet cache, a checkout, `out\app` and the packages of each run) |
| GPU | not needed; the video tests run with `--mpv-vo gpu,null` and fall back to mpv's null output |
| Software | PowerShell 7.4+ (`pwsh`), .NET SDK 8.0.4xx (`global.json`: 8.0.400, latest patch), Node.js 20 LTS or newer, Git for Windows, 7-Zip with `7z.exe` on PATH, Microsoft Edge WebView2 Runtime (Evergreen), OpenSSH Server |
| Account | a local user only for the CI (for example `ci`), not an administrator; the app must never be installed for this user by hand (the install test installs and uninstalls it) |
| Session | the CI user is **logged on** (automatic logon after a restart) and the runs start in that session. The end-to-end tests open WPF and WebView2 windows and the install test creates desktop shortcuts; whether this works in a non-interactive session (a service, or a command started over SSH, which runs without a desktop) has not been tried. |
| Network out | HTTPS to github.com and its download servers (checkout, the pinned libmpv archive), api.nuget.org (packages, `vpk`), and for the portal test the IPTV OS test portal |
| Network in | SSH from the agent server only (to start a run and fetch its log) |
| Secrets | only the portal test's test line: user environment variables `E2E_PORTAL_URL` and `E2E_MAC`, set by the owner. No GitHub token is needed on the machine; the agent server sets the commit status. Without them the `portal` step says so and is not run. |
| Updates | Windows Update on (WebView2 and the OS); restarts outside working hours |

A Windows licence is part of the machine's cost; that is the owner's
decision.

How a run gets there is part of the local CI in the iptvos repository (the
poller on the agent server). A way that keeps the desktop session: the CI
user has a scheduled task "run only when the user is logged on" that checks
out the requested commit and runs
`pwsh -File build\ci.ps1 -Log C:\ci\logs\<sha>.log`; the agent server starts
it over SSH (`schtasks /run`), waits for the log's `PASSED`/`FAILED` line and
sets `local-ci/windows`. This has not been built or tried; it is a proposal
for whoever sets up the machine.
