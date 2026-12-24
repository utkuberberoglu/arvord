<#
  Runs the product's tests (README decision 12): the rule tests, and the system tests - the real API on a scratch
  database of each configured engine, called as real people; each scratch database is dropped at the end. For the
  product's developers and for a company after a setup or an update: "does the product work on this server?".

    powershell -ExecutionPolicy Bypass -File release\test.ps1
    powershell -ExecutionPolicy Bypass -File release\test.ps1 -Engines PostgreSql
    powershell -ExecutionPolicy Bypass -File release\test.ps1 -Area Chat          # the tests of one area (App.Tests.Features.Chat)
    powershell -ExecutionPolicy Bypass -File release\test.ps1 -Area FrontEnd      # only the web pages' rules (FrontEnd/tests, Node)
    powershell -ExecutionPolicy Bypass -File release\test.ps1 -Filter "*.SignInTests.A_recovery_code*"   # tests by name

  -Filter: a test's full name (App.Tests.Features.Auth.SignInTests.A_recovery_code_signs_in_once), with '*' at its start
  and/or end for several ("*.SignInTests.*" is a class). It picks among the .NET tests and leaves out the web pages'
  ones; with -Area FrontEnd it picks the web pages' tests by their title instead ("*timer*"). With -Area both narrow.

  The servers (BackEnd\WebApp.API\appsettings.json): Tests:SqlServer / Tests:PostgreSql - a connection the tests may create a
  database with; its database name is never used - else the server of ConnectionStrings:Database for Database:Engine. The
  login needs the right to create a database (SQL Server: dbcreator; PostgreSQL: CREATEDB).
  The tests are built outside the installation (a running API keeps its own files locked) and leave no process behind.
  The results: release\out\tests\<time>.html (to read) and .trx (for tools).
#>
param(
    [string[]]$Engines = @(),
    [string]$Area = "",
    [string]$Filter = ""
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$build = Join-Path ([IO.Path]::GetTempPath()) ("arvord-tests-" + [Guid]::NewGuid().ToString("N").Substring(0, 8))
$results = Join-Path $root "release\out\tests"
$stamp = Get-Date -Format "yyyyMMdd-HHmmss"

$env:Tests__Root = $root
if ($Engines.Count -gt 0) { $env:Tests__Engines = $Engines -join "," } else { Remove-Item Env:Tests__Engines -ErrorAction SilentlyContinue }

try {
    $failed = 0
    if ($Area -ne "FrontEnd") {
        Write-Host "Building the tests ..."
        dotnet build (Join-Path $root "BackEnd\App.Tests\App.Tests.csproj") -o $build --disable-build-servers -nodeReuse:false -v q -clp:ErrorsOnly
        if ($LASTEXITCODE -ne 0) { throw "The tests could not be built (see the errors above)." }

        New-Item -ItemType Directory -Force -Path $results | Out-Null
        $arguments = @("-noLogo", "-html", (Join-Path $results "$stamp.html"), "-trx", (Join-Path $results "$stamp.trx"))
        if ($Area -ne "") { $arguments += @("-namespace", "App.Tests.Features.$Area", "-namespace", "App.Tests.Rules") }
        if ($Filter -ne "") { $arguments += @("-method", $Filter) }
        Push-Location $build
        try {
            & (Join-Path $build "App.Tests.exe") @arguments
            $failed = $LASTEXITCODE
        } finally { Pop-Location }
    }

    # The web pages' own small rules (FrontEnd/tests, Node's built-in test runner: no package to install), on the
    # compiled js/ the pages run. Without Node (an installation that only takes the compiled pages) they are skipped.
    if (($Area -eq "" -and $Filter -eq "") -or $Area -eq "FrontEnd") {
        if (Get-Command node -ErrorAction SilentlyContinue) {
            Push-Location (Join-Path $root "FrontEnd")
            try {
                if (Test-Path "node_modules\typescript") { & npx tsc -p . ; if ($LASTEXITCODE -ne 0) { $failed = 1 } }
                Write-Host ""
                Write-Host "Web pages' rules (FrontEnd/tests):"
                # -Filter's '*' becomes the regular expression Node's runner takes for a test's title.
                $pattern = @()
                if ($Filter -ne "") { $pattern = @("--test-name-pattern=^" + ([regex]::Escape($Filter) -replace '\\\*', '.*') + '$') }
                & node --test --test-reporter=spec --import ./tests/setup.mjs @pattern "tests/*.test.mjs"
                if ($LASTEXITCODE -ne 0) { $failed = 1 }
            } finally { Pop-Location }
        } else {
            Write-Host "FrontEnd/tests skipped: Node.js is not installed." -ForegroundColor Yellow
        }
    }

    Write-Host ""
    if (Test-Path (Join-Path $results "$stamp.html")) { Write-Host "Report: $(Join-Path $results "$stamp.html")" }
    if ($failed -ne 0) {
        Write-Host "Some tests failed: each failure names the rule the product no longer keeps." -ForegroundColor Red
        exit 1
    }
    Write-Host "All tests passed." -ForegroundColor Green
}
finally {
    Remove-Item -Recurse -Force $build -ErrorAction SilentlyContinue
    Remove-Item Env:Tests__Root, Env:Tests__Engines -ErrorAction SilentlyContinue
}
