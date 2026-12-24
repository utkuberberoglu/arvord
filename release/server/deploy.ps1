<#
  Puts an Arvord server bundle (release\publish-server.ps1) in place on this IIS server. Runs on the server, from the
  bundle's folder, in PowerShell as administrator.

    powershell -ExecutionPolicy Bypass -File deploy.ps1 -Site C:\inetpub\arvord -Pool arvord `
        -HostName arvord.example.com -NodeIp 203.0.113.10 -Engine PostgreSql

  -Site gets Api\ (the IIS site's physical path) and FrontEnd\ (the web pages, Frontend:Path).
  The first run also makes what is missing: the app pool (No Managed Code, always running, never idle, no timed
  recycle - the API runs timers and the meetings' media server), the IIS site with an http binding for -HostName,
  Api\App_Data with write access for the pool, the meetings' firewall rules, and Api\appsettings.json from
  appsettings.example.json (the web pages' folder, the address, the media server's address and the database engine
  filled in). It then stops: fill in the connection string in Api\appsettings.json, start the pool and
  the site, and open the site at once: its setup page makes the first administrator (whoever opens it first can).
  Every later run only replaces the product's files. Never touched: Api\appsettings.json and Api\App_Data\ (keys, files,
  sign-in link). The server's one address is Server:Address in Api\appsettings.json (-HostName fills it in on the first
  run). The pool is stopped while the files change (IIS keeps the API's DLLs open).
#>
param(
    [Parameter(Mandatory = $true)][string]$Site,
    [Parameter(Mandatory = $true)][string]$Pool,
    [string]$HostName = "",
    [string]$NodeIp = "",
    [ValidateSet("", "SqlServer", "PostgreSql")][string]$Engine = ""
)
$ErrorActionPreference = "Stop"
Import-Module WebAdministration
$bundle = $PSScriptRoot
$api = Join-Path $Site "Api"
$web = Join-Path $Site "FrontEnd"
$settings = Join-Path $api "appsettings.json"
$first = -not (Test-Path $settings)
New-Item -ItemType Directory -Force $api, $web, (Join-Path $api "App_Data") | Out-Null

# The app pool and the site, if they are not there yet
if (-not (Test-Path "IIS:\AppPools\$Pool")) {
    New-WebAppPool -Name $Pool | Out-Null
    $p = "IIS:\AppPools\$Pool"
    Set-ItemProperty $p -Name managedRuntimeVersion -Value ""
    Set-ItemProperty $p -Name startMode -Value AlwaysRunning
    Set-ItemProperty $p -Name processModel.idleTimeout -Value ([TimeSpan]::Zero)
    Set-ItemProperty $p -Name processModel.loadUserProfile -Value $true
    Set-ItemProperty $p -Name recycling.periodicRestart.time -Value ([TimeSpan]::Zero)
    Stop-WebAppPool $Pool   # it runs only once its settings are filled in
    "App pool $Pool made."
}
if (-not (Get-Website | Where-Object { $_.Name -eq $Pool })) {
    if (-not $HostName) { throw "The IIS site $Pool is not there yet: give -HostName (e.g. arvord.example.com)." }
    New-Website -Name $Pool -PhysicalPath $api -ApplicationPool $Pool -Port 80 -HostHeader $HostName | Out-Null
    Set-ItemProperty "IIS:\Sites\$Pool" -Name applicationDefaults.preloadEnabled -Value $true
    Stop-Website -Name $Pool   # it starts only once its settings are filled in
    "IIS site $Pool made (http, $HostName). The certificate: wacs, N, this site."
}

# The product's files; the server's own are left alone
if ((Get-WebAppPoolState $Pool).Value -ne "Stopped") {
    Stop-WebAppPool $Pool
    for ($i = 0; $i -lt 60 -and (Get-WebAppPoolState $Pool).Value -ne "Stopped"; $i++) { Start-Sleep -Milliseconds 500 }
}
robocopy (Join-Path $bundle "Api") $api /MIR /XD App_Data /XF appsettings.json /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "Copying the API failed (robocopy $LASTEXITCODE)." }
robocopy (Join-Path $bundle "FrontEnd") $web /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "Copying the web pages failed (robocopy $LASTEXITCODE)." }

if ($first) {
    # The pool writes its keys, files and the media server's settings in App_Data
    & icacls (Join-Path $api "App_Data") /grant "IIS AppPool\$($Pool):(OI)(CI)M" | Out-Null
    # The meetings' media ports (README "Meetings"); the server's provider may have a firewall of its own as well
    if (-not (Get-NetFirewallRule -DisplayName "Arvord meeting media UDP" -ErrorAction SilentlyContinue)) {
        New-NetFirewallRule -DisplayName "Arvord meeting media UDP" -Direction Inbound -Action Allow -Protocol UDP -LocalPort 50000-60000 | Out-Null
        New-NetFirewallRule -DisplayName "Arvord meeting media TCP" -Direction Inbound -Action Allow -Protocol TCP -LocalPort 7881 | Out-Null
        "Firewall: UDP 50000-60000 and TCP 7881 opened."
    }
    # The settings file, from the plain one
    $s = Get-Content -Raw -Encoding UTF8 (Join-Path $bundle "appsettings.example.json") | ConvertFrom-Json
    $s.Frontend.Path = $web
    if ($HostName) { $s.Server.Address = "https://$HostName" }   # the web, the API and the phone app's one address
    if ($Engine) { $s.Database.Engine = $Engine }
    if ($NodeIp) { $s | Add-Member -NotePropertyName Meetings -NotePropertyValue ([pscustomobject]@{ NodeIp = $NodeIp }) -Force }
    [IO.File]::WriteAllText($settings, ($s | ConvertTo-Json -Depth 10), (New-Object Text.UTF8Encoding $false))
    try {
        if ((Get-WindowsFeature Web-WebSockets).InstallState -ne "Installed") {
            Write-Warning "IIS WebSocket Protocol is not installed (chat and meetings need it): Install-WindowsFeature Web-WebSockets"
        }
    } catch { }
    ""
    "First install: fill in $settings -"
    "  ConnectionStrings:Database (and Database:Engine if -Engine was not given)."
    "Then: Start-WebAppPool $Pool; Start-Website $Pool, and open the site at once: its setup page makes the first"
    "  administrator (not a sample person's e-mail), and whoever opens it first can."
    return
}

Start-WebAppPool $Pool
"Updated $Site; pool $Pool started."
