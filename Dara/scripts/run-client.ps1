# starts the console client of one instance: takes a login code (existing client) or a registration code (-New) from
# the running API with the password Seed__Accounts__Password of Dara/tools/Dara.MigrationService/.env, then runs the
# CLI with it; the accounts (bob,
# room-101, alice, carol, dave) come from the seed of Dara.MigrationService, which run-api.ps1 runs before the API;
# the seed adds no device client, so the first start of an instance needs -New
param(
    [string]$Client,
    [switch]$New,
    [string]$Name,
    [string]$Account = 'bob',
    [string]$Server = 'http://localhost:5273'
)
$ErrorActionPreference = 'Stop'

function Stop-Script([string]$message) {
    Write-Host $message
    exit 1
}

if ($New) {
    if (-not $Name) { Stop-Script "-New needs -Name <name>" }
    $instance = $Name
} else {
    if (-not $Client) { Stop-Script "give -Client <name> of an existing client, or -New -Name <name>" }
    $instance = $Client
}
$instance = $instance -replace '[^A-Za-z0-9_-]', ''
if ($instance.Length -eq 0 -or $instance.Length -gt 64) { Stop-Script "the name needs 1 to 64 letters, digits, - or _" }

$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$envPath = Join-Path $repo 'Dara\tools\Dara.MigrationService\.env'
if (-not (Test-Path $envPath)) { Stop-Script "Dara/tools/Dara.MigrationService/.env not found, run Dara/scripts/setup-dev.ps1 first" }
$password = $null
# the first value wins, as in the api (DotEnv)
foreach ($l in [IO.File]::ReadAllLines($envPath)) {
    if ($l -match '^\s*Seed__Accounts__Password\s*=(.*)$') { $password = $Matches[1].Trim(); break }
}
if (-not $password) { Stop-Script "Seed__Accounts__Password is empty in Dara/tools/Dara.MigrationService/.env, run Dara/scripts/setup-dev.ps1" }

$base = $Server.TrimEnd('/')

function Get-ErrorText($err) {
    $text = ''
    try {
        $stream = $err.Exception.Response.GetResponseStream()
        $text = (New-Object IO.StreamReader($stream)).ReadToEnd()
    } catch { }
    return $text
}

try {
    $body = @{ login = $Account; password = $password } | ConvertTo-Json
    $login = Invoke-WebRequest -Uri "$base/auth/login" -Method Post -Body $body -ContentType 'application/json' -UseBasicParsing
} catch {
    if ($null -eq $_.Exception.Response) { Stop-Script "the host does not answer at $base; start it with Dara/scripts/run-api.ps1" }
    Stop-Script "login of account '$Account' refused ($([int]$_.Exception.Response.StatusCode)); check the account and Seed__Accounts__Password in Dara/tools/Dara.MigrationService/.env; the accounts come from Dara.MigrationService (run-api.ps1 runs it), the host may run with an older .env"
}

# the cookie is marked Secure, so over http a session that sends it is built by hand
$session = New-Object Microsoft.PowerShell.Commands.WebRequestSession
foreach ($h in @($login.Headers['Set-Cookie'])) {
    $pair = ($h -split ';')[0]
    $at = $pair.IndexOf('=')
    $cookie = New-Object System.Net.Cookie($pair.Substring(0, $at), $pair.Substring($at + 1), '/', ([Uri]$base).Host)
    $session.Cookies.Add($cookie)
}

function Invoke-Account([string]$method, [string]$path) {
    return Invoke-RestMethod -Uri "$base$path" -Method $method -WebSession $session -UseBasicParsing
}

try {
    if ($New) {
        $code = (Invoke-Account 'Post' '/account/clients/registration-code').code
        $codeArgument = '--register-code'
    } else {
        # Windows PowerShell 5.1 may return the json array as one object
        $clients = @()
        foreach ($item in @(Invoke-Account 'Get' '/account/clients')) { $clients += $item }
        $found = $clients | Where-Object { $_.name -eq $Client } | Select-Object -First 1
        if (-not $found) {
            $names = ($clients | ForEach-Object { $_.name }) -join ', '
            Stop-Script "account '$Account' has no client '$Client'; its clients: $names"
        }
        $code = (Invoke-Account 'Post' "/account/clients/$($found.clientId)/login-code").code
        $codeArgument = '--login-code'
    }
} catch {
    if ($null -eq $_.Exception.Response) { Stop-Script "the host does not answer at $base; start it with Dara/scripts/run-api.ps1" }
    $status = [int]$_.Exception.Response.StatusCode
    $detail = Get-ErrorText $_
    if ($status -eq 409 -or $status -eq 403 -or $detail -match 'revoked') {
        Stop-Script "the client '$Client' cannot get a login code ($status), it may be revoked: $detail"
    }
    Stop-Script "the host refused the code ($status): $detail"
}
if (-not $code) { Stop-Script "the host returned no code" }

$cliArguments = @('--instance', $instance, '--server', $base, $codeArgument, $code)
# a new client registers under the name given to the script
if ($New) { $cliArguments += @('--name', $Name) }
& dotnet run --project (Join-Path $repo 'Dara\src\Clients\Dara.Clients.Cli') -- @cliArguments
exit $LASTEXITCODE
