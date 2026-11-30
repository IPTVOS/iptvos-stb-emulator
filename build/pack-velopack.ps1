<#
  Builds the installer and update packages from a publish folder with Velopack (vpk):
    IptvOsStbEmulator-win-Setup.exe      per-user installer (%LocalAppData%\IptvOsStbEmulator, no admin)
    IptvOsStbEmulator-win-Portable.zip   portable copy (does not update itself)
    IptvOsStbEmulator-<version>-full.nupkg, -delta.nupkg   update packages
    releases.win.json, assets.win.json, RELEASES           update feed

  The vpk version is pinned in .config/dotnet-tools.json and must match the
  Velopack package in the app project.

  Usage: ./build/pack-velopack.ps1 -Version 0.2.0 -PackDir out/app -OutputDir artifacts/velopack -ReleaseNotes docs/release-notes/v0.2.0.md
#>
param(
    [Parameter(Mandatory)] [string] $Version,
    [Parameter(Mandatory)] [string] $PackDir,
    [Parameter(Mandatory)] [string] $OutputDir,
    [Parameter(Mandatory)] [string] $ReleaseNotes,
    # Extra vpk arguments, e.g. a signing template once code signing is set up.
    [string[]] $ExtraArgs = @()
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path (Join-Path $PackDir 'IptvOsStbEmulator.exe'))) { throw "IptvOsStbEmulator.exe is missing from $PackDir" }
if (-not (Test-Path $ReleaseNotes)) { throw "release notes $ReleaseNotes are missing" }

dotnet tool restore
if ($LASTEXITCODE -ne 0) { throw 'dotnet tool restore failed' }

$arguments = @(
    'pack',
    '--skip-updates',
    '--packId', 'IptvOsStbEmulator',
    '--packVersion', $Version,
    '--packDir', $PackDir,
    '--mainExe', 'IptvOsStbEmulator.exe',
    '--packTitle', 'IPTV OS STB Emulator',
    '--packAuthors', 'IPTV OS contributors',
    '--runtime', 'win-x64',
    '--channel', 'win',
    '--releaseNotes', $ReleaseNotes,
    '--shortcuts', 'Desktop,StartMenuRoot',
    '--outputDir', $OutputDir
) + $ExtraArgs

# The app icon (the IPTV OS mark) for Setup.exe; the app build writes it (see WriteBrandIcon).
$icon = Join-Path $PSScriptRoot '..\src\IptvOs.StbEmulator.App\obj\brand\app.ico'
if (Test-Path $icon) { $arguments += @('--icon', (Resolve-Path $icon).Path) }
else { Write-Warning "app icon $icon not found; Setup.exe gets Velopack's default icon" }

dotnet vpk @arguments
if ($LASTEXITCODE -ne 0) { throw "vpk pack failed (exit code $LASTEXITCODE)" }

$setup = Join-Path $OutputDir 'IptvOsStbEmulator-win-Setup.exe'
if (-not (Test-Path $setup)) { throw "vpk did not produce $setup" }
Get-ChildItem $OutputDir | ForEach-Object { "{0,12:N0}  {1}" -f $_.Length, $_.Name }
