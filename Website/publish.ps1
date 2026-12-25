# Builds the site that goes to arvord.com in Website\dist\, and with -Target copies it into the IIS site's folder.
# The site runs on our own server's IIS (user decision 2026-11-03); web.config holds its IIS settings.
#
# The page reads the product's own fonts and tab icon from ..\FrontEnd\ (one copy, shared with the product). This script
# copies them next to the page and drops the "../FrontEnd/" prefix, so the folder works on its own.
#
#   powershell -ExecutionPolicy Bypass -File Website\publish.ps1                                # only builds dist\
#   powershell -ExecutionPolicy Bypass -File Website\publish.ps1 -Target C:\inetpub\arvord      # builds and copies
#
# -Target is the IIS site's physical path (on the server itself, or a share of it, e.g. \\server\arvord$). The folder
# is made the same as dist\: files the site no longer has are removed from it.

param([string]$Target)

$ErrorActionPreference = "Stop"
$site = $PSScriptRoot
$frontEnd = Join-Path $site "..\FrontEnd"
$dist = Join-Path $site "dist"

if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
New-Item -ItemType Directory -Force (Join-Path $dist "img"), (Join-Path $dist "fonts") | Out-Null

# The pages, with the shared files' paths made local. UTF-8 without a BOM, as the source.
$page = ""
foreach ($name in "index.html", "privacy.html") {
    $text = [IO.File]::ReadAllText((Join-Path $site $name)).Replace("../FrontEnd/", "")
    [IO.File]::WriteAllText((Join-Path $dist $name), $text, (New-Object Text.UTF8Encoding $false))
    $page += $text
}

# Pictures only (img\CREDITS.md stays in the repo), the search files, the IIS settings, the fonts with their licences,
# the tab icon.
Copy-Item (Join-Path $site "img\*") (Join-Path $dist "img") -Include *.webp, *.jpg, *.png
Copy-Item (Join-Path $site "robots.txt"), (Join-Path $site "sitemap.xml"), (Join-Path $site "web.config") $dist
Copy-Item (Join-Path $frontEnd "fonts\*") (Join-Path $dist "fonts") -Include *.woff2, *-OFL.txt
Copy-Item (Join-Path $frontEnd "favicon.ico"), (Join-Path $frontEnd "favicon.svg") $dist

# Nothing the pages ask for may be missing.
# (src="...", href="..." and url(...); links to other sites, mail and the page's own #anchors are left out.)
$missing = [regex]::Matches($page, '(?:(?:src|href)="|url\(["'']?)(?![a-z]+:|#)([^"'')?#]+)') |
    ForEach-Object { $_.Groups[1].Value } |
    Where-Object { -not (Test-Path (Join-Path $dist $_)) } | Sort-Object -Unique
if ($missing) { throw "Missing in dist: $($missing -join ', ')" }

$files = Get-ChildItem $dist -Recurse -File
"Built $dist - $($files.Count) files, $([math]::Round(($files | Measure-Object Length -Sum).Sum / 1MB, 1)) MB"

if ($Target) {
    # /MIR: the target becomes the same as dist\ (robocopy's codes below 8 mean success)
    robocopy $dist $Target /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy failed ($LASTEXITCODE)" }
    "Copied to $Target"
}
