# rebuilds Dara.slnx from the folders on disk: every project and every file outside a project gets the solution folder
# of its location, where the folders of src/ count as root folders and every folder name starts with a capital letter
# (src/Modules/Identity -> /Modules/Identity/, tests/Api -> /Tests/Api/, scripts -> /Scripts/); the files at the root
# of Dara go to /Solution Items/. Files ignored by git, bin, obj and artifacts are left out.
# Usage (from anywhere): powershell -ExecutionPolicy Bypass -File Dara/scripts/update-solution.ps1
param([string]$Root = (Split-Path $PSScriptRoot -Parent))
$ErrorActionPreference = 'Stop'

$solutionName = 'Dara.slnx'
$skip = '(^|/)(bin|obj|artifacts|\.vs|\.idea|\.git)(/|$)|\.user$'

function Get-SolutionFolder([string]$dir) {
    if (-not $dir) { return '/Solution Items/' }
    $parts = @($dir.Split('/'))
    if ($parts[0] -eq 'src') { $parts = @($parts | Select-Object -Skip 1) }
    if ($parts.Count -eq 0) { return '/Solution Items/' }
    $parts = $parts | ForEach-Object { $_.Substring(0, 1).ToUpperInvariant() + $_.Substring(1) }
    return '/' + ($parts -join '/') + '/'
}

Push-Location $Root
try {
    # tracked files and new files git does not ignore
    $files = @(& git -c core.quotepath=off ls-files --cached --others --exclude-standard -- . |
        ForEach-Object { $_.Replace('\', '/') } | Where-Object { $_ -notmatch $skip -and (Test-Path -LiteralPath $_) } | Sort-Object -Unique)
    if ($LASTEXITCODE -ne 0) { throw 'git ls-files failed' }

    $projects = @($files | Where-Object { $_ -like '*.csproj' })
    $projectDirs = @($projects | ForEach-Object { (Split-Path $_ -Parent).Replace('\', '/') + '/' })
    $items = @($files | Where-Object {
        $f = $_
        $f -ne $solutionName -and -not ($projectDirs | Where-Object { $f.StartsWith($_) })
    })

    $folders = @{}
    function Add-Entry([string]$folder, [string]$entry) {
        $acc = ''
        foreach ($p in $folder.Trim('/').Split('/')) {
            $acc += "/$p"
            if (-not $folders.ContainsKey("$acc/")) { $folders["$acc/"] = New-Object System.Collections.ArrayList }
        }
        [void]$folders[$folder].Add($entry)
    }
    foreach ($p in $projects) {
        $projectDir = (Split-Path $p -Parent).Replace('\', '/')
        Add-Entry (Get-SolutionFolder ((Split-Path $projectDir -Parent).Replace('\', '/'))) "    <Project Path=""$p"" />"
    }
    foreach ($f in $items) {
        Add-Entry (Get-SolutionFolder ((Split-Path $f -Parent).Replace('\', '/'))) "    <File Path=""$f"" />"
    }

    $sb = New-Object System.Text.StringBuilder
    [void]$sb.Append("<Solution>`n")
    foreach ($k in ($folders.Keys | Sort-Object)) {
        $entries = @($folders[$k] | Sort-Object { $_ -notlike '*<Project*' }, { $_ })
        if ($entries.Count -eq 0) { [void]$sb.Append("  <Folder Name=""$k"" />`n"); continue }
        [void]$sb.Append("  <Folder Name=""$k"">`n")
        foreach ($e in $entries) { [void]$sb.Append("$e`n") }
        [void]$sb.Append("  </Folder>`n")
    }
    [void]$sb.Append("</Solution>`n")
    [IO.File]::WriteAllText((Join-Path (Get-Location) $solutionName), $sb.ToString(), (New-Object System.Text.UTF8Encoding($false)))
    "$solutionName : $($projects.Count) projects, $($items.Count) files, $($folders.Count) solution folders"
}
finally { Pop-Location }
