#requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Build,
    [Parameter(Mandatory)][string]$Output,
    [ValidateSet('CS','EN')][string]$Language = 'CS',
    [ValidateSet(720,1080)][int]$Height = 720
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Workspace.ps1"
. "$PSScriptRoot/../Installer/Candidate.ps1"

function Assert-LunarCapture([string]$Folder, [string]$Language, [int]$Width, [int]$Height) {
    $lines = Get-Content -LiteralPath (Join-Path $Folder 'check.log')
    Assert-LunarPlayerLog $lines "UI capture $Language"
    foreach ($marker in 'SILENT TEST ACTIVE',"UI LANGUAGE $Language",'HOME CHECK OK','PROFILE CHECK OK',
                         'LAN BROWSER CHECK OK','BINDING CANCEL CHECK OK','RESULT VIEWS CHECK OK','EXIT SAVE CHECK OK',
                         'PROFILE EDIT AND RETRY CHECK OK','FIRST PROFILE GATE CHECK OK','READ ONLY PROFILE CHECK OK',
                         'SETTINGS DRAFT CHECK OK','UPDATE UI CHECK OK','PAUSE TEXT INPUT CHECK OK',
                         'PAUSE SETTINGS CHECK OK','UI CHECK OK') {
        if ($lines -cnotcontains $marker) { throw "Capture failed at $marker" }
    }

    $sessions = @(Get-ChildItem -LiteralPath $Folder -Directory -Filter 'UI-*')
    if ($sessions.Count -ne 1) { throw 'Expected one UI capture session' }
    $screens = @(
        'Home','Local','LAN','Host','Browse','Join','IP','Timeout','Hangar','Compare',
        'Profiles','Unassigned','FirstProfile','One-Profiles','One-Local','One-Host','One-IP',
        'ProfileChanged','ProfileLeave','Busy','ReadOnly','ReadOnlyLeave','ProfileFailure','FirstProfileFailure',
        'SettingsChanged','SettingsLeave','PausedLeave','NetworkUpdate','HomeUpdate',
        'Rotated','Striped','Stats','TankStats','History','Graphics','Audio','Keys','KeysEdit',
        'Game','Charge','Reload','Network','Language','Defaults','Room','Simulation','Bots',
        'Rules','Map','Battle','Pause','Exit','ExitSave','Bomb-3','Bomb-2','Bomb-1','Out'
    )
    # File checks complement the interaction assertions. Review readability in both languages.
    Add-Type -AssemblyName System.Drawing
    foreach ($name in $screens) {
        $path = Join-Path $sessions[0].FullName "Check-$name.png"
        if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing $name" }
        $image = [Drawing.Image]::FromFile($path)
        try {
            if ($image.RawFormat.Guid -ne [Drawing.Imaging.ImageFormat]::Png.Guid) { throw "Expected PNG for $name" }
            if ($image.Width -ne $Width -or $image.Height -ne $Height) {
                throw "$name is $($image.Width)x$($image.Height), expected ${Width}x${Height}"
            }
        } finally { $image.Dispose() }
    }
    $screens.Count
}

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
    $width = [int]($Height * 16 / 9)
    $flags = "-silentTest -uiCheck -force-d3d11 -screen-fullscreen 0 -screen-width $width -screen-height $Height"
    if ($Language -eq 'EN') { $flags += ' -uiEnglish' }
    $p = Start-Process -FilePath "$copy/LunarArena.exe" -WorkingDirectory $target -PassThru -ArgumentList "$flags -logFile ""$log"""
    if (!$p.WaitForExit(120000)) { $p.Kill(); $p.WaitForExit(); throw 'Capture timeout' }
    if ($p.ExitCode) { throw "UI check failed ($($p.ExitCode)). See $log" }
    $count = Assert-LunarCapture $target $Language $width $Height
    if ((Assert-LunarCandidate $source $version) -cne $stamp) { throw 'Player changed during capture' }
    Write-Output "CAPTURE OK $Language $count"
} finally {
    Remove-LunarScratch $scratch
}
