#requires -Version 7.0
# Exercise launcher arguments and publisher checks without a private key or a running player.
param([Parameter(Mandatory)][string]$Build)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/../Installer/Candidate.ps1"
. "$PSScriptRoot/../Installer/ReleaseTools.ps1"
. "$PSScriptRoot/Workspace.ps1"
$handler = (Resolve-Path -LiteralPath "$Build/UnityCrashHandler64.exe").Path
Assert-LunarUnityHandler $handler
$thumbprint = (Get-AuthenticodeSignature -LiteralPath $handler).SignerCertificate.Thumbprint
Assert-LunarSignature $handler $thumbprint

function Assert-SignatureRejected([string]$File, [string]$Expected) {
    try { Assert-LunarSignature $File $Expected }
    catch {
        if ($_.Exception.Message -like 'Unexpected signature for *') { return }
        throw
    }
    throw 'Unexpected signer accepted'
}

$scratch = New-LunarScratch ([IO.Path]::GetTempPath()) ("LunarProbe-" + [guid]::NewGuid().ToString('N'))
try {
    $folder = (New-Item -ItemType Directory -Path "$($scratch.Path)/LAN test").FullName
    $launcher = New-LunarLanLauncher $folder (Get-LunarProjectVersion)
    $two = Join-Path $folder 'Launch-Two-Windows.exe'
    Copy-Item -LiteralPath $launcher -Destination $two
    Assert-SignatureRejected $handler ('0' * 40)
    Assert-SignatureRejected $launcher $thumbprint
    $source = Join-Path $folder 'Recorder.cs'
    @'
using System;
using System.IO;
internal static class Recorder
{
    static void Main(string[] args)
    {
        File.WriteAllLines(Path.Combine(Environment.CurrentDirectory, args[1] + ".txt"), args);
    }
}
'@ | Set-Content -LiteralPath $source -Encoding ascii
    & "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /target:exe "/out:$folder/LunarArena.exe" $source
    if ($LASTEXITCODE) { throw 'Recorder compilation failed' }
    foreach ($bad in '0','9','invalid') {
        & $launcher $bad
        if ($LASTEXITCODE -ne 1) { throw "Accepted invalid window count: $bad" }
    }
    foreach ($n in 2,8) {
        if ($n -eq 2) { & $two } else { & $launcher $n }
        if ($LASTEXITCODE) { throw "Launcher failed for $n windows" }
        $deadline = (Get-Date).AddSeconds(10)
        do {
            Start-Sleep -Milliseconds 100
            $files = @(Get-ChildItem -LiteralPath $folder -Filter '*.txt' -File)
        } until ($files.Count -ge $n -or (Get-Date) -gt $deadline)
        if ($files.Count -ne $n) { throw "Expected $n player processes" }
        foreach ($i in 1..$n) {
            $actual = Get-Content -LiteralPath "$folder/-lanPlayer$i.txt"
            $log = Join-Path ([IO.Path]::GetTempPath()) "LunarArena-$i.log"
            $expected = "-lanWindow -lanPlayer$i -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile $log"
            if ($actual.Count -ne 10 -or ($actual -join ' ') -cne $expected) { throw "Invalid arguments for slot $i" }
            Remove-Item -LiteralPath "$folder/-lanPlayer$i.txt"
        }
    }
    Write-Output 'SIGNING AND LAN LAUNCHER CHECKS OK'
} finally { Remove-LunarScratch $scratch }
