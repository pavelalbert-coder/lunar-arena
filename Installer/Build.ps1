#requires -Version 7.0
param(
    [string]$Version,
    [string]$CertificateThumbprint,
    [switch]$Portable,
    [switch]$RecordRelease,
    [string]$TimestampUrl
)
. "$PSScriptRoot/ReleaseTools.ps1"
. "$PSScriptRoot/Terms.ps1"
. "$PSScriptRoot/Privacy.ps1"
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Candidate.ps1"
$Version = Get-LunarProjectVersion $Version
$root = Split-Path $PSScriptRoot -Parent
$src = if ($env:LUNAR_PLAYER_DIR) { (Resolve-Path -LiteralPath $env:LUNAR_PLAYER_DIR).Path.TrimEnd('\','/') } else { Join-Path $root "work/PublicWindows/LunarArena-$Version" }
$output = if ($env:LUNAR_OUTPUT_DIR) { $env:LUNAR_OUTPUT_DIR } else { Join-Path $root 'outputs' }
$tempRoot = if ($env:LUNAR_TEMP_DIR) { $env:LUNAR_TEMP_DIR } else { Join-Path $root 'work' }

$candidate = Assert-LunarCandidate $src $Version
$work = Join-Path $tempRoot ("installer\" + [guid]::NewGuid().ToString('N'))

. "$PSScriptRoot/Publish.ps1"
$output = [IO.Path]::GetFullPath($output, $PWD.Path)
if (Test-Path -LiteralPath $output) { throw "Choose a new distribution folder: $output" }
New-Item -ItemType Directory -Force -Path $work | Out-Null
# Run the real multi-process checks on this exact player before creating any payload.
$probeLogs = Join-Path $tempRoot ("save-probes-" + [guid]::NewGuid().ToString('N'))
& "$root/Tests/SaveProcesses.ps1" -Build $src -Logs $probeLogs
if ($candidate -cne (Assert-LunarCandidate $src $Version)) { throw 'Candidate changed during save checks' }
$notes = Join-Path $work 'notes.txt'
[IO.File]::WriteAllText($notes, (Get-LunarNotes $Version))
$exe = Join-Path $work "LunarArena-$Version-Setup.exe"
$compiler = "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
foreach ($item in 'LunarArena.exe','UnityPlayer.dll','LunarArena_Data/Managed/Assembly-CSharp.dll','MonoBleedingEdge') {
    if (!(Test-Path -LiteralPath (Join-Path $src $item))) { throw "Missing $item" }
}
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$id = (Select-String '^build-guid=([a-fA-F0-9]{32})$' "$src/LunarArena_Data/boot.config").Matches.Groups[1].Value
if (!$id) { throw 'Unity build GUID not found' }
$catalogSource = Join-Path $PSScriptRoot 'Builds.txt'
if (!$RecordRelease) {
    $scratchCatalog = Join-Path $work 'RehearsalBuilds.txt'
    Copy-Item -LiteralPath $catalogSource -Destination $scratchCatalog
    $catalogSource = $scratchCatalog
}
# Check installation identity and preservation of user settings against an in-memory registry.
$storageTest = Join-Path $work 'InstallerStorageTests.exe'
& $compiler /nologo /target:exe /codepage:65001 /r:System.IO.Compression.dll /out:"$storageTest" "/resource:$catalogSource,catalog" "$PSScriptRoot\Package.cs" "$root\Tests\InstallerStorageTests.cs"
if ($LASTEXITCODE) { throw 'Cannot compile installer storage tests' }
& $storageTest $Version $tempRoot
if ($LASTEXITCODE) { throw 'Installer storage tests failed. Release stopped.' }
$catalog = Join-Path $work 'Builds.txt'
$originalHash = (Get-FileHash -LiteralPath $catalogSource).Hash
Copy-Item -LiteralPath $catalogSource -Destination $catalog
if ((Get-FileHash -LiteralPath $catalog).Hash -cne $originalHash) { throw 'Catalog changed while copying' }
$existing = Select-String "^$id " -LiteralPath $catalog
if ($existing -and $existing.Line -ne "$id $Version") { throw 'Build GUID/version mismatch' }
if (!$existing) { [IO.File]::AppendAllText($catalog, "$id $Version`n", [Text.Encoding]::ASCII) }
$player = New-LunarPlayerCopy (Join-Path $src 'LunarArena.exe') $work $Version
if (!$CertificateThumbprint) { Write-Warning 'Unsigned release. No trusted publisher signature.' }
Invoke-LunarSigning $player $CertificateThumbprint $TimestampUrl
$null = Invoke-LunarScan $player
$payload = Join-Path $work 'game.zip'
$archive = [System.IO.Compression.ZipArchive]::new([IO.File]::Create($payload),[IO.Compression.ZipArchiveMode]::Create)
$terms = Join-Path $work 'LICENSES.txt'
$bytes = 0L
$count = 0
try {
    [IO.File]::WriteAllText($terms, (Get-LunarTerms))
    [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$terms,'LICENSES.txt') | Out-Null
    $bytes += (Get-Item $terms).Length
    $count++
    foreach ($file in Get-ChildItem -LiteralPath $src -Recurse -File) {
        $name = $file.FullName.Substring($src.Length + 1).Replace('\','/')
        # Keep the Unity runtime intact. Never ship debugging, development or convenience files.
        if ($name -notmatch '^(D3D12|LunarArena_Data|MonoBleedingEdge)/|^(LunarArena|UnityCrashHandler64)\.exe$|^(UnityPlayer|concrt140|dstorage(core)?|msvcp140(_[a-z0-9_]+)?|vcruntime140(_[a-z0-9_]+)?)\.dll$') { continue }
        if ($name -match '\.(pdb|log|bak|tmp|cmd|ps1)$|(^|/)__MACOSX/|(^|/)(Thumbs.db|desktop.ini)$') { continue }
        if ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Unexpected link $name" }
        $source = if ($name -eq 'LunarArena.exe') { Get-Item -LiteralPath $player } else { $file }
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$source.FullName,$name) | Out-Null
        $bytes += $source.Length
        $count++
    }
} finally { $archive.Dispose() }
if ($candidate -cne (Assert-LunarCandidate $src $Version)) { throw 'Candidate changed while packaging' }
Assert-LunarPrivacy $payload
$hash = Invoke-LunarScan $payload
@"
using System.Reflection;
[assembly: AssemblyTitle("Lunar Arena Setup")]
[assembly: AssemblyProduct("Lunar Arena")]
[assembly: AssemblyCompany("Lunar Arena Project")]
[assembly: AssemblyVersion("$Version.0")]
[assembly: AssemblyFileVersion("$Version.0")]
[assembly: AssemblyInformationalVersion("$Version")]
[assembly: AssemblyDescription("Lunar Arena Windows installer")]
internal static class Release
{
    internal const string Version = "$Version";
    internal const string BuildId = "$id";
    internal const string Digest = "$hash";
    internal const long Size = ${bytes}L;
}
"@ | Set-Content "$work\Release.cs" -Encoding UTF8
$manifest = Join-Path $work 'setup.manifest'
(Get-Content -Raw -LiteralPath "$PSScriptRoot\setup.manifest").Replace('version="1.0.0.0"', "version=""$Version.0""") |
    Set-Content -LiteralPath $manifest -Encoding utf8
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /out:"$exe" /win32icon:"$PSScriptRoot\Bastion.ico" /win32manifest:"$manifest" /r:System.IO.Compression.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "/resource:$notes,notes" "/resource:$terms,terms" "/resource:$payload,game" "/resource:$catalog,catalog" "/resource:$root\LunarArena\Assets\Resources\CommandArt.png,art" "$work\Release.cs" "$PSScriptRoot\Setup.cs" "$PSScriptRoot\Package.cs"
if ($LASTEXITCODE) {throw 'Setup compilation failed'}
Assert-LunarMetadata $exe $Version 'Lunar Arena Setup'
Invoke-LunarSigning $exe $CertificateThumbprint $TimestampUrl
Assert-LunarPrivacy $exe
$digest = Invoke-LunarScan $exe
Write-LunarChecksum $exe $digest

if ($Portable) {
    $portableFile = Join-Path $work "LunarArena-$Version-Windows-x64.zip"
    Copy-Item -LiteralPath $payload -Destination $portableFile
    $zip = [IO.Compression.ZipFile]::Open($portableFile,'Update')
    try {
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,"$root/Docs/PLAYING.md",'PLAYING.md') | Out-Null
        foreach ($name in 'Launch-Two-Windows.cmd','Launch-LAN.cmd') {
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,"$root/Distribution/$name",$name) | Out-Null
        }
    } finally { $zip.Dispose() }
    $zip = [IO.Compression.ZipFile]::OpenRead($portableFile)
    try { Assert-LunarTerms $zip } finally { $zip.Dispose() }
    Assert-LunarPrivacy $portableFile
    $zipDigest = Invoke-LunarScan $portableFile
    Write-LunarChecksum $portableFile $zipDigest
}

$files = @($exe)
if ($Portable) { $files += $portableFile }
Publish-LunarSet $output $files $catalogSource $catalog $originalHash
$published = Join-Path $output ([IO.Path]::GetFileName($exe))
Write-Output "$published ($count files, $bytes bytes installed)"
Write-Output "SHA256 $digest"
Write-Output "PACKAGED $candidate"
