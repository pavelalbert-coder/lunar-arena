# Windows release checks. No signing material is stored in this project.
function Get-LunarNotes([string]$Version) {
    $text = Get-Content -LiteralPath "$PSScriptRoot/../CHANGELOG.md" -Raw -Encoding utf8
    $sections = [regex]::Matches($text, '(?ms)^## ' + [regex]::Escape($Version) + '( – [^\r\n]+)?[ \t]*\r?\n(.*?)(?=^## |\z)')
    if ($sections.Count -ne 1 -or !$sections[0].Groups[2].Value.Trim()) { throw "Missing or duplicate notes for $Version" }
    $body = $sections[0].Groups[2].Value.Trim()
    if ($sections[0].Groups[1].Success) { $body = $Version + $sections[0].Groups[1].Value + "`n`n" + $body }
    return (($body -replace '(?m)^- ', '• ') -replace '\r?\n', [Environment]::NewLine)
}

function Assert-LunarMetadata([string]$Path, [string]$Version, [string]$Title) {
    $info = [Diagnostics.FileVersionInfo]::GetVersionInfo($Path)
    if ($info.CompanyName -ne 'Lunar Arena Project' -or $info.ProductName -ne 'Lunar Arena' -or
        $info.FileDescription -ne $Title -or $info.ProductVersion -ne $Version -or
        $info.FileVersion -ne "$Version.0") { throw "Invalid release metadata in $Path" }
}

function New-LunarPlayerCopy([string]$Source, [string]$Work, [string]$Version) {
    if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid version' }
    if ((Get-AuthenticodeSignature -LiteralPath $Source).Status -ne 'NotSigned') {
        throw 'Expected an unsigned Unity build. Refusing to modify signed content.'
    }
    $folder = Join-Path $Work 'metadata'
    New-Item -ItemType Directory -Path $folder -Force | Out-Null
    $template = Join-Path $folder 'LunarArena.exe'
    $target = Join-Path $Work 'LunarArena.exe'
    $code = Join-Path $folder 'Metadata.cs'
    @"
using System.Reflection;
[assembly: AssemblyTitle("Lunar Arena")]
[assembly: AssemblyProduct("Lunar Arena")]
[assembly: AssemblyCompany("Lunar Arena Project")]
[assembly: AssemblyVersion("$Version.0")]
[assembly: AssemblyFileVersion("$Version.0")]
[assembly: AssemblyInformationalVersion("$Version")]
internal static class Metadata { static void Main() {} }
"@ | Set-Content -LiteralPath $code -Encoding UTF8
    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /out:"$template" $code
    if ($LASTEXITCODE) { throw 'Cannot generate Windows version resource' }
    if (!('LunarWindowsVersion' -as [type])) { Add-Type -Path "$PSScriptRoot\WindowsVersion.cs" }
    [IO.File]::Copy($Source, $target)
    [LunarWindowsVersion]::Apply($template, $target)
    Assert-LunarMetadata $target $Version 'Lunar Arena'
    return $target
}

function Invoke-LunarSigning([string]$Path, [string]$Thumbprint, [string]$TimestampUrl) {
    if (!$Thumbprint -and !$TimestampUrl) { return }
    if ($Thumbprint -notmatch '^[0-9a-f]{40}$' -or $TimestampUrl -notmatch '^https?://\S+$') {
        throw 'Specify a certificate thumbprint and an RFC 3161 timestamp URL together.'
    }
    $tool = Get-ChildItem -Path "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue |
        Sort-Object { [version]$_.Directory.Parent.Name } -Descending | Select-Object -First 1
    if (!$tool) { throw 'Install Windows SDK Signing Tools.' }
    $publisher = Get-AuthenticodeSignature -LiteralPath $tool.FullName
    if ($publisher.Status -ne 'Valid' -or $publisher.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation,') {
        throw 'Cannot verify Microsoft SignTool.'
    }
    & $tool.FullName sign /s My /sha1 $Thumbprint /fd SHA256 /tr $TimestampUrl /td SHA256 $Path
    if ($LASTEXITCODE) { throw "Signing failed for $Path" }
    & $tool.FullName verify /pa /all /tw $Path
    if ($LASTEXITCODE) { throw "Signature verification failed for $Path" }
    $signature = Get-AuthenticodeSignature -LiteralPath $Path
    if ($signature.Status -ne 'Valid' -or !$signature.TimeStamperCertificate -or
        $signature.SignerCertificate.Thumbprint -ne $Thumbprint) { throw "Unexpected signature for $Path" }
}

function Assert-LunarScanResult([int]$ExitCode, [string[]]$Lines, [string]$File) {
    # Skipped scans can also return zero. Require a positive clean verdict on this exact path.
    $expected = "Scanning $File found no threats."
    if ($ExitCode -ne 0 -or $Lines -notcontains $expected) {
        throw "Defender did not confirm a clean scan for $File (exit $ExitCode). $($Lines -join ' ')"
    }
}

function Invoke-LunarScan([string]$Path) {
    $file = (Get-Item -LiteralPath $Path -ErrorAction Stop).FullName
    $tool = Join-Path $env:ProgramData 'Microsoft\Windows Defender\Platform\CurrentVersion\MpCmdRun.exe'
    if (!(Test-Path -LiteralPath $tool)) { $tool = Join-Path $env:ProgramFiles 'Windows Defender\MpCmdRun.exe' }
    $signature = Get-AuthenticodeSignature -LiteralPath $tool
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation,') {
        throw 'Cannot verify Microsoft Defender scanner.'
    }
    $before = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
    $lines = @(& $tool -Scan -ScanType 3 -File $file -DisableRemediation 2>&1)
    Assert-LunarScanResult $LASTEXITCODE $lines $file
    if ($before -ne (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash) { throw "Changed during scan: $file" }
    Write-Host "Defender OK  $file"
    return $before
}

function Write-LunarChecksum([string]$Path, [string]$VerifiedHash) {
    $digest = (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash
    if ($digest -ne $VerifiedHash) { throw 'File changed after scan.' }
    "$digest  $([IO.Path]::GetFileName($Path))" | Set-Content -LiteralPath "$Path.sha256" -Encoding ascii
}
