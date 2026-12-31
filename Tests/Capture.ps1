#requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Build,
    [Parameter(Mandatory)][string]$Output,
    [ValidateSet('CS','EN')][string]$Language = 'CS'
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Workspace.ps1"
. "$PSScriptRoot/../Installer/Candidate.ps1"
$source = (Resolve-Path -LiteralPath $Build).Path
$target = [IO.Path]::GetFullPath($Output, $PWD.Path)
$prefix = $source.TrimEnd('\') + '\'
if ($target.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase) -or (Test-Path -LiteralPath $target)) {
    throw 'Choose a new output directory outside the player'
}
$version = Get-LunarProjectVersion
$stamp = Assert-LunarCandidate $source $version
$null = New-Item -ItemType Directory -Path $target
$scratch = New-LunarTestPlayer Capture $source
try {
    $copy = Join-Path $scratch.Path 'Game'
    if ((Get-LunarCandidate $copy $version) -cne $stamp) { throw 'Capture copy differs from tested build' }
    $log = Join-Path $target 'check.log'
    $flags = '-silentTest -uiCheck -force-d3d11 -screen-fullscreen 0 -screen-width 1280 -screen-height 720'
    if ($Language -eq 'EN') { $flags += ' -uiEnglish' }
    $p = Start-Process -FilePath "$copy/LunarArena.exe" -WorkingDirectory $target -PassThru -ArgumentList "$flags -logFile ""$log"""
    if (!$p.WaitForExit(120000)) { $p.Kill(); $p.WaitForExit(); throw 'Capture timeout' }
    $lines = Get-Content -LiteralPath $log
    if ($p.ExitCode) { throw "UI check failed ($($p.ExitCode)). See $log" }
    foreach ($marker in 'SILENT TEST ACTIVE',"UI LANGUAGE $Language",'UI CHECK OK') {
        if ($lines -cnotcontains $marker) { throw "Capture failed at $marker" }
    }
    $images = @(Get-ChildItem "$target/UI-*/Check-*.png")
    foreach ($name in 'Home','Browse','Timeout','Battle','Bomb-3','Bomb-2','Bomb-1') {
        if ($images.Name -notcontains "Check-$name.png") { throw "Missing $name" }
    }
    $null = Assert-LunarCandidate $source $version
    Write-Output "CAPTURE OK $Language $($images.Count)"
} finally {
    Remove-LunarScratch $scratch
}
