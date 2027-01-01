#requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Build,
    [Parameter(Mandatory)][string]$Output,
    [switch]$CompareCounters,
    [switch]$LongRun
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Workspace.ps1"
$folder = (Resolve-Path -LiteralPath $Build).Path
$managed = "$folder/LunarArena_Data/Managed"
foreach ($item in @(@('Assembly-CSharp','SILENT TEST ACTIVE'), @('Lunar.Diagnostics','-battleMetrics'))) {
    $bytes = [IO.File]::ReadAllBytes("$managed/$($item[0]).dll")
    if (![Text.Encoding]::Unicode.GetString($bytes).Contains($item[1]) -and
        ![Text.Encoding]::Unicode.GetString($bytes,1,$bytes.Length-1).Contains($item[1])) {
        throw "Missing $($item[1])"
    }
}
$target = [IO.Path]::GetFullPath($Output, $PWD.Path)
if ($target.StartsWith($folder + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Keep logs outside the player' }
$null = New-Item -ItemType Directory -Path $target
$rounds = if ($LongRun) { 6 } else { 1 }
$runs = if ($LongRun) {
    if (!$CompareCounters) { throw 'LongRun requires CompareCounters on a development build' }
    'metricsLong'
} elseif ($CompareCounters) { 'base1','metrics1','metrics2','base2' } else { 'base1','base2' }
$scratch = $null
try {
    if ($CompareCounters) {
        # Unity's development player starts PlayerConnection before game code runs.
        $scratch = New-LunarTestPlayer Performance $folder
        $folder = Join-Path $scratch.Path 'Game'
    }
    foreach ($run in $runs) {
        $log = "$target/$run.log"
        $flags = "-silentTest -batchmode -force-d3d11 -lanWindow -measureDrive -performanceCheck -logFile ""$log"""
        # Batch mode skips rendering on Windows. The control and measured runs
        # must both present the same window for the comparison to be meaningful.
        $options = @{WindowStyle = 'Hidden'}
        if ($CompareCounters) {
            $flags = $flags.Replace('-batchmode', '-screen-fullscreen 0 -screen-width 1280 -screen-height 720')
            $options = @{}
        }
        if ($run.StartsWith('metrics')) { $flags += ' -battleMetrics' }
        if ($LongRun) { $flags += ' -longBattleCheck -diag-job-temp-memory-leak-validation' }
        $p = Start-Process "$folder/LunarArena.exe" -WorkingDirectory $folder -ArgumentList $flags @options -PassThru
        try {
            $ram = 0L
            $cpu = 0
            $watch = [Diagnostics.Stopwatch]::StartNew()
            while (!$p.WaitForExit(200)) {
                $p.Refresh()
                if (!$p.HasExited) {
                    $ram = [Math]::Max($ram, $p.WorkingSet64)
                    $cpu = $p.TotalProcessorTime.TotalSeconds
                }
                if ($watch.Elapsed.TotalSeconds -gt (50 + 15 * $rounds)) { $p.Kill(); $p.WaitForExit(); throw "Timeout $run" }
            }
            $lines = Get-Content -LiteralPath $log
            Assert-LunarPlayerLog $lines "Performance $run"
            if ($p.ExitCode -or $lines -cnotcontains 'SILENT TEST ACTIVE' -or
                !($lines -match '^PERFORMANCE CHECK OK tanks=8') -or !($lines -match '^DRIVE frames=')) { throw $run }
            $metrics = @($lines -match '^BATTLE METRICS ')
            if ($LongRun) {
                $samples = @($lines -match '^ROUND SAMPLE ')
                if ($samples.Count -ne $rounds -or @($lines -match '^PERFORMANCE CHECK OK tanks=8').Count -ne $rounds -or
                    @($lines -match '^DRIVE frames=').Count -ne $rounds) { throw 'Incomplete long run' }
                $samples | Set-Content "$target/rounds.log"
            }
            if ($metrics.Count -ne ($rounds * [int]$run.StartsWith('metrics'))) { throw "Unexpected counter state $run" }
            if ($metrics -match 'gpuN=0 |drawN=0 |allocN=0 ') { throw "Missing rendering samples $run" }
            "$run RAM=$([math]::Round($ram/1MB)) CPU=$cpu $($lines -match '^DRIVE frames|^PERFORMANCE CHECK OK|^BATTLE METRICS ')" |
                Tee-Object -FilePath "$target/perf.log" -Append
        } finally { $p.Dispose() }
    }
} finally {
    if ($scratch) { Remove-LunarScratch $scratch }
}
