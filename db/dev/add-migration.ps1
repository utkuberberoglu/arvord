<#
  Adds a migration for every database from the one model (CLAUDE.md "When changing the schema"): after the entity and its
  configuration (BackEnd/App.Persistence/AppDbContext.cs, AppDbContextSchema.cs) are changed.
  Usage, from the repo root:
    powershell -ExecutionPolicy Bypass -File db\dev\add-migration.ps1 -Name TicketDueDates
  Each database's migration lands in BackEnd\App.Persistence\Engines\<Engine>\Migrations. Read them; SQL written by hand
  goes in only for what the model cannot say, once per database. The API applies them at its next start.
  The engines are DatabaseEngine.Names (App.Persistence/Engines/DatabaseEngine.cs); a new database adds its name here too.
#>
param([Parameter(Mandatory = $true)][string]$Name)
$ErrorActionPreference = "Stop"
# No build server or MSBuild node stays behind (CLAUDE.md: leftover ones lock files and drag builds out).
$env:MSBUILDDISABLENODEREUSE = "1"; $env:DOTNET_CLI_USE_MSBUILD_SERVER = "0"; $env:UseSharedCompilation = "false"
$persistence = Join-Path $PSScriptRoot "..\..\BackEnd\App.Persistence"
foreach ($engine in "SqlServer", "PostgreSql") {
    dotnet ef migrations add $Name --project $persistence --startup-project $persistence --context "${engine}Context" --output-dir "Engines/$engine/Migrations"
    if ($LASTEXITCODE -ne 0) { throw "dotnet ef failed for $engine." }
}
# The first check builds again: the last "migrations add" built before writing its own files.
$build = @()
foreach ($engine in "SqlServer", "PostgreSql") {
    dotnet ef migrations has-pending-model-changes --project $persistence --startup-project $persistence --context "${engine}Context" @build
    if ($LASTEXITCODE -ne 0) { throw "The $engine model still has changes no migration has." }
    $build = @("--no-build")
}
