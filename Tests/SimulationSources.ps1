param([Parameter(Mandatory)][string]$Assets)
$ErrorActionPreference = 'Stop'

# Keep the headless regression suites and balance measurements on the same game sources.
$required = @(
    'MenuNavigation','Standings','PlayerTotals','LanReplication','EliminationFeed','PlanetDeck',
    'LanFrame','LanRoom','LanSession','LanWire','Spec','Duel','Hazards','Supplies','Field',
    'BotPilot','BotTraits','BotRoute','BotGunner','GameRules','MatchEngine','ImpactPhysics'
)
$sources = @(Get-ChildItem -LiteralPath $Assets -File -Filter *.cs -Recurse |
    Where-Object { $_.BaseName -in $required })
$changes = @(Compare-Object $required @($sources.BaseName) -CaseSensitive)
if ($changes.Count) { throw "Missing or duplicate test sources: $($changes.InputObject -join ', ')" }
$sources.FullName
