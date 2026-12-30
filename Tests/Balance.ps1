param([string]$data='C:/Program Files/Unity/Hub/Editor/6000.7.1f1/Editor/Data')
$ErrorActionPreference='Stop'
. "$PSScriptRoot/../Installer/Candidate.ps1"
$version = Get-LunarProjectVersion
$mono="$data/MonoBleedingEdge/bin/mono.exe"
$csc="$data/MonoBleedingEdge/lib/mono/4.5/csc.exe";
$root=Split-Path -Parent $PSScriptRoot
$assets=Join-Path $root 'LunarArena/Assets'
$sources=Get-ChildItem -Path $assets -Filter *.cs -Recurse|Where-Object {$_.BaseName -in 'MenuNavigation','Standings','PlayerTotals','LanReplication','EliminationFeed','PlanetDeck','LanFrame','LanRoom','LanSession','LanWire','Spec','Duel','Hazards','Supplies','Field','BotPilot','BotTraits','BotRoute','BotGunner','GameRules','MatchEngine','ImpactPhysics'}|ForEach-Object {$_.FullName}
$dir=Join-Path $env:TEMP ('LunarTests-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $dir|Out-Null
$exe=Join-Path $dir "Balance.exe"
& $mono $csc /nologo /optimize+ "/out:$exe" "$PSScriptRoot/Balance.cs" @sources
if($LASTEXITCODE){throw 'Balance compilation failed'}
New-Item -ItemType Directory -Force "$root/outputs"|Out-Null
& $mono $exe "$root/outputs/Balance-$version.csv"
if($LASTEXITCODE){throw 'Balance run failed'}
Remove-Item -LiteralPath $exe
Remove-Item -LiteralPath $dir
