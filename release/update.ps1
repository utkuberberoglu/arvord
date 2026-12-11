<#
  Applies an update package to an installation (the customer's side; runs from the package's root).

    powershell -ExecutionPolicy Bypass -File update.ps1 -Target D:\BPM
    powershell -ExecutionPolicy Bypass -File update.ps1 -Target D:\BPM -Force

  Writes only the product's files: none of the customer's paths (BackEnd\App.Processes, appsettings.json) is in the
  package, so your processes and settings do not change. First it compares the installed product files with the
  installation's release\manifest.txt: if you changed product files by hand it lists them and stops (-Force goes on; a
  copy of those files stays under release\backup\<time>). It deletes the files the new version no longer has. At the end
  it writes the new migrations to apply and the next steps.
#>
param(
    [Parameter(Mandatory = $true)][string]$Target,
    [switch]$Force
)
$ErrorActionPreference = "Stop"
$package = $PSScriptRoot
$Target = (Resolve-Path $Target).Path

function Read-Manifest([string]$path) {
    $map = @{}
    if (Test-Path $path) {
        foreach ($line in Get-Content -Encoding UTF8 $path) {
            if ($line -match "^([0-9a-f]{64})  (.+)$") { $map[$Matches[2]] = $Matches[1] }
        }
    }
    return $map
}
function Hash-Of([string]$full) { (Get-FileHash -Algorithm SHA256 -LiteralPath $full).Hash.ToLowerInvariant() }
function Full([string]$base, [string]$relative) { Join-Path $base ($relative -replace "/", "\") }

$oldManifest = Read-Manifest (Full $Target "release/manifest.txt")
$newManifest = Read-Manifest (Full $package "release/manifest.txt")
if ($newManifest.Count -eq 0) { throw "The package has no release\manifest.txt: this is not an update package." }
if ($oldManifest.Count -eq 0) { Write-Warning "The installation has no release\manifest.txt: product files changed by hand could not be compared." }

# 1) Product files changed by hand (their hash changed since they were installed).
$changed = @($oldManifest.Keys | Where-Object {
    $full = Full $Target $_
    (Test-Path $full) -and ((Hash-Of $full) -ne $oldManifest[$_]) -and ($newManifest[$_] -ne (Hash-Of $full))
} | Sort-Object)
if ($changed.Count -gt 0) {
    Write-Host "Product files changed by hand (the update writes the product's new version over them):" -ForegroundColor Yellow
    $changed | ForEach-Object { Write-Host "  $_" }
    if (-not $Force) {
        Write-Host "Take your changes, then run it again with -Force. Nothing was changed." -ForegroundColor Yellow
        exit 1
    }
    $backup = Full $Target ("release/backup/" + (Get-Date -Format "yyyyMMdd-HHmmss"))
    foreach ($file in $changed) {
        $copy = Full $backup $file
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $copy) | Out-Null
        Copy-Item -LiteralPath (Full $Target $file) -Destination $copy
    }
    Write-Host "Their copies: $backup"
}

# 2) The product's new files (only the manifest's: the customer's paths are not in the package).
foreach ($file in $newManifest.Keys) {
    $destination = Full $Target $file
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $destination) | Out-Null
    Copy-Item -LiteralPath (Full $package $file) -Destination $destination -Force
}

# 3) Files the product no longer has (in the old manifest and not in the new one; all of them product files).
$removed = @($oldManifest.Keys | Where-Object { -not $newManifest.ContainsKey($_) } | Sort-Object)
foreach ($file in $removed) {
    $full = Full $Target $file
    if (Test-Path $full) { Remove-Item -LiteralPath $full }
}

# 4) The installation's new record.
New-Item -ItemType Directory -Force -Path (Full $Target "release") | Out-Null
Copy-Item (Full $package "release/manifest.txt") (Full $Target "release/manifest.txt") -Force
Copy-Item (Full $package "release/version.txt") (Full $Target "release/version.txt") -Force

Write-Host ""
Write-Host "Updated: version $(Get-Content (Full $package 'release/version.txt')) - $($newManifest.Count) product files, $($removed.Count) removed." -ForegroundColor Green
Write-Host "Next steps:"
# An installation from before the API kept its database itself had db/migrations (SQL Server, up to schema version 55).
if (@($oldManifest.Keys | Where-Object { $_ -like "db/migrations/*.sql" }).Count -gt 0) {
    Write-Host "  0. Your database is SQL Server's of the earlier versions: bring it to schema version 55 with the frozen"
    Write-Host "     migrations, in order (one already applied skips itself):"
    Write-Host "       Get-ChildItem `"$(Full $Target 'db/legacy/migrations')\*.sql`" | Sort-Object Name | ForEach-Object { sqlcmd -S <server> -d <database> -I -b -i `$_.FullName }"
}
Write-Host "  1. Build and start the API: it brings the database up to date itself at start (its migrations, for the database"
Write-Host "     in Database:Engine)."
Write-Host "  Your processes (BackEnd\App.Processes) and appsettings.json did not change."
