# The stack of the scenarios of chapter 5: an own export and build of a commit, an own LocalDB instance and own files.
#   stack.ps1 up [-Commit <hash>]   exports and builds Dara and the plugins of the scenarios, creates and seeds the databases
#   node run.mjs [...]              runs the scenarios, see README.md
#   stack.ps1 down                  stops the programs of the stack, drops its databases and deletes its files
param([Parameter(Mandatory)][ValidateSet('up', 'down')][string]$Action, [string]$Commit = 'HEAD')

$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path "$PSScriptRoot\..\..").Path
$instance = 'DaraScenarios'                          # stack.mjs has the same name and folder
$folder = "$env:LOCALAPPDATA\Temp\dara-scenarios"    # not $env:TEMP, which can be a short path
$modules = 'Identity', 'Authorization', 'Groups', 'Plugins'

function Assert-Exit([string]$What) { if ($LASTEXITCODE -ne 0) { throw "$What ended with $LASTEXITCODE" } }

function Invoke-Sql([string]$Query) {
    sqlcmd -S "(localdb)\$instance" -E -b -Q $Query
    Assert-Exit 'sqlcmd'
}

function Start-Stack {
    if (Test-Path $folder) { throw "$folder exists: run 'stack.ps1 down' first" }
    if ((sqllocaldb info) -contains $instance) { throw "the LocalDB instance $instance exists: run 'stack.ps1 down' first" }
    'src', 'build', 'databases', 'storage', 'logs' | ForEach-Object { New-Item -ItemType Directory "$folder\$_" | Out-Null }

    $hash = git -C $repository rev-parse $Commit; Assert-Exit 'git rev-parse'
    Set-Content "$folder\commit.txt" $hash -Encoding ascii
    git -C $repository archive -o "$folder\src.tar" $hash Dara; Assert-Exit 'git archive'
    tar -xf "$folder\src.tar" -C "$folder\src"; Assert-Exit 'tar'
    Push-Location "$folder\src\Dara"
    try {
        dotnet build Dara.slnx -c Release "-p:SourceRevisionId=$hash" "-p:DaraArtifactsPath=$folder\build\\" -v q -nologo |
            Select-Object -Last 4
        Assert-Exit 'dotnet build'
    }
    finally { Pop-Location }

    # the plugins are no projects of the solution, so the server is built without any knowledge of them
    Copy-Item "$PSScriptRoot\plugins" "$folder\src\plugins" -Recurse
    foreach ($plugin in Get-ChildItem "$folder\src\plugins" -Directory) {
        dotnet build $plugin.FullName -c Release -o "$folder\plugins\$($plugin.Name)" -v q -nologo | Out-Null
        Assert-Exit "the build of $($plugin.Name)"
    }
    Set-Content "$folder\plugins\text.dll" 'this is not an assembly' -Encoding ascii

    sqllocaldb create $instance -s; Assert-Exit 'sqllocaldb create'
    foreach ($module in $modules) {
        $file = "$folder\databases\Dara_$module"
        Invoke-Sql ("CREATE DATABASE [Dara_$module] ON (NAME=Dara_$module, FILENAME='$file.mdf') " +
            "LOG ON (NAME=Dara_${module}_log, FILENAME='${file}_log.ldf')")
    }
    "ready: $hash in $folder"
}

function Stop-Stack {
    Get-Process | Where-Object { $_.Path -and $_.Path.StartsWith("$folder\", 'OrdinalIgnoreCase') } |
        ForEach-Object { "stopping $($_.Id) $($_.Name)"; Stop-Process -Id $_.Id -Force }
    if ((sqllocaldb info) -contains $instance) {
        foreach ($module in $modules) {
            Invoke-Sql ("IF DB_ID('Dara_$module') IS NOT NULL BEGIN " +
                "ALTER DATABASE [Dara_$module] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [Dara_$module] END")
        }
        sqllocaldb stop $instance; sqllocaldb delete $instance; Assert-Exit 'sqllocaldb delete'
    }
    $left = @($folder, "$env:LOCALAPPDATA\Microsoft\Microsoft SQL Server Local DB\Instances\$instance")
    $left += Get-ChildItem "$env:LOCALAPPDATA\Dara" -Directory -Filter 'scenario-*' -ErrorAction SilentlyContinue |
        ForEach-Object FullName
    foreach ($path in $left) { if (Test-Path $path) { Remove-Item $path -Recurse -Force -Confirm:$false; "deleted $path" } }
}

if ($Action -eq 'up') { Start-Stack } else { Stop-Stack }
