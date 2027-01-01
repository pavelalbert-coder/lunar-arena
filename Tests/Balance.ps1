param(
    [string]$data='C:/Program Files/Unity/Hub/Editor/6000.7.1f1/Editor/Data',
    [switch]$LegacyMines
)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/../Installer/Candidate.ps1"
$version = Get-LunarProjectVersion
$mono="$data/MonoBleedingEdge/bin/mono.exe"
$csc="$data/MonoBleedingEdge/lib/mono/4.5/csc.exe";
$root=Split-Path -Parent $PSScriptRoot
$assets=Join-Path $root 'LunarArena/Assets'
$sources = & "$PSScriptRoot/SimulationSources.ps1" -Assets $assets
$dir=Join-Path $env:TEMP ('LunarTests-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $dir|Out-Null
$exe=Join-Path $dir "Balance.exe"
& $mono $csc /nologo /optimize+ "/out:$exe" "$PSScriptRoot/Balance.cs" @sources
if($LASTEXITCODE){throw 'Balance compilation failed'}
New-Item -ItemType Directory -Force "$root/outputs"|Out-Null
if ($LegacyMines) {
    & $mono $exe "$root/outputs/Balance-$version-LegacyMines.csv" --legacy-mines
} else {
    & $mono $exe "$root/outputs/Balance-$version.csv"
}
if($LASTEXITCODE){throw 'Balance run failed'}
Remove-Item -LiteralPath $exe
Remove-Item -LiteralPath $dir
