# Embedded in Setup and Uninstall. Entry arguments are supplied by LanFirewall.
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
    $currentRules = @(Get-NetFirewallRule -PolicyStore PersistentStore)
    foreach ($protocol in 'TCP','UDP') {
        $id = 'LunarArena.Setup.' + $key + '.' + $protocol
        $rule = @($currentRules | Where-Object Name -eq $id)
        if (!$rule.Count) { $missing += $protocol; continue }
        $app = $rule[0] | Get-NetFirewallApplicationFilter
        $port = $rule[0] | Get-NetFirewallPortFilter
        if ($rule.Count -ne 1 -or $rule[0].Group -cne $group -or $app.Program -ne $Game -or
            $rule[0].Direction -ne 'Inbound' -or $rule[0].Action -ne 'Allow' -or
            $port.Protocol -ne $protocol -or ($port.LocalPort -join ',') -ne $ports[$protocol]) {
            throw 'Unexpected firewall rule owner'
        }
        $owned += $rule[0]
    }
    if ($Mode -eq 'Check') { if ($owned.Count) { return 4 }; return 0 }
    if ($Mode -eq 'Remove') {
        foreach ($rule in $owned) { Remove-NetFirewallRule -PolicyStore PersistentStore -Name $rule.Name }
        return 0
    }
    if (!(Test-Path -LiteralPath $Game -PathType Leaf)) { throw 'Missing game' }
    $ip = @(Get-NetIPAddress -IPAddress $Address -AddressFamily IPv4 -AddressState Preferred)
    if ($ip.Count -ne 1) { throw 'Ambiguous adapter' }
    $ip = $ip[0]
    $prefix = [int]$ip.PrefixLength
    $min = if ($Address -match '^10\.') { 8 } elseif ($Address -match '^192\.168\.') { 16 }
        elseif ($Address -match '^172\.(1[6-9]|2[0-9]|3[01])\.') { 12 } else { 33 }
    if ($prefix -lt $min -or $prefix -gt 30) { throw 'Expected a private IPv4 subnet' }
    $profile = (Get-NetConnectionProfile -InterfaceIndex $ip.InterfaceIndex).NetworkCategory.ToString()
    if ($profile -notin 'Private','Public' -or $ip.InterfaceAlias -match '[*?\[\]]') { throw 'Unsupported network' }
    $bytes = ([IPAddress]$Address).GetAddressBytes()
    for ($i=0; $i -lt 4; $i++) {
        $bits = [Math]::Max(0,[Math]::Min(8,$prefix - 8*$i))
        $bytes[$i] = $bytes[$i] -band (255 -shl (8-$bits))
    }
    $subnet = ($bytes -join '.') + '/' + $prefix
    $scope = $ip.InterfaceAlias + ' ' + $profile + ' ' + $subnet
    foreach ($rule in $owned) {
        if ($rule.Description -cne $scope -or $rule.Enabled -ne 'True') { return 3 }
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
