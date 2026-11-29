<#
.SYNOPSIS
  Downloads the pinned LGPL libmpv build (build/libmpv.json), checks its
  SHA-256 and puts libmpv-2.dll into artifacts/libmpv/. The app project
  copies it next to the executable when it is there.

  Needs 7-Zip (7z.exe on PATH; preinstalled on GitHub's windows runners).
  Set LIBMPV_URL / LIBMPV_SHA256 to use a mirror of the same file.
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$pin = Get-Content (Join-Path $PSScriptRoot 'libmpv.json') -Raw | ConvertFrom-Json
$url = if ($env:LIBMPV_URL) { $env:LIBMPV_URL } else { $pin.url }
$sha = if ($env:LIBMPV_SHA256) { $env:LIBMPV_SHA256 } else { $pin.sha256 }

$cache = Join-Path $root 'artifacts/cache'
$out = Join-Path $root 'artifacts/libmpv'
New-Item -ItemType Directory -Force $cache, $out | Out-Null
$archive = Join-Path $cache ($sha + '.7z')

if (-not (Test-Path $archive)) {
  Write-Host "Downloading $url"
  Invoke-WebRequest -Uri $url -OutFile "$archive.part" -UseBasicParsing
  Move-Item "$archive.part" $archive -Force
}

$actual = (Get-FileHash $archive -Algorithm SHA256).Hash.ToLowerInvariant()
if ($actual -ne $sha.ToLowerInvariant()) {
  Remove-Item $archive -Force
  throw "libmpv archive SHA-256 mismatch: expected $sha, got $actual"
}

$tmp = Join-Path $cache 'extract'
if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
& 7z x $archive "-o$tmp" -y | Out-Null
if ($LASTEXITCODE -ne 0) { throw "7z failed with exit code $LASTEXITCODE" }

$dll = Get-ChildItem $tmp -Recurse -Filter 'libmpv-2.dll' | Select-Object -First 1
if (-not $dll) { throw 'libmpv-2.dll not found in the archive' }
Copy-Item $dll.FullName (Join-Path $out 'libmpv-2.dll') -Force
$dllSha = (Get-FileHash (Join-Path $out 'libmpv-2.dll') -Algorithm SHA256).Hash.ToLowerInvariant()
Write-Host "libmpv-2.dll ready (archive $sha, dll $dllSha)"
Remove-Item $tmp -Recurse -Force
