#requires -Version 7.0
# Read-only verification of the two local distribution artifacts.
param(
    [Parameter(Mandatory)][string]$Build,
    [Parameter(Mandatory)][string]$Distribution,
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,
    [ValidatePattern('^[0-9a-fA-F]{40}$')][string]$CertificateThumbprint
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/../Installer/Candidate.ps1"
. "$PSScriptRoot/../Installer/Inventory.ps1"
. "$PSScriptRoot/../Installer/Terms.ps1"
. "$PSScriptRoot/../Installer/Privacy.ps1"
. "$PSScriptRoot/../Installer/ReleaseTools.ps1"
. "$PSScriptRoot/Workspace.ps1"
$Version = Get-LunarProjectVersion $Version
$Build = (Get-Item -LiteralPath $Build).FullName.TrimEnd('\','/')
$stamp = Assert-LunarCandidate $Build $Version
$guid = $stamp.Split(' ')[1]
$installed = $standalone = $uninstallerBytes = $null
foreach ($suffix in 'Setup.exe','Windows-x64.zip') {
    $name = "LunarArena-$Version-$suffix"
    $file = Join-Path $Distribution $name
    $sum = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
    $sidecar = (Get-Content -LiteralPath "$file.sha256" -Raw).TrimEnd()
    if ($sidecar -cne "$sum  $name") { throw "Checksum mismatch for $name" }
    if ($suffix -eq 'Setup.exe') {
        $setup = $file
        $setupHash = $sum
        Assert-LunarPrivacy $file ([ref]$installed) ([ref]$uninstallerBytes)
    } else {
        $portable = $file
        $portableHash = $sum
        Assert-LunarPrivacy $file ([ref]$standalone)
    }
    Write-Output "SHA256 OK $name $sum"
}
Assert-LunarMetadata $setup $Version 'Lunar Arena Setup'
$signature = Get-AuthenticodeSignature -LiteralPath $setup
if (!$CertificateThumbprint -and $signature.Status -ne 'NotSigned') {
    $CertificateThumbprint = $signature.SignerCertificate.Thumbprint
    if (!$CertificateThumbprint) { throw 'Cannot identify Setup signer' }
}
if ($CertificateThumbprint) { Assert-LunarSignature $setup $CertificateThumbprint }
else { Write-Warning 'Unsigned Setup and project executables expected. No verified publisher.' }
$record = Get-LunarPackageRecord $Build $stamp $setupHash $portableHash $CertificateThumbprint
Assert-LunarDistributionFiles $Build $record $installed $standalone
Write-Output "FILE HASHES OK Setup=$($installed.Count) Portable=$($standalone.Count)"
$archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $portable).Path)
try {
    Assert-LunarTerms $archive
    $names = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($entry in $archive.Entries) {
        $path = $entry.FullName.Replace('\','/')
        if (!$names.Add($path) -or $path -match '(^/|:|(^|/)\.\.?(/|$))') {
            throw "Unexpected ZIP path $path"
        }
    }
    foreach ($part in 'Launch-LAN.exe','Launch-Two-Windows.exe','PLAYING.md','LunarArena.exe','UnityPlayer.dll','LunarArena_Data/boot.config',
                        'LunarArena_Data/Managed/Assembly-CSharp.dll') {
        $entry = $archive.GetEntry($part)
        if (!$entry -or !$entry.Length) { throw "Missing $part" }
    }
    # Check only fixed filenames. Both packages contain identical player and Unity handler bytes.
    $scratch = New-LunarScratch ($env:LUNAR_TEMP_DIR ?? $env:TEMP) ("LunarProbe-" + [guid]::NewGuid().ToString('N'))
    try {
        foreach ($name in 'UnityCrashHandler64.exe','LunarArena.exe','Launch-LAN.exe','Uninstall.exe') {
            $path = Join-Path $scratch.Path $name
            if ($name -eq 'Uninstall.exe') {
                [IO.File]::WriteAllBytes($path, $uninstallerBytes)
                $expected = $installed[$name]
                Assert-LunarMetadata $path $Version 'Lunar Arena Uninstaller'
            } else {
                [IO.Compression.ZipFileExtensions]::ExtractToFile($archive.GetEntry($name), $path)
                $expected = $standalone[$name]
                if ($name -eq 'LunarArena.exe') { Assert-LunarMetadata $path $Version 'Lunar Arena' }
                if ($name -eq 'Launch-LAN.exe') { Assert-LunarMetadata $path $Version 'Lunar Arena LAN Launcher' }
            }
            if ((Get-FileHash -LiteralPath $path).Hash -cne $expected) { throw "Changed executable: $name" }
            if ($name -eq 'UnityCrashHandler64.exe') { Assert-LunarUnityHandler $path }
            elseif ($CertificateThumbprint) { Assert-LunarSignature $path $CertificateThumbprint }
            elseif ((Get-AuthenticodeSignature -LiteralPath $path).Status -ne 'NotSigned') {
                throw "Inconsistent signing for $name"
            }
        }
    } finally { Remove-LunarScratch $scratch }
    $reader = [IO.StreamReader]::new($archive.GetEntry('LunarArena_Data/boot.config').Open())
    try { $config = $reader.ReadToEnd() } finally { $reader.Dispose() }
    if ($config -cnotmatch "(?m)^build-guid=$guid\r?$") { throw 'Portable build GUID mismatch' }
    if ((Assert-LunarCandidate $Build $Version) -cne $stamp) { throw 'Candidate changed during distribution checks' }
    Write-Output "LOCAL DISTRIBUTION OK $Version $guid"
} finally { $archive.Dispose() }
