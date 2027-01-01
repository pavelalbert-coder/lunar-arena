param([string]$Version, [ValidatePattern('^[0-9]+\.[0-9]+\.[0-9]+$')][string]$Prior,
    [string]$PriorSetup, [string]$PriorSetupSha256)
$ErrorActionPreference = 'Stop'
if ([bool]$PriorSetup -ne [bool]$PriorSetupSha256) { throw 'Supply both prior Setup and published SHA-256' }
. "$PSScriptRoot/Candidate.ps1"
$Version = Get-LunarProjectVersion $Version
. "$PSScriptRoot/ReleaseTools.ps1"
. "$PSScriptRoot/Terms.ps1"
$root = Split-Path $PSScriptRoot -Parent
$src = if ($env:LUNAR_PLAYER_DIR) { (Resolve-Path -LiteralPath $env:LUNAR_PLAYER_DIR).Path.TrimEnd('\','/') } else { Join-Path $root "work/PublicWindows/LunarArena-$Version" }
$output = if ($env:LUNAR_OUTPUT_DIR) { $env:LUNAR_OUTPUT_DIR } else { Join-Path $root 'outputs' }
$tempRoot = if ($env:LUNAR_TEMP_DIR) { $env:LUNAR_TEMP_DIR } else { Join-Path $root 'work' }
$previousPlayer = $src
$expectedAction = 'Reinstall'
if ($Prior) {
    if ([version]$Prior -ge [version]$Version) { throw 'Prior must be an earlier version' }
    if (!$env:LUNAR_PRIOR_DIR -or !(Test-Path -LiteralPath "$env:LUNAR_PRIOR_DIR/LunarArena_Data/boot.config" -PathType Leaf)) {
        throw 'Set LUNAR_PRIOR_DIR to the verified earlier player before testing an upgrade'
    }
    $previousPlayer = (Resolve-Path -LiteralPath $env:LUNAR_PRIOR_DIR).Path
    $expectedAction = 'Update'
}
$base = Join-Path $tempRoot ('inst-' + [guid]::NewGuid().ToString('N').Substring(0,7))
$target = Join-Path $base ('Lunar ' + [char]0x03A9)
$game = Join-Path $target 'Game'
Write-Output "Test folder $target"
$exe = Join-Path $output "LunarArena-$Version-Setup.exe"
$digest = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
if ((Get-Content -LiteralPath "$exe.sha256" -Raw).Trim() -ne "$digest  $([IO.Path]::GetFileName($exe))") {
    throw 'Invalid installer checksum'
}
Assert-LunarMetadata $exe $Version 'Lunar Arena Setup'
$assembly = [Reflection.Assembly]::LoadFile($exe)
$reader = [IO.StreamReader]::new($assembly.GetManifestResourceStream('notes'))
try {
    if ($reader.ReadToEnd() -cne (Get-LunarNotes $Version)) { throw "Release notes mismatch" }
    Write-Output "Release notes $Version OK"
} finally { $reader.Dispose() }
$termsReader = [IO.StreamReader]::new($assembly.GetManifestResourceStream('terms'))
try {
    if ($termsReader.ReadToEnd() -cne (Get-LunarTerms)) { throw 'Installer terms mismatch' }
} finally { $termsReader.Dispose() }
$type = $assembly.GetType("Package",$true)
if ($PriorSetup) {
    . "$root/Tests/SetupUpgrade.ps1"
    Test-LunarSetupUpgrade $assembly $PriorSetup $PriorSetupSha256 $tempRoot
}
function Invoke-SetupStep([string]$name,[object[]]$arguments) {
    $method = $type.GetMethod($name,[Reflection.BindingFlags]'Static,NonPublic')
    for ($i=0; $i -lt $arguments.Length; $i++) { $arguments[$i] = $arguments[$i].PSObject.BaseObject }
    $method.Invoke($null,$arguments)
}
function Assert-Setup([bool]$ok,[string]$message) {
    if (!$ok) {throw $message}
    Write-Output "OK $message"
}
function Get-SetupPlan([string]$location,[string]$expected) {
    $plan = Invoke-SetupStep 'Inspect' @($location)
    $action = $plan.GetType().GetProperty('Action',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($plan,$null)
    if ($action -ne $expected) {throw "$action expected $expected"}
    return $plan
}
if ($Prior) {
    foreach ($required in 'LunarArena.exe','UnityPlayer.dll','LunarArena_Data/Managed/Assembly-CSharp.dll') {
        Assert-Setup (Test-Path -LiteralPath (Join-Path $previousPlayer $required) -PathType Leaf) "missing prior $required"
    }
    $inputPlan = Get-SetupPlan $previousPlayer 'Update'
    $inputVersion = $inputPlan.GetType().GetField('Previous',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($inputPlan)
    Assert-Setup ($inputVersion -eq [version]$Prior) 'prior input version'
}
$progress = [Action[int]]{param($n) $script:last = $n}
$plan = Get-SetupPlan $target 'Install'
Invoke-SetupStep 'Install' @($plan,$progress)
Assert-Setup ($script:last -eq 100) 'installation'
$uninstall = Join-Path $target 'Uninstall.exe'
Assert-LunarMetadata $uninstall $Version 'Lunar Arena Uninstaller'
$embedded = $assembly.GetManifestResourceStream('Uninstall.exe')
try { $toolHash = (Get-FileHash -InputStream $embedded).Hash }
finally { $embedded.Dispose() }
Assert-Setup ((Get-FileHash -LiteralPath $uninstall).Hash -ceq $toolHash) 'installed uninstaller'
Assert-Setup ((Get-Content -LiteralPath "$game\LICENSES.txt" -Raw -Encoding utf8) -ceq (Get-LunarTerms)) 'installed terms'
Invoke-SetupStep 'CreateLink' @($target,$plan)
$linkPath = Join-Path $target 'Lunar Arena.lnk'
$launcher = Invoke-SetupStep 'ReadLink' @($linkPath)
Assert-Setup ($launcher[0] -eq "$game\LunarArena.exe") 'Unicode shortcut'
Assert-Setup ($launcher[1] -eq "$game\LunarArena.exe" -and $launcher[2] -eq '0') 'embedded shortcut icon'
Invoke-SetupStep 'CreateLink' @($target,$plan)
$files = @(Get-ChildItem -LiteralPath $game -File -Recurse)
Assert-Setup ($files.Count -gt 100 -and !($files | Where-Object {$_.FullName -ne "$game\LICENSES.txt" -and $_.FullName -match 'DontShip|\.cmd$|\.txt$|\.pdb$'})) 'runtime only'
$marker = Join-Path $game 'test-user-data.txt'
Set-Content -LiteralPath $marker -Value 'preserve'
$plan = Get-SetupPlan $target 'Reinstall'
$nested = Get-SetupPlan $game 'Reinstall'
Assert-Setup ($nested.GetType().GetField('Root','Instance,NonPublic').GetValue($nested) -eq $target) 'Game resolves to the installation root'
[IO.File]::WriteAllText("$game\LunarArena.exe",'damaged')
$locked = [IO.File]::Open("$game\UnityPlayer.dll",'Open','Read','None')
try {
    $rejected=$false
    try { Invoke-SetupStep 'Install' @($plan,$progress) } catch { $rejected=$true }
    Assert-Setup ($rejected -and [IO.File]::ReadAllText("$game\LunarArena.exe") -eq 'damaged') 'locked files'
} finally { $locked.Dispose() }
Invoke-SetupStep 'Install' @($nested,$progress)
Assert-Setup ((Get-Item "$game\LunarArena.exe").Length -gt 50000) 'repair'
Assert-Setup ((Get-FileHash -LiteralPath $uninstall).Hash -ceq $toolHash) 'uninstaller after repair'
Assert-Setup ((Get-Content -LiteralPath "$game\LICENSES.txt" -Raw -Encoding utf8) -ceq (Get-LunarTerms)) 'installed terms'
$boot = "$game\LunarArena_Data\boot.config"
if ($Prior) {
    # Restore the previous runtime in the disposable target, not just its build GUID.
    foreach ($item in Get-ChildItem -LiteralPath $previousPlayer -File -Recurse) {
        $relative = [IO.Path]::GetRelativePath($previousPlayer,$item.FullName)
        if ($relative -notmatch '^(D3D12|LunarArena_Data|MonoBleedingEdge)\\|^(LunarArena|UnityCrashHandler64)\.exe$|^[^\\]+\.dll$') { continue }
        $dest = Join-Path $game $relative
        $null = [IO.Directory]::CreateDirectory((Split-Path $dest))
        [IO.File]::Copy($item.FullName,$dest,$true)
    }
    $assemblyPath = 'LunarArena_Data/Managed/Assembly-CSharp.dll'
    Assert-Setup ((Get-FileHash "$game/$assemblyPath").Hash -eq (Get-FileHash "$previousPlayer/$assemblyPath").Hash) 'prior runtime'
}
$fixture = Join-Path $game 'test-profile.json'
Set-Content -LiteralPath $fixture -Value '{"preferences":{"quality":2},"profiles":{"users":[{"name":"Test","stats":{"recent":[{"kills":3}]}}]}}'
$fixtureHash = (Get-FileHash -LiteralPath $fixture).Hash
$plan = Get-SetupPlan $target $expectedAction
if ($Prior) {
    $previous = $plan.GetType().GetField('Previous',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($plan)
    Assert-Setup ($previous -eq [version]$Prior) 'previous version recognized'
}
Invoke-SetupStep 'Install' @($plan,$progress)
Assert-Setup ((Get-Content $marker) -eq 'preserve') 'preserved user data'
Assert-Setup ((Get-Content -LiteralPath "$game\LICENSES.txt" -Raw -Encoding utf8) -ceq (Get-LunarTerms)) 'installed terms'
Assert-Setup ((Get-FileHash -LiteralPath $fixture).Hash -eq $fixtureHash) 'preserved profile fixture'
$plan = Get-SetupPlan $target 'Reinstall'
$catalog=$type.GetField('Catalog',[Reflection.BindingFlags]'Static,NonPublic').GetValue($null)
$id = ((Get-Content $boot | Where-Object {$_ -like 'build-guid=*'}) -split '=')[1]
$catalog[$id] = [Version]'99.0.0'
$newer = Get-SetupPlan $target 'Older version'
$rejected = $false
try { Invoke-SetupStep 'Install' @($newer,$progress) } catch { $rejected=$true }
Assert-Setup $rejected 'no downgrade'
$catalog[$id] = [Version]$Version
$portable = Get-SetupPlan $previousPlayer $expectedAction
Assert-Setup ($null -ne $portable) 'portable build detected'
# Only the player is stamped and optionally signed before packaging. Compare it to the embedded copy.
Add-Type -AssemblyName System.IO.Compression
$stream = $assembly.GetManifestResourceStream('game')
$zip = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Read)
try {
    Assert-LunarTerms $zip
    $entry = $zip.GetEntry('LunarArena.exe').Open()
    try { $expectedPlayer = (Get-FileHash -InputStream $entry -Algorithm SHA256).Hash }
    finally { $entry.Dispose() }
} finally { $zip.Dispose() }
Assert-LunarMetadata "$game\LunarArena.exe" $Version 'Lunar Arena'
foreach ($file in $files) {
    if ($file.FullName -eq "$game\LunarArena.exe") {
        Assert-Setup ((Get-FileHash -LiteralPath $file.FullName).Hash -eq $expectedPlayer) 'player hash'
        continue
    }
    if ($file.FullName -eq "$game\LICENSES.txt") { continue }
    $original = $src + $file.FullName.Substring($game.Length)
    if ((Get-FileHash -LiteralPath $original).Hash -ne (Get-FileHash -LiteralPath $file.FullName).Hash) {throw $original}
}
Write-Output "OK $($files.Count) file hashes"
$locked = [IO.File]::Open("$game\UnityPlayer.dll",'Open','Read','None')
try {
    $rejected=$false
    try { Invoke-SetupStep 'Remove' @($plan) } catch { $rejected=$true }
    Assert-Setup ($rejected -and (Get-FileHash "$game\LunarArena.exe").Hash -eq $expectedPlayer) 'locked uninstall'
} finally { $locked.Dispose() }
Invoke-SetupStep 'Remove' @($plan)
Invoke-SetupStep 'RemoveLink' @($target,$plan)
Assert-Setup (!(Test-Path -LiteralPath $linkPath)) 'shortcut removed'
Assert-Setup (!(Test-Path -LiteralPath $uninstall)) 'uninstaller removed'
Assert-Setup (@($files | Where-Object { Test-Path -LiteralPath $_.FullName }).Count -eq 0) 'runtime removed'
Assert-Setup ((Get-Content $marker) -eq 'preserve') 'retained user data'
Assert-Setup ((Get-FileHash -LiteralPath $fixture).Hash -eq $fixtureHash) 'retained profile'
Write-Output 'OK uninstall'
