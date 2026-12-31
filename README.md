# Lunar Arena 1.1.1

**Windows x64** · Up to 8 tanks · Local & LAN · English & Czech

[Download the latest public release](https://github.com/pavelalbert-coder/lunar-arena/releases/latest) · [How to play](Docs/PLAYING.md) · [What's new](CHANGELOG.md)

Lunar Arena is a Windows tank game for up to eight tanks. Play a local duel, team up against NPCs or host a match on a trusted LAN. Charge shots to control range, use steel for cover and watch for chain explosions.

![Eight tanks battle across six arenas in 4v4 Chaos, with flying crates and chain explosions](Docs/Media/LunarArena-Chaos.gif)

*Six arenas in 13 seconds. Development footage from the 1.1.0 update.*

**New in 1.1.1** · See [where a connection failed](Docs/Media/LunarArena-Timeout.png) and [troubleshoot a missing room](Docs/PLAYING.md#connection-problems). Windows Setup can now [allow LAN access on a trusted subnet](Docs/PLAYING.md#optional-lan-access-during-installation). This is optional.

## Play

Choose the installer or portable ZIP under **Assets**. [Verify the download](#verify-a-windows-download) before running or extracting it.

Run the Windows x64 installer or extract the entire portable ZIP and open **LunarArena.exe**. Read LICENSES.txt in the game folder. You do not need Unity or Blender to play.

Create a profile on first launch. New installations start in English. Switch to Czech under **Settings → Language**. In the lobby, select your local profile to edit it. Back or Esc returns to the same room. LAN players on the same PC confirm readiness together.

Update every computer in a LAN match together. The 1.1 series uses a different LAN protocol from 1.0.0. Close all game windows before installing or repairing the game.

## Verify a Windows download

The 1.1.1 downloads are unsigned. Windows may show **Unknown publisher** or a SmartScreen warning. Keep Windows security protections enabled. Compare the output below with the matching SHA-256 value on the release page and in the accompanying `.sha256` file.

Open PowerShell in the download folder and run the line for your file. These commands only read the downloaded file.

~~~powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\LunarArena-1.1.1-Setup.exe | Select-Object -ExpandProperty Hash
Get-FileHash -Algorithm SHA256 -LiteralPath .\LunarArena-1.1.1-Windows-x64.zip | Select-Object -ExpandProperty Hash
~~~

<details>
<summary>Original unsigned 1.0.0 downloads</summary>

[Original v1.0.0 release](https://github.com/pavelalbert-coder/lunar-arena/releases/tag/v1.0.0)

~~~powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\LunarArena-1.0.0-Setup.exe | Select-Object -ExpandProperty Hash
Get-FileHash -Algorithm SHA256 -LiteralPath .\LunarArena-1.0.0-Windows-x64.zip | Select-Object -ExpandProperty Hash
~~~

| Original GitHub download | SHA-256 |
|---|---|
| LunarArena-1.0.0-Setup.exe | `06A8C92E4AA041E769A434D8EC391506CF3B3B0C80A3C682BCB397552D24CE8D` |
| LunarArena-1.0.0-Windows-x64.zip | `AB2A7DC0476A415197314635C1F553FB440C1089F0E224C97BAF47C745D2F91D` |

</details>

Compare all 64 characters, ignoring case. If the values differ, do not run the file. A match confirms identical bytes. It does not establish a verified Windows publisher or guarantee safety.

## Build from source

1. Install Git, PowerShell 7 and Python 3.10 or later. From the repository root, run `./Tests/Verify.ps1` in PowerShell 7. This check runs without the editor.
2. Open the **LunarArena** subfolder in Unity Hub with Unity 6000.7.1f1 and Windows build support. Open `Assets/LunarArena.unity` and press Play.
3. Exit Play mode and choose **Lunar Arena → Build Windows LAN**. To launch multiple windows, copy both scripts from Distribution next to LunarArena.exe.
4. Run `./Tests/Verify.ps1 -Full` for the silent test suites including stress tests. See [development](Docs/DEVELOPMENT.md) for the silent Unity batch build, installer checks and release commands.

[Architecture](Docs/ARCHITECTURE.md) · [Coding standards](Docs/CODING_STANDARDS.md) · [Contributing](.github/CONTRIBUTING.md) · [Security](.github/SECURITY.md) · [Roadmap](Docs/ROADMAP.md)

## License

The project's original code and technical documentation use the [MIT license](LICENSE). The [game and asset terms](Installer/GameTerms.txt) cover the included game assets. Read [Docs/RIGHTS.md](Docs/RIGHTS.md) for attribution and third-party exceptions.
