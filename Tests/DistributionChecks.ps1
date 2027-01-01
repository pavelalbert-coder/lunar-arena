#requires -Version 7.0
# Synthetic runtime paths, final hashes and log lines only. No packages or signatures are created.
param([string]$ScratchRoot = $env:LUNAR_TEMP_DIR)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Workspace.ps1"
. "$PSScriptRoot/../Installer/Candidate.ps1"
. "$PSScriptRoot/../Installer/Inventory.ps1"
. "$PSScriptRoot/../Installer/Privacy.ps1"
. "$PSScriptRoot/../Installer/Terms.ps1"

function Assert-LunarRejection([scriptblock]$Probe, [string]$Reason) {
    try { $null = & $Probe }
    catch {
        if (!$_.Exception.Message.StartsWith($Reason, [StringComparison]::Ordinal)) { throw }
        return
    }
    throw "Accepted an invalid fixture: $Reason"
}

function Get-LunarTextHash([string]$Text) {
    [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($Text)))
}

$valid = 'SILENT TEST ACTIVE','UI CHECK OK','PERFORMANCE CHECK OK tanks=8','DRIVE frames=100'
Assert-LunarPlayerLog $valid 'Fixture'
foreach ($errorLine in 'NullReferenceException: after success','CHECK FAILED','Assertion failed','Error: X','Warning: X','Fatal error') {
    Assert-LunarRejection { Assert-LunarPlayerLog ($valid + $errorLine) 'Fixture' } 'Fixture reported diagnostics'
}
Write-Output 'PLAYER LOG OK: clean run and six negative controls'

if (!$ScratchRoot) { $ScratchRoot = [IO.Path]::GetTempPath() }
$scratch = New-LunarScratch $ScratchRoot ('LunarProbe-' + [guid]::NewGuid().ToString('N'))
try {
    $build = Join-Path $scratch.Path 'Player [fixture]'
    $longFile = 'LunarArena_Data/' + ('nested/' * 32) + 'Ω.bytes'
    $files = [ordered]@{
        'LunarArena.exe' = 'raw player'
        'UnityCrashHandler64.exe' = 'handler'
        'UnityPlayer.dll' = 'engine'
        'MonoBleedingEdge/EmbedRuntime/mono.dll' = 'runtime'
        'LunarArena_Data/Managed/Assembly-CSharp.dll' = 'logic'
        'LunarArena_Data/boot.config' = 'build-guid=' + ('1' * 32)
        'LunarArena_Data/sample.pdb' = 'excluded'
        'Other/readme.txt' = 'excluded'
    }
    $files.Add($longFile, 'long path')
    $installed = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    foreach ($entry in $files.GetEnumerator()) {
        $path = Join-Path $build $entry.Key
        $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))
        [IO.File]::WriteAllText($path, $entry.Value)
        if ($entry.Value -ne 'excluded') { $installed.Add($entry.Key, (Get-LunarTextHash $entry.Value)) }
    }
    $installed.Add('LICENSES.txt', (Get-LunarTextHash (Get-LunarTerms)))
    Assert-LunarRejection { Assert-LunarPrivacy (Join-Path $build 'LunarArena.exe') } 'LunarArena.exe - invalid PE'
    $portable = [Collections.Generic.Dictionary[string,string]]::new($installed, [StringComparer]::Ordinal)
    $portable.Add('PLAYING.md', (Get-FileHash -LiteralPath "$PSScriptRoot/../Docs/PLAYING.md").Hash)
    foreach ($signer in '', ('1' * 40)) {
        $record = [ordered]@{
            Candidate = Get-LunarCandidate $build '7.8.9'
            Signer = $signer
            Player = Get-LunarTextHash "stamped $signer"
            Uninstaller = Get-LunarTextHash "removal $signer"
            Launcher = Get-LunarTextHash "launcher $signer"
            Setup = Get-LunarTextHash "setup $signer"
            Portable = Get-LunarTextHash "zip $signer"
        }
        $installed['LunarArena.exe'] = $portable['LunarArena.exe'] = $record.Player
        $installed['Uninstall.exe'] = $record.Uninstaller
        $portable['Launch-LAN.exe'] = $portable['Launch-Two-Windows.exe'] = $record.Launcher
        Write-LunarPackageRecord $build $record
        $read = Get-LunarPackageRecord $build $record.Candidate $record.Setup $record.Portable $signer
        Assert-LunarDistributionFiles $build $read $installed $portable
        Assert-LunarRejection { Get-LunarPackageRecord $build $read.Candidate $read.Setup $read.Portable ('2' * 40) } 'Package record'
        Assert-LunarRejection { Get-LunarPackageRecord $build (Get-LunarCandidate $build '7.8.8') $read.Setup $read.Portable $signer } 'Package record'
        Assert-LunarRejection { Get-LunarPackageRecord $build $read.Candidate $read.Setup ('F' * 64) $signer } 'Package record'
    }
    $check = { Assert-LunarDistributionFiles $build $read $installed $portable }
    foreach ($map in $installed, $portable) {
        $label = if ($map -eq $installed) { 'Setup' } else { 'Portable' }
        $saved = $map[$longFile]
        $null = $map.Remove($longFile)
        Assert-LunarRejection $check "$label missing file"
        $map.Add($longFile.ToUpperInvariant(), $saved)
        Assert-LunarRejection $check "$label missing file"
        $null = $map.Remove($longFile.ToUpperInvariant())
        $map.Add($longFile, $saved)
        $map.Add('stale.dll', $saved)
        Assert-LunarRejection $check "$label unexpected file"
        $null = $map.Remove('stale.dll')
        foreach ($name in @($map.Keys)) {
            $saved = $map[$name]
            $map[$name] = Get-LunarTextHash 'different'
            Assert-LunarRejection $check "$label SHA-256 mismatch: $name"
            $map[$name] = $saved
        }
    }
    & $check
    $destination = [IO.Directory]::CreateDirectory((Join-Path $scratch.Path 'installed')).FullName
    [IO.File]::WriteAllText("$destination/fixture.txt", 'preserve')
    [IO.File]::WriteAllText("$destination/UnityPlayer.dll", 'engine')
    $expected = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    $expected.Add('UnityPlayer.dll', $installed['UnityPlayer.dll'])
    Assert-LunarInstalledFiles $destination $expected @('fixture.txt')
    [IO.File]::WriteAllText("$destination/retired.dll", 'previous runtime')
    Assert-LunarRejection { Assert-LunarInstalledFiles $destination $expected @('fixture.txt') } 'Installed runtime unexpected file: retired.dll'
    Write-Output "DISTRIBUTION INPUTS OK: $($installed.Count) setup and $($portable.Count) portable paths, altered hashes, missing and extra files, signer and version mismatches"
} finally {
    Remove-LunarScratch $scratch
}
