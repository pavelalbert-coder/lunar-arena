# No live firewall calls. Every networking command used by the policy is shadowed below.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/../Installer/LanRules.ps1"
$rules = @{}
$failUdp = $false
$offline = $false
$prefix = 24
$profile = 'Public'
$game = Join-Path $PSScriptRoot "Setup's test\Game\LunarArena.exe"
$address = '192.168.10.18'

function Test-Path($LiteralPath,$PathType) { return $LiteralPath -eq $game }
function Get-NetIPAddress($IPAddress,$AddressFamily,$AddressState) {
    if ($offline) { throw 'Unexpected IP lookup during removal' }
    [pscustomobject]@{ InterfaceAlias='Ethernet'; InterfaceIndex=3; PrefixLength=$prefix }
}
function Get-NetConnectionProfile($InterfaceIndex) {
    if ($offline) { throw 'Unexpected profile lookup during removal' }
    [pscustomobject]@{NetworkCategory=$profile}
}
function Get-NetFirewallRule($PolicyStore,$Enabled,$Action,$Direction) {
    if ($PolicyStore -eq 'PersistentStore') { return $rules.Values }
    $rules.Values | Where-Object Action -eq Block
}
function Get-NetFirewallApplicationFilter { process { [pscustomobject]@{Program=$_.Program} } }
function Get-NetFirewallPortFilter { process { $_ } }
function Get-NetFirewallInterfaceFilter { process { [pscustomobject]@{InterfaceAlias=$_.InterfaceAlias} } }
function Get-NetFirewallAddressFilter { process { [pscustomobject]@{LocalAddress=$_.LocalAddress; RemoteAddress=$_.RemoteAddress} } }
function New-NetFirewallRule {
    [CmdletBinding()]
    param($Name,$DisplayName,$Description,$Group,$PolicyStore,$Program,$Direction,$Action,
          $Enabled,$Protocol,$LocalPort,$RemotePort,$EdgeTraversalPolicy,$Profile,$InterfaceAlias,$LocalAddress,$RemoteAddress)
    if ($failUdp -and $Protocol -eq 'UDP') { throw 'Synthetic failure' }
    $rules.Add($Name,[pscustomobject](@{} + $PSBoundParameters))
}
function Remove-NetFirewallRule($PolicyStore,$Name) { $rules.Remove($Name) }
function Assert-Refused($Reason) {
    try { Invoke-LunarRules Add $game $address }
    catch { if ($_.Exception.Message -ne $Reason) { throw }; return }
    throw "Expected rejection: $Reason"
}
if ((Invoke-LunarRules Check $game '') -ne 0) { throw 'Unexpected rules' }
$profile = 'DomainAuthenticated'
Assert-Refused 'Unsupported network'
$profile = 'Public'
$prefix = 8
Assert-Refused 'Expected a private IPv4 subnet'
$prefix = 24
$failUdp = $true
Assert-Refused 'Synthetic failure'
if ($rules.Count) { throw 'Incomplete rollback' }
$failUdp = $false
foreach ($pass in 1,2) {
    if ((Invoke-LunarRules Add $game $address) -ne 0 -or $rules.Count -ne 2) { throw 'Install or repair failed' }
}
foreach ($rule in $rules.Values) {
    $port = if ($rule.Protocol -eq 'TCP') { 7777 } else { 39771 }
    if ($rule.Program -ne $game -or $rule.RemoteAddress -ne '192.168.10.0/24' -or
        $rule.LocalPort -ne $port -or $rule.InterfaceAlias -ne 'Ethernet' -or $rule.Profile -ne 'Public' -or
        $rule.Direction -ne 'Inbound' -or $rule.Action -ne 'Allow' -or $rule.EdgeTraversalPolicy -ne 'Block') {
        throw 'Incorrect rule scope'
    }
}
if ((Invoke-LunarRules Check $game '') -ne 4) { throw 'Missing rules' }
function Assert-ScopeMismatch($Rule, $Field, $Value) {
    $previous = $Rule.$Field
    try {
        $Rule.$Field = $Value
        $before = ConvertTo-Json -InputObject $rules -Depth 5 -Compress
        if ((Invoke-LunarRules Add $game $address) -ne 3) { throw "Accepted $($Rule.Protocol) $Field mismatch" }
        if ((ConvertTo-Json -InputObject $rules -Depth 5 -Compress) -cne $before) {
            throw "Repair modified rules after $($Rule.Protocol) $Field mismatch"
        }
        # Simulate offline removal on a copy. Only untouched rules may be deleted.
        $offline = $true
        $rules = $rules.Clone()
        $check = if ($rules.Count -gt 1) { 4 } else { 3 }
        if ((Invoke-LunarRules Check $game '') -ne $check) { throw 'Incorrect removal preflight' }
        if ((Invoke-LunarRules Remove $game '') -ne 3 -or $rules.Count -ne 1 -or !$rules.ContainsKey($Rule.Name)) {
            throw "Unexpected removal after $($Rule.Protocol) $Field mismatch"
        }
    } finally { $Rule.$Field = $previous }
}
foreach ($rule in @($rules.Values)) {
    # Keep the original description while changing the effective filters.
    Assert-ScopeMismatch $rule RemoteAddress '192.168.10.44/32'
    Assert-ScopeMismatch $rule RemoteAddress @('192.168.10.0/24','192.168.11.0/24')
    Assert-ScopeMismatch $rule LocalAddress '192.168.10.18'
    Assert-ScopeMismatch $rule LocalPort '12345'
    Assert-ScopeMismatch $rule RemotePort '12345'
    Assert-ScopeMismatch $rule EdgeTraversalPolicy 'Allow'
    Assert-ScopeMismatch $rule InterfaceAlias 'Wi-Fi'
    Assert-ScopeMismatch $rule InterfaceAlias @('Ethernet','Wi-Fi')
    Assert-ScopeMismatch $rule Profile 'Private'
    Assert-ScopeMismatch $rule Profile 'Public, Private'
    Assert-ScopeMismatch $rule Enabled 'False'
    Assert-ScopeMismatch $rule Description 'Edited by the user'
}
$first = @($rules.Values)[0]
$first.RemoteAddress = @('192.168.10.0/255.255.255.0')
$first.InterfaceAlias = @('Ethernet')
if ((Invoke-LunarRules Add $game $address) -ne 0) { throw 'Equivalent subnet or interface rejected' }
$tcp = $rules.Values | Where-Object Protocol -eq TCP
$udp = $rules.Values | Where-Object Protocol -eq UDP
$rules.Remove($tcp.Name)
Assert-ScopeMismatch $udp RemoteAddress 'Any'
if ((Invoke-LunarRules Add $game $address) -ne 0 -or $rules.Count -ne 2) { throw 'Missing TCP rule not restored' }
$first = @($rules.Values)[0]
$first.Program = 'Other.exe'
Assert-Refused 'Unexpected firewall rule owner'
$first.Program = $game
$rules['Other'] = [pscustomobject]@{Name='Other'; Program=$game; Action='Block'; Profile='Public'; Enabled='True'; Direction='Inbound'}
if ((Invoke-LunarRules Add $game $address) -ne 2) { throw 'Block not reported' }
$offline = $true
if ((Invoke-LunarRules Remove $game '') -ne 0 -or $rules.Count -ne 1 -or !$rules.ContainsKey('Other')) {
    throw 'Wrong rules removed'
}
Write-Output 'LAN RULES OK'
