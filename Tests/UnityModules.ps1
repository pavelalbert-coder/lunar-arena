param([string]$Data = 'C:/Program Files/Unity/Hub/Editor/6000.7.1f1/Editor/Data')
$ErrorActionPreference = 'Stop'

# Local regression baseline only. Never write into Unity or replace UPM fingerprints.
$root = Split-Path -Parent $PSScriptRoot
$packages = Join-Path $Data 'Resources/PackageManager/BuiltInPackages'
$managed = Join-Path $Data 'Managed/UnityEngine'
$lock = Get-Content -Raw -LiteralPath "$root/LunarArena/Packages/packages-lock.json" | ConvertFrom-Json
$modules = @($lock.dependencies.PSObject.Properties | Where-Object {
    $_.Name -like 'com.unity.modules.*' -and $_.Value.source -eq 'builtin'
} | Sort-Object Name)
if (!$modules.Count) { throw 'No built-in engine modules in packages-lock.json.' }

$revision = (Get-Item -LiteralPath "$Data/../Unity.exe").VersionInfo.ProductVersion
$snapshot = Join-Path $PSScriptRoot "UnityModules-$revision.csv"
$files = @{}
$missing = @()
foreach ($module in $modules) {
    $name = $module.Name
    $path = Join-Path $packages $name
    $manifest = Get-Content -Raw -LiteralPath "$path/package.json" | ConvertFrom-Json
    if ($manifest.name -cne $name -or $manifest.version -ne $module.Value.version) {
        throw "Unexpected module name or version in $path/package.json"
    }
    if (!(Test-Path -LiteralPath "$path.sha1" -PathType Leaf)) { $missing += $name }
    $short = $name.Split('.')[-1]
    $assembly = Get-Item -LiteralPath "$managed/UnityEngine.${short}Module.dll"
    $files[$assembly.Name] = $assembly.FullName
    foreach ($item in Get-ChildItem -LiteralPath $path -File -Recurse -Force) {
        $relative = $item.FullName.Substring($path.Length + 1).Replace('\', '/')
        $files["$name/$relative"] = $item.FullName
    }
}

if ($missing.Count) {
    Write-Output "Review package provenance independently. Missing UPM fingerprints for $($missing -join ', ')."
}
if (!(Test-Path -LiteralPath $snapshot)) {
    Write-Warning "No local reference for Unity $revision. Only names, versions and DLL presence checked."
    return
}
$reference = @(Import-Csv -LiteralPath $snapshot)
$changes = @(Compare-Object @($reference.File) @($files.Keys) | ForEach-Object { $_.InputObject })
foreach ($entry in $reference) {
    if (!$files.ContainsKey($entry.File)) { continue }
    $actual = (Get-FileHash -LiteralPath $files[$entry.File] -Algorithm SHA256).Hash
    if ($actual -ne $entry.SHA256) { $changes += $entry.File }
}
if ($changes.Count) { throw "Unity $revision differs from the local baseline: $($changes -join ', ')" }
Write-Output "Unity $revision local baseline OK: $($modules.Count) modules, $($files.Count) files. Missing UPM fingerprints: $($missing.Count)."
