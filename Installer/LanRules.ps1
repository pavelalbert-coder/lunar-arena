# Embedded in Setup and Uninstall. Entry arguments are supplied by LanFirewall.
function Get-LunarSubnets([string]$Address, [int]$Prefix) {
    $min = if ($Address -match '^10\.') { 8 } elseif ($Address -match '^192\.168\.') { 16 }
        elseif ($Address -match '^172\.(1[6-9]|2[0-9]|3[01])\.') { 12 } else { 33 }
    if ($Prefix -lt $min -or $Prefix -gt 30) { throw 'Expected a private IPv4 subnet' }
    $bytes = ([IPAddress]$Address).GetAddressBytes()
    $mask = [byte[]]::new(4)
    for ($i=0; $i -lt 4; $i++) {
        $bits = [Math]::Max(0,[Math]::Min(8,$Prefix - 8*$i))
        $mask[$i] = 255 -band (255 -shl (8-$bits))
        $bytes[$i] = $bytes[$i] -band $mask[$i]
    }
    $network = ($bytes -join '.') + '/'
    return ($network + $Prefix),($network + ($mask -join '.'))
}

# Verify the original Setup scope without needing the adapter to be online.
function Test-LunarScope($Rule, $Port) {
    if ($Rule.Enabled -ne 'True' -or $Rule.EdgeTraversalPolicy -ne 'Block' -or
        ($Port.RemotePort -join ',') -ne 'Any' -or
        $Rule.Description -cnotmatch '^(.+) (Private|Public) ([0-9.]+)/([0-9]{1,2})\z') { return $false }
    $alias,$category = $Matches[1],$Matches[2]
    try { $subnets = Get-LunarSubnets $Matches[3] $Matches[4] }
    catch { return $false }
    $interfaces = @($Rule | Get-NetFirewallInterfaceFilter)
    $addresses = @($Rule | Get-NetFirewallAddressFilter)
    return $Rule.Description -ceq ($alias + ' ' + $category + ' ' + $subnets[0]) -and
        ($Rule.Profile -join ',') -eq $category -and $alias -notmatch '[*?\[\]]' -and
        $interfaces.Count -eq 1 -and @($interfaces[0].InterfaceAlias).Count -eq 1 -and
        ($interfaces[0].InterfaceAlias -join '') -eq $alias -and
        $addresses.Count -eq 1 -and ($addresses[0].LocalAddress -join ',') -eq 'Any' -and
        ($addresses[0].RemoteAddress -join ',') -in $subnets
}

function Invoke-LunarRules([string]$Mode, [string]$Game, [string]$Address) {
    $ErrorActionPreference = 'Stop'
    if ($Mode -notin 'Check','Add','Remove' -or
        $Game -notmatch '^[A-Za-z]:\\.+\\Game\\LunarArena\.exe$' -or
        [IO.Path]::GetFullPath($Game) -cne $Game) { throw 'Invalid firewall request' }
    $hash = [Security.Cryptography.SHA256]::Create()
    try { $key = [BitConverter]::ToString($hash.ComputeHash([Text.Encoding]::UTF8.GetBytes($Game.ToUpperInvariant()))).Replace('-','') }
    finally { $hash.Dispose() }
    $group = 'Lunar Arena Setup'
    $ports = @{ TCP = 7777; UDP = 39771 }
    $owned = @()
    $missing = @()
    $status = 0
    $currentRules = @(Get-NetFirewallRule -PolicyStore PersistentStore)
    foreach ($protocol in 'TCP','UDP') {
        $id = 'LunarArena.Setup.' + $key + '.' + $protocol
        $rule = @($currentRules | Where-Object Name -eq $id)
        if (!$rule.Count) { $missing += $protocol; continue }
        $app = $rule[0] | Get-NetFirewallApplicationFilter
        $port = $rule[0] | Get-NetFirewallPortFilter
        if ($rule.Count -ne 1 -or $rule[0].Group -cne $group -or $app.Program -ne $Game) {
            throw 'Unexpected firewall rule owner'
        }
        if ($rule[0].Direction -ne 'Inbound' -or $rule[0].Action -ne 'Allow' -or
            $port.Protocol -ne $protocol -or ($port.LocalPort -join ',') -ne $ports[$protocol] -or
            !(Test-LunarScope $rule[0] $port)) {
            if ($Mode -eq 'Add') { return 3 }
            $status = 3
            continue
        }
        $owned += $rule[0]
    }
    if ($Mode -eq 'Check') { if ($owned.Count) { return 4 }; return $status }
    if ($Mode -eq 'Remove') {
        foreach ($rule in $owned) { Remove-NetFirewallRule -PolicyStore PersistentStore -Name $rule.Name }
        return $status
    }
    if (!(Test-Path -LiteralPath $Game -PathType Leaf)) { throw 'Missing game' }
    $ip = @(Get-NetIPAddress -IPAddress $Address -AddressFamily IPv4 -AddressState Preferred)
    if ($ip.Count -ne 1) { throw 'Ambiguous adapter' }
    $ip = $ip[0]
    $subnet = (Get-LunarSubnets $Address $ip.PrefixLength)[0]
    $profile = (Get-NetConnectionProfile -InterfaceIndex $ip.InterfaceIndex).NetworkCategory.ToString()
    if ($profile -notin 'Private','Public' -or $ip.InterfaceAlias -match '[*?\[\]]') { throw 'Unsupported network' }
    $scope = $ip.InterfaceAlias + ' ' + $profile + ' ' + $subnet
    foreach ($rule in $owned) {
        if ($rule.Description -cne $scope) { return 3 }
    }
    $created = @()
    try {
        foreach ($protocol in $missing) {
            $id = 'LunarArena.Setup.' + $key + '.' + $protocol
            $params = @{
                Name = $id; DisplayName = 'Lunar Arena LAN ' + $protocol + ' ' + $ports[$protocol]
                Description = $scope; Group = $group; PolicyStore = 'PersistentStore'
                Program = $Game; Direction = 'Inbound'; Action = 'Allow'; Enabled = 'True'
                Protocol = $protocol; LocalPort = $ports[$protocol]; EdgeTraversalPolicy = 'Block'
                RemotePort = 'Any'; LocalAddress = 'Any'
                Profile = $profile; InterfaceAlias = $ip.InterfaceAlias; RemoteAddress = $subnet
            }
            $null = New-NetFirewallRule @params
            $created += $id
        }
    } catch {
        foreach ($id in $created) { Remove-NetFirewallRule -PolicyStore PersistentStore -Name $id -ErrorAction Continue }
        throw
    }
    # Explicit Windows blocks take precedence. Leave them to the administrator.
    $blocks = Get-NetFirewallRule -PolicyStore ActiveStore |
        Where-Object { $_.Enabled -eq 'True' -and $_.Action -eq 'Block' -and $_.Direction -eq 'Inbound' -and
            ($_.Profile -eq 'Any' -or ($_.Profile.ToString() -split ', ') -contains $profile) } |
        Get-NetFirewallApplicationFilter | Where-Object Program -eq $Game
    if ($blocks) { return 2 }
    return 0
}
