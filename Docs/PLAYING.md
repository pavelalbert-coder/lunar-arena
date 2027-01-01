# Lunar Arena for Windows

Read LICENSES.txt before playing. Keep the game files together and run LunarArena.exe. Create a profile on first launch. English is the default even on a Czech PC. Select **Settings → Language** to change it and apply the change. Restoring defaults selects English and keeps your profiles. The installed and portable editions share profiles on the same Windows account. Back up the entire Saves folder under %USERPROFILE%\AppData\LocalLow\Lunar Arena Project\Lunar Arena before moving to another PC.

## Optional LAN access during installation

Setup starts in **Express** mode. Check the displayed destination, choose whether to create a desktop shortcut and start the installation. **Expert** lets you change the folder or configure LAN access. Returning to Express restores the original destination and clears the pending LAN selection. It leaves existing firewall rules alone.

On a trusted home network, select **Expert → Allow LAN** and choose the adapter by its local IPv4 address. This is off by default. Windows asks for administrator approval. Declining still lets you play locally. Setup creates inbound rules only for the installed game, the chosen adapter, its current Private or Public profile and its local IPv4 subnet. Use this only on a network you trust, even if Windows labels it Public. Domain networks and portable copies are excluded.

The rules cover TCP 7777 for hosting and UDP 39771 for discovery. A custom TCP port needs a matching rule. Setup preserves existing blocks and manual exceptions. A block can take precedence over an allow rule. If the adapter, network or profile changes, review the rules in Windows Firewall. Both uninstall options request removal of this installation's own Setup rules when present.

If you select **Allow LAN** during repair, Setup checks the actual filters on both rules. If they differ from the selected network or the expected ports and addresses, Setup reports the conflict and leaves the rules alone. Uninstall skips rules with changed filters and asks you to review them in Windows Firewall.

## Repair or uninstall

Close all game windows, including portable copies. Open **Uninstall.exe** next to the **Game** folder, or run the matching Setup, select the installation folder and choose **Uninstall**.

- **Uninstall and keep my data** is the default. Your profiles, match history and settings will be available after reinstalling.
- **Uninstall and permanently delete my data** also removes all eight player slots, their automatic backups, settings and player logs for this Windows account. This affects every installation and portable copy on that account. Back up the Saves folder elsewhere before confirming if you may want it later.

Both options remove matching shortcuts and leave unrelated files, modified game files and editor saves in place. Close the uninstaller to finish. If Windows blocks the final cleanup, delete the remaining **Uninstall.exe** manually after it closes.

Keep the matching Setup for repairs. Select **Reinstall** to restore game files. The original 1.0.0 installer has no standalone uninstaller and only supports removal with data preserved. If a shortcut already points to another installation, open **Game → LunarArena.exe** in the new folder.

When updating an installed copy, select the folder containing **Uninstall.exe**. Selecting its **Game** subfolder also works when Setup can verify the parent installation. If the uninstaller is missing, select the parent folder directly. For a portable copy, select the extracted folder containing the game and LAN launchers.

If Setup cannot identify the game or the existing uninstaller, leave that folder intact. Install into a new empty folder under the same Windows account. Open the game from the new location and check your profiles and history before deciding what to keep from the old folder. Do not copy damaged runtime files into the new installation.

For the portable edition, close the game and remove the extracted files when you no longer need them. Keep a backup of any personal files in that folder.

## Controls

| Action | Player 1 | Player 2 |
|---|---|---|
| Drive and turn | W A S D | Arrow keys |
| Charge and fire | Space | Right Ctrl |

Hold fire to extend range. Release to shoot or wait for automatic fire at maximum range. Friendly fire can destroy allies. The white bar below the tank shows reload progress. Game settings let you hide names above tanks.

In **Settings → Controls**, click an action around a tank or select it and press Enter. Press a new key when the action turns gold. Choosing a key already in use swaps the two assignments. Esc cancels the assignment and keeps the selected action in focus. Hold several keys to check which actions the keyboard registers for each player.

In Profiles and Settings, **Save** turns gold when you have valid changes. It turns grey again after saving or undoing your edits. All settings tabs share one draft. Switch tabs freely, then save once. When leaving with changes, choose **Save**, **Discard changes** or **Esc** to keep editing. Changing profiles also checks for unsaved edits.

