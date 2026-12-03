# prepares Dara/src/Api/Dara.Api/.env for a local run: creates it from .env.example, adds missing keys and fills
# the empty secrets (Jwt__SigningKey, MSSQL_SA_PASSWORD, ConnectionStrings__Dara built from it, Seed__UserPassword);
# existing values are never changed; prints no secret
$ErrorActionPreference = 'Stop'

$apiFolder = Join-Path $PSScriptRoot '..\src\Api\Dara.Api'
$examplePath = Join-Path $apiFolder '.env.example'
$envPath = Join-Path $apiFolder '.env'
$utf8 = New-Object System.Text.UTF8Encoding($false)

function New-RandomText([int]$length) {
    $chars = 'abcdefghijkmnopqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789'
    $bytes = New-Object byte[] $length
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    $rng.GetBytes($bytes)
    $rng.Dispose()
    $text = ''
    foreach ($b in $bytes) { $text += $chars[$b % $chars.Length] }
    return $text
}

# the sa password of SQL Server needs three of four classes: upper case, lower case and digits here (no symbols, so it
# stays plain in the connection string and in docker compose)
function New-SqlPassword {
    do { $text = New-RandomText 24 } while ($text -cnotmatch '[A-Z]' -or $text -cnotmatch '[a-z]' -or $text -notmatch '[0-9]')
    return $text
}

function New-SigningKey {
    $bytes = New-Object byte[] 48
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    $rng.GetBytes($bytes)
    $rng.Dispose()
    return [Convert]::ToBase64String($bytes)
}

if (-not (Test-Path $examplePath)) { throw ".env.example not found: $examplePath" }
$exampleLines = [IO.File]::ReadAllLines($examplePath, $utf8)

$lines = New-Object System.Collections.Generic.List[string]
if (Test-Path $envPath) {
    foreach ($l in [IO.File]::ReadAllLines($envPath, $utf8)) { $lines.Add($l) }
}
$created = $lines.Count -eq 0
$changed = $false

function Find-Key([string]$key) {
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -match '^\s*([^#=\s][^=]*?)\s*=') {
            if ($Matches[1] -eq $key) { return $i }
        }
    }
    return -1
}

# keys of the example missing in .env (commented optional keys stay comments of the example only)
if ($created) {
    foreach ($l in $exampleLines) { $lines.Add($l) }
    Write-Host "created .env from .env.example"
    $changed = $true
} else {
    $pendingComments = New-Object System.Collections.Generic.List[string]
    foreach ($l in $exampleLines) {
        if ($l -match '^\s*([^#=\s][^=]*?)\s*=') {
            $key = $Matches[1]
            if ((Find-Key $key) -lt 0) {
                if ($pendingComments.Count -gt 0) {
                    $lines.Add('')
                    foreach ($c in $pendingComments) { $lines.Add($c) }
                }
                $lines.Add($l)
                Write-Host "added missing key $key"
                $changed = $true
            }
            $pendingComments.Clear()
        } elseif ($l.Trim().StartsWith('#')) {
            $pendingComments.Add($l)
        } else {
            $pendingComments.Clear()
        }
    }
}

function Set-IfEmpty([string]$key, [string]$value) {
    $index = Find-Key $key
    if ($index -lt 0) {
        $lines.Add("$key=$value")
        return $true
    }
    $current = $lines[$index].Substring($lines[$index].IndexOf('=') + 1).Trim()
    if ($current.Length -eq 0) {
        $lines[$index] = "$key=$value"
        return $true
    }
    return $false
}

if (Set-IfEmpty 'Jwt__SigningKey' (New-SigningKey)) { Write-Host "filled Jwt__SigningKey"; $changed = $true }
if (Set-IfEmpty 'Seed__UserPassword' (New-RandomText 16)) { Write-Host "filled Seed__UserPassword"; $changed = $true }
if (Set-IfEmpty 'MSSQL_SA_PASSWORD' (New-SqlPassword)) { Write-Host "filled MSSQL_SA_PASSWORD"; $changed = $true }

# the server of Dara/docker-compose.yml with the sa password of this file
$saIndex = Find-Key 'MSSQL_SA_PASSWORD'
$saPassword = $lines[$saIndex].Substring($lines[$saIndex].IndexOf('=') + 1).Trim()
if (Set-IfEmpty 'ConnectionStrings__Dara' "Server=localhost,1433;User Id=sa;Password=$saPassword;TrustServerCertificate=True") { Write-Host "filled ConnectionStrings__Dara"; $changed = $true }

if ($changed) {
    [IO.File]::WriteAllText($envPath, (($lines -join "`n") + "`n"), $utf8)
} else {
    Write-Host ".env is ready, nothing changed"
}
