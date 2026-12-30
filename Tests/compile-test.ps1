#requires -Version 7.0
param(
    [switch]$Editor,
    [string]$Player = $env:LUNAR_PLAYER_DIR,
    [string]$Data = 'C:/Program Files/Unity/Hub/Editor/6000.7.1f1/Editor/Data',
    [string]$Output = (Join-Path ([IO.Path]::GetTempPath()) ("Lunar-" + [guid]::NewGuid().ToString('N') + ".dll"))
)
$ErrorActionPreference = 'Stop'
if (!$Player) { throw 'Specify -Player with a Mono build folder.' }
$managed = Join-Path $Player 'LunarArena_Data/Managed'
if (!(Test-Path -LiteralPath "$managed/UnityEngine.CoreModule.dll")) { throw "Missing $managed" }
$refs = Get-ChildItem -LiteralPath $managed -Filter *.dll | Where-Object Name -Match '^(Unity.*|mscorlib|netstandard|System(\..*)?)\.dll$'
$root = (Resolve-Path "$PSScriptRoot/../LunarArena/Assets/Scripts").Path
$definitions = @{}
$folders = @{}
$groups = @{'Assembly-CSharp' = @()}
foreach ($file in Get-ChildItem $root -Recurse -Filter *.asmdef) {
    $def = Get-Content $file -Raw | ConvertFrom-Json
    $definitions[$def.name] = $def
    $folders[$file.DirectoryName] = $def.name
    $groups[$def.name] = @()
}
foreach ($file in Get-ChildItem $root -Recurse -Filter *.cs) {
    $dir = $file.DirectoryName
    while ($dir -ne $root -and !$folders.ContainsKey($dir)) { $dir = Split-Path $dir }
    $name = $folders[$dir] ?? 'Assembly-CSharp'
    $groups[$name] += $file.FullName
}
$symbols = 'UNITY_STANDALONE_WIN,UNITY_STANDALONE,UNITY_6000_0_OR_NEWER'
if ($Editor) {
    $symbols += ',UNITY_EDITOR,UNITY_EDITOR_WIN'
    $refs += Get-ChildItem "$Data/Managed/UnityEngine" -Filter 'UnityEditor*.dll'
    $groups['Assembly-CSharp-Editor'] = @(Get-ChildItem "$root/../Editor" -Recurse -Filter *.cs | ForEach-Object FullName)
    if (!$groups['Assembly-CSharp-Editor'].Count) { throw 'Editor sources missing' }
}
$temp = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString('N')))
$built = @{}
try {
    while ($built.Count -lt $groups.Count) {
        $count = $built.Count
        foreach ($name in $groups.Keys) {
            if ($built[$name]) { continue }
            $def = $definitions[$name]
            $deps = if ($def) { $def.references | Where-Object { $_ -like 'Lunar.*' } } else { $definitions.Keys }
            if ($name -eq 'Assembly-CSharp-Editor') { $deps = @($deps) + 'Assembly-CSharp' }
            if ($deps | Where-Object { !$built[$_] }) { continue }
            $argsFile = Join-Path $temp 'compile.rsp'
            $inputs = @($refs | Where-Object { !$def.noEngineReferences -or $_.Name -notlike 'Unity*' } | ForEach-Object { '/r:"' + $_.FullName + '"' })
            foreach ($dep in $deps) { $inputs += '/r:"' + $built[$dep] + '"' }
            $inputs += $groups[$name] | ForEach-Object { '"' + $_ + '"' }
            $inputs | Set-Content $argsFile -Encoding utf8BOM
            $dll = Join-Path $temp "$name.dll"
            & "$Data/MonoBleedingEdge/bin/mono.exe" "$Data/MonoBleedingEdge/lib/mono/4.5/csc.exe" /noconfig /codepage:65001 /nologo /target:library /nostdlib /langversion:latest "/define:$symbols" "/out:$dll" "@$argsFile"
            if ($LASTEXITCODE) { throw "Compilation failed for $name" }
            $built[$name] = $dll
            Write-Output "Compiled $name"
        }
        if ($count -eq $built.Count) { throw 'Unresolved or circular assembly dependency' }
    }
    Copy-Item $built['Assembly-CSharp'] -Destination $Output
} finally {
    foreach ($file in Get-ChildItem $temp -File) { Remove-Item -LiteralPath $file.FullName }
    Remove-Item -LiteralPath $temp.FullName
}
