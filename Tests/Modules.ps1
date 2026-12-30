#requires -Version 7.0
param([string]$Build)
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../LunarArena/Assets/Scripts'
$definitions = @{}
foreach ($file in Get-ChildItem $root -Recurse -Filter *.asmdef) {
    $def = Get-Content $file -Raw | ConvertFrom-Json
    if ($def.name -cne $file.BaseName -or $definitions.ContainsKey($def.name)) { throw "Invalid module $file" }
    $definitions[$def.name] = $def
}
$required = 'Simulation','Bots','Profiles','Transport','Settings','Matches','Network','Storage','Sound','Graphics','Interface','Diagnostics'
$done = @{}
foreach ($module in $required) {
    $name = "Lunar.$module"
    $def = $definitions[$name]
    if (!$def) { throw "Missing $name" }
    if ($module -in 'Simulation','Bots','Profiles','Transport') {
        if (!$def.noEngineReferences -or ($def.references | Where-Object { $_ -ne 'Lunar.Simulation' })) {
            throw "$name must stay independent of Unity and the application"
        }
    }
    foreach ($dep in $def.references) {
        if ($dep -like 'Lunar.*' -and !$done[$dep]) { throw "Missing or reversed dependency $name -> $dep" }
    }
    if ($Build) {
        $path = Join-Path $Build "LunarArena_Data/Managed/$name.dll"
        if ([Reflection.AssemblyName]::GetAssemblyName($path).Name -cne $name) { throw "Wrong player assembly $name" }
    }
    $done[$name] = $true
}
if ($definitions.Count -ne $done.Count) { throw 'Update the module inventory for new assemblies' }
Write-Output "MODULES OK $($done.Count)"
