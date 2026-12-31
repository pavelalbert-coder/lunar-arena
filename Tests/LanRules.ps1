# No live firewall calls. Every networking command used by the policy is shadowed below.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/../Installer/LanRules.ps1"
$rules = @{}
$failUdp = $false
$prefix = 24
$profile = 'Public'
$game = Join-Path $PSScriptRoot "Setup's test\Game\LunarArena.exe"
$address = '192.168.10.18'

function Test-Path($LiteralPath,$PathType) { return $LiteralPath -eq $game }
function Get-NetIPAddress($IPAddress,$AddressFamily,$AddressState) {
    [pscustomobject]@{ InterfaceAlias='Ethernet'; InterfaceIndex=3; PrefixLength=$prefix }
}
function Get-NetConnectionProfile($InterfaceIndex) { [pscustomobject]@{NetworkCategory=$profile} }
function Get-NetFirewallRule($PolicyStore,$Enabled,$Action,$Direction) {
    if ($PolicyStore -eq 'PersistentStore') { return $rules.Values }
    $rules.Values | Where-Object Action -eq Block
}
function Get-NetFirewallApplicationFilter { process { [pscustomobject]@{Program=$_.Program} } }
function Get-NetFirewallPortFilter { process { $_ } }
function New-NetFirewallRule {
    [CmdletBinding()]
    param($Name,$DisplayName,$Description,$Group,$PolicyStore,$Program,$Direction,$Action,
          $Enabled,$Protocol,$LocalPort,$EdgeTraversalPolicy,$Profile,$InterfaceAlias,$RemoteAddress)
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
$first = @($rules.Values)[0]
$first.Program = 'Other.exe'
Assert-Refused 'Unexpected firewall rule owner'
$first.Program = $game
$rules['Other'] = [pscustomobject]@{Name='Other'; Program=$game; Action='Block'; Profile='Public'; Enabled='True'; Direction='Inbound'}
if ((Invoke-LunarRules Add $game $address) -ne 2) { throw 'Block not reported' }
if ((Invoke-LunarRules Remove $game '') -ne 0 -or $rules.Count -ne 1 -or !$rules.ContainsKey('Other')) {
    throw 'Wrong rules removed'
}
Write-Output 'LAN RULES OK'
