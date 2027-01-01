# The player is stamped and optionally signed. Everything else in the Unity runtime
# must come unchanged from the exact candidate that passed the Windows checks.
function Get-LunarRuntimeFiles([string]$Build) {
    $base = (Get-Item -LiteralPath $Build).FullName
    foreach ($file in Get-ChildItem -LiteralPath $base -Recurse -File) {
        $name = [IO.Path]::GetRelativePath($base, $file.FullName).Replace('\','/')
        if ($name -notmatch '^(D3D12|LunarArena_Data|MonoBleedingEdge)/|^(LunarArena|UnityCrashHandler64)\.exe$|^(UnityPlayer|concrt140|dstorage(core)?|msvcp140(_[a-z0-9_]+)?|vcruntime140(_[a-z0-9_]+)?)\.dll$') { continue }
        if ($name -match '\.(pdb|log|bak|tmp|cmd|ps1)$|(^|/)__MACOSX/|(^|/)(Thumbs.db|desktop.ini)$') { continue }
        if ($name -match '\.(exe|bat|vbs|js|com|scr|msi)$' -and $name -notin 'LunarArena.exe','UnityCrashHandler64.exe') {
            throw "Unexpected executable in player: $name"
        }
        if ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Unexpected link $name" }
        [pscustomobject]@{ Name = $name; File = $file }
    }
}

function Get-LunarPayloadHashes([string]$Build, [string]$PlayerHash) {
    $hashes = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    foreach ($entry in Get-LunarRuntimeFiles $Build) {
        $hash = if ($entry.Name -ceq 'LunarArena.exe') { $PlayerHash }
                else { (Get-FileHash -LiteralPath $entry.File.FullName -Algorithm SHA256).Hash }
        $hashes.Add($entry.Name, $hash)
    }
    $terms = [Text.Encoding]::UTF8.GetBytes((Get-LunarTerms))
    $hashes.Add('LICENSES.txt', [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($terms)))
    return $hashes
}

function Assert-LunarPayloadHashes($Expected, $Actual, [string]$Label) {
    foreach ($item in $Expected.GetEnumerator()) {
        if (!$Actual.ContainsKey($item.Key)) { throw "$Label missing file: $($item.Key)" }
        if ($Actual[$item.Key] -cne $item.Value) { throw "$Label SHA-256 mismatch: $($item.Key)" }
    }
    foreach ($name in $Actual.Keys) {
        if (!$Expected.ContainsKey($name)) { throw "$Label unexpected file: $name" }
    }
}

function Assert-LunarInstalledFiles([string]$Game, $Expected, [string[]]$PreservedFiles) {
    # Re-enumerate after repair or upgrade. A first-install listing misses stale files.
    $base = (Get-Item -LiteralPath $Game).FullName
    $actual = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    foreach ($file in Get-ChildItem -LiteralPath $base -File -Recurse -Force) {
        $name = [IO.Path]::GetRelativePath($base, $file.FullName).Replace('\','/')
        if ($name -cin $PreservedFiles) { continue }
        $actual.Add($name, (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash)
    }
    Assert-LunarPayloadHashes $Expected $actual 'Installed runtime'
    Write-Output "OK $($actual.Count) file hashes"
}

function Assert-LunarDistributionFiles([string]$Build, $Record, $Installed, $Portable) {
    $expected = Get-LunarPayloadHashes $Build $Record.Player
    $expected.Add('Uninstall.exe', $Record.Uninstaller)
    Assert-LunarPayloadHashes $expected $Installed 'Setup'
    if ($null -ne $Portable) {
        $null = $expected.Remove('Uninstall.exe')
        $expected.Add('PLAYING.md', (Get-FileHash -LiteralPath "$PSScriptRoot/../Docs/PLAYING.md" -Algorithm SHA256).Hash)
        $expected.Add('Launch-LAN.exe', $Record.Launcher)
        $expected.Add('Launch-Two-Windows.exe', $Record.Launcher)
        Assert-LunarPayloadHashes $expected $Portable 'Portable'
    }
}

function Write-LunarPackageRecord([string]$Build, $Record) {
    $folder = [IO.Directory]::CreateDirectory("$Build.packaged")
    if ($folder.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) { throw 'Unexpected link in package records' }
    $path = Join-Path $folder.FullName "$($Record.Setup).json"
    $Record | ConvertTo-Json | Out-File -LiteralPath $path -Encoding utf8 -NoClobber
}

function Get-LunarPackageRecord([string]$Build, [string]$Candidate, [string]$SetupHash,
                                [string]$PortableHash, [string]$Signer) {
    $path = Join-Path "$Build.packaged" "$SetupHash.json"
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing local packaging record $path" }
    $record = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
    if ($record.Candidate -cne $Candidate -or $record.Setup -cne $SetupHash -or
        $record.Portable -cne $PortableHash -or $record.Signer -ne $Signer) {
        throw 'Package record does not match the candidate, downloads or signing identity'
    }
    return $record
}
