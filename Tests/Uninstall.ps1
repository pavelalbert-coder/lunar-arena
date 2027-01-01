# Exercise the installer with a small synthetic payload and an in-memory registry.
param([string]$PriorSetup, [string]$PriorSetupSha256)
$ErrorActionPreference = 'Stop'
if ([bool]$PriorSetup -ne [bool]$PriorSetupSha256) { throw 'Supply both prior Setup and published SHA-256' }
. "$PSScriptRoot/Workspace.ps1"
. "$PSScriptRoot/../Installer/ReleaseTools.ps1"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$installer = (Resolve-Path "$PSScriptRoot/../Installer").Path
$parent = [IO.Directory]::CreateDirectory("$PSScriptRoot/../work").FullName
$scratch = New-LunarScratch $parent ("LunarProbe-" + [guid]::NewGuid().ToString('N'))
$work = $scratch.Path
try {
    $src = [IO.Directory]::CreateDirectory("$work/fixture").FullName
    $null = [IO.Directory]::CreateDirectory("$src/LunarArena_Data")
    [IO.File]::WriteAllText("$src/LunarArena.exe", 'player fixture')
    [IO.File]::WriteAllText("$src/content.bin", 'original')
    [IO.File]::WriteAllText("$src/LunarArena_Data/app.info", "Lunar Arena Project" + [char]10 + "Lunar Arena")
    [IO.File]::WriteAllText("$src/LunarArena_Data/boot.config", 'build-guid=test')
    $payload = "$work\game.zip"
    [IO.Compression.ZipFile]::CreateFromDirectory($src, $payload)
    $size = (Get-ChildItem -LiteralPath $src -Recurse -File | Measure-Object Length -Sum).Sum
    $catalog = [IO.File]::ReadAllText("$installer/Builds.txt").TrimEnd()
    [IO.File]::WriteAllText("$work/Builds.txt", $catalog + [Environment]::NewLine + 'test 1.2.3')
    Write-LunarSetupMetadata $work '1.2.3' 'test' (Get-FileHash $payload).Hash $size
    $tool = New-LunarUninstaller $work '1.2.3' $payload
    $compiler = "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    $common = @('/nologo','/target:exe','/platform:x64','/codepage:65001','/main:UninstallTests',
        '/r:System.IO.Compression.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll',
        "/resource:$work\Builds.txt,catalog","/resource:$work\inventory.txt,inventory","/win32manifest:$work\setup.manifest",
        "$work\Release.cs","$installer\Package.cs","$installer\LanFirewall.cs","/resource:$installer\LanRules.ps1,lanRules","$installer\Uninstall.cs",
        "$PSScriptRoot\InstallerStorageTests.cs","$PSScriptRoot\UninstallTests.cs")
    & $compiler "/out:$work\Probe.exe" /define:REMOVAL_TEST "/resource:$payload,game" "/resource:$tool,Uninstall.exe" "/resource:$PSScriptRoot\..\LunarArena\Assets\Resources\CommandArt.png,art" @common "$installer\Setup.cs"
    if ($LASTEXITCODE) { throw 'Removal test compilation failed' }
    & "$work\Probe.exe" $work
    if ($LASTEXITCODE) { throw 'Removal tests failed' }
    if ($PriorSetup) {
        . "$PSScriptRoot/SetupUpgrade.ps1"
        $candidate = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$work/Probe.exe"))
        Test-LunarSetupUpgrade $candidate $PriorSetup $PriorSetupSha256 $parent
    }
    $folder = [IO.Directory]::CreateDirectory("$work/Lunar & " + [char]0x03A9).FullName
    [IO.Compression.ZipFile]::ExtractToDirectory($payload, "$folder/Game")
    & $compiler "/out:$folder\Uninstall.exe" '/define:REMOVAL_TEST;UNINSTALLER' @common
    if ($LASTEXITCODE) { throw 'Exit test compilation failed' }
    & "$folder\Uninstall.exe"
    if ($LASTEXITCODE) { throw 'Exit test failed' }
    for ($i = 0; $i -lt 100 -and [IO.Directory]::Exists($folder); $i++) { Start-Sleep -Milliseconds 100 }
    if ([IO.Directory]::Exists($folder)) {
        $left = (Get-ChildItem -LiteralPath $folder -Force).Name -join ', '
        throw "Uninstaller did not clean up after exit. Remaining files: $left"
    }
    Write-Output 'UNINSTALL OK: repair, locks, preservation, full removal, shortcuts, registry, self-removal'
} finally { Remove-LunarScratch $scratch }
