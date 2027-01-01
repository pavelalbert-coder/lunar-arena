# Architecture

The Unity project lives in LunarArena. Models holds Blender sources and exporters, AudioTools the synthesis tools. Tests and Installer are independent of the runtime. The scene entry point LunarArena and TankProfile remain in Assembly-CSharp. Move scripts with their .meta files to preserve serialized references.

## Assembly boundaries

| Assembly | Responsibility |
|---|---|
| Lunar.Simulation | Rules, maps, physics, random events, battle state and scoring |
| Lunar.Bots | NPC targeting, navigation and decisions |
| Lunar.Profiles | Player identities, results and statistics |
| Lunar.Transport | LAN connections, sessions, frames and protocol |
| Lunar.Settings | Configuration, controls, translations and automated mode |
| Lunar.Matches | Round and match lifecycle |
| Lunar.Network | Mapping settings and round state to network messages |
| Lunar.Storage | Save loading, repair, backups and locks |
| Lunar.Sound | Channels, mixing and peak control |
| Lunar.Graphics | Terrain, models, rendering resources and lifetime |
| Lunar.Interface | Menus, HUD, previews and results |
| Lunar.Diagnostics | Data, network, UI and performance checks |

The first four assemblies compile independently of Unity. Simulation does not depend on bots. DiagnosticContracts.cs defines narrow views of live state. Do not retain scene references across rebuilds. Tests/Modules.ps1 checks dependencies. Tests/UiBoundary.ps1 inspects compiled UI capture contracts.

## From input to results

LunarArena coordinates Unity callbacks. TankInput reads five bindings for each local slot. MatchOptions stores serialized choices. Keep the order and types of fields and enum values stable. Participant settings reference current arrays after loading a simulation.

Personality IDs in saves and LAN packets are 0–5, 11 (Collector) and 13 (Random in the lobby only). Keep the gaps reserved. `SaveRepair`, `RoomCodec` and `RoundCodec` map retired IDs 6–10 and 12 to Balanced (5). Use `GameRules.PersonalityIndex` and `PersonalityAt` to translate between IDs and menu positions. `MatchController.Begin` draws from the first `PersonalityCount` entries once per match without changing the lobby choices. The host sends resolved IDs through `RoundCodec`.

MatchEngine subdivides frames. Apply controls before physics and preserve float precision when rounding step counts. Duel resolves movement and shots. Field builds the arena. Hazards and Supplies handle events. ExplosionRules separates damage and push radii.

BotPilot checks immediate escape before asking BotRoute for a path. BotGunner handles aiming and firing. From Sergeant up, pilots use Field.Travel to predict the earliest unshielded shell blast within 1.45 seconds. A reflection continues the path and the prediction time limit alone never causes a blast.

Personality sets the preferred engagement distance before chassis adjustments. Aggressors close in briefly, Hunters favor wounded enemies and Predators favor flanking isolated targets. Tacticians leave cover before the reload finishes. Mobile Snipers can circle while reloading but stay back when charging.

Collectors ignore repairs at full health. Once damaged, they pursue a reachable repair even if a closer or more seriously damaged ally is already heading for it. They also pursue engine and loader drops while the corresponding effect is active. They can return fire on long pickup runs and prioritize the final approach. A nearby repair only delays firing when the pilot can actually pursue it. Pilots estimate pickup reach using the remaining boost duration. Exact ties among eligible tanks at the closest distance are resolved by reservoir sampling.

BotGunner estimates target motion using the same ground speed multiplier as Duel.Drive. It accounts for current terrain, damaged tracks and engine boost without anticipating effect expiry or the target's next input. Difficulty affects lead and aiming error. Snipers reduce the distance component of aiming error on direct shots at tanks. From Sergeant up they also lead direct shots further. Weapon spread is unchanged.

Recruit and Private pilots pause after aligning before they start charging. The longer opening delay applies until the tank fires its first shot. Swift pilots skip only the shorter follow-up pause. BotGunner samples one timing error per shot plan and converts it to a range offset using the tank's charge rate. Tracking and movement reuse that offset. The pilot checks friendly clearance before charging and again on release. The weapon and player controls use the same physics at every difficulty.

BotGunner checks allies at their current positions and projects their velocity to the traced impact time, including early collisions and reflections. A direct shot can shift away from an ally by up to one spread radius. Before charging and releasing, the pilot checks the center line and two lateral samples for danger to itself or an ally. It can offset a bank shot around nearby cover or release one tick early before a returning shot becomes unsafe. These checks cannot predict every spread angle or change of direction.

BotRoute checks both tile centers and the links between them. Rotated solid corners can block a link in both directions. If the first step fails from the tank's actual position, the pilot retries once with unsafe exits excluded. The next route calculation clears those exclusions.

Pilots assume a four-unit blast radius while a bomb is falling. Escape, route and portal decisions use the revealed radius after landing. Pilots check both deliberate portal use and incidental crossings for blocked exits, live tanks, mines and exposed bomb blasts. A new hazard can trigger replanning between decisions. The simulation still governs momentum and teleportation.

