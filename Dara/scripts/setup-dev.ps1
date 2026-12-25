# prepares the three .env files of a local run, the one writer of them: each one is created from the template next to
# it (.env.example), gets the keys of its template it lacks and has its empty secrets filled; a value that is set is
# never changed and a key outside the template is never removed, only named. Prints no secret.
#   Dara/.env                              docker compose: MSSQL_SA_PASSWORD
#   Dara/src/.env                          Dara.Api and Dara.Storage.Api: Jwt__SigningKey, ConnectionStrings__Dara
#                                          (built from MSSQL_SA_PASSWORD), Modules__Groups__ApiKeyProtection__Key,
#                                          Modules__Identity__ClientCodes__Key, Storage__ApiKeys__0; Dara.MigrationService reads it too
#   Dara/tools/Dara.MigrationService/.env  the seed: ServerAdmin*, Seed__Accounts__Password; the keys of model
#                                          providers stay as written by hand
# An older Dara/.env keeps its MSSQL_SA_PASSWORD (SQL Server in Docker knows it); its other keys are only named.
# Nothing is started: Dara.Storage.Api listens on Urls of its appsettings.json (http://localhost:5290), the default file
# storage server of Dara.MigrationService points there.
# -DryRun prints what it would do and writes nothing.
param(
    [switch]$DryRun
)
$ErrorActionPreference = 'Stop'

$dara = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$utf8 = New-Object System.Text.UTF8Encoding($false)
$prefix = if ($DryRun) { 'would have ' } else { '' }
# keys nothing reads any more (the old seed and the old default file storage server, the old seed of the api, the old
# disk file store)
$retiredKeys = @('Seed__UserPassword', 'Storage__DefaultServer__ApiKey', 'Storage__DefaultServer__OwnerLogin',
    'Seed__Enabled', 'Seed__WaitTimeout', 'Seed__AgentProvider', 'Seed__AgentModel', 'Seed__AgentApiKey', 'Plugins__FilesFolder')

function Say([string]$text) { Write-Host "$prefix$text" }

function New-RandomText([int]$length) {
    $chars = 'abcdefghijkmnopqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789'
    # a byte from the limit up is drawn again, else the first characters would come more often (GetInt32 of the generator
    # is missing in windows powershell)
    $limit = 256 - 256 % $chars.Length
    $byte = New-Object byte[] 1
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    $text = ''
    while ($text.Length -lt $length) {
        $rng.GetBytes($byte)
        if ($byte[0] -lt $limit) { $text += $chars[$byte[0] % $chars.Length] }
    }
    $rng.Dispose()
    return $text
}

# the sa password of SQL Server needs three of four classes: upper case, lower case and digits here (no symbols, so it
# stays plain in the connection string and in docker compose)
function New-SqlPassword {
    do { $text = New-RandomText 24 } while ($text -cnotmatch '[A-Z]' -or $text -cnotmatch '[a-z]' -or $text -notmatch '[0-9]')
    return $text
}

function New-Base64Key([int]$size) {
    $bytes = New-Object byte[] $size
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    $rng.GetBytes($bytes)
    $rng.Dispose()
    return [Convert]::ToBase64String($bytes)
}

function Get-Key([string]$line) {
    if ($line -match '^\s*([^#=\s][^=]*?)\s*=') { return $Matches[1] }
    return $null
}

