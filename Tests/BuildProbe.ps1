param([string]$Data, [string]$Output)
$ErrorActionPreference = 'Stop'
$cecil = Get-ChildItem "$Data/MonoBleedingEdge/lib/mono/gac/Mono.Cecil/0.11.*/Mono.Cecil.dll" | Select-Object -First 1
if (!$cecil) { throw 'Unity Mono.Cecil 0.11 missing' }
& "$Data/MonoBleedingEdge/bin/mono.exe" "$Data/MonoBleedingEdge/lib/mono/4.5/csc.exe" /nologo "/r:$cecil" "/out:$Output" "$PSScriptRoot/BranchProbe.cs"
if ($LASTEXITCODE) { throw 'Branch tool compilation failed' }