Local steering checks the other live tanks' relative motion over a short interval. It distinguishes proximity to a dormant mine from an imminent blast behind steel. Escape directions stay fixed in world space while the hull turns. After 0.45 seconds of commanded motion without progress, the pilot temporarily favors a different direction.

During Duel.ResolvingRound, keep stepping surviving pilots even without a target. They can escape a bomb, a triggered mine or a predicted shell blast and favor a nearby repair along the escape route. They cannot fire, including releasing a held shot.

Match coordinates round completion. MatchController tracks model choices, scores and totals across rounds. ScoreCounter combines completed totals with live tank stats. Snapshots must not credit the same result twice. ReplayTests compares 17 scenarios against Tests/Replay-Bombs.txt without instrumentation.

## Physics and networking

MatchOptions.Physics selects a profile for each round. PhysicsLevel order is shared with the menu, saves, RoomCodec and ImpactPhysics. Changing it needs migration. Use the current center, Cell.RotateTo and Cell.Distance2 for moving pieces. Field.Travel tests rotated squares across grid edges. BotRoute.Build uses surface costs. Field.MarkBlocked accounts for displaced objects.

After a chain of collisions, ImpactPhysics makes a bounded position correction for resting tanks still overlapping an obstacle. Keep the same clearance as Duel.Drive. Field.Travel measures distance through reflections and treats a corner within 0.0001 world units as a single contact. A destructible module touching that corner takes priority over a steel reflection.

Duel.AdvanceShots orders shell impacts, mines and timed bombs within a simulation step. It traces competing paths without emitting effects and checks paths again after earlier blasts remove obstacles. On exact ties, mines resolve by position, followed by the bomb and then shells by player slot. A chain starts at the actual detonation time. Fuses advance once per step. Shell damage to tanks uses the same steel visibility test as mine damage, bomb damage and knockback. Destructible modules retain their own damage rules.

During round resolution, TickBonuses keeps active effects and notices on the simulation clock. New portals and deliveries stop. Wait for a transfer in progress and recheck the exit on arrival. Existing supplies can land, expire or be collected without extending the round. At touchdown, recheck clearance against current module positions and orientations. If blocked, use the nearest valid interior delivery site, breaking distance ties by column then row without consuming a random draw. If none exists, discard the drop and retry after one second during active play.

LanSession manages connections, LanRoom seats, LanWire transport and LanFrame snapshots. LanReplication schedules synchronization. The host computes knockback. RoomCodec sends rules and LanFrame carries tank motion and piece transforms under physics. Keep queued data immutable when reusing scratch buffers. The host can send HoldRound with the current round number to stop the countdown. Guests wait for the next host load. Older guests can still display a countdown because they do not recognize this message. Validate both peers after protocol changes. ImpactTests covers collisions, knockback, chaining, teleportation and position transfer.

Drive messages still carry two five-bit inputs. The host keeps the latest motion and consumes fire transitions in order, one per seat per simulation step. A backlog holds up to eight transitions per seat. After 500 ms without a control update or when the host resumes a paused match, a host-only marker cancels an unfinished charge without firing and discards buffered input. On resume each guest seat waits for its held fire key to be released independently. Movement is unaffected. The normal ten-second idle timeout yields to the fifteen-second loading deadline during round loading.

Discovery advertises total tank capacity and counts reserved human seats, including queued players. The browser subtracts the mandatory PvE opponent from the capacity. An optional trailing flag marks a running match closed to late joins. Older browsers ignore the flag. When it is absent the host still enforces admission. Aliases are unique within a room regardless of letter case and do not rename local profiles. Only changes to the resolved active seats invalidate readiness. A ready guest waits for the host to confirm the unready state before editing. A match load cancels the pending edit.

The Unity entry point clears LanWire.Diagnostic during subsystem registration. ReleaseValidation checks two muted Play Mode starts with domain reload disabled and exactly one listener each time.

## Settings and persistence

MatchOptions.DefaultEnglish controls initial language and explicit reset. A stored en value overrides the default. GameText holds bilingual entries, with the choice made at the point of display. Keep names entered by the player intact. ScreenFlow owns transitions, pause and return. Menu draws the selected page and BattleHud draws the live match.

ScreenFlow creates a ResultView when opening paused statistics, the roster, final results or a simulation report. It releases the view on the next page transition. Scoreboard formats rows, standings and awards once for the current view. The roster skips the score snapshot entirely. These screens rely on the match being stationary while open. Recording a completed match takes a separate dated snapshot for player history.

SaveRepository uses Saves/player-1.json through player-8.json under Application.persistentDataPath. EditorSaves isolates editor sessions. Schema 1 covers profiles, statistics, seat assignments, the previous local match, simulation and preferences. Version the schema separately from the game. Add migrations before accepting new formats.

The writer owns the slot's .lock handle from before reading until shutdown. Other instances can read but cannot save. Never remove the lock while a process may own it. SaveRepair validates individual fields. SaveJson ignores object key order and whitespace outside strings. Preserve the original before replacing repaired or migrated data. Unsupported formats remain protected.