# one .env file with the lines of its template; Name is the path from the folder above Dara for the messages
function Open-EnvFile([string]$relative) {
    $path = Join-Path $dara $relative
    $examplePath = "$path.example"
    if (-not (Test-Path $examplePath)) { throw "template not found: $examplePath" }

    $lines = New-Object System.Collections.Generic.List[string]
    if (Test-Path $path) {
        foreach ($l in [IO.File]::ReadAllLines($path, $utf8)) { $lines.Add($l) }
    }
    $example = [IO.File]::ReadAllLines($examplePath, $utf8)
    return @{
        Name = 'Dara/' + $relative.Replace('\', '/')
        Path = $path
        Example = $example
        Keys = @($example | ForEach-Object { Get-Key $_ } | Where-Object { $_ })
        # commented keys of the template: optional, written by hand, never added
        OptionalKeys = @($example | Where-Object { $_ -match '^\s*#\s*([A-Za-z_][A-Za-z0-9_]*)\s*=' } | ForEach-Object { $Matches[1] })
        Lines = $lines
        Changed = $false
    }
}

# the line of a key that counts for the hosts: the last one with a value, else the last one
function Find-Key($file, [string]$key) {
    $found = -1
    for ($i = $file.Lines.Count - 1; $i -ge 0; $i--) {
        if ((Get-Key $file.Lines[$i]) -ne $key) { continue }
        if ((Get-LineValue $file.Lines[$i]).Length -gt 0) { return $i }
        if ($found -lt 0) { $found = $i }
    }
    return $found
}

function Get-LineValue([string]$line) {
    return $line.Substring($line.IndexOf('=') + 1).Trim()
}

function Get-Value($file, [string]$key) {
    $index = Find-Key $file $key
    if ($index -lt 0) { return '' }
    return Get-LineValue $file.Lines[$index]
}

# a new file is the template; an existing one gets the keys of the template it lacks, each with the comment above it
# (commented optional keys stay in the template)
function Add-TemplateKeys($file) {
    if ($file.Lines.Count -eq 0) {
        foreach ($l in $file.Example) { $file.Lines.Add($l) }
        Say "created $($file.Name) from its template"
        $file.Changed = $true
        return
    }

    $pendingComments = New-Object System.Collections.Generic.List[string]
    foreach ($l in $file.Example) {
        $key = Get-Key $l
        if ($key) {
            if ((Find-Key $file $key) -lt 0) {
                if ($pendingComments.Count -gt 0) {
                    $file.Lines.Add('')
                    foreach ($c in $pendingComments) { $file.Lines.Add($c) }
                }
                $file.Lines.Add($l)
                Say "added missing key $key to $($file.Name)"
                $file.Changed = $true
            }
            $pendingComments.Clear()
        } elseif ($l.Trim().StartsWith('#')) {
            $pendingComments.Add($l)
        } else {
            $pendingComments.Clear()
        }
    }
}

function Set-IfEmpty($file, [string]$key, [string]$value) {
    $index = Find-Key $file $key
    if ($index -ge 0 -and (Get-Value $file $key).Length -gt 0) { return }

    if ($index -lt 0) { $file.Lines.Add("$key=$value") } else { $file.Lines[$index] = "$key=$value" }
    Say "filled $key in $($file.Name)"
    $file.Changed = $true
}

# keys outside the template of a file: retired ones, ones of another file (not read here), the rest overrides of
# appsettings.json (docker compose reads none of them from Dara/.env)
function Show-OtherKeys($file, $files) {
    $other = @($file.Lines | ForEach-Object { Get-Key $_ } |
        Where-Object { $_ -and $file.Keys -notcontains $_ -and $file.OptionalKeys -notcontains $_ })
    $retired = @($other | Where-Object { $retiredKeys -contains $_ })
    if ($retired.Count -gt 0) { Write-Host "keys nothing reads any more, remove them from $($file.Name): $($retired -join ', ')" }

    $rest = @($other | Where-Object { $retiredKeys -notcontains $_ })
    foreach ($f in $files) {
        if ($f.Name -eq $file.Name) { continue }
        $moved = @($rest | Where-Object { $f.Keys -contains $_ })
        if ($moved.Count -gt 0) { Write-Host "keys of $($f.Name) found in $($file.Name), not read there: $($moved -join ', ')" }
        $rest = @($rest | Where-Object { $f.Keys -notcontains $_ })
    }

    if ($rest.Count -eq 0) { return }
    if ($file.Name -eq 'Dara/.env') {
        Write-Host "keys docker compose does not read in Dara/.env: $($rest -join ', ')"
    } else {
        Write-Host "keys outside the template of $($file.Name) (they override appsettings.json): $($rest -join ', ')"
    }
}

# a change of an earlier line of such a key has no effect
function Show-RepeatedKeys($file) {
    $repeated = @($file.Lines | ForEach-Object { Get-Key $_ } | Where-Object { $_ } | Group-Object | Where-Object { $_.Count -gt 1 } | ForEach-Object { $_.Name })
    if ($repeated.Count -gt 0) { Write-Host "keys set more than once in $($file.Name), only the last value counts: $($repeated -join ', ')" }
}

# the driver connects to the network addresses of the computer for localhost, compose publishes only 127.0.0.1
function Show-LocalhostServer($file) {
    if ((Get-Value $file 'ConnectionStrings__Dara') -match '(^|;)\s*(Server|Data Source|Address|Addr|Network Address)\s*=\s*(tcp:)?(localhost|\(local\)|\.)\s*(,|;|$)') {
        Write-Host "ConnectionStrings__Dara of $($file.Name) names localhost, SQL Server of docker compose answers only on 127.0.0.1: write 127.0.0.1 for the server"
    }
}

function Save-EnvFile($file) {
    if ($file.Changed -and -not $DryRun) {
        [IO.File]::WriteAllText($file.Path, (($file.Lines -join "`n") + "`n"), $utf8)
    }
}

$compose = Open-EnvFile '.env'
$servers = Open-EnvFile 'src\.env'
$seed = Open-EnvFile 'tools\Dara.MigrationService\.env'
$files = @($compose, $servers, $seed)

foreach ($f in $files) { Add-TemplateKeys $f }

Set-IfEmpty $compose 'MSSQL_SA_PASSWORD' (New-SqlPassword)

# the server of Dara/docker-compose.yml with the sa password of Dara/.env
$saPassword = Get-Value $compose 'MSSQL_SA_PASSWORD'
Set-IfEmpty $servers 'Jwt__SigningKey' (New-Base64Key 48)
Set-IfEmpty $servers 'ConnectionStrings__Dara' "Server=127.0.0.1,1433;User Id=sa;Password=$saPassword;TrustServerCertificate=True"
Set-IfEmpty $servers 'Modules__Groups__ApiKeyProtection__Key' (New-Base64Key 32)
Set-IfEmpty $servers 'Modules__Identity__ClientCodes__Key' (New-Base64Key 32)
Set-IfEmpty $servers 'Storage__ApiKeys__0' (New-RandomText 32)

Set-IfEmpty $seed 'ServerAdminLogin' 'admin'
Set-IfEmpty $seed 'ServerAdminEmail' 'admin@dara.local'
Set-IfEmpty $seed 'ServerAdminPassword' (New-RandomText 16)
Set-IfEmpty $seed 'Seed__Accounts__Password' (New-RandomText 16)

foreach ($f in $files) {
    Show-OtherKeys $f $files
    Show-RepeatedKeys $f
    Save-EnvFile $f
}
Show-LocalhostServer $servers

if (@($files | Where-Object { $_.Changed }).Count -eq 0) {
    if ($DryRun) { Write-Host "the .env files are ready, nothing would change" } else { Write-Host "the .env files are ready, nothing changed" }
}
