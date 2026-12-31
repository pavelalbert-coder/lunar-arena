# Lunar Arena for Windows

Read LICENSES.txt before playing. Keep the game files together and run LunarArena.exe. Create a profile on first launch. English is the default even on a Czech PC. Select **Settings → Language** to change it and apply the change. Restoring defaults selects English and keeps your profiles. The installed and portable editions share profiles on the same Windows account. Back up the entire Saves folder under %USERPROFILE%\AppData\LocalLow\Lunar Arena Project\Lunar Arena before moving to another PC.

## Optional LAN access during installation

On a trusted home network, select **Allow LAN** and choose the adapter by its local IPv4 address. This is off by default. Windows asks for administrator approval. Declining still lets you play locally. Setup creates inbound rules only for the installed game, the chosen adapter, its current Private or Public profile and its local IPv4 subnet. Use this only on a network you trust, even if Windows labels it Public. Domain networks and portable copies are excluded.

The rules cover TCP 7777 for hosting and UDP 39771 for discovery. A custom TCP port needs a matching rule. Setup preserves existing blocks and manual exceptions. A block can take precedence over an allow rule. If the adapter, network or profile changes, review the rules in Windows Firewall. Both uninstall options request removal of this installation's own Setup rules when present.

## Repair or uninstall

Close all game windows, including portable copies. Open **Uninstall.exe** next to the **Game** folder, or run the matching Setup, select the installation folder and choose **Uninstall**.

- **Uninstall and keep my data** is the default. Your profiles, match history and settings will be available after reinstalling.
- **Uninstall and permanently delete my data** also removes all eight player slots, their automatic backups, settings and player logs for this Windows account. This affects every installation and portable copy on that account. Back up the Saves folder elsewhere before confirming if you may want it later.

Both options remove matching shortcuts and leave unrelated files, modified game files and editor saves in place. Close the uninstaller to finish. If Windows blocks the final cleanup, delete the remaining **Uninstall.exe** manually after it closes.

Keep the matching Setup for repairs. Select **Reinstall** to restore game files. The original 1.0.0 installer has no standalone uninstaller and only supports removal with data preserved. If a shortcut already points to another installation, open **Game → LunarArena.exe** in the new folder.

For the portable edition, close the game and remove the extracted files when you no longer need them. Keep a backup of any personal files in that folder.

## Controls

| Action | Player 1 | Player 2 |
|---|---|---|
| Drive and turn | W A S D | Arrow keys |
| Charge and fire | Space | Right Ctrl |

Hold fire to extend range. Release to shoot or wait for automatic fire at maximum range. Friendly fire can destroy allies. See Settings → Controls for key bindings. Quitting from the menu or closing the game window requires confirmation. The white bar below the tank shows reload progress. Game settings let you hide names above tanks.

Set the number of rounds under Rules. The next round starts after five seconds. Press Enter or click the countdown to start it immediately. Esc stops the countdown. In LAN games only the host can stop it and start a held round. During play, the host can pause with P or Esc. A guest opening the menu does not stop the match.

## Build a match

Use Map to set the initial mine count. Under Rules → Environment, enable each benefit and falling bombs separately. Select Yes to reveal its frequency. Craters are always enabled. Use the NPC tab to configure opponents individually or apply the top row to all NPCs. In Simulation, set Repeat in the lobby and adjust speed with + and - during play. Hover over the crosshair for difficulty or the brain for personality.

Once a bomb lands, you have three seconds to leave its red circle. The radius is one, two or three tiles. Steel shields against damage. With physics enabled the shock wave extends another 0.75 tiles. After the last opponent falls you can drive until explosions finish, but firing stops.

Choose one to ten rounds. The default is five, including draws. Diamonds show round winners, white indicates a draw and Σ shows personal points. Earn one point per enemy health point removed, 50 for a kill, 25 per ricochet hit shot and an extra 25 for a kill by a mine you detonated. The first shooter gets credit for a mine chain. Driving over a mine and self-damage earn no points.

## LAN play

Use the same game version on every PC and a trusted local network. Update all players together because 1.1.0 adds a synchronized round hold that 1.0.0 cannot read. Up to eight tanks can play, including NPCs. Discovery uses UDP 39771. Use Find game or connect directly to the host address shown in the lobby. The default TCP port is 7777.

For several windows on one PC, run Launch-Two-Windows.exe or use Launch-LAN.exe to choose one to eight windows. The original 1.0.0 ZIP uses the same names with a .cmd extension. Run one launcher once for the group. Each window has its own profile slot. Alt+Tab changes which window receives keyboard input. More windows increase the load.

1. Choose Network play → Create game. Leave the adapter on Auto. Include NPCs in the capacity. For a local test you can hide the room.
2. In each other window, choose Network play → Direct connection. Use 127.0.0.1 only when the host runs on this PC.
3. Each guest PC confirms readiness once for its local players. The host starts the game. PvP requires players on both teams.

### Connection problems

If a room is missing, try the host's address directly. If that works, check the room visibility and incoming UDP on the browsing PC. A visible room confirms discovery only. If TCP fails, check the host's address, port and inbound firewall rules. A timeout alone cannot identify the cause. If TCP succeeded, check the room, password, capacity and game versions. The failure screen reports the connection stage, destination and local IP when available.

## Audio

Use the arrows in Settings → Audio to switch presets. Moving a slider selects the custom preset. Adaptive music reacts to gunfire and the final two survivors of larger battles. With adaptation off, Orbita plays in battle. Set music to 0% to disable it. M toggles all sound.

## Updates and saves

Close every game window before installation or repair. For the portable edition, extract the complete ZIP into a new folder. Use the same version on every PC in a LAN match.

On the first successful rewrite of a 1.0.0 save, 1.1.0 keeps the original as a .bak file beside the slot. The retired pause hints and optional quit confirmation are removed. Your profile, match history, language and other settings carry over.

If saving fails, check free space and write permissions. Read-only mode preserves the original file. If another window owns the slot, close both and restart. For manual recovery, exit the game, back up the entire Saves folder, then copy the correct .bak file to the original slot filename. A .lock file is not a backup.
