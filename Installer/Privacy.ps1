#requires -Version 7.0
function Assert-LunarPrivacy([string]$Path, [hashtable]$ExecutableHashes, [ref]$Uninstaller) {
    if (!('LunarPrivacy' -as [type])) {
        Add-Type -Path "$PSScriptRoot/Privacy.cs" -ReferencedAssemblies @(
            'System.Reflection.Metadata','System.Collections.Immutable','System.IO.Compression',
            'System.Linq','System.Collections','System.Security.Cryptography','System.Memory')
    }
    $audit = [LunarPrivacy]::new("$PSScriptRoot/VendorDebug.txt")
    try { Write-Host ($audit.Verify((Get-Item -LiteralPath $Path).FullName)) }
    catch { throw $_.Exception.GetBaseException().Message }
    if ($null -ne $ExecutableHashes) {
        foreach ($item in $audit.Executables.GetEnumerator()) { $ExecutableHashes.Add($item.Key, $item.Value) }
    }
    if ($Uninstaller) { $Uninstaller.Value = $audit.Uninstaller }
}
