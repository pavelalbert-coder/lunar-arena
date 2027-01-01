#requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Prior,
    [Parameter(Mandatory)][string]$Build,
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$PriorVersion,
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,
    [ValidateSet('Original','CS','EN')][string]$Language = 'Original',
    [Parameter(Mandatory)][string]$Logs
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Workspace.ps1"
if ([version]$PriorVersion -gt [version]$Version) { throw 'Downgrade is not a migration test' }
$id = [guid]::NewGuid().ToString('N')
$scratch = New-LunarScratch ([IO.Path]::GetTempPath()) "LunarProbe-$id"
$dir = $scratch.Path
$null = [IO.Directory]::CreateDirectory($Logs)
'Upgrade' | Set-Content "$dir/test.marker"
function Invoke-SaveVersion([string]$Folder, [string]$Role, [string]$Module, [string]$Version) {
    $assembly = "$Folder/LunarArena_Data/Managed"
    foreach ($pair in @(@('Assembly-CSharp','SILENT TEST ACTIVE'), @($Module,'-saveProbe'))) {
        $bytes = [IO.File]::ReadAllBytes("$assembly/$($pair[0]).dll")
        if (![Text.Encoding]::Unicode.GetString($bytes).Contains($pair[1]) -and
            ![Text.Encoding]::Unicode.GetString($bytes,1,$bytes.Length-1).Contains($pair[1])) { throw "Missing $($pair[1])" }
    }
    $log = Join-Path $Logs "$Role-$id.log"
    'finish after first save' | Set-Content "$dir/$Role.stop"
    $flags = "-silentTest -batchmode -force-d3d11 -saveProbe $id $Role -logFile `"$log`""
    $p = Start-Process -FilePath "$Folder/LunarArena.exe" -WorkingDirectory $Folder -ArgumentList $flags -WindowStyle Hidden -PassThru
    try {
        if (!$p.WaitForExit(45000)) { $p.Kill(); throw "Timeout $Role" }
        $lines = Get-Content -LiteralPath $log
        if ($p.ExitCode -or $lines -cnotcontains 'SILENT TEST ACTIVE' -or
            $lines -cnotcontains "PLAYER VERSION $Version" -or $lines -cnotcontains "SLOT CHECK OK $Role") { throw "Check $log" }
    } finally { $p.Dispose() }
    Get-Content "$dir/player-1.json" -Raw | ConvertFrom-Json
}
# Start from the actual old writer. Populate only fields present in its schema.
$old = Invoke-SaveVersion $Prior 'owner' 'Lunar.Diagnostics' $PriorVersion
if ($old.profiles.users.Count -ne 1 -or $old.profiles.users[0].name -cne 'owner') { throw 'Old profile missing' }
# Development builds can share the last public version number while adding a preference.
$lastWithoutUpdates = [version]'1.2.0'
$priorUpdates = $old.preferences.PSObject.Properties['manualUpdatesOnly']
if (([version]$PriorVersion -gt $lastWithoutUpdates -or $null -ne $priorUpdates) -and
    $priorUpdates.Value -isnot [bool]) { throw 'Invalid original manualUpdatesOnly preference' }
if ($Language -ne 'Original') {
    $old.match.en = $Language -eq 'EN'
    $old.preferences.room = 'Custom room ' + [char]0x03A9
    if ($null -ne $priorUpdates) { $old.preferences.manualUpdatesOnly = $true }
}
$stats = $old.profiles.users[0].stats
$totals = $stats.pvp[0]
$totals.matches = 1
$totals.wins = 1
$totals.kills = 3
$totals.shots = 7
$totals.hits = 4
$totals.damage = 60
$totals.points = 420
$totals.scored = 1
$stats.recent = @([ordered]@{
    date='2026-12-30'; planet='VIRIDIS'; online=$true; pve=$false; scored=$true
    model=0; side=0; won=3; lost=0; rounds=3; points=420; kills=3; deaths=0
    hits=4; shots=7; damage=60; rebounds=0
})
$old | ConvertTo-Json -Depth 60 -Compress | Set-Content -LiteralPath "$dir/player-1.json" -Encoding utf8 -NoNewline
$originalHash = (Get-FileHash -LiteralPath "$dir/player-1.json").Hash
$new = Invoke-SaveVersion $Build 'next' 'Lunar.Diagnostics' $Version
if (($new.profiles.users.name -join ',') -cne 'owner,next') { throw 'Profile migration failed' }

function Assert-ProfilePreserved($Expected, $Actual) {
    if (($Expected | ConvertTo-Json -Depth 60 -Compress) -cne ($Actual | ConvertTo-Json -Depth 60 -Compress)) {
        throw 'Changed original profile or history'
    }
}
$owner = $new.profiles.users[0]
Assert-ProfilePreserved $old.profiles.users[0] $owner
foreach ($sample in @($owner.stats.pvp[0], $owner.stats.recent[0])) {
    $sample.kills++
    try {
        Assert-ProfilePreserved $old.profiles.users[0] $owner
        throw 'Lost statistics went undetected'
    } catch {
        if ($_.Exception.Message -cne 'Changed original profile or history') { throw }
    } finally { $sample.kills-- }
}
Write-Output 'PROFILE HISTORY OK totals and recent, two negative controls'
$retiredControls = [version]$PriorVersion -lt [version]'1.1.0' -and [version]$Version -ge [version]'1.1.0'
if ($retiredControls) {
    # Only the two retired controls may disappear. Compare every remaining field below.
    foreach ($section in 'match','simulation','preferences') {
        $field = if ($section -eq 'preferences') { 'confirm' } else { 'hints' }
        if ($null -eq $old.$section) { continue }
        if ($old.$section.$field -isnot [bool] -or $null -ne $new.$section.PSObject.Properties[$field]) {
            throw "Unexpected migration of $section.$field"
        }
        $old.$section.PSObject.Properties.Remove($field)
        Write-Output "RETIRED SETTING OK $section.$field"
    }
}
$updates = $new.preferences.PSObject.Properties['manualUpdatesOnly']
if (([version]$Version -gt $lastWithoutUpdates -or $null -ne $updates) -and
    ($updates.Name -cne 'manualUpdatesOnly' -or $updates.Value -isnot [bool])) {
    throw 'Invalid migrated manualUpdatesOnly preference'
}
$addedUpdates = $null -eq $priorUpdates -and $null -ne $updates
if ($addedUpdates) {
    if ([version]$Version -lt $lastWithoutUpdates -or $updates.Value) { throw 'Unexpected manualUpdatesOnly default' }
    # Ignore only the validated addition. Existing values and all unrelated fields must survive.
    $new.preferences.PSObject.Properties.Remove('manualUpdatesOnly')
    Write-Output 'NEW SETTING OK preferences.manualUpdatesOnly=false'
}
foreach ($key in 'schema','match','preferences','simulation','hasSimulation') {
    if (($old.$key | ConvertTo-Json -Depth 60 -Compress) -cne ($new.$key | ConvertTo-Json -Depth 60 -Compress)) { throw "Changed $key" }
}
$backups = @(Get-ChildItem $dir -Filter *.bak -File)
if ($retiredControls -or $addedUpdates) {
    if ($backups.Count -ne 1 -or $backups[0].Name -notmatch '^player-1\.json\.[a-f0-9]{32}\.bak$' -or
        (Get-FileHash -LiteralPath $backups[0].FullName).Hash -cne $originalHash) {
        throw 'Expected one byte-identical backup of the original save'
    }
    Write-Output 'ORIGINAL SAVE BACKUP OK'
} elseif ($backups.Count) { throw 'Unexpected backup for unchanged format' }
Write-Output "SAVE UPGRADE OK $PriorVersion -> $Version"
Remove-LunarScratch $scratch
