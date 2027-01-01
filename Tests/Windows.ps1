param([string]$Build, [string]$Version)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/../Installer/Candidate.ps1"
. "$PSScriptRoot/Workspace.ps1"
$Version = Get-LunarProjectVersion $Version
if (!$Build) {
    $folder = Join-Path $PSScriptRoot '../work/CleanWindows'
    $latest = Get-ChildItem -LiteralPath $folder -Directory |
        Where-Object { $_.Name -match '^\d{8}-\d{6}$' } |
        Sort-Object Name -Descending |
        Select-Object -First 1
    if (!$latest) { throw 'Create a clean Windows build first or specify -Build.' }
    $Build = $latest.FullName
}
$Build = (Get-Item -LiteralPath $Build).FullName
$exe = (Resolve-Path "$Build/LunarArena.exe").Path
# Reject unrelated players before launching or replacing their test record.
$managed = Join-Path $Build 'LunarArena_Data/Managed'
foreach ($pair in @(@('Assembly-CSharp','SILENT TEST ACTIVE'), @('Lunar.Diagnostics','PUBLIC RELEASE LINE'))) {
    $bytes = [IO.File]::ReadAllBytes("$managed/$($pair[0]).dll")
    # UTF-16 literals can begin at either byte alignment.
    if (![Text.Encoding]::Unicode.GetString($bytes).Contains($pair[1]) -and
        ![Text.Encoding]::Unicode.GetString($bytes, 1, $bytes.Length - 1).Contains($pair[1])) {
        throw "Missing $($pair[1]). Rebuild the test player first."
    }
}
$candidate = Get-LunarCandidate $Build $Version
if (Test-Path -LiteralPath "$Build.tested.txt") { Remove-Item -LiteralPath "$Build.tested.txt" }
Write-Output "Testing $exe"
$logs = Join-Path ($env:LUNAR_TEMP_DIR ?? $env:TEMP) ("LunarArena-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $logs | Out-Null
Write-Output "Logs in $logs"
$port = Get-Random -Minimum 30000 -Maximum 45000
$players = @()

function Start-ArenaCheck([string]$role, [string]$flags) {
    $log = Join-Path $logs "$role.log"
    $options = "-silentTest -batchmode -force-d3d11 -lanWindow -measureDrive -logFile `"$log`" $flags"
    Start-Process -FilePath $exe -WorkingDirectory (Split-Path $exe) -ArgumentList $options -WindowStyle Hidden -PassThru
}

function Assert-ArenaCheck($process, [string]$role, [string[]]$expected) {
    if (!$process.WaitForExit(35000) -or $process.ExitCode -ne 0) { throw "$role failed" }
    $lines = Get-Content -LiteralPath (Join-Path $logs "$role.log")
    if ($lines -cnotcontains "DEFAULT LANGUAGE EN") { throw "$role initial language" }
    if ($lines -cnotcontains "PLAYER VERSION $Version") { throw "$role version mismatch" }
    foreach ($message in (@('SILENT TEST ACTIVE','^PUBLIC RELEASE LINE$') + $expected)) {
        if (!($lines -match $message)) { throw "$role missing $message" }
    }
    Assert-LunarPlayerLog $lines $role
    $lines -match 'CHECK OK|DRIVE frames'
}

try {
    $players += Start-ArenaCheck local ''
    Assert-ArenaCheck $players[0] local @(
        'PUBLIC PROFILE ROUND TRIP OK','NPC SAVE MIGRATION CHECK OK','SAVE REPLACE RETRY OK','SAVE BACKUP POLICY OK',
        'SAVE REPAIR OK','SAVE DEDUPLICATION AND DISK FULL CHECK OK','SAVE MEMORY ONLY CHECK OK',
        'SAVE BUSY START AND READ RETRY OK','SAVE FIRST PROFILE RETRY OK','SAVE LOAD RETRY OK',
        'LAN DISPLAY CHECK OK','SAVE CHECK OK','UPDATE PREFERENCE SAVE CHECK OK','UPDATE PREFERENCE MIGRATION OK',
        'URP CHECK OK','PORTRAIT CACHE CHECK OK','TERRAIN CHECK OK',
        'GRAPHICS CHECK OK rebuilds=12','CONTRACT CHECK OK','ROUND COUNT CHECK OK','TEAM STRIP CHECK OK',
        'MIXER CHECK OK','DRIVE frames'
    )
    $players += Start-ArenaCheck server "-localLanCheck $port"
    Start-Sleep -Seconds 3
    $players += Start-ArenaCheck client "-localLanCheck $port -guestProfile"
    Assert-ArenaCheck $players[1] server @('ROUND HOLD CHECK OK','LAN CHECK OK host map 8102 planet VIRIDIS','DRIVE frames','PLAYER HISTORY CHECK OK','SCORE CHECK OK kills=2 points=460','DRAW CHECK OK rounds=4 score=2:2','REMATCH CHECK OK')
    Assert-ArenaCheck $players[2] client @('ROUND HOLD CHECK OK','LAN CHECK OK guest map 8102 planet VIRIDIS','DRIVE frames','PLAYER HISTORY CHECK OK','SCORE CHECK OK kills=2 points=460','DRAW CHECK OK rounds=4 score=2:2','GUEST RESULTS CHECK OK','REMATCH CHECK OK')
    $port = Get-Random -Minimum 45001 -Maximum 49000
    $players += Start-ArenaCheck coopHost "-localLanCheck $port -coopCheck"
    Start-Sleep -Seconds 3
    $players += Start-ArenaCheck coopClient "-localLanCheck $port -guestProfile -coopCheck"
    Assert-ArenaCheck $players[3] coopHost @('COOP CHECK OK','PLAYER HISTORY CHECK OK','REMATCH CHECK OK')
    Assert-ArenaCheck $players[4] coopClient @('COOP CHECK OK','PLAYER HISTORY CHECK OK','GUEST RESULTS CHECK OK','REMATCH CHECK OK')
    $hostNames = Get-Content (Join-Path $logs 'coopHost.log') | Where-Object { $_ -match '^BOT ROSTER ' }
    $guestNames = Get-Content (Join-Path $logs 'coopClient.log') | Where-Object { $_ -match '^BOT ROSTER ' }
    if (!$hostNames -or $hostNames -cne $guestNames) { throw 'LAN bot names differ' }
    Write-Output $hostNames
    $players += Start-ArenaCheck stress '-performanceCheck'
    Assert-ArenaCheck $players[5] stress @('PERFORMANCE CHECK OK tanks=8','DRIVE frames')
}
finally {
    foreach ($process in $players) {
        if (!$process.HasExited) { $process.Kill() }
        $process.Dispose()
    }
}

if ($candidate -cne (Get-LunarCandidate $Build $Version)) { throw 'Player changed during test' }
$candidate | Set-Content -LiteralPath "$Build.tested.txt" -Encoding ascii
Write-Output "WINDOWS OK $candidate"
