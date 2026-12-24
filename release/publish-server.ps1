<#
  Builds a server installation of Arvord for IIS (our own test or demo server, e.g. test.arvord.com): the API published
  in Release with the process code and its pages, the meetings' media server, the compiled web pages, the sample data
  and the script that puts it in place on the server.

    powershell -ExecutionPolicy Bypass -File release\publish-server.ps1            # -> release\out\server\

  Copy the folder to the server and run deploy.ps1 there (its header says how). The bundle never holds a settings file
  or App_Data: the server keeps its own (appsettings.json, keys, files), and this machine's never leave it.
#>
param([string]$Out = "")
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
if ($Out -eq "") { $Out = Join-Path $PSScriptRoot "out\server" }
if (Test-Path $Out) { Remove-Item $Out -Recurse -Force }
New-Item -ItemType Directory -Force $Out | Out-Null

# The meetings' media server (pinned version, SHA-256 checked); WebApp.API.csproj publishes livekit\ with the API.
& (Join-Path $PSScriptRoot "download-livekit.ps1")

# The web pages' scripts (ts -> js).
Push-Location (Join-Path $root "FrontEnd")
try {
    & npx tsc -p .
    if ($LASTEXITCODE -ne 0) { throw "The frontend could not be compiled (npx tsc)." }
} finally { Pop-Location }

# The assistant's Windows app (AssistantPC -> FrontEnd\downloads\ArvordAI.exe): the server gives it to the AI computer.
& (Join-Path $PSScriptRoot "build-assistant-app.ps1")

# The API in Release. No build servers stay behind (CLAUDE.md: leftover MSBuild processes lock files).
$api = Join-Path $Out "Api"
& dotnet publish (Join-Path $root "BackEnd\WebApp.API\WebApp.API.csproj") -c Release -o $api --disable-build-servers -nodeReuse:false
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)." }

# This machine's settings and keys never go to a server.
Get-ChildItem $api -Filter "appsettings*.json" | Remove-Item -Force
if (Test-Path (Join-Path $api "App_Data")) { Remove-Item (Join-Path $api "App_Data") -Recurse -Force }

# The version, beside the API: a server has no release\ folder above it (ProductVersion reads either).
Copy-Item (Join-Path $PSScriptRoot "version.txt") $api

# The web pages without their sources and tools (the API would not serve those anyway).
$web = Join-Path $Out "FrontEnd"
robocopy (Join-Path $root "FrontEnd") $web /E /XD ts node_modules tests /XF package.json package-lock.json tsconfig.json CLAUDE.md /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "Copying the web pages failed (robocopy $LASTEXITCODE)." }

# The sample data (optional, after the first start), the plain settings file and the server's script.
New-Item -ItemType Directory -Force (Join-Path $Out "db") | Out-Null
Copy-Item (Join-Path $root "db\sample-organization.sql"), (Join-Path $root "db\sample-leave-request.sql"), (Join-Path $root "db\package-inventory.sql") (Join-Path $Out "db")
Copy-Item (Join-Path $PSScriptRoot "setup\appsettings.json") (Join-Path $Out "appsettings.example.json")
Copy-Item (Join-Path $PSScriptRoot "server\deploy.ps1") $Out

# What a server cannot run without.
foreach ($must in "Api\WebApp.API.dll", "Api\version.txt", "Api\App.Processes.dll", "Api\web.config", "Api\livekit\livekit-server.exe", "FrontEnd\index.html", "FrontEnd\js\main.js", "FrontEnd\downloads\ArvordAI.exe") {
    if (-not (Test-Path (Join-Path $Out $must))) { throw "Missing in the bundle: $must" }
}
foreach ($never in "Api\App_Data", "Api\appsettings.json", "Api\appsettings.Development.json") {
    if (Test-Path (Join-Path $Out $never)) { throw "Must not be in the bundle: $never" }
}
$files = Get-ChildItem $Out -Recurse -File
"Built $Out - $($files.Count) files, $([math]::Round(($files | Measure-Object Length -Sum).Sum / 1MB, 1)) MB"
