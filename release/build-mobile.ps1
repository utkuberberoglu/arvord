<#
  Builds a company's Android app (user decision 2026-10-28: every company publishes its own app, privately).

  The product's Mobile/ folder never changes: it is copied to a temporary folder, the company's files are applied there
  (Mobile/company/ by default - the customer's folder: company.json, logo.png, icon.png, google-services.json, ca.pem,
  key.properties), then it is built and the folder removed. Out: an APK (to try, or GitHub Releases) and an App Bundle
  (for Managed Google Play), named after the company and the version.

    powershell -ExecutionPolicy Bypass -File release\build-mobile.ps1
    powershell -ExecutionPolicy Bypass -File release\build-mobile.ps1 -Company D:\acme\company -BuildNumber 12

  The server the app talks to is written in one place, the app's own Mobile\assets\settings.json -> serverUrl (user
  decision 2026-11-05; the customer's file, an update never changes it). This script does not read it: the app does,
  in every build, and says what to fill in when it is missing or wrong.

  Needs Flutter (C:\flutter by default, or on PATH) and the Android SDK. The iPhone app is built on a Mac with
  release/build-mobile.sh. Mobile/README.md says what each company file is and where it comes from.
#>
param(
    [string]$Company = "",
    [string]$Out = "",
    [int]$BuildNumber = 0,
    [string]$Flutter = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$mobile = Join-Path $root "Mobile"
if ($Company -eq "") { $Company = Join-Path $mobile "company" }
if ($Out -eq "") { $Out = Join-Path $root "release\out\mobile" }
if ($Flutter -eq "") {
    $onPath = Get-Command flutter -ErrorAction SilentlyContinue
    $Flutter = if ($onPath) { $onPath.Source } else { "C:\flutter\bin\flutter.bat" }
}
if (-not (Test-Path (Join-Path $Company "company.json"))) {
    throw "No company.json in $Company. Copy Mobile\company.example to Mobile\company and fill it in (Mobile\README.md)."
}

# ---- The company's values, checked -------------------------------------------------------------------------------
$settings = Get-Content (Join-Path $Company "company.json") -Raw -Encoding UTF8 | ConvertFrom-Json
foreach ($key in @("name", "androidApplicationId")) {
    if (-not $settings.$key) { throw "company.json needs `"$key`"." }
}

# White text on the brand colour must stay readable (DESIGN.md: at least 4.5:1).
function Get-Luminance([string]$hex) {
    $h = $hex.TrimStart("#")
    $channels = 0, 2, 4 | ForEach-Object {
        $c = [Convert]::ToInt32($h.Substring($_, 2), 16) / 255.0
        if ($c -le 0.03928) { $c / 12.92 } else { [Math]::Pow(($c + 0.055) / 1.055, 2.4) }
    }
    return 0.2126 * $channels[0] + 0.7152 * $channels[1] + 0.0722 * $channels[2]
}
if ($settings.brandColor) {
    $contrast = 1.05 / ((Get-Luminance $settings.brandColor) + 0.05)
    if ($contrast -lt 4.5) {
        throw ("brandColor {0} is too light: white text on it has {1:N1}:1 contrast, at least 4.5:1 is needed." -f $settings.brandColor, $contrast)
    }
}

# ---- A temporary copy with the company applied -------------------------------------------------------------------
$work = Join-Path ([IO.Path]::GetTempPath()) ("bpm-mobile-" + [Guid]::NewGuid().ToString("N").Substring(0, 8))
Write-Host "Copying Mobile to $work ..."
robocopy $mobile $work /E /NFL /NDL /NJH /NJS /NP /XD build .dart_tool .gradle Pods company .idea | Out-Null
if ($LASTEXITCODE -ge 8) { throw "Copying Mobile failed (robocopy $LASTEXITCODE)." }

try {
    Copy-Item (Join-Path $Company "company.json") (Join-Path $work "assets\company.json") -Force
    foreach ($image in @("logo.png", "icon.png")) {
        $source = Join-Path $Company $image
        if (Test-Path $source) { Copy-Item $source (Join-Path $work "assets\company\$image") -Force }
    }
    $google = Join-Path $Company "google-services.json"
    if (Test-Path $google) {
        Copy-Item $google (Join-Path $work "android\app\google-services.json") -Force
    } else {
        Write-Warning "No google-services.json: this Android app gets no push notifications."
    }

    # The company's own certificate authority (a server with an internal certificate).
    $ca = Join-Path $Company "ca.pem"
    if (Test-Path $ca) {
        $raw = Join-Path $work "android\app\src\main\res\raw"
        New-Item -ItemType Directory -Force $raw | Out-Null
        Copy-Item $ca (Join-Path $raw "company_ca.pem") -Force
        $config = Join-Path $work "android\app\src\main\res\xml\network_security_config.xml"
        (Get-Content $config -Raw) -replace "<!-- bpm:company-ca -->", '<certificates src="@raw/company_ca" />' |
            Set-Content $config -Encoding UTF8
    }

    # The launcher icon from icon.png (1024 x 1024), in Android's sizes.
    $icon = Join-Path $work "assets\company\icon.png"
    if (Test-Path $icon) {
        Add-Type -AssemblyName System.Drawing
        $sizes = @{ "mdpi" = 48; "hdpi" = 72; "xhdpi" = 96; "xxhdpi" = 144; "xxxhdpi" = 192 }
        $image = [System.Drawing.Image]::FromFile($icon)
        try {
            foreach ($density in $sizes.Keys) {
                $size = $sizes[$density]
                $bitmap = New-Object System.Drawing.Bitmap $size, $size
                $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
                $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                $graphics.DrawImage($image, 0, 0, $size, $size)
                $graphics.Dispose()
                $bitmap.Save((Join-Path $work "android\app\src\main\res\mipmap-$density\ic_launcher.png"), [System.Drawing.Imaging.ImageFormat]::Png)
                $bitmap.Dispose()
            }
        } finally {
            $image.Dispose()
        }
    }

    # ---- Build ---------------------------------------------------------------------------------------------------
    $arguments = @("--release")
    if ($BuildNumber -gt 0) { $arguments += "--build-number=$BuildNumber" }
    $keys = Join-Path $Company "key.properties"
    if (Test-Path $keys) {
        $arguments += "-PbpmKeyProperties=$keys"
    } else {
        Write-Warning "No key.properties: signed with the debug key - for trying only, not for Google Play."
    }

    Push-Location $work
    try {
        & $Flutter pub get
        if ($LASTEXITCODE -ne 0) { throw "flutter pub get failed." }
        & $Flutter build apk @arguments
        if ($LASTEXITCODE -ne 0) { throw "flutter build apk failed." }
        & $Flutter build appbundle @arguments
        if ($LASTEXITCODE -ne 0) { throw "flutter build appbundle failed." }
    } finally {
        Pop-Location
    }

    # ---- Out -----------------------------------------------------------------------------------------------------
    $version = ((Get-Content (Join-Path $work "pubspec.yaml")) | Where-Object { $_ -match "^version:" }) -replace "version:\s*", ""
    $name = ($settings.name -replace "[^A-Za-z0-9]+", "-").Trim("-")
    New-Item -ItemType Directory -Force $Out | Out-Null
    Copy-Item (Join-Path $work "build\app\outputs\flutter-apk\app-release.apk") (Join-Path $Out "$name-$version.apk") -Force
    Copy-Item (Join-Path $work "build\app\outputs\bundle\release\app-release.aab") (Join-Path $Out "$name-$version.aab") -Force
    Write-Host "Built: $Out\$name-$version.apk and .aab" -ForegroundColor Green
} finally {
    Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
}
