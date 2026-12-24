<#
  Builds the assistant's Windows app (a tool of the side that develops the product): AssistantPC\ -> FrontEnd\downloads\ArvordAI.exe,
  one file, self-contained (the computer needs no .NET). The server gives it from there (Administration -> Assistant's
  download) and the installed apps update themselves from it (by its SHA-256). package.ps1 and publish-server.ps1 call
  it; on a development machine run it once to try the app (FrontEnd\downloads\ is not in git).

    powershell -ExecutionPolicy Bypass -File release\build-assistant-app.ps1 [-Version 1.4]

  Try it on this machine without installing anything: FrontEnd\downloads\ArvordAI.exe --dev (the work runs in its window,
  as you, against a server whose certificate you trust - https://localhost:7288 too).
#>
param([string]$Version = "")
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
if ($Version -eq "") { $Version = Get-Date -Format "yyyy.M.d" }

$temp = Join-Path ([System.IO.Path]::GetTempPath()) ("arvord-ai-" + [guid]::NewGuid().ToString("N"))
try {
    # No build servers stay behind (CLAUDE.md: leftover MSBuild processes lock files).
    & dotnet publish (Join-Path $root "AssistantPC\ArvordAI.csproj") -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
        -p:DebugType=none -p:Version=$Version -o $temp --disable-build-servers -nodeReuse:false
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish of the assistant's app failed ($LASTEXITCODE)." }
    $downloads = Join-Path $root "FrontEnd\downloads"
    New-Item -ItemType Directory -Force $downloads | Out-Null
    Copy-Item (Join-Path $temp "ArvordAI.exe") (Join-Path $downloads "ArvordAI.exe") -Force
    $file = Get-Item (Join-Path $downloads "ArvordAI.exe")
    "Built $($file.FullName) ($Version) - $([math]::Round($file.Length / 1MB, 1)) MB"
} finally {
    Remove-Item $temp -Recurse -Force -ErrorAction SilentlyContinue
}
