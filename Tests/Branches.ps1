#requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Build,
    [Parameter(Mandatory)][string]$Output,
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,
    [string]$Data = 'C:/Program Files/Unity/Hub/Editor/6000.7.1f1/Editor/Data'
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Workspace.ps1"
. "$PSScriptRoot/../Installer/Candidate.ps1"
$Version = Get-LunarProjectVersion $Version
$source = (Resolve-Path -LiteralPath $Build).Path
$target = [IO.Path]::GetFullPath($Output, $PWD.Path)
if ($target.StartsWith($source + '\', [StringComparison]::OrdinalIgnoreCase) -or (Test-Path $target)) {
    throw 'Use a new folder outside the player'
}
$candidate = Assert-LunarCandidate $source $Version
$null = New-Item -ItemType Directory $target
& "$PSScriptRoot/Run.ps1" -Data $Data -BranchDir $target
& "$PSScriptRoot/BuildProbe.ps1" -Data $Data -Output "$target/Probe.exe"

# Keep the release and the exact replay suites free of measurement calls.
$scratch = New-LunarScratch $target 'Player'
$copy = Join-Path $scratch.Path 'Game'
Copy-Item -LiteralPath $source -Destination $copy -Recurse
$dll = 'LunarArena_Data/Managed/Lunar.Storage.dll'
& "$Data/MonoBleedingEdge/bin/mono.exe" "$target/Probe.exe" "$source/$dll" "$target/Lunar.Storage.dll" "$target/Save.hits" SaveRepository Save
if ($LASTEXITCODE) { throw 'Storage instrumentation failed' }
Copy-Item "$target/Lunar.Storage.dll" "$copy/$dll" -Force
$log = "$target/save.log"
$flags = "-silentTest -batchmode -force-d3d11 -lanWindow -measureDrive -logFile ""$log"""
$p = Start-Process "$copy/LunarArena.exe" -WorkingDirectory $copy -ArgumentList $flags -WindowStyle Hidden -PassThru
try {
    if (!$p.WaitForExit(45000)) { $p.Kill(); throw 'Storage test timeout' }
    $lines = Get-Content $log
    if ($p.ExitCode -or $lines -cnotcontains 'SILENT TEST ACTIVE' -or $lines -cnotcontains 'SAVE CHECK OK' -or
        $lines -cnotcontains 'SAVE REPLACE RETRY OK') {
        throw 'Storage scenario failed'
    }
} finally { $p.Dispose() }
if ((Assert-LunarCandidate $source $Version) -cne $candidate) { throw 'Player changed during branch checks' }
$rows = foreach ($name in 'Save','Drop','Detonate') {
    $edges = @(Get-Content "$target/$name.hits.edges")
    $hits = @(Get-Content "$target/$name.hits" | Sort-Object -Unique)
    if (!$hits.Count -or ($hits | Where-Object { $_ -notin $edges })) { throw "Invalid results for $name" }
    Write-Host "$name $($hits.Count)/$($edges.Count) selected branch edges"
    foreach ($edge in $edges) { [pscustomobject]@{Edge=$edge; Covered=$edge -cin $hits} }
}
$rows | Export-Csv "$target/branches.csv"
Remove-LunarScratch $scratch
