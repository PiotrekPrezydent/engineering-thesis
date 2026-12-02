# starts the API for a local run (profile http, http://localhost:5273); prepares .env first
$ErrorActionPreference = 'Stop'

$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
& (Join-Path $PSScriptRoot 'setup-dev.ps1')

$listener = Get-NetTCPConnection -LocalPort 5273 -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1
if ($listener) {
    $owner = Get-Process -Id $listener.OwningProcess -ErrorAction SilentlyContinue
    $name = if ($owner) { $owner.ProcessName } else { 'unknown' }
    Write-Host "port 5273 is in use by process $name (id $($listener.OwningProcess)); stop it and run again"
    exit 1
}

Write-Host ""
Write-Host "panel: http://localhost:5273/panel/ (login bob or room-101)"
Write-Host "password: Dara/src/Server/Apps/API/.env, key Seed__UserPassword"
Write-Host ""

& dotnet run --project (Join-Path $repo 'Dara\src\Server\Apps\API') --launch-profile http
exit $LASTEXITCODE
