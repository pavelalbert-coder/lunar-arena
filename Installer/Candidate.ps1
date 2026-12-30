# Unity Player Settings are the single source for the public game version.
function Get-LunarProjectVersion([string]$Requested) {
    $settings = Join-Path $PSScriptRoot '../LunarArena/ProjectSettings/ProjectSettings.asset'
    $entries = @(Select-String -LiteralPath $settings -CaseSensitive -Pattern '^\s*bundleVersion:')
    if ($entries.Count -ne 1 -or $entries[0].Line -cnotmatch '^\s*bundleVersion:\s*([0-9]+\.[0-9]+\.[0-9]+)\s*$') {
        throw 'Expected one numeric bundleVersion in Unity Player Settings'
    }
    $current = $Matches[1]
    if ($Requested -and $Requested -cne $current) { throw "Expected project version $current, got $Requested" }
    return $current
}

# Record exactly which Unity player passed the Windows suite, outside the payload.
function Get-LunarCandidate([string]$Build, [string]$Version) {
    $base = (Get-Item -LiteralPath $Build).FullName
    $ids = @(Select-String '^build-guid=([a-fA-F0-9]{32})$' -LiteralPath "$base/LunarArena_Data/boot.config")
    if ($ids.Count -ne 1) { throw 'Expected one Unity build GUID' }
    $id = $ids[0].Matches[0].Groups[1].Value
    $entries = foreach ($file in Get-ChildItem -LiteralPath $base -File -Recurse -Force) {
        $relative = [IO.Path]::GetRelativePath($base,$file.FullName).Replace('\','/')
        "$((Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash)  $relative"
    }
    [Array]::Sort($entries,[StringComparer]::Ordinal)
    $bytes = [Text.Encoding]::UTF8.GetBytes(($entries -join "`n"))
    $digest = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes))
    # Never reuse a test record from another release line with the same version.
    "$Version $id $digest public"
}

function Assert-LunarCandidate([string]$Build,[string]$Version) {
    $stamp = "$Build.tested.txt"
    if (!(Test-Path -LiteralPath $stamp -PathType Leaf)) { throw "Missing Windows test record $stamp" }
    $expected = (Get-Content -LiteralPath $stamp -Raw).Trim()
    if ($expected -cne (Get-LunarCandidate $Build $Version)) { throw 'Candidate version, GUID or content mismatch' }
    $expected
}
