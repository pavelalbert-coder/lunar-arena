#requires -Version 7.0
param([Parameter(Mandatory)][string]$Build, [Parameter(Mandatory)][string]$Logs)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Workspace.ps1"
$exe = (Resolve-Path "$Build/LunarArena.exe").Path
$markers = @{
    'Assembly-CSharp' = 'SILENT TEST ACTIVE'
    'Lunar.Diagnostics' = '-saveProbe'
}
foreach ($entry in $markers.GetEnumerator()) {
    $marker = $entry.Value
    $binary = [IO.File]::ReadAllBytes("$Build/LunarArena_Data/Managed/$($entry.Key).dll")
    if (![Text.Encoding]::Unicode.GetString($binary).Contains($marker) -and
        ![Text.Encoding]::Unicode.GetString($binary,1,$binary.Length-1).Contains($marker)) { throw "Missing $marker" }
}
$null = [IO.Directory]::CreateDirectory($Logs)
function Start-SlotProbe([string]$Role) {
    $log = Join-Path $Logs "$case-$Role.log"
    $flags = "-silentTest -batchmode -force-d3d11 -saveProbe $id $Role -logFile `"$log`""
    $p = Start-Process -FilePath $exe -WorkingDirectory $Build -ArgumentList $flags -WindowStyle Hidden -PassThru
    $running[$Role] = $p
    $until = [DateTime]::UtcNow.AddSeconds(35)
    while (!(Test-Path -LiteralPath "$dir/$Role.ready")) {
        if ($p.HasExited -or [DateTime]::UtcNow -gt $until) { throw "Probe failed $log" }
        Start-Sleep -Milliseconds 100
    }
    if (!(Select-String -Quiet -SimpleMatch 'SILENT TEST ACTIVE' -LiteralPath $log)) { throw "Missing silence $log" }
}
function Stop-SlotProbe([string]$Role) {
    Set-Content "$dir/$Role.stop" 'stop'
    $p = $running[$Role]
    if (!$p.WaitForExit(15000) -or $p.ExitCode -or
        !(Select-String -SimpleMatch "SLOT CHECK OK $Role" -Quiet -LiteralPath "$Logs/$case-$Role.log")) { throw "$case $Role did not finish" }
}
foreach ($case in 'reader-first','owner-first','crash','different') {
    $id = [guid]::NewGuid().ToString('N')
    $scratch = New-LunarScratch ([IO.Path]::GetTempPath()) "LunarProbe-$id"
    $dir = $scratch.Path
    Set-Content "$dir/test.marker" $case
    $running = @{}
    try {
        Start-SlotProbe owner
        if ($case -eq 'different') {
            Start-SlotProbe other
            Stop-SlotProbe other
            Stop-SlotProbe owner
            if ((Get-Content "$dir/player-2.json" -Raw | ConvertFrom-Json).profiles.users.name -ne 'other') { throw 'Independent save missing' }
        } else {
            Start-SlotProbe reader
            if ($case -eq 'reader-first') { Stop-SlotProbe reader }
            if ($case -eq 'crash') {
                $running.owner.Kill()
                if (!$running.owner.WaitForExit(10000)) { throw 'Probe still running' }
            } else { Stop-SlotProbe owner }
            Start-SlotProbe next
            Stop-SlotProbe next
            if ($case -ne 'reader-first') { Stop-SlotProbe reader }
        }
        $names = (Get-Content "$dir/player-1.json" -Raw | ConvertFrom-Json).profiles.users.name -join ','
        $expected = if ($case -eq 'different') { 'owner' } else { 'owner,next' }
        if ($names -cne $expected) { throw "$case unexpected profiles $names" }
        Write-Output "SAVE PROCESSES OK $case $names"
    } finally {
        foreach ($p in $running.Values) {
            if (!$p.HasExited) { $p.Kill(); $null = $p.WaitForExit(10000) }
            $p.Dispose()
        }
    }
    Remove-LunarScratch $scratch
}
