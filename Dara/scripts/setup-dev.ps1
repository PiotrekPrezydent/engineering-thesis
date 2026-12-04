# prepares Dara/.env for a local run, the one writer of that file: creates it from Dara/.env.example (or moves the old
# Dara/src/Api/Dara.Api/.env there once), adds keys of the template missing in it and fills the empty secrets
# (Jwt__SigningKey, MSSQL_SA_PASSWORD, ConnectionStrings__Dara built from it, Seed__UserPassword); a value that is set
# is never changed and a key outside the template is never removed, only listed; prints no secret.
# -DryRun prints what it would do and writes nothing.
param(
    [switch]$DryRun
)
$ErrorActionPreference = 'Stop'

$dara = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$examplePath = Join-Path $dara '.env.example'
$envPath = Join-Path $dara '.env'
# the place of .env until TASK-ENG-068
$oldEnvPath = Join-Path $dara 'src\Api\Dara.Api\.env'
# keys nothing reads any more (the seed of the api before TASK-ENG-063, the disk file store before TASK-ENG-064)
$retiredKeys = @('Seed__Enabled', 'Seed__WaitTimeout', 'Seed__AgentProvider', 'Seed__AgentModel', 'Seed__AgentApiKey', 'Plugins__FilesFolder')
$utf8 = New-Object System.Text.UTF8Encoding($false)
$prefix = if ($DryRun) { 'would have ' } else { '' }

function Say([string]$text) { Write-Host "$prefix$text" }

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

function Get-Key([string]$line) {
    if ($line -match '^\s*([^#=\s][^=]*?)\s*=') { return $Matches[1] }
    return $null
}

if (-not (Test-Path $examplePath)) { throw ".env.example not found: $examplePath" }
$exampleLines = [IO.File]::ReadAllLines($examplePath, $utf8)

# the old .env moves once; with both files only Dara/.env counts
$source = $envPath
$moved = $false
if (-not (Test-Path $envPath) -and (Test-Path $oldEnvPath)) {
    Say "moved src/Api/Dara.Api/.env to Dara/.env (its values stay)"
    $moved = $true
    if ($DryRun) { $source = $oldEnvPath } else { Move-Item -LiteralPath $oldEnvPath -Destination $envPath }
} elseif (Test-Path $oldEnvPath) {
    Write-Host "src/Api/Dara.Api/.env is not read any more (Dara/.env is), delete it"
}

$lines = New-Object System.Collections.Generic.List[string]
if (Test-Path $source) {
    foreach ($l in [IO.File]::ReadAllLines($source, $utf8)) { $lines.Add($l) }
}
$created = $lines.Count -eq 0
$changed = $false

function Find-Key([string]$key) {
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ((Get-Key $lines[$i]) -eq $key) { return $i }
    }
    return -1
}

# keys of the template missing in .env, each with the comment above it (commented optional keys stay in the template)
if ($created) {
    foreach ($l in $exampleLines) { $lines.Add($l) }
    Say "created Dara/.env from .env.example"
    $changed = $true
} else {
    $pendingComments = New-Object System.Collections.Generic.List[string]
    foreach ($l in $exampleLines) {
        $key = Get-Key $l
        if ($key) {
            if ((Find-Key $key) -lt 0) {
                if ($pendingComments.Count -gt 0) {
                    $lines.Add('')
                    foreach ($c in $pendingComments) { $lines.Add($c) }
                }
                $lines.Add($l)
                Say "added missing key $key"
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

if (Set-IfEmpty 'Jwt__SigningKey' (New-SigningKey)) { Say "filled Jwt__SigningKey"; $changed = $true }
if (Set-IfEmpty 'Seed__UserPassword' (New-RandomText 16)) { Say "filled Seed__UserPassword"; $changed = $true }
if (Set-IfEmpty 'MSSQL_SA_PASSWORD' (New-SqlPassword)) { Say "filled MSSQL_SA_PASSWORD"; $changed = $true }

# the server of Dara/docker-compose.yml with the sa password of this file
$saIndex = Find-Key 'MSSQL_SA_PASSWORD'
$saPassword = $lines[$saIndex].Substring($lines[$saIndex].IndexOf('=') + 1).Trim()
if (Set-IfEmpty 'ConnectionStrings__Dara' "Server=localhost,1433;User Id=sa;Password=$saPassword;TrustServerCertificate=True") { Say "filled ConnectionStrings__Dara"; $changed = $true }

# keys outside the template stay; old ones are named, the rest are overrides of appsettings.json
$templateKeys = @($exampleLines | ForEach-Object { Get-Key $_ } | Where-Object { $_ })
$extraKeys = @($lines | ForEach-Object { Get-Key $_ } | Where-Object { $_ -and $templateKeys -notcontains $_ })
$retired = @($extraKeys | Where-Object { $retiredKeys -contains $_ })
$overrides = @($extraKeys | Where-Object { $retiredKeys -notcontains $_ })
if ($retired.Count -gt 0) { Write-Host "keys nothing reads any more, remove them from Dara/.env: $($retired -join ', ')" }
if ($overrides.Count -gt 0) { Write-Host "keys outside .env.example (they override appsettings.json): $($overrides -join ', ')" }

if ($DryRun) {
    if (-not $changed -and -not $moved) { Write-Host "Dara/.env is ready, nothing would change" }
} elseif ($changed) {
    [IO.File]::WriteAllText($envPath, (($lines -join "`n") + "`n"), $utf8)
} elseif (-not $moved) {
    Write-Host "Dara/.env is ready, nothing changed"
}
