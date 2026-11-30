<#
  Install -> start -> uninstall test of the Velopack Setup.exe (Windows, CI).

    1. Puts a v0.1.0-style profile file (no real data) in the old place,
       %LocalAppData%\IPTV OS\STB Emulator\profiles.json.
    2. Runs Setup.exe --silent: per-user install to %LocalAppData%\IptvOsStbEmulator,
       uninstall entry in HKCU, desktop and Start menu shortcuts.
    3. Starts the installed app with the local fixture portal and its automation
       script (the same test as the plain build), and checks that the profile
       file moved to %AppData%\IPTV OS\STB Emulator.
    4. Runs Update.exe --uninstall --silent and checks that the app, the
       uninstall entry and the shortcuts are gone while %AppData% settings stay.

  Usage: ./build/smoke-install.ps1 -Setup artifacts/velopack/IptvOsStbEmulator-win-Setup.exe -OutputDir smoke
#>
param(
    [Parameter(Mandatory)] [string] $Setup,
    [Parameter(Mandatory)] [string] $OutputDir
)

$ErrorActionPreference = 'Stop'

$packId = 'IptvOsStbEmulator'
$title = 'IPTV OS STB Emulator'
$root = Join-Path $env:LOCALAPPDATA $packId
$exe = Join-Path $root 'current\IptvOsStbEmulator.exe'
$updateExe = Join-Path $root 'Update.exe'
$uninstallKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$packId"
$shortcuts = @(
    (Join-Path ([Environment]::GetFolderPath('Desktop')) "$title.lnk"),
    (Join-Path ([Environment]::GetFolderPath('Programs')) "$title.lnk")
)
$oldProfiles = Join-Path $env:LOCALAPPDATA 'IPTV OS\STB Emulator\profiles.json'
$newProfiles = Join-Path $env:APPDATA 'IPTV OS\STB Emulator\profiles.json'
$repo = Split-Path $PSScriptRoot -Parent

$OutputDir = [IO.Path]::GetFullPath($OutputDir)
New-Item -ItemType Directory -Force $OutputDir | Out-Null
$results = [System.Collections.Generic.List[object]]::new()
function Check([string] $label, [bool] $ok, [string] $detail = '') {
    $results.Add([pscustomobject]@{ label = $label; passed = $ok; detail = $detail })
    "$(if ($ok) { 'PASS' } else { 'FAIL' }) $label $(if ($detail) { '— ' + $detail })"
}
function WaitUntil([scriptblock] $condition, [int] $seconds) {
    $deadline = (Get-Date).AddSeconds($seconds)
    while ((Get-Date) -lt $deadline) {
        if (& $condition) { return $true }
        Start-Sleep -Milliseconds 500
    }
    return [bool](& $condition)
}

try {
    if (Test-Path $root) { throw "$root already exists; this test needs a machine without the app installed" }

    # 1. Old profile location
    New-Item -ItemType Directory -Force (Split-Path $oldProfiles) | Out-Null
    Remove-Item $newProfiles -ErrorAction SilentlyContinue
    '{ "version": 1, "activeProfile": null, "profiles": [] }' | Set-Content -Encoding utf8 $oldProfiles

    # 2. Install
    $p = Start-Process -FilePath ([IO.Path]::GetFullPath($Setup)) -ArgumentList '--silent', '--log', (Join-Path $OutputDir 'setup.log') -PassThru
    $null = $p.Handle # keeps ExitCode readable after the process ends
    if (-not $p.WaitForExit(300000)) { $p.Kill(); throw 'Setup.exe did not finish within 5 minutes' }
    Check 'Setup.exe --silent exits with 0' ($p.ExitCode -eq 0) "exit code $($p.ExitCode)"
    Check 'the app is installed under %LocalAppData%' (Test-Path $exe) $exe
    Check 'Update.exe is installed next to it' (Test-Path $updateExe)
    $entry = Get-ItemProperty $uninstallKey -ErrorAction SilentlyContinue
    Check 'Settings -> Apps has an uninstall entry' ($null -ne $entry) "$($entry.DisplayName) $($entry.DisplayVersion)"
    foreach ($s in $shortcuts) { Check "shortcut $s" (Test-Path $s) }

    # 3. Start the installed copy with the fixture portal
    if (Test-Path $exe) {
        $e2e = Join-Path $OutputDir 'fixture'
        $arguments = @('--fixture', (Join-Path $repo 'tests/fixtures/portal'), '--automation', (Join-Path $repo 'tests/e2e/fixture.json'),
                       '--output', $e2e, '--user-data', (Join-Path ($env:RUNNER_TEMP ?? $env:TEMP) 'wv2-installed'), '--mpv-vo', 'gpu,null')
        $app = Start-Process -FilePath $exe -ArgumentList $arguments -PassThru
        $null = $app.Handle
        if (-not $app.WaitForExit(300000)) { $app.Kill(); Check 'the installed app finishes the fixture test' $false 'timeout' }
        else {
            $result = Get-Content (Join-Path $e2e 'result.json') -Raw -ErrorAction SilentlyContinue
            $passed = $app.ExitCode -eq 0 -and $result -and ($result | ConvertFrom-Json).passed
            Check 'the installed app starts and passes the fixture test' $passed "exit code $($app.ExitCode)"
        }

        Check 'the profile file moved to %AppData%' ((Test-Path $newProfiles) -and -not (Test-Path $oldProfiles))
    }

    # 4. Uninstall
    if (Test-Path $updateExe) {
        $u = Start-Process -FilePath $updateExe -ArgumentList '--uninstall', '--silent' -PassThru
        $null = $u.Handle
        if (-not $u.WaitForExit(120000)) { $u.Kill(); throw 'Update.exe --uninstall did not finish within 2 minutes' }
        Check 'Update.exe --uninstall --silent exits with 0' ($u.ExitCode -eq 0) "exit code $($u.ExitCode)"
        Check 'the app files are gone' (WaitUntil { -not (Test-Path $exe) } 30)
        Check 'the uninstall entry is gone' (WaitUntil { -not (Test-Path $uninstallKey) } 30)
        foreach ($s in $shortcuts) { Check "shortcut removed: $s" (-not (Test-Path $s)) }
        Check 'the profiles in %AppData% are kept' (Test-Path $newProfiles)
    }
}
catch {
    Check 'smoke test ran to the end' $false $_.Exception.Message
}

$results | ConvertTo-Json | Set-Content -Encoding utf8 (Join-Path $OutputDir 'smoke.json')
if ($env:GITHUB_STEP_SUMMARY) {
    "### Install -> start -> uninstall (Setup.exe, silent)`n" >> $env:GITHUB_STEP_SUMMARY
    foreach ($r in $results) { "- $(if ($r.passed) { 'PASS' } else { 'FAIL' }) $($r.label) $(if ($r.detail) { '— ' + $r.detail })" >> $env:GITHUB_STEP_SUMMARY }
}
if ($results | Where-Object { -not $_.passed }) { throw 'install smoke test failed' }
