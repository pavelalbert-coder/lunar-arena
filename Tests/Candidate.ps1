#requires -Version 7.0
param([Parameter(Mandatory)][string]$Build, [string]$Version)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/../Installer/Candidate.ps1"
$Version = Get-LunarProjectVersion $Version
$actual = Assert-LunarCandidate $Build $Version
function Assert-Refused([string]$Location,[string]$Number,[string]$Expected) {
    try { $null = Assert-LunarCandidate $Location $Number } catch {
        if ($_.Exception.Message -notlike "$Expected*") { throw }
        Write-Output "REJECTED $Expected"
        return
    }
    throw "Accepted an invalid candidate"
}
Assert-Refused $Build '99.0.0' 'Candidate version'
$test = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path "$test/LunarArena_Data"
Copy-Item -LiteralPath "$Build/LunarArena_Data/boot.config" -Destination "$test/LunarArena_Data"
Assert-Refused $test $Version 'Missing Windows'
$actual | Set-Content "$test.tested.txt"
Assert-Refused $test $Version 'Candidate version'
$publicStamp = Get-LunarCandidate $test $Version
($publicStamp -replace ' public$', '') | Set-Content "$test.tested.txt"
Assert-Refused $test $Version 'Candidate version'
$publicStamp | Set-Content "$test.tested.txt"
$null = Assert-LunarCandidate $test $Version
Add-Content "$test/LunarArena_Data/boot.config" 'modified'
Assert-Refused $test $Version 'Candidate version'
Write-Output "CANDIDATE TESTS OK $actual"
