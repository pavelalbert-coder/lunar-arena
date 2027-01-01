function Assert-LunarPlayerLog([string[]]$Lines, [string]$Role) {
    # A success marker does not cancel an exception logged later, including during shutdown.
    $issues = @($Lines -match 'Exception:|CHECK FAILED|\b(?:error|warning|assertion failed|fatal)\b')
    if ($issues.Count) { throw "$Role reported diagnostics ($($issues.Count)): $($issues[0])" }
}

# Keep the executable path independent of timestamps and output languages.
# New-LunarScratch refuses a concurrent run or a directory left over from a crash.
function New-LunarTestPlayer([ValidateSet('Capture','Performance')][string]$Suite, [string]$Source) {
    $work = [IO.Path]::GetFullPath("$PSScriptRoot/../work")
    $parent = Join-Path $work $Suite
    foreach ($dir in $work,$parent) {
        if (!(Test-Path -LiteralPath $dir)) { $null = New-Item -ItemType Directory -Path $dir -ErrorAction Stop }
        if ((Get-Item -LiteralPath $dir -Force).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) {
            throw "Unexpected link in test path: $dir"
        }
    }
    if ($parent.StartsWith($Source.TrimEnd('\','/') + '\', [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Keep test players outside the source build'
    }
    $scratch = New-LunarScratch $parent 'Player'
    try {
        Copy-Item -LiteralPath $Source -Destination "$($scratch.Path)/Game" -Recurse -ErrorAction Stop
        $scratch
    } catch {
        Remove-LunarScratch $scratch
        throw
    }
}

# Only directories created exclusively by the current run may be removed.
function New-LunarScratch([string]$Parent, [string]$Leaf) {
    $base = (Get-Item -LiteralPath $Parent -Force).FullName.TrimEnd('\','/')
    if ($Leaf -cnotmatch '^(Player|LunarProbe-[a-f0-9]{32})$') { throw 'Unexpected scratch name' }
    $path = Join-Path $base $Leaf
    $null = New-Item -ItemType Directory -Path $path -ErrorAction Stop
    $token = [guid]::NewGuid().ToString('N')
    [IO.File]::WriteAllText("$path/.lunar-owned", $token)
    [pscustomobject]@{ Parent=$base; Path=$path; Leaf=$Leaf; Token=$token }
}

function Remove-LunarScratch($Owner) {
    $path = (Get-Item -LiteralPath $Owner.Path -Force).FullName
    if ($Owner.Leaf -cnotmatch '^(Player|LunarProbe-[a-f0-9]{32})$' -or
        $path -cne (Join-Path $Owner.Parent $Owner.Leaf) -or
        (Get-Item -LiteralPath $path -Force).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint) -or
        [IO.File]::ReadAllText("$path/.lunar-owned") -cne $Owner.Token) { throw 'Scratch ownership mismatch' }
    foreach ($entry in Get-ChildItem -LiteralPath $path -Force -Recurse -ErrorAction Stop) {
        if ($entry.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) { throw "Link inside $path" }
    }
    Remove-Item -LiteralPath $path -Force -Recurse -ErrorAction Stop
}
