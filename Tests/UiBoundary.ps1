#requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Build,
    [string]$Data = 'C:/Program Files/Unity/Hub/Editor/6000.7.1f1/Editor/Data'
)
$ErrorActionPreference = 'Stop'
$cecil = Get-ChildItem "$Data/MonoBleedingEdge/lib/mono/gac/Mono.Cecil/0.11.*/Mono.Cecil.dll" | Select-Object -First 1
if (!$cecil) { throw 'Unity Mono.Cecil 0.11 missing' }
Add-Type -Path $cecil.FullName
$path = (Resolve-Path "$Build/LunarArena_Data/Managed/Lunar.Diagnostics.dll").Path
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($path)
try {
    $ui = $assembly.MainModule.GetType('Lunar.Diagnostics.UiCapture')
    if (!$ui -or !$ui.IsSealed) { throw 'Missing isolated capture class' }
    $allowed = 'IBattleView','IMenuHost','IMatchHost','IAudioHost'
    $fields = @($ui.Fields | ForEach-Object { $_.FieldType.FullName })
    if (Compare-Object @($allowed | ForEach-Object { "Lunar.Diagnostics.$_" }) $fields) {
        throw 'Review the capture dependencies'
    }
    # The body of CheckUi is in the compiler-generated coroutine.
    foreach ($type in @($ui) + @($ui.NestedTypes)) {
        foreach ($method in $type.Methods) {
            if (!$method.HasBody) { continue }
            foreach ($instruction in $method.Body.Instructions) {
                if ($instruction.Operand -isnot [Mono.Cecil.MemberReference]) { continue }
                if ($instruction.Operand.FullName -match 'Lunar\.(Network\.|Transport\.|Diagnostics\.(INetworkHost|ArenaDiagnostics))') {
                    throw "Unexpected network dependency in $method"
                }
            }
        }
    }
    Write-Output "UI BOUNDARY OK $fields"
} finally { $assembly.Dispose() }
