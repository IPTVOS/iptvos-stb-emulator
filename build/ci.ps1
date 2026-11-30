<#
  The whole CI of the app on Windows (docs/ci.md): the steps of the Windows
  job of .github/workflows/ci.yml as one script, also for a developer's PC. The
  Linux part alone is build/ci.sh.

    ./build/ci.ps1                          a CI build: <VersionPrefix>-local.<commits>
    ./build/ci.ps1 -Log C:\ci\logs\x.log    the full log there (default: ci-logs\ci-<time>.log)
    ./build/ci.ps1 -Version 0.2.0-beta.3    the build of a release tag (unsigned, nothing uploaded)
    ./build/ci.ps1 -NoInstall               without the install test (it installs into
                                            and uninstalls from this user's profile)
    ./build/ci.ps1 -NoPortal                without the IPTV OS portal test

  Steps: tools, version, libmpv (pinned, SHA-256 checked), restore (locked),
  build, the .NET tests, the box API shim's Node tests, publish (win-x64,
  self-contained), licences and release notes, file metadata, the local
  fixture portal end-to-end test, the unsigned zip, the Velopack installer,
  install -> start -> uninstall, and the IPTV OS portal end-to-end test when
  E2E_PORTAL_URL and E2E_MAC are set (a test line; otherwise the step says
  so and is not run).

  Prints one line per step, then "PASSED in <n>s: ..." or "FAILED in <n>s: ..."
  (the same as build/ci.sh and the iptvos repository's local CI); exit code
  0 = all passed, 1 = a step failed. A step after a failed one is not run.
  What it made: out\app, artifacts\ (zip, velopack\, ci-summary.md,
  ci-result.json), e2e\, smoke\, TestResults\.

  Needs PowerShell 7.4+, the .NET SDK of global.json, Node.js 20+, Git, 7-Zip
  (7z on PATH) and the WebView2 runtime; see docs/ci.md.
#>
# Parameters only by name: a stray value must not end up in -Version.
[CmdletBinding(PositionalBinding = $false)]
param(
    [string] $Log,
    # A release tag's version (vMAJOR.MINOR.PATCH[-PRERELEASE] without the v);
    # it must match VersionPrefix in Directory.Build.props.
    [string] $Version,
    # The pre-release part of a CI build; default local.<number of commits>.
    [string] $VersionSuffix,
    [switch] $NoInstall,
    [switch] $NoPortal,
    # Also show every step's output (GitHub Actions does; the log has it anyway).
    [switch] $ShowOutput
)

$ErrorActionPreference = 'Stop'
# A native command that exits non-zero throws (PowerShell 7.3+).
$PSNativeCommandUseErrorActionPreference = $true
if ($PSVersionTable.PSVersion -lt [version]'7.4') { throw "PowerShell 7.4 or newer is needed (this is $($PSVersionTable.PSVersion))" }

$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
# Directory.Build.props: a CI build (deterministic paths, locked restore)
$env:IPTVOS_CI = 'true'
# In GitHub Actions the workflow shows artifacts/ci-summary.md; the scripts
# called here would add a second copy of their part.
Remove-Item Env:GITHUB_STEP_SUMMARY -ErrorAction SilentlyContinue

if (-not $Log) { $Log = Join-Path 'ci-logs' ("ci-" + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.log') }
New-Item -ItemType Directory -Force (Split-Path -Parent ([IO.Path]::GetFullPath($Log))) | Out-Null
$Log = [IO.Path]::GetFullPath($Log)
Set-Content -Path $Log -Value $null
$tmp = Join-Path ([IO.Path]::GetTempPath()) ('stb-ci-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
New-Item -ItemType Directory -Force $tmp | Out-Null
New-Item -ItemType Directory -Force artifacts | Out-Null

$script:passed = @()
$script:failed = @()
$script:summary = @()
$start = [Diagnostics.Stopwatch]::StartNew()

# Step NAME { ... }: runs the block after the steps before it passed; one line
# on the screen, the block's output into the log (its last lines on the screen
# when it failed). A step fails when the block throws or a command exits non-zero.
function Step([string] $Name, [scriptblock] $Body) {
    if ($script:failed) { Skip $Name 'the steps above failed'; return }
    $out = Join-Path $tmp "$Name.out"
    $t = [Diagnostics.Stopwatch]::StartNew()
    $ok = $true
    try {
        if ($ShowOutput) { & $Body *>&1 | Tee-Object -FilePath $out | Out-Host }
        else { & $Body *>&1 | Out-File -FilePath $out -Encoding utf8 }
    } catch {
        $ok = $false
        ($_ | Out-String) | Add-Content $out
    }
    $secs = [int]$t.Elapsed.TotalSeconds
    Add-Content $Log "===== $Name ($(if ($ok) { 'ok' } else { 'failed' }), ${secs}s)"
    if (Test-Path $out) { Get-Content $out | Add-Content $Log }
    Add-Content $Log ''
    if ($ok) {
        $script:passed += $Name
        $line = 'ok    {0,-10} {1,4}s' -f $Name, $secs
        $line
    } else {
        $script:failed += $Name
        $line = 'FAIL  {0,-10} {1,4}s' -f $Name, $secs
        $line
        if (Test-Path $out) { Get-Content $out -Tail 15 | ForEach-Object { "      | $_" } }
    }
    $script:summary += "- $line"
}

# Skip NAME REASON: a step that is not run (the reason on the screen and in the summary)
function Skip([string] $Name, [string] $Reason) {
    if ($script:failed) { $Reason = 'the steps above failed' }
    $line = 'skip  {0,-10} {1}' -f $Name, $Reason
    $line; Add-Content $Log $line; $script:summary += "- $line"
}

function Need([string[]] $Tools) {
    foreach ($t in $Tools) {
        if (-not (Get-Command $t -ErrorAction SilentlyContinue)) { throw "missing tool: $t (docs/ci.md)" }
    }
}

$app = Join-Path $root 'out\app'
$exe = Join-Path $app 'IptvOsStbEmulator.exe'
$state = @{ version = $null; notes = $null; zip = $null; setup = $null }

Step tools {
    if (-not $IsWindows) { throw 'build/ci.ps1 needs Windows (the Linux part is build/ci.sh)' }
    Need dotnet, node, git, 7z
    "pwsh $($PSVersionTable.PSVersion)"
    "dotnet $(dotnet --version)"
    "node $(node --version)"
    git --version
    "Windows $([Environment]::OSVersion.Version)"
    $wv2 = Get-ItemProperty 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'HKCU:\SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}' -ErrorAction SilentlyContinue |
        Select-Object -First 1
    # Not fatal here: the end-to-end steps show whether WebView2 works.
    if ($wv2) { "WebView2 $($wv2.pv)" } else { 'WebView2: not found in the registry; the end-to-end tests need it (docs/ci.md)' }
}

Step version {
    $prefix = dotnet msbuild src/IptvOs.StbEmulator.App -getProperty:VersionPrefix
    if (-not $prefix) { throw 'could not read VersionPrefix' }
    if ($Version) {
        # Same rules as release.yml and ReleaseVersion.TryParseTag (src/IptvOs.StbEmulator.Core/Updates).
        if ("v$Version" -cnotmatch '^v(0|[1-9][0-9]{0,8})\.(0|[1-9][0-9]{0,8})\.(0|[1-9][0-9]{0,8})(-[0-9A-Za-z-]+(\.[0-9A-Za-z-]+)*)?$') {
            throw "version '$Version' is not MAJOR.MINOR.PATCH or MAJOR.MINOR.PATCH-PRERELEASE"
        }
        if (($Version.Split('-', 2) | Select-Object -Skip 1) -match '(^|\.)0[0-9]+(\.|$)') { throw 'numeric pre-release parts must not start with 0' }
        if ($Version.Split('-')[0] -ne $prefix) { throw "version $Version does not match <VersionPrefix>$prefix</VersionPrefix> in Directory.Build.props" }
        $state.version = $Version
    } else {
        $suffix = $VersionSuffix
        if (-not $suffix) { $suffix = "local.$(git rev-list --count HEAD)" }
        $state.version = "$prefix-$suffix"
    }
    $state.notes = "docs/release-notes/v$prefix.md"
    if (-not (Test-Path $state.notes)) { throw "$($state.notes) is missing (copy docs/release-notes/TEMPLATE.md)" }
    "version $($state.version), commit $(git rev-parse HEAD), notes $($state.notes)"
}
# -p:Version for a release (exactly the tag), -p:VersionSuffix for a CI build
function VersionArg {
    if ($Version) { "-p:Version=$Version" } else { "-p:VersionSuffix=$($state.version.Substring($state.version.IndexOf('-') + 1))" }
}

Step libmpv { ./build/fetch-libmpv.ps1 }

Step restore { dotnet restore --locked-mode }

Step build { dotnet build -c Release --no-restore (VersionArg) }

Step test { dotnet test -c Release --no-build --logger trx --results-directory TestResults }

Step shim { node --test tests/shim/stb-shim.test.mjs }

Step publish {
    if (Test-Path $app) { Remove-Item $app -Recurse -Force }
    dotnet publish src/IptvOs.StbEmulator.App -c Release -r win-x64 --self-contained (VersionArg) -o $app
}

Step files {
    if (-not (Test-Path (Join-Path $app 'libmpv-2.dll'))) { throw 'libmpv-2.dll is missing from the publish folder' }
    Copy-Item LICENSE, THIRD_PARTY_NOTICES.md, README.md, PRIVACY.md $app
    Copy-Item $state.notes (Join-Path $app 'RELEASE-NOTES.md')
    Copy-Item licenses (Join-Path $app 'licenses') -Recurse
}

Step metadata {
    # Our own files carry the product name and this build's version
    # (SignPath signs only files whose metadata is set).
    $v = $state.version
    $prefix = $v.Split('-')[0]
    $bad = @()
    foreach ($name in 'IptvOsStbEmulator.exe', 'IptvOsStbEmulator.dll', 'IptvOs.StbEmulator.Core.dll') {
        $info = (Get-Item (Join-Path $app $name)).VersionInfo
        "$name`t$($info.ProductName)`t$($info.ProductVersion)`t$($info.FileVersion)`t$($info.CompanyName)"
        if ($info.ProductName -ne 'IPTV OS STB Emulator') { $bad += "$name ProductName '$($info.ProductName)'" }
        if ($info.ProductVersion.Split('+')[0] -ne $v) { $bad += "$name ProductVersion '$($info.ProductVersion)', expected $v" }
        if ($info.FileVersion -ne "$prefix.0") { $bad += "$name FileVersion '$($info.FileVersion)', expected $prefix.0" }
    }
    if ($bad) { throw ("file metadata is wrong:`n" + ($bad -join "`n")) }
}

Step fixture {
    if (Test-Path e2e/fixture) { Remove-Item e2e/fixture -Recurse -Force }
    ./build/e2e.ps1 -Exe $exe -Fixture tests/fixtures/portal -Automation tests/e2e/fixture.json `
        -OutputDir e2e/fixture -Title 'End-to-end: local fixture portal' -UserData (Join-Path $tmp 'wv2-fixture')
}

Step zip {
    $name = "IptvOsStbEmulator-$($state.version)-win-x64-unsigned.zip"
    $state.zip = Join-Path 'artifacts' $name
    if (Test-Path $state.zip) { Remove-Item $state.zip -Force }
    Compress-Archive -Path (Join-Path $app '*') -DestinationPath $state.zip
    "$name  SHA-256 $((Get-FileHash $state.zip -Algorithm SHA256).Hash.ToLowerInvariant())"
}

Step installer {
    if (Test-Path artifacts/velopack) { Remove-Item artifacts/velopack -Recurse -Force }
    ./build/pack-velopack.ps1 -Version $state.version -PackDir $app -OutputDir artifacts/velopack -ReleaseNotes $state.notes
    $state.setup = 'artifacts/velopack/IptvOsStbEmulator-win-Setup.exe'
    "IptvOsStbEmulator-win-Setup.exe  SHA-256 $((Get-FileHash $state.setup -Algorithm SHA256).Hash.ToLowerInvariant())"
}

if ($NoInstall) {
    Skip install '-NoInstall'
} else {
    Step install {
        if (Test-Path smoke) { Remove-Item smoke -Recurse -Force }
        ./build/smoke-install.ps1 -Setup $state.setup -OutputDir smoke
    }
}

if ($NoPortal) {
    Skip portal '-NoPortal'
} elseif (-not $env:E2E_PORTAL_URL -or -not $env:E2E_MAC) {
    Skip portal 'E2E_PORTAL_URL / E2E_MAC are not set on this machine'
} else {
    Step portal {
        if (Test-Path e2e/portal) { Remove-Item e2e/portal -Recurse -Force }
        # The script may wait up to 4 minutes for the previous run's box session to run out (tests/e2e/portal.json).
        ./build/e2e.ps1 -Exe $exe -PortalEnv E2E_PORTAL_URL -MacEnv E2E_MAC -Automation tests/e2e/portal.json `
            -OutputDir e2e/portal -Title 'End-to-end: IPTV OS portal' -UserData (Join-Path $tmp 'wv2-portal') -TimeoutSeconds 660
    }
}

$secs = [int]$start.Elapsed.TotalSeconds
$ok = -not $script:failed
$result = if ($ok) { "PASSED in ${secs}s: $($script:passed -join ' ')" } else { "FAILED in ${secs}s: $($script:failed -join ' ')" }

# For people and for the GitHub workflow: what ran, the e2e steps, the files.
$md = @("## IPTV OS STB Emulator CI – $(if ($ok) { 'passed' } else { 'failed' })", '',
        "Version ``$($state.version)``, commit ``$(git rev-parse HEAD)``", '') + $script:summary + @('', $result, '')
foreach ($f in 'e2e/fixture/summary.md', 'e2e/portal/summary.md') { if (Test-Path $f) { $md += (Get-Content $f) + @('') } }
if (Test-Path smoke/smoke.json) {
    $md += @('### Install -> start -> uninstall (Setup.exe, silent)', '')
    foreach ($r in (Get-Content smoke/smoke.json -Raw | ConvertFrom-Json)) { $md += "- $(if ($r.passed) { 'PASS' } else { 'FAIL' }) $($r.label)$(if ($r.detail) { ' — ' + $r.detail })" }
    $md += ''
}
$md | Set-Content -Encoding utf8 artifacts/ci-summary.md
@{ passed = $ok; version = $state.version; zip = $state.zip; setup = $state.setup; log = $Log } |
    ConvertTo-Json | Set-Content -Encoding utf8 artifacts/ci-result.json

Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
$result; Add-Content $Log $result
"log: $Log"
exit $(if ($ok) { 0 } else { 1 })
