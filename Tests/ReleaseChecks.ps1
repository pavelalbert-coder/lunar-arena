#requires -Version 7.0
# Tests an unsigned Unity build without creating an installer or touching outputs.
param([Parameter(Mandatory)][string]$Player)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/../Installer/ReleaseTools.ps1"

. "$PSScriptRoot/../Installer/Candidate.ps1"

function Assert-Rejected([scriptblock]$Action, [string]$Message) {
    try { & $Action }
    catch {
        if ($_.Exception.Message -notlike "*$Message*") { throw }
        return
    }
    throw "Expected rejection: $Message"
}

$src = (Resolve-Path -LiteralPath $Player).Path
$original = (Get-FileHash -LiteralPath $src).Hash
$dir = Join-Path (Split-Path $PSScriptRoot) ("work\release-tests\" + [guid]::NewGuid().ToString('N'))
$game = New-LunarPlayerCopy $src $dir (Get-LunarProjectVersion)
if ((Get-FileHash -LiteralPath $src).Hash -ne $original) { throw 'Source was modified' }
Invoke-LunarSigning $game '' ''
Assert-Rejected { Invoke-LunarSigning $game 'bad' '' } 'certificate thumbprint'
Assert-Rejected { Invoke-LunarSigning $game '' 'https://example.invalid' } 'certificate thumbprint'
Assert-Rejected { Assert-LunarScanResult 0 "Scanning $game was skipped." $game } 'Defender'
Assert-Rejected { Assert-LunarScanResult 0 "Scanning another.exe found no threats." $game } 'Defender'
Assert-Rejected { Assert-LunarScanResult 2 "Scanning $game found no threats." $game } 'Defender'
Assert-Rejected { Assert-LunarScanResult 0 @() $game } 'Defender'
$hash = Invoke-LunarScan $game
Write-LunarChecksum $game $hash
if ((Get-Content -LiteralPath "$game.sha256" -Raw).Trim() -ne "$hash  LunarArena.exe") { throw 'Checksum mismatch' }
$archive = Join-Path $dir 'test.zip'
Compress-Archive -LiteralPath $game -DestinationPath $archive
$zipHash = Invoke-LunarScan $archive
[IO.File]::AppendAllText($archive, 'changed')
Assert-Rejected { Write-LunarChecksum $archive $zipHash } 'changed after scan'
Write-Output 'RELEASE CHECKS OK'
