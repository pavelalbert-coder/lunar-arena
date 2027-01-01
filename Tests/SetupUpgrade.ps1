# Use the original Setup's package code and resources. Never run its UI, register a
# path in HKCU, touch the real desktop, or request firewall changes on this machine.
function Test-LunarSetupUpgrade {
    param(
        [Reflection.Assembly]$Candidate,
        [string]$PriorSetup,
        [string]$PriorSetupSha256,
        [string]$Parent
    )
    $ErrorActionPreference = 'Stop'
    . "$PSScriptRoot/Workspace.ps1"
    . "$PSScriptRoot/../Installer/ReleaseTools.ps1"
    $file = (Get-Item -LiteralPath $PriorSetup).FullName
    if ($PriorSetupSha256 -notmatch '^[a-fA-F0-9]{64}$' -or
        (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $PriorSetupSha256) {
        throw 'Prior Setup must match its published SHA-256'
    }
    $prior = [Diagnostics.FileVersionInfo]::GetVersionInfo($file).ProductVersion
    Assert-LunarMetadata $file $prior 'Lunar Arena Setup'
    $version = $Candidate.GetType('Release',$true).GetField('Version','NonPublic,Static').GetRawConstantValue()
    if ([version]$prior -ge [version]$version) { throw 'Expected an earlier Setup' }
    $old = [Reflection.Assembly]::LoadFile($file)
    $id = $old.GetType('Release',$true).GetField('BuildId','NonPublic,Static').GetRawConstantValue()
    if ((Get-Content -LiteralPath "$PSScriptRoot/../Installer/Builds.txt") -cnotcontains "$id $prior") {
        throw 'Unrecognized prior Setup build'
    }
    function Invoke-PackageMethod([Reflection.Assembly]$source, [string]$name, [object[]]$parameters) {
        $method = $source.GetType('Package',$true).GetMethod($name,[Reflection.BindingFlags]'NonPublic,Static')
        for ($i = 0; $i -lt $parameters.Length; $i++) { $parameters[$i] = $parameters[$i].PSObject.BaseObject }
        $method.Invoke($null, $parameters)
    }
    function Assert-InstalledTool([Reflection.Assembly]$source, [string]$expected) {
        Assert-LunarMetadata $tool $expected 'Lunar Arena Uninstaller'
        $stream = $source.GetManifestResourceStream('Uninstall.exe')
        try { $hash = (Get-FileHash -InputStream $stream).Hash }
        finally { $stream.Dispose() }
        if ((Get-FileHash -LiteralPath $tool).Hash -ne $hash) { throw 'Wrong installed uninstaller' }
    }
    function Test-Shortcut([Reflection.Assembly]$source, $plan) {
        Invoke-PackageMethod $source CreateLink @($root,$plan)
        $link = Invoke-PackageMethod $source ReadLink @("$root\Lunar Arena.lnk")
        if ($link[0] -ne $player -or $link[1] -ne $player -or $link[2] -ne '0') { throw 'Wrong shortcut target or icon' }
    }
    $progress = [Action[int]]{param($value)}
    foreach ($choice in 'Root','Game') {
        $scratch = New-LunarScratch $Parent ('LunarProbe-' + [guid]::NewGuid().ToString('N'))
        try {
            $root = Join-Path $scratch.Path 'Upgrade'
            $game = Join-Path $root 'Game'
            $player = Join-Path $game 'LunarArena.exe'
            $tool = Join-Path $root 'Uninstall.exe'
            $plan = Invoke-PackageMethod $old Inspect @($root)
            Invoke-PackageMethod $old Install @($plan,$progress)
            Assert-InstalledTool $old $prior
            Test-Shortcut $old $plan
            $marker = Join-Path $game 'user-file.txt'
            [IO.File]::WriteAllText($marker,'preserve')
            $selected = if ($choice -eq 'Game') { $game } else { $root }
            $update = Invoke-PackageMethod $Candidate Inspect @($selected)
            $type = $update.GetType()
            if ($type.GetField('Root','NonPublic,Instance').GetValue($update) -ne $root -or
                $type.GetField('Game','NonPublic,Instance').GetValue($update) -ne $game -or
                $type.GetField('Previous','NonPublic,Instance').GetValue($update) -ne [version]$prior -or
                $type.GetProperty('Action',[Reflection.BindingFlags]'NonPublic,Instance').GetValue($update) -ne 'Update') {
                throw "Incorrect upgrade plan for $choice"
            }
            Invoke-PackageMethod $Candidate Install @($update,$progress)
            Assert-InstalledTool $Candidate $version
            Test-Shortcut $Candidate $update
            $repair = Invoke-PackageMethod $Candidate Inspect @($selected)
            if (!$type.GetProperty('CanRemove',[Reflection.BindingFlags]'NonPublic,Instance').GetValue($repair)) { throw 'Mismatched installed build' }
            $expected = (Get-FileHash -LiteralPath $player).Hash
            [IO.File]::WriteAllText($player,'damaged')
            Invoke-PackageMethod $Candidate Install @($repair,$progress)
            if ((Get-FileHash -LiteralPath $player).Hash -ne $expected) { throw 'Repair failed after upgrade' }
            Assert-InstalledTool $Candidate $version
            if (!(Invoke-PackageMethod $Candidate Remove @($repair))) { throw 'Modified files after repair' }
            Invoke-PackageMethod $Candidate RemoveLink @($root,$repair)
            if ((Test-Path -LiteralPath $player) -or (Test-Path -LiteralPath $tool) -or
                (Test-Path -LiteralPath "$root\Lunar Arena.lnk") -or [IO.File]::ReadAllText($marker) -cne 'preserve') {
                throw 'Removal failed after upgrade'
            }
            Write-Output "SETUP UPGRADE OK $prior -> $version via $choice (package methods)"
        } finally { Remove-LunarScratch $scratch }
    }
}
