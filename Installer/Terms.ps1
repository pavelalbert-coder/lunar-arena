#requires -Version 7.0
function Get-LunarTerms {
    $parts = foreach ($path in 'GameTerms.txt','../LICENSE','ThirdPartyNotices.txt') {
        $text = Get-Content -LiteralPath (Join-Path $PSScriptRoot $path) -Encoding utf8 -Raw
        if ([string]::IsNullOrWhiteSpace($text)) { throw "Missing terms $path" }
        $text.TrimEnd().Replace("`r`n", "`n")
    }
    ($parts -join "`n`n").Replace("`n", "`r`n") + "`r`n"
}

function Assert-LunarTerms([IO.Compression.ZipArchive]$Archive) {
    $entry = $Archive.GetEntry('LICENSES.txt')
    if (!$entry) { throw 'Missing LICENSES.txt' }
    $reader = [IO.StreamReader]::new($entry.Open())
    try {
        if ($reader.ReadToEnd() -cne (Get-LunarTerms)) { throw 'Incorrect LICENSES.txt' }
    } finally { $reader.Dispose() }
}