**Settings → Reset** previews the defaults. **Restore defaults** selects 1920 × 1080 fullscreen and English, then opens Graphics for review. Save to keep the changes. Profiles, tank appearance, match history and statistics are preserved. A new Windows player slot starts in a 1280 × 720 window.

Quitting from the menu or closing the game window requires confirmation.

If another window owns the same slot, the second window opens in read-only mode. With an existing profile you can play, but profile edits, settings and results will not be saved. If a write fails, fix the problem and select **Try again** as often as needed. Your draft stays available during retries. **Continue without saving** keeps the session read-only. At exit, **Quit without saving** discards pending changes.

You need a saved profile to play. If the game cannot load one or save your first profile, resolve the problem and retry, or quit. An unreadable save is protected from replacement.

Set the number of rounds under Rules. The next round starts after five seconds. Press Enter or click the countdown to start it immediately. Esc stops the countdown. In LAN games only the host can stop it and start a held round. During play, the host can pause with P or Esc. A guest opening the menu does not stop the match.

## Build a match

The Hangar opens on Swift. Choose **Compare tanks** to see all five models together. Each bar uses the same scale across tanks. Forward and reverse speeds share a scale, with two game units per tile. The gold bar measures reload time, so a shorter bar means the next shot is ready sooner. Viewing a tank leaves your profile selection unchanged.

Use Map to set the initial mine count. Under Rules → Environment, enable each benefit and falling bombs separately. Select Yes to reveal its frequency. Craters are always enabled. Use the NPC tab to configure opponents individually or apply the top row to all NPCs. In Simulation, set Repeat in the lobby and adjust speed with + and - during play. Hover over the crosshair for difficulty or the brain for personality.

The six difficulty ranks, from easiest to hardest, are Recruit, Private, Corporal, Sergeant, Captain and General. New solo and co-op rosters start NPCs at Private. Simulation starts with Random difficulty. For more time to line up your first shot, try Recruit. Recruits and Privates pause briefly after aiming and can release their shots a little early or late.

Choose a personality to set the NPC's tactics. Aggressor closes in before firing. Sniper keeps its distance and aims direct shots more accurately at long range. Tactician seeks cover while reloading. Hunter targets wounded opponents. Predator tries to flank isolated enemies. Balanced favors mid-range combat. Collector prioritizes useful pickups and can return fire on the way.

Random difficulty draws from all six ranks. Random personality draws from all seven tactics with equal chances. Each NPC keeps its choices for the entire match. Older setups retain their difficulty, Collector and Random selections. Retired personalities load as Balanced.

Once a bomb lands, you have three seconds to leave its red circle. The radius is one, two or three tiles. With physics enabled the shock wave extends another 0.75 tiles. Steel blocks damage and knockback from shells, mines and bombs when it lies between the blast and the centre of your tank. Crates and concrete do not provide this protection.

If a moving obstacle covers a supply beacon, the drop lands at the nearest free delivery site. After the last opponent falls you can still drive and collect existing supplies while the round resolves. Active bonuses keep counting down. Firing stops and no new portals or supplies appear. A transfer in progress finishes before the result. If the exit becomes blocked, the tank stays at the entrance. A clear exit inside a bomb's blast radius is still dangerous.

Choose one to ten rounds. The default is five, including draws. Diamonds show round winners. A white diamond means a draw.

The score separates the teams in the top bar. Cards extend from the score toward the edges. The score stays centered unless a team has more than four tanks. Each additional tank shifts it by one card toward the smaller team. Eliminated tanks keep their places.

## Personal points (Σ)

Σ shows your total across all rounds. Damage is capped at the tank's remaining health points (HP). Your score can go below zero.

| What happens | Points |
|---|---:|
| You damage an enemy | +1 per HP |
| You destroy an enemy with a shell | +50 |
| A mine you triggered destroys an enemy | +75 |
| Your ricochet damages one or more enemies | +25 once per shell |
| You survive the round | +30 |
| Your team wins the round, even if you were eliminated | +50 |
| You damage a teammate | −1 per HP |
| You destroy a teammate | An additional −100 |

**Example.** Your ricochet takes an enemy's last 20 HP. You earn 20 for damage, 50 for the kill and 25 for the ricochet. You survive and your team wins, so you score **20 + 50 + 25 + 30 + 50 = 175 points**. If the shot also takes 10 HP from a teammate who survives the hit, subtract 10 for a total of **165 points**.

