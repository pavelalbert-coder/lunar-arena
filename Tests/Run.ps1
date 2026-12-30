#requires -Version 7.0
param(
    [string]$Data = 'C:/Program Files/Unity/Hub/Editor/6000.7.1f1/Editor/Data',
    [switch]$Stress,
    [string]$CoverageDir,
    [string]$BranchDir
)
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot/Modules.ps1"
& "$PSScriptRoot/UnityModules.ps1" -Data $Data
$mono = "$Data/MonoBleedingEdge/bin/mono.exe"
$csc = "$Data/MonoBleedingEdge/lib/mono/4.5/csc.exe"
$root = Split-Path -Parent $PSScriptRoot
$assets = Join-Path $root 'LunarArena/Assets'
$required = @(
    'MenuNavigation','Standings','PlayerTotals','LanReplication','EliminationFeed','PlanetDeck',
    'LanFrame','LanRoom','LanSession','LanWire','Spec','Duel','Hazards','Supplies','Field',
    'BotPilot','BotTraits','BotRoute','BotGunner','GameRules','MatchEngine','ImpactPhysics'
)
$sources = Get-ChildItem -Path $assets -Filter *.cs -Recurse | Where-Object { $_.BaseName -in $required }
if (Compare-Object $required $sources.BaseName) { throw 'Missing or duplicate test sources' }
$sources = $sources.FullName
$suites = @('ProfileTests','ImpactTests','ReplayTests','Tests','ArchitectureTests','LanTests','TraitTests','TacticsTests','BotTests')
if ($Stress) { $suites += 'ChaosTests' }
$dir = Join-Path $env:TEMP ('LunarTests-' + [guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory $dir
try {
    if ($BranchDir) {
        if ($CoverageDir -or $Stress) { throw 'Use an isolated branch run' }
        $null = New-Item -ItemType Directory -Force $BranchDir
        $suites = 'Tests','LanTests'
        & "$PSScriptRoot/BuildProbe.ps1" -Data $Data -Output "$dir/Probe.exe"
    }
    if ($CoverageDir) {
        $null = New-Item -ItemType Directory -Force $CoverageDir
        $cecil = Get-ChildItem "$Data/MonoBleedingEdge/lib/mono/gac/Mono.Cecil/0.11.*/Mono.Cecil.dll" | Select-Object -First 1
        if (!$cecil) { throw 'Unity Mono.Cecil 0.11 missing' }
        & $mono $csc /nologo /define:INSTRUMENT "/r:$cecil" "/out:$dir/Instrument.exe" "$PSScriptRoot/Coverage.cs"
        if ($LASTEXITCODE) { throw 'Coverage tool compilation failed' }
        $methods = @()
        $hits = @()
    }
    foreach ($name in $suites) {
        # Exact replay checks must run without injected calls, which can affect Mono JIT inlining.
        $instrument = $CoverageDir -and $name -ne 'ReplayTests'
        $exe = Join-Path $dir "$name.exe"
        $extra = @()
        if ($name -eq 'ProfileTests') {
            # Serialization fields are populated by Unity outside the headless test.
            $extra = @("$assets/Scripts/Persistence/Profiles/ProfileData.cs", "$assets/Scripts/Persistence/Profiles/ProfileStats.cs", "/nowarn:0649")
        }
        if ($instrument) { $extra += "$PSScriptRoot/Coverage.cs" }
        & $mono $csc /nologo "/out:$exe" "$PSScriptRoot/$name.cs" @sources @extra
        if ($LASTEXITCODE) { throw "Compilation failed $name" }
        if ($instrument) {
            & $mono "$dir/Instrument.exe" $exe "$exe.methods"
            if ($LASTEXITCODE) { throw "Instrumentation failed for $name" }
            $methods += Get-Content "$exe.methods"
            Remove-Item -LiteralPath "$exe.methods"
        }
        if ($BranchDir) {
            $type, $method = if ($name -eq 'Tests') { 'Duel','Detonate' } else { 'LanSession','Drop' }
            $probe = "$dir/$name-probe.exe"
            & $mono "$dir/Probe.exe" $exe $probe "$BranchDir/$method.hits" $type $method
            if ($LASTEXITCODE) { throw "Probe failed for $method" }
            $exe = $probe
        }
        $result = @(& $mono $exe)
        if ($LASTEXITCODE) { throw "$name failed $result" }
        if ($name -eq 'ReplayTests') {
            # Protocol 0x17 records the bomb radius selected by the host.
            $expected = Get-Content "$PSScriptRoot/Replay-Bombs.txt"
            if (Compare-Object $result[0..3] $expected[0..3] -SyncWindow 0) { throw "Player-only replay regression" }
            if (Compare-Object $result $expected -SyncWindow 0) { throw "Replay differs from bomb protocol reference" }
        }
        Write-Output "$name OK ($($result.Count)) $($result[-1])"
        if ($instrument) {
            $hits += Get-Content "$exe.hits"
            Remove-Item -LiteralPath "$exe.hits"
        }
        Remove-Item -LiteralPath $exe
    }
    if ($CoverageDir) {
        $rows = $methods | Sort-Object -Unique -CaseSensitive | ForEach-Object {
            [pscustomobject]@{Method = $_; Covered = $hits -ccontains $_}
        }
        $rows | Export-Csv "$CoverageDir/methods.csv" -NoTypeInformation
        Write-Output "COVERAGE $(@($rows | Where-Object Covered).Count)/$($rows.Count)"
    }
} finally {
    # The temporary directory is private to this run and contains files only.
    foreach ($file in Get-ChildItem -LiteralPath $dir -File) {
        Remove-Item -LiteralPath $file.FullName
    }
    Remove-Item -LiteralPath $dir
}