SaveIssue distinguishes contention, access problems, unavailable space and invalid data. RetryLoad reopens a protected slot without writing over it. A failed write blocks automatic saves until an explicit retry succeeds. Read-only play requires a previously saved profile. Memory-only diagnostics use synthetic data without raising a storage warning.

SettingsEdit tracks one snapshot across all settings tabs, including reset and the pause menu. Discard restores the snapshot and reapplies it. Profile edits stage roster and seat changes together and publish them to the live game only after a successful write. Leaving an editor with pending changes defers navigation until the player saves or discards the draft.

SaveRepository compares the serialized snapshot with the last successful write or equivalent input. A pending migration, failed write or missing file always requires another write. A confirmed quit either commits the current changes or records an explicit choice to leave without saving. OnApplicationQuit skips a second write in both cases.

DisplaySelection holds the effective resolution and window mode for the session. The multi-window launcher overrides both at startup. Only explicit changes update the corresponding fields in Preferences.

Profile repair gives duplicates distinct names without discarding history. If a target disappears before migration, the first save uses a non-overwriting move. An unexpected replacement must not be overwritten.

The update preference lives in the existing settings draft. Older saves default to startup checks. The main writable player caches the result and UTC time for 24 hours in Unity PlayerPrefs, including failed attempts. Manual checks bypass this interval. Automated runs use injected responses and never contact GitHub or launch a browser. The editor and secondary slots skip automatic checks.

`GitHubReleases` reads the [latest public release](https://docs.github.com/en/rest/releases/releases#get-the-latest-release) over HTTPS on a worker thread. `ReleaseCheck` accepts only stable `vMAJOR.MINOR.PATCH` tags and compares versions numerically. `ReleaseMonitor` updates the menu on the Unity thread. Only an explicit click opens a URL built from the fixed repository and the validated version. This path is independent of LAN traffic.

## Graphics and assets

Unity 6000.7.1f1 uses URP 17.7.0. Assets/ArenaURP.asset selects ArenaRenderer in Forward mode. Quality selects 1, 2, 4 or 8 MSAA samples and controls shadows on the directional light. Workshop clones StandardHull and StandardGlow using URP/Lit. Keep _EMISSION enabled on StandardGlow in builds. Lunar and Salvage sample main light shadows. Pulse and Vortex draw effects.

MapPhoto renders one camera to a texture when the map changes. TankPortraits caches color and grayscale thumbnails for each slot. Invalidate both when model, paint or pattern changes. PulsePool recycles effect objects.

Use Blender 5.3.1 for the six scenes. Set LUNAR_EXPORT_ROOT to an absolute scratch directory before exporting. Otherwise scripts can overwrite project files. From the repository root run `blender -b --factory-startup --python-exit-code 1 --python Models/forge.py`, then run the same command with the trailing arguments -- --expansion to export Swift and Titan. The two runs write Lunar.blend and Expansion.blend. Next run colony.py, supplies.py, anomalies.py, moon.py and hangar.py in that order with the same Blender options and no expansion argument. The hangar previews read previously generated JSON. asset_export.py owns paths and serialization. Review changes before copying output back. FleetStudy references the system Bahnschrift font. Do not distribute the font.

## Audio and diagnostics

The game ships with 48 WAV files in LunarArena/Assets/Resources/Sound. Normal builds use the included assets. The optional generator needs Python and NumPy. Its default mode writes 40 files. Expansion mode writes eight more, covering Idle, Drive, Start and Fire for model indices 3 and 4. Long tracks use Vorbis and short effects use PCM in the player.

Use a new PowerShell session in the repository root to regenerate both sets without touching the imported assets.

~~~powershell
$env:ARENA_AUDIO_OUT = Join-Path $PWD ("work/audio-" + [guid]::NewGuid().ToString("N"))
python -B ./AudioTools/build.py
if ($LASTEXITCODE -or @(Get-ChildItem $env:ARENA_AUDIO_OUT -Filter *.wav).Count -ne 40) { throw "Base audio failed" }
python -B ./AudioTools/build.py --expansion
if ($LASTEXITCODE) { throw "Expansion audio failed" }
$expected = (Get-ChildItem ./LunarArena/Assets/Resources/Sound -Filter *.wav).Name
$actual = (Get-ChildItem $env:ARENA_AUDIO_OUT -Filter *.wav).Name
if ($actual.Count -ne 48 -or (Compare-Object $expected $actual)) { throw "Check the audio inventory" }
~~~

Arena.mixer routes eight categories corresponding to Bus and decibel parameters. Master volume and muting apply at the listener. PeakGuard limits both channels together. GameAudio uses 16 shared short-effect sources, three loops per tank and up to four concurrent projectile sounds. Soundtrack follows simulation events without protocol changes and synchronizes layers to the DSP clock.

Keep every automated instance muted before its first sound. The separate editor audio test writes Library/ArenaAudioCheck.txt. Run a listening check only with advance notice. Compare simulation, hidden player and rendered performance separately. See [development](DEVELOPMENT.md) for commands, coverage limits and release checks.
