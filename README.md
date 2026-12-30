# Lunar Arena 1.0.0

Lunar Arena is a Windows tank game for up to eight tanks. Play a local duel, team up against NPCs or host a match on a trusted LAN. Charge shots to control range, use steel for cover and watch for chain explosions.

## Play

Run the Windows x64 installer or extract the entire portable ZIP and open **LunarArena.exe**. Read LICENSES.txt in the game folder. You do not need Unity or Blender to play.

Create a profile on first launch. New installations start in English. Switch to Czech under **Settings → Language**. In the lobby, select your local profile to edit it. Back or Esc returns to the same room. LAN players on the same PC confirm readiness together.

Use the same game version on every computer in a LAN match. Close all game windows before installing or repairing the game.

[Controls, LAN and save recovery](Docs/PLAYING.md) · [Release notes](CHANGELOG.md)

## Build from source

1. Install Git, PowerShell 7 and Python 3.10 or later. From the repository root, run `./Tests/Verify.ps1` in PowerShell 7. This check runs without the editor.
2. Open the **LunarArena** subfolder in Unity Hub with Unity 6000.7.1f1 and Windows build support. Open `Assets/LunarArena.unity` and press Play.
3. Exit Play mode and choose **Lunar Arena → Build Windows LAN**. To launch multiple windows, copy both scripts from Distribution next to LunarArena.exe.
4. Run `./Tests/Verify.ps1 -Full` for the silent test suites including stress tests. See [development](Docs/DEVELOPMENT.md) for the silent Unity batch build, installer checks and release commands.

[Architecture](Docs/ARCHITECTURE.md) · [Coding standards](Docs/CODING_STANDARDS.md) · [Contributing](.github/CONTRIBUTING.md) · [Security](.github/SECURITY.md) · [Roadmap](Docs/ROADMAP.md)

## License

The project's original code and technical documentation use the [MIT license](LICENSE). The [game and asset terms](Installer/GameTerms.txt) cover the included game assets. Read [Docs/RIGHTS.md](Docs/RIGHTS.md) for attribution and third-party exceptions.
