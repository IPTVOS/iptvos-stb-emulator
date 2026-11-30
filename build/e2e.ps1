<#
  Runs one end-to-end test of the built app (Windows): the emulator with an
  automation script, then its result.json. Used by build/ci.ps1 and by the
  GitHub workflows.

    Local fixture portal (no network):
      ./build/e2e.ps1 -Exe out/app/IptvOsStbEmulator.exe -Fixture tests/fixtures/portal `
        -Automation tests/e2e/fixture.json -OutputDir e2e/fixture

    IPTV OS portal with a test line (the portal URL and the MAC come from
    environment variables; the app keeps them out of its log and result):
      ./build/e2e.ps1 -Exe out/app/IptvOsStbEmulator.exe -PortalEnv E2E_PORTAL_URL -MacEnv E2E_MAC `
        -Automation tests/e2e/portal.json -OutputDir e2e/portal -TimeoutSeconds 660

  Writes app.log, result.json and summary.md (one line per script step) into
  OutputDir. Throws when the app fails, times out or reports a failed step.
#>
param(
    [Parameter(Mandatory)] [string] $Exe,
    [Parameter(Mandatory)] [string] $Automation,
    [Parameter(Mandatory)] [string] $OutputDir,
    [string] $Fixture,
    [string] $PortalEnv,
    [string] $MacEnv,
    [string] $Title = 'End-to-end',
    # WebView2's profile folder for this run; a new one under TEMP by default.
    [string] $UserData,
    [int] $TimeoutSeconds = 300
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path $Exe)) { throw "$Exe is missing" }
$out = [IO.Path]::GetFullPath($OutputDir)
New-Item -ItemType Directory -Force $out | Out-Null
if (-not $UserData) { $UserData = Join-Path ([IO.Path]::GetTempPath()) ("wv2-" + [IO.Path]::GetFileName($out) + "-" + [guid]::NewGuid().ToString('N').Substring(0, 8)) }

$arguments = @()
if ($Fixture) { $arguments += @('--fixture', $Fixture) }
if ($PortalEnv) {
    if (-not $MacEnv) { throw '-PortalEnv needs -MacEnv' }
    foreach ($name in $PortalEnv, $MacEnv) {
        if (-not [Environment]::GetEnvironmentVariable($name)) { throw "environment variable $name is not set" }
    }
    $arguments += @('--portal-env', $PortalEnv, '--mac-env', $MacEnv)
}
$arguments += @('--automation', $Automation, '--output', $out, '--user-data', $UserData, '--mpv-vo', 'gpu,null')

$p = Start-Process -FilePath $Exe -ArgumentList $arguments -PassThru
if (-not $p.WaitForExit($TimeoutSeconds * 1000)) {
    $p.Kill()
    throw "the emulator did not finish within $TimeoutSeconds seconds"
}

# Both files are redacted by the app (portal key, stream credentials, MAC tail).
Get-Content (Join-Path $out 'app.log') -ErrorAction SilentlyContinue
$result = Get-Content (Join-Path $out 'result.json') -Raw -ErrorAction SilentlyContinue
$result

$lines = @("### $Title", '')
if ($result) {
    $r = $result | ConvertFrom-Json
    foreach ($s in $r.steps) {
        $state = if ($s.passed) { 'PASS' } elseif ($s.warned) { 'WARN' } else { 'FAIL' }
        $lines += "- $state $($s.label)$(if ($s.detail) { ' — ' + $s.detail })"
        if ($s.warned -and $env:GITHUB_ACTIONS -eq 'true') { "::warning::$($Title): $($s.label) — $($s.detail)" }
    }
} else {
    $lines += '- no result.json'
}
$lines | Set-Content -Encoding utf8 (Join-Path $out 'summary.md')

if ($p.ExitCode -ne 0) { throw "$Title failed (exit code $($p.ExitCode))" }
if (-not $result -or -not ($result | ConvertFrom-Json).passed) { throw "$Title failed (result.json)" }
