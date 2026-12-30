#requires -Version 7.0
# Read-only verification of the two local distribution artifacts.
param(
    [Parameter(Mandatory)][string]$Build,
    [Parameter(Mandatory)][string]$Distribution,
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/../Installer/Candidate.ps1"
. "$PSScriptRoot/../Installer/Terms.ps1"
. "$PSScriptRoot/../Installer/Privacy.ps1"
$Version = Get-LunarProjectVersion $Version
$stamp = Assert-LunarCandidate $Build $Version
$guid = $stamp.Split(' ')[1]
foreach ($suffix in 'Setup.exe','Windows-x64.zip') {
    $name = "LunarArena-$Version-$suffix"
    $file = Join-Path $Distribution $name
    if ($suffix -eq "Windows-x64.zip") { $portable = $file }
    $sum = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
    $sidecar = (Get-Content -LiteralPath "$file.sha256" -Raw).TrimEnd()
    if ($sidecar -cne "$sum  $name") { throw "Checksum mismatch for $name" }
    Assert-LunarPrivacy $file
    Write-Output "SHA256 OK $name"
}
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
    foreach ($part in 'Launch-LAN.cmd','Launch-Two-Windows.cmd','PLAYING.md','LunarArena.exe','UnityPlayer.dll','LunarArena_Data/boot.config',
                        'LunarArena_Data/Managed/Assembly-CSharp.dll') {
        $entry = $archive.GetEntry($part)
        if (!$entry -or !$entry.Length) { throw "Missing $part" }
    }
    $reader = [IO.StreamReader]::new($archive.GetEntry('LunarArena_Data/boot.config').Open())
    try { $config = $reader.ReadToEnd() } finally { $reader.Dispose() }
    if ($config -cnotmatch "(?m)^build-guid=$guid\r?$") { throw 'Portable build GUID mismatch' }
    Write-Output "LOCAL DISTRIBUTION OK $Version $guid"
} finally { $archive.Dispose() }
