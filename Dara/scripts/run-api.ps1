# starts the API for a local run (profile http, http://localhost:5273): prepares the three .env files (setup-dev.ps1),
# starts SQL Server in Docker (Dara/docker-compose.yml, which reads Dara/.env), runs Dara.MigrationService with
# --seed dev (migrations of every module; on empty databases ServerAdmin, the default file storage server and the
# development data: five accounts, a group of alice), then the API. -Reset drops the databases first. The file storage
# server Dara.Storage.Api runs on its own (http://localhost:5290), the command is printed at the end
param(
    [switch]$Reset
)
$ErrorActionPreference = 'Stop'

$dara = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
& (Join-Path $PSScriptRoot 'setup-dev.ps1')

$listener = Get-NetTCPConnection -LocalPort 5273 -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1
if ($listener) {
    $owner = Get-Process -Id $listener.OwningProcess -ErrorAction SilentlyContinue
    $name = if ($owner) { $owner.ProcessName } else { 'unknown' }
    Write-Host "port 5273 is in use by process $name (id $($listener.OwningProcess)); stop it and run again"
    exit 1
}

$arguments = @('run', '--project', (Join-Path $dara 'src\Api\Dara.Api'), '--launch-profile', 'http')
if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
    Write-Host "docker not found: install Docker Desktop and start it"
    exit 1
}
Write-Host "SQL Server: docker compose up (Dara/docker-compose.yml)"
& docker compose --project-directory $dara -f (Join-Path $dara 'docker-compose.yml') up -d --wait
if ($LASTEXITCODE -ne 0) {
    Write-Host "SQL Server did not start; is Docker Desktop running?"
    exit $LASTEXITCODE
}

$migrationArguments = @('run', '--project', (Join-Path $dara 'tools\Dara.MigrationService'), '--', '--seed', 'dev')
if ($Reset) { $migrationArguments += '--reset' }
& dotnet @migrationArguments
if ($LASTEXITCODE -ne 0) {
    Write-Host "Dara.MigrationService failed, the API does not start"
    exit $LASTEXITCODE
}
Write-Host "accounts: bob, room-101, alice, carol, dave; password: Dara/tools/Dara.MigrationService/.env, key Seed__Accounts__Password"

Write-Host ""
Write-Host "file storage server (plugins), in another terminal: dotnet run --project $(Join-Path $dara 'src\Api\Dara.Storage.Api')"
Write-Host "panel: http://localhost:5273/"
Write-Host ""
& dotnet @arguments
exit $LASTEXITCODE
