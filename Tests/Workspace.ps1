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
