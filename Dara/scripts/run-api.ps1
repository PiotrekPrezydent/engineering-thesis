# starts the API for a local run (profile http, http://localhost:5273); prepares .env first. The API seeds only with
# --seed <folder>: by default Dara/seeds/default (accounts bob and room-101), -Seed <folder> another one (relative to
# the current folder), -NoSeed none
param(
    [string]$Seed,
    [switch]$NoSeed
)
$ErrorActionPreference = 'Stop'

$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if ($NoSeed -and $Seed) {
    Write-Host "-NoSeed and -Seed exclude each other"
    exit 1
}
$seedFolder = $null
if (-not $NoSeed) {
    if (-not $Seed) { $Seed = Join-Path $repo 'Dara\seeds\default' }
    if (-not (Test-Path $Seed -PathType Container)) {
        Write-Host "seed folder not found: $Seed"
        exit 1
    }
    $seedFolder = (Resolve-Path $Seed).Path
}
& (Join-Path $PSScriptRoot 'setup-dev.ps1')

$listener = Get-NetTCPConnection -LocalPort 5273 -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1
if ($listener) {
    $owner = Get-Process -Id $listener.OwningProcess -ErrorAction SilentlyContinue
    $name = if ($owner) { $owner.ProcessName } else { 'unknown' }
    Write-Host "port 5273 is in use by process $name (id $($listener.OwningProcess)); stop it and run again"
    exit 1
}

Write-Host ""
Write-Host "panel: http://localhost:5273/"
if ($seedFolder) {
    Write-Host "seed: $seedFolder"
    Write-Host "default seed accounts: bob and room-101, password: Dara/src/Api/Dara.Api/.env, key Seed__UserPassword"
} else {
    Write-Host "no seed: the API starts without data"
}
Write-Host ""

$arguments = @('run', '--project', (Join-Path $repo 'Dara\src\Api\Dara.Api'), '--launch-profile', 'http')
if ($seedFolder) { $arguments += @('--', '--seed', $seedFolder) }
& dotnet @arguments
exit $LASTEXITCODE
