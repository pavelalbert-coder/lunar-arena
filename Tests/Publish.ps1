#requires -Version 7.0
param([Parameter(Mandatory)][string]$Output)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/../Installer/Publish.ps1"
. "$PSScriptRoot/Workspace.ps1"
$base = (New-Item -ItemType Directory -Path $Output).FullName
$catalog = "$base/catalog.txt"
$next = "$base/next.txt"
$dest = "$base/Distribution"
'original' | Set-Content $catalog
'updated' | Set-Content $next
$hash = (Get-FileHash $catalog).Hash
$files = @("$base/setup.exe", "$base/portable.zip")
foreach ($file in $files) {
    'fixture' | Set-Content $file
    "$((Get-FileHash $file).Hash)  $([IO.Path]::GetFileName($file))" | Set-Content "$file.sha256"
}
function Assert-PublishFailure([string]$Reason) {
    try { Publish-LunarSet $dest $files $catalog $next $hash }
    catch {
        if ($_.Exception.Message -notlike "*$Reason*" -or (Get-FileHash $catalog).Hash -cne $hash) { throw }
        Write-Output "REJECTED $Reason"
        return
    }
    throw "Accepted $Reason"
}
'changed' | Set-Content $files[1]
Assert-PublishFailure 'checksum mismatch'
'fixture' | Set-Content $files[1]
$lock = [IO.File]::Open($catalog, 'Open', 'Read', 'Read')
try { Assert-PublishFailure 'Replace' } finally { $lock.Dispose() }
if (Test-Path $dest) { throw 'Partial set after failure' }
Publish-LunarSet $dest $files $catalog $next $hash
if ((Get-FileHash $catalog).Hash -cne (Get-FileHash $next).Hash -or @(Get-ChildItem $dest).Count -ne 4) {
    throw 'Incomplete publication'
}
$hash = (Get-FileHash $catalog).Hash
Assert-PublishFailure 'new distribution folder'
$scratch = New-LunarScratch $base 'Player'
$token = $scratch.Token
$scratch.Token = 'wrong'
try { Remove-LunarScratch $scratch; throw 'Removed unowned copy' }
catch { if ($_.Exception.Message -notlike '*ownership mismatch*') { throw } }
$scratch.Token = $token
Remove-LunarScratch $scratch
if ((Test-Path $scratch.Path) -or !(Test-Path $dest)) { throw 'Unsafe cleanup' }
Write-Output 'PUBLICATION AND CLEANUP OK'
