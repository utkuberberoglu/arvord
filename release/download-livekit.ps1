<#
  Downloads the meetings' media server (LiveKit) (a tool of the side that develops the product; package.ps1 calls it too).

    powershell -ExecutionPolicy Bypass -File release\download-livekit.ps1

  Decision (2026-10-15): LiveKit's own published Windows file is used; the version is fixed and the file is not used if
  its SHA-256 does not match the one below. Its source is kept as a guarantee in the fork on the product owner's GitHub:
  https://github.com/utkuberberoglu/livekit (tag v1.13.10; before the version is raised the fork is brought up to date on
  GitHub with "Sync fork", so that the new version's tag is there too). The file is unpacked under
  BackEnd\WebApp.API\livekit\: it is not in the repo, it goes into the package (product-paths.txt -> BackEnd/WebApp.API/);
  the API starts it itself for meetings (the Meetings settings). The customer's server needs neither Go nor anything else.
  When the version changes, the two lines below change together (SHA-256: from the version's checksums.txt).
#>
param([string]$Into = "")
$ErrorActionPreference = "Stop"
$Version = "1.13.10"
$Sha256 = "fd4b7c2c3c1e4c71adaa4f6a046ad1c0abaaaf1e09fae904b35bf231ffae11d2"   # livekit_1.13.10_windows_amd64.zip

$root = Split-Path -Parent $PSScriptRoot
if ($Into -eq "") { $Into = Join-Path $root "BackEnd\WebApp.API\livekit" }
$program = Join-Path $Into "livekit-server.exe"
$stamp = Join-Path $Into "version.txt"
if ((Test-Path $program) -and (Test-Path $stamp) -and ((Get-Content $stamp -Raw).Trim() -eq "$Version $Sha256")) {
    Write-Host "LiveKit $Version is already there: $program"
    return
}

$zip = Join-Path ([System.IO.Path]::GetTempPath()) ("livekit-" + [guid]::NewGuid().ToString("N") + ".zip")
try {
    $url = "https://github.com/livekit/livekit/releases/download/v$Version/livekit_${Version}_windows_amd64.zip"
    Write-Host "Downloading: $url"
    Invoke-WebRequest -Uri $url -OutFile $zip -UseBasicParsing
    $actual = (Get-FileHash -Algorithm SHA256 -LiteralPath $zip).Hash.ToLowerInvariant()
    if ($actual -ne $Sha256) { throw "The LiveKit file's SHA-256 does not match: $actual (expected $Sha256). The file was not used." }
    New-Item -ItemType Directory -Force -Path $Into | Out-Null
    Expand-Archive -LiteralPath $zip -DestinationPath $Into -Force
    if (-not (Test-Path $program)) { throw "The archive has no livekit-server.exe: $url" }
    "$Version $Sha256" | Set-Content -Encoding ASCII $stamp
    Write-Host "LiveKit $Version is ready: $program"
} finally {
    Remove-Item -Force $zip -ErrorAction SilentlyContinue
}
