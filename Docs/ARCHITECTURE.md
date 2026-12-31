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

MatchEngine subdivides frames. Apply controls before physics and preserve float precision when rounding step counts. Duel resolves movement and shots. Field builds the arena. Hazards and Supplies handle events. BotPilot checks immediate escape before asking BotRoute for a path. BotGunner handles aiming and firing. During Duel.ResolvingRound surviving tanks can escape but cannot fire. ExplosionRules separates damage and push radii.

Match coordinates round completion. MatchController tracks model choices, scores and totals across rounds. ScoreCounter combines completed totals with live tank stats. Snapshots must not credit the same result twice. ReplayTests compares 17 scenarios against Tests/Replay-Bombs.txt without instrumentation.

## Physics and networking

MatchOptions.Physics selects a profile for each round. PhysicsLevel order is shared with the menu, saves, RoomCodec and ImpactPhysics. Changing it needs migration. Use the current center, Cell.RotateTo and Cell.Distance2 for moving pieces. Field.Travel tests rotated squares across grid edges. BotRoute.Build uses surface costs. Field.MarkBlocked accounts for displaced objects.

LanSession manages connections, LanRoom seats, LanWire transport and LanFrame snapshots. LanReplication schedules synchronization. The host computes knockback. RoomCodec sends rules and LanFrame carries tank motion and piece transforms under physics. Keep queued data immutable when reusing scratch buffers. The host can send HoldRound with the current round number to stop the countdown. Guests wait for the next host load. Older guests can still display a countdown because they do not recognize this message. Validate both peers after protocol changes. ImpactTests covers collisions, knockback, chaining, teleportation and position transfer.

The Unity entry point clears LanWire.Diagnostic during subsystem registration. ReleaseValidation checks two muted Play Mode starts with domain reload disabled and exactly one listener each time.

## Settings and persistence

MatchOptions.DefaultEnglish controls initial language and explicit reset. A stored en value overrides the default. GameText holds bilingual entries, with the choice made at the point of display. Keep names entered by the player intact. ScreenFlow owns transitions, pause and return. Menu draws the selected page, BattleHud and Scoreboard draw live state.

SaveRepository uses Saves/player-1.json through player-8.json under Application.persistentDataPath. EditorSaves isolates editor sessions. Schema 1 covers profiles, statistics, seat assignments, the previous local match, simulation and preferences. Version the schema separately from the game. Add migrations before accepting new formats.

The writer owns the slot's .lock handle from before reading until shutdown. Other instances can read but cannot save. Never remove the lock while a process may own it. SaveRepair validates individual fields. SaveJson ignores object key order and whitespace outside strings. Preserve the original before replacing repaired or migrated data. Unsupported formats remain protected. A successful retry clears the write warning.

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