Neither team gets the win bonus in a draw. The first shot to trigger a mine gets credit for the chain it starts. If two shots land at exactly the same instant, the lower player slot goes first. Self-damage, falling bombs and mine chains triggered by a bomb or by driving over a mine earn no points.

## LAN play

Use the same game version on every PC and a trusted local network. Update all players together so that the room list shows the same seat availability on each PC. Up to eight tanks can play, including NPCs. Discovery uses UDP 39771. Use **Find game** to browse rooms. To enter an address manually, press Esc to return to **Network play** and choose **Direct connection**.

Click your local IPv4 address in Network settings, when creating a room or in the host lobby to copy it. Share the address with the other players. The port is separate and defaults to TCP 7777.

Find game shows reserved human seats, including players waiting for the next match. A PvE room always reserves at least one tank for an NPC. A full room cannot accept another player. A closed room does not accept late joins. If only one seat is available, only one local player can join from the list. The host checks availability again on connection.

The port you enter when joining is separate from your own hosting port. In automatic mode the host listens on all interfaces. The first IPv4 address shown may belong to a VPN or another adapter. Check the interface beside the address and share an address on the same network as your guests. The network preview does not test connectivity.

If the host stops receiving controls for half a second, it stops applying the guest's movement commands and cancels any unfinished charge. Resuming after a host pause also clears pending guest inputs. Release the fire key and press again after either interruption. On the final results screen guests can go back to review the last round or disconnect. Only the host can return everyone to the lobby.

For several windows on one PC, run Launch-Two-Windows.exe or use Launch-LAN.exe to choose one to eight windows. The original 1.0.0 ZIP uses the same names with a .cmd extension. Run one launcher once for the group. Each window has its own profile slot. Alt+Tab changes which window receives keyboard input. More windows increase the load.

The launcher temporarily uses a 1280 × 720 window. Your normal resolution and display mode are preserved. To change either for the current player slot, select a new value and choose **Save**.

1. Choose Network play → Create game. Leave the adapter on Auto. Include NPCs in the capacity. For a local test you can hide the room.
2. In each other window, choose Network play → Direct connection. Use 127.0.0.1 only when the host runs on this PC.
3. Each guest PC confirms readiness once for its local players. The host starts the game. PvP requires players on both teams.

If you open a profile while ready, wait for the host to clear your ready state. If the match starts first, you join the match. Changes to inactive profiles leave the other players' readiness intact. After a LAN pause, release the fire key and press it again to charge a new shot.

### Connection problems

If a room is missing, try the host's address directly. If that works, check the room visibility and incoming UDP on the browsing PC. A visible room confirms discovery only. If TCP fails, check the host's address, port and inbound firewall rules. A timeout alone cannot identify the cause. If TCP succeeded, check the room, password, capacity and game versions. The failure screen reports the connection stage, destination and local IP when available.

## Audio

Use the arrows in Settings → Audio to switch presets. Moving a slider selects the custom preset. Adaptive music reacts to gunfire and the final two survivors of larger battles. With adaptation off, Orbita plays in battle. Set music to 0% to disable it. M toggles all sound. While editing a room name in the pause menu, M types a letter. Click outside the field to use the shortcut again.

## Updates and saves

By default, the main player checks the latest public GitHub release at startup at most once every 24 hours. If a newer version is available, select **New version** beside the version number on the main menu to open its GitHub page in your browser. The game never downloads or installs an update for you.

Under **Settings → Network → Internet connection**, select **Manually only** and save to disable startup checks. **Check now** works in either mode. A failed check can be retried and does not prevent offline or LAN play. GitHub receives the connection's public IP address and standard request headers. The game sends no profiles, saves or LAN settings.

Close every game window before installation or repair. For the portable edition, extract the complete ZIP into a new folder. Use the same version on every PC in a LAN match.

When upgrading from 1.1.1, keep your existing saves. On the first successful rewrite of a 1.0.0 save, the game keeps the original as a .bak file beside the slot. The retired pause hints and optional quit confirmation are removed. Your profile, match history, language and other settings carry over.

If saving fails, check free space and write permissions. Read-only mode preserves the original file. If another window owns the slot, close that window and restart the read-only session, or use **Try again** if the first profile is blocked. For manual recovery, exit the game, back up the entire Saves folder, then copy the correct .bak file to the original slot filename. A .lock file is not a backup.
