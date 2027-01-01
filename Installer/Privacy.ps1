#requires -Version 7.0
function Assert-LunarPrivacy([string]$Path, [ref]$FileHashes, [ref]$Uninstaller) {
    if (!('LunarPrivacy' -as [type])) {
        Add-Type -Path "$PSScriptRoot/Privacy.cs" -ReferencedAssemblies @(
            'System.Reflection.Metadata','System.Collections.Immutable','System.IO.Compression',
            'System.Linq','System.Collections','System.Security.Cryptography','System.Memory')
    }
    $audit = [LunarPrivacy]::new("$PSScriptRoot/VendorDebug.txt")
    try { Write-Host ($audit.Verify((Get-Item -LiteralPath $Path).FullName)) }
    catch { throw $_.Exception.GetBaseException().Message }
    if ($null -ne $FileHashes) { $FileHashes.Value = $audit.Files }
    if ($null -ne $Uninstaller) { $Uninstaller.Value = $audit.Uninstaller }
}
