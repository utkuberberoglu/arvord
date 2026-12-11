<#
  Builds the product package (a tool of the side that develops the product).

    powershell -ExecutionPolicy Bypass -File release\package.ps1 -Version 1.4           # update package
    powershell -ExecutionPolicy Bypass -File release\package.ps1 -Version 1.4 -Setup    # first-install package

  An update package holds only the product's paths (release\product-paths.txt): the customer's processes and settings
  file are never in it, so they cannot be overwritten. In the package:
    - the product's files, at their places in the repo (FrontEnd\js compiled: the customer need not run npm);
    - release\manifest.txt: the SHA-256 of every product file (update.ps1 finds the product files the customer changed
      by hand with it);
    - update.ps1 and NOTES.md (release\notes\<version>.md) at the root.
  A setup package also brings the skeleton, the plain settings and the samples in release\setup-paths.txt.
#>
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [switch]$Setup,
    [string]$Out = ""
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
if ($Out -eq "") { $Out = Join-Path $PSScriptRoot "out" }

# Reads a list of lines: no comments or empty lines; the ones starting with "!" exclude.
function Read-List([string]$path) {
    Get-Content -Encoding UTF8 $path | ForEach-Object { $_.Trim() } | Where-Object { $_ -ne "" -and -not $_.StartsWith("#") }
}

# The files of a path in the repo (a folder: everything in it), relative to the repo root, separated by "/".
function Get-Files([string]$relative) {
    $full = Join-Path $root ($relative.TrimEnd("/") -replace "/", "\")
    if (Test-Path $full -PathType Leaf) { return @($relative) }
    if (-not (Test-Path $full -PathType Container)) { throw "A path in the list is not in the repo: $relative" }
    Get-ChildItem -Path $full -Recurse -File | ForEach-Object {
        $_.FullName.Substring($root.Length + 1) -replace "\\", "/"
    }
}

$lines = Read-List (Join-Path $PSScriptRoot "product-paths.txt")
$excludes = $lines | Where-Object { $_.StartsWith("!") } | ForEach-Object { $_.Substring(1) }
$includes = $lines | Where-Object { -not $_.StartsWith("!") }

function Test-Excluded([string]$file) {
    foreach ($x in $excludes) {
        if ($file -eq $x -or ("/" + $file).Contains($x) -or $file.EndsWith($x)) { return $true }
    }
    return $false
}

# The meetings' media server (LiveKit, a fixed version, SHA-256 checked): goes into the package with BackEnd/WebApp.API/livekit/.
& (Join-Path $PSScriptRoot "download-livekit.ps1")

# The frontend is compiled: the compiled js goes into the package too.
Push-Location (Join-Path $root "FrontEnd")
try {
    & npx tsc -p .
    if ($LASTEXITCODE -ne 0) { throw "The frontend could not be compiled (npx tsc)." }
} finally { Pop-Location }

# The assistant's Windows app (AssistantPC -> FrontEnd/downloads/ArvordAI.exe): the server gives it to the customer's AI computer.
& (Join-Path $PSScriptRoot "build-assistant-app.ps1") -Version $Version

$product = $includes | ForEach-Object { Get-Files $_ } | Where-Object { -not (Test-Excluded $_) } | Sort-Object -Unique

$kind = if ($Setup) { "setup" } else { "update" }
$stage = Join-Path ([System.IO.Path]::GetTempPath()) ("bpm-package-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $stage | Out-Null
try {
    function Copy-Into([string]$from, [string]$to) {
        $target = Join-Path $stage ($to -replace "/", "\")
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
        Copy-Item -LiteralPath (Join-Path $root ($from -replace "/", "\")) -Destination $target
    }

    # The product's files and their manifest (only the product's files: none of the customer's paths is in it).
    $manifest = foreach ($file in $product) {
        Copy-Into $file $file
        $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $root ($file -replace "/", "\"))).Hash.ToLowerInvariant()
        "$hash  $file"
    }
    New-Item -ItemType Directory -Force -Path (Join-Path $stage "release") | Out-Null
    $manifest | Set-Content -Encoding UTF8 (Join-Path $stage "release\manifest.txt")
    "$Version" | Set-Content -Encoding UTF8 (Join-Path $stage "release\version.txt")

    if ($Setup) {
        foreach ($line in Read-List (Join-Path $PSScriptRoot "setup-paths.txt")) {
            $parts = $line -split "\s*=>\s*"
            if ($parts.Count -eq 2) {
                # A file to a new place, or a folder's files under a new folder.
                $from = $parts[0].TrimEnd("/")
                $to = $parts[1].TrimEnd("/")
                foreach ($file in Get-Files $parts[0]) { Copy-Into $file ($to + $file.Substring($from.Length)) }
            }
            else { Get-Files $parts[0] | Where-Object { -not (Test-Excluded $_) } | ForEach-Object { Copy-Into $_ $_ } }
        }
    } else {
        Copy-Item (Join-Path $PSScriptRoot "update.ps1") (Join-Path $stage "update.ps1")
    }

    $notes = Join-Path $PSScriptRoot "notes\$Version.md"
    if (Test-Path $notes) { Copy-Item $notes (Join-Path $stage "NOTES.md") }
    else { Write-Warning "No release note: release\notes\$Version.md (template: release\notes\_template.md)." }

    New-Item -ItemType Directory -Force -Path $Out | Out-Null
    # A fixed name, so the site's link .../releases/latest/download/Arvord-setup.zip always gets the newest (2026-12-10);
    # the version is the release's and release\version.txt's.
    $zip = Join-Path $Out "Arvord-$kind.zip"
    if (Test-Path $zip) { Remove-Item $zip }
    Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $zip
    Write-Host "Ready: $zip ($($product.Count) product files)"
} finally {
    Remove-Item -Recurse -Force $stage
}
