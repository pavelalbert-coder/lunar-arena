# Publish a complete, verified set by renaming a sibling directory.
# The catalog changes last, using atomic replacement on its own volume.
function Publish-LunarSet {
    param([string]$Destination, [string[]]$Files, [string]$CatalogSource,
          [string]$Catalog, [string]$OriginalHash)
    $dest = [IO.Path]::GetFullPath($Destination, $PWD.Path).TrimEnd('\','/')
    if (Test-Path -LiteralPath $dest) { throw "Choose a new distribution folder: $dest" }
    $parent = Split-Path $dest -Parent
    $id = [guid]::NewGuid().ToString('N')
    $stage = Join-Path $parent ".lunar-$id"
    $null = New-Item -ItemType Directory -Path $stage -ErrorAction Stop
    foreach ($file in $Files) {
        $name = [IO.Path]::GetFileName($file)
        $target = Join-Path $stage $name
        [IO.File]::Copy($file, $target)
        [IO.File]::Copy("$file.sha256", "$target.sha256")
        $digest = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash
        if ((Get-Content -LiteralPath "$target.sha256" -Raw).TrimEnd() -cne "$digest  $name") {
            throw "Distribution checksum mismatch: $name"
        }
    }
    if (!$Files.Count -or @(Get-ChildItem -LiteralPath $stage -Force).Count -ne 2 * $Files.Count) {
        throw 'Incomplete distribution'
    }
    $pending = "$CatalogSource.$id.tmp"
    $mutex = [Threading.Mutex]::new($false, 'Local\LunarArenaReleaseCatalog')
    $held = $false
    $created = $false
    try {
        try { $held = $mutex.WaitOne(0) }
        catch [Threading.AbandonedMutexException] { $held = $true }
        if (!$held) { throw 'Another publication is running' }
        if ((Get-FileHash -LiteralPath $CatalogSource).Hash -cne $OriginalHash) { throw 'Catalog changed during build' }
        $changed = (Get-FileHash -LiteralPath $Catalog).Hash -cne $OriginalHash
        if ($changed) {
            [IO.File]::Copy($Catalog, $pending)
            $created = $true
        }
        [IO.Directory]::Move($stage, $dest)
        try {
            if ($changed) { [IO.File]::Replace($pending, $CatalogSource, [System.Management.Automation.Language.NullString]::Value) }
        } catch {
            [IO.Directory]::Move($dest, $stage)
            throw
        }
    } finally {
        if ($held) { $mutex.ReleaseMutex() }
        $mutex.Dispose()
        if ($created -and [IO.File]::Exists($pending)) { Remove-Item -LiteralPath $pending -ErrorAction Stop }
    }
}
