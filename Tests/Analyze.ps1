#requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Player,
    [Parameter(Mandatory)][string]$Output,
    [string]$Data = 'C:/Program Files/Unity/Hub/Editor/6000.7.1f1/Editor/Data'
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../LunarArena/Assets/Scripts").Path
$sdk = Get-ChildItem "$Data/DotNetSdk/sdk" -Directory | Sort-Object Name -Descending | Select-Object -First 1
$analyzers = "$sdk/Sdks/Microsoft.NET.Sdk/analyzers"
$null = New-Item -ItemType Directory -Force $Output
$refs = Get-ChildItem "$Player/LunarArena_Data/Managed" -Filter *.dll |
    Where-Object Name -Match '^(Unity.*|mscorlib|netstandard|System(\..*)?)\.dll$'
$inputs = @($refs | ForEach-Object { '/r:"' + $_.FullName + '"' })
foreach ($name in 'Microsoft.CodeAnalysis.NetAnalyzers','Microsoft.CodeAnalysis.CSharp.NetAnalyzers') {
    $inputs += '/analyzer:"' + "$analyzers/$name.dll" + '"'
}
$inputs += Get-ChildItem $root -Recurse -Filter *.cs | ForEach-Object { '"' + $_.FullName + '"' }
$inputs | Set-Content "$Output/analysis.rsp" -Encoding utf8BOM
& "$Data/DotNetSdk/dotnet.exe" "$sdk/Roslyn/bincore/csc.dll" /noconfig /nologo /target:library /nostdlib /langversion:9 /define:UNITY_STANDALONE_WIN,UNITY_STANDALONE,UNITY_6000_0_OR_NEWER "/out:$Output/Analysis.dll" "/errorlog:$Output/analysis.sarif,version=2.1" "@$Output/analysis.rsp"
if ($LASTEXITCODE) { throw 'Static analysis failed' }
$results = (Get-Content "$Output/analysis.sarif" -Raw | ConvertFrom-Json -AsHashtable).runs[0].results
if ($results.ruleId -match '^AD0001|^CS8032') { throw 'Analyzer failed' }
$results | Group-Object ruleId | Sort-Object Count -Descending | Format-Table Count,Name
