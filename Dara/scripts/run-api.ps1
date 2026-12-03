# starts the API for a local run (profile http, http://localhost:5273): prepares .env, starts SQL Server in Docker
# (Dara/docker-compose.yml), runs Dara.MigrationService (migrations of every module, the development data on empty
# databases: five accounts), then the API. -Reset drops the databases first
param(
    [switch]$Reset
)
$ErrorActionPreference = 'Stop'

$dara = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$envFile = Join-Path $dara 'src\Api\Dara.Api\.env'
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
& docker compose --project-directory $dara -f (Join-Path $dara 'docker-compose.yml') --env-file $envFile up -d --wait
if ($LASTEXITCODE -ne 0) {
    Write-Host "SQL Server did not start; is Docker Desktop running?"
    exit $LASTEXITCODE
}

$migrationArguments = @('run', '--project', (Join-Path $dara 'tools\Dara.MigrationService'))
if ($Reset) { $migrationArguments += @('--', '--reset') }
& dotnet @migrationArguments
if ($LASTEXITCODE -ne 0) {
    Write-Host "Dara.MigrationService failed, the API does not start"
    exit $LASTEXITCODE
}
Write-Host "accounts: bob, room-101, alice, carol, dave; password: Dara/src/Api/Dara.Api/.env, key Seed__UserPassword"

Write-Host ""
Write-Host "panel: http://localhost:5273/"
Write-Host ""
& dotnet @arguments
exit $LASTEXITCODE
