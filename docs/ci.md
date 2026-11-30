# CI

**Where it runs (the owner's decision of 30 November 2026, IPT-595):** the
Windows build, the tests and the signed release build run in GitHub Actions on
GitHub-hosted runners. Code signing with SignPath Foundation requires builds
made there (its origin verification), and GitHub's hosted runners cost nothing
for this public repository. There is no Windows build machine of our own.
The Linux part may also run on our own CI server (optional, see below).

The checks are scripts in this repository, so the same steps run in GitHub
Actions, on our CI server and on a contributor's machine:

| script | where | steps |
|---|---|---|
| `build/ci.sh` | Linux (GitHub's `ubuntu-latest`, our agent server), any OS with bash | `sdk` (global.json's SDK is there), `restore` (locked), `build` (Release, `EnableWindowsTargeting`), `test` (.NET unit tests), `shim` (Node tests of the box API script) |
| `build/ci.ps1` | Windows (GitHub's `windows-latest`, a contributor's PC) | `tools`, `version`, `libmpv` (pinned, SHA-256 checked), `restore`, `build`, `test`, `shim`, `publish` (win-x64, self-contained), `files` (licences, release notes), `metadata` (product name and version of our files), `fixture` (end-to-end test with the local fixture portal: WebView2 and libmpv), `zip` (unsigned), `installer` (Velopack Setup.exe), `install` (install -> start -> uninstall), `portal` (end-to-end test against the IPTV OS portal, when `E2E_PORTAL_URL` and `E2E_MAC` are set) |
| `build/e2e.ps1` | Windows | one end-to-end test of the built app (used by `ci.ps1` and by the portal job of `ci.yml`) |

Both CI scripts print one line per step and end with `PASSED in <n>s: ...` or
`FAILED in <n>s: ...`; exit code 0 = all passed, 1 = a step failed. A step
after a failed one is not run (`skip`). The full output of every step goes to
the log (`--log FILE` / `-Log FILE`, default `ci-logs/ci-<time>.log`).

```sh
bash build/ci.sh                     # Linux: about 15 s on the agent server once packages are cached
bash build/ci.sh --log /tmp/ci.log
```

```powershell
./build/ci.ps1                       # Windows: version <VersionPrefix>-local.<commits>
./build/ci.ps1 -Version 0.2.0-beta.3 # the build of a release tag (unsigned, nothing uploaded)
./build/ci.ps1 -NoInstall -NoPortal  # on a developer's PC: without the install test and the portal test
```

Parameters of `build/ci.ps1` are taken by name only. To pass them from a
variable, splat a hashtable (`$a = @{ VersionSuffix = 'ci.7' }; ./build/ci.ps1 @a`),
not an array.

`build/ci.ps1` leaves `out\app` (the app), `artifacts\` (the zip,
`velopack\` with Setup.exe and the update packages, `ci-summary.md`,
`ci-result.json`), `e2e\` (fixture and portal test output, redacted),
`smoke\` (install test) and `TestResults\`.

**The install test changes the user profile it runs in:** it installs the app
into `%LocalAppData%\IptvOsStbEmulator`, moves a made-up profile file into
`%AppData%\IPTV OS\STB Emulator` and uninstalls again. It refuses to run when
the app is installed for that user. On your own PC use `-NoInstall`.

## GitHub Actions

- `.github/workflows/ci.yml`, on every pull request, on `main` and on `v*`
  tags: `ubuntu-latest` runs `bash build/ci.sh`; `windows-latest` runs
  `build/ci.ps1 -NoPortal` (version `<VersionPrefix>-ci.<run>`, or the tag's
  version) and uploads the zip, Setup.exe, the CI log and the test output;
  then the portal job runs `build/e2e.ps1` against the IPTV OS portal when the
  repository secrets `E2E_PORTAL_URL` and `E2E_MAC` are set. The step summary
  shows `artifacts/ci-summary.md`.
- `.github/workflows/release.yml`, on a `v*` tag: builds, tests, packs and
  uploads the release; the SignPath signing steps are in it, disabled until
  signing is set up (IPT-561).

## Our own CI server (optional)

The iptvos repository's local CI (its `docs/local-ci.md`: `scripts/ci/poll.sh`
on the agent server, the `local-ci` commit status) may also check this
repository with `bash build/ci.sh`; the script has the same interface as its
`scripts/ci.sh`. That poller lives in the iptvos repository and is changed
there. It would need: the repository `IPTVOS/iptvos-stb-emulator` and the
branch `main` (instead of `rc-prep`), the script `bash build/ci.sh` (the file
is not marked executable in git), its own state and lock, and the owner's
token with commit status rights on this repository. The .NET SDK on the agent
server is at `/home/paperclip/.dotnet`; `build/ci.sh` finds it there, in
`$DOTNET_ROOT`, or on PATH.
