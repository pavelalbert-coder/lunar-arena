# Exercise only the setup form and its plan. No installer payload, LAN access or administrative actions.
param([string]$ScratchRoot = "$PSScriptRoot/../work", [switch]$Capture)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Workspace.ps1"
. "$PSScriptRoot/../Installer/Candidate.ps1"
$root = (Get-Item -LiteralPath "$PSScriptRoot/..").FullName
if (!(Test-Path -LiteralPath "$root/work")) { $null = New-Item -ItemType Directory -Path "$root/work" }
$parent = Get-Item -LiteralPath $ScratchRoot
for ($dir = $parent; $dir.FullName -ne "$root\work"; $dir = $dir.Parent) {
    if (!$dir.FullName.StartsWith("$root\work\", [StringComparison]::OrdinalIgnoreCase) -or
        $dir.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) { throw 'Use an existing folder under work' }
}
if ($dir.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) { throw 'Unexpected link in work path' }
$scratch = New-LunarScratch $parent.FullName ("LunarProbe-" + [guid]::NewGuid().ToString('N'))
$work = $scratch.Path
$oldTemp, $oldTmp = $env:TEMP, $env:TMP
try {
    $env:TEMP = $env:TMP = $work
    $version = Get-LunarProjectVersion
    [IO.File]::WriteAllText("$work/Builds.txt", "test $version`nprevious 0.1.0`nfuture 9999.0.0`n")
    $compiler = "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    & $compiler /nologo /target:exe /platform:x64 /codepage:65001 /main:SetupUiTests "/out:$work\Probe.exe" `
        /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.IO.Compression.dll `
        "/resource:$work\Builds.txt,catalog" "/resource:$root\LunarArena\Assets\Resources\CommandArt.png,art" `
        "$root\Installer\Package.cs" "$root\Installer\Setup.cs" "$PSScriptRoot\InstallerStorageTests.cs" "$PSScriptRoot\SetupUiTests.cs"
    if ($LASTEXITCODE) { throw 'Setup form test compilation failed' }
    & "$work/Probe.exe" $version $Capture.IsPresent
    if ($LASTEXITCODE) { throw 'Setup form checks failed' }
    if ($Capture) {
        foreach ($name in 'Express.png', 'Expert.png') {
            [IO.File]::Copy("$work/$name", (Join-Path $parent.FullName $name))
        }
    }
} finally {
    $env:TEMP, $env:TMP = $oldTemp, $oldTmp
    Remove-LunarScratch $scratch
}
