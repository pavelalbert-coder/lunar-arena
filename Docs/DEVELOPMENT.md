# Development and recovery

## Start with a clean copy

Use a short path such as C:\Dev\lunar-arena to leave room for Unity PackageCache. Work from the directory containing README.md. Open its LunarArena subfolder in Unity Hub with Unity 6000.7.1f1 (d6f3d73be958), Windows x64 support and a valid license. Let Unity restore packages. Open Assets/LunarArena.unity. Models includes six source scenes for Blender 5.3.1. FleetStudy references the system font C:\Windows\Fonts\bahnschrift.ttf. Relink locally if needed. See [architecture](ARCHITECTURE.md) for export paths.

Install Git for Windows, PowerShell 7 and Python 3.10 or later separately. An editor such as VS Code is optional. Open a new PowerShell 7 terminal after changing PATH. In a Git clone the checks use git ls-files. For an extracted archive, run them before Unity creates Library and Logs. The included models and audio are ready to import.

Run the following in the repository root.

~~~powershell
git --version
pwsh --version
python --version
./Tests/Verify.ps1
~~~

Supply -Python for a custom interpreter and -Data for a custom Unity Editor/Data path. The offline checks cover version agreement, direct packages, Unity metadata, paths, some sensitive patterns, module boundaries and rejection tests. The language check flags Czech diacritics and common legacy phrases outside localized game expressions. Review English prose, strings without accents, artwork, binaries and redistribution rights separately. Keep translations for both supported languages. The Source workflow runs these fast checks with read-only permissions.

For a routine change, compile affected code and run targeted tests. With an existing Mono build, run both compile-test commands below. Inspect changed screens in the running game. Save full builds, stress testing and packaging for releases or explicit requests.

## Release checklist

1. Freeze scope, compare against the previous public tag when available, check versions and verify a restorable backup including Unity, Blender, tests, tools and release documentation.
2. Review dependencies, lifecycle, unused code, runtime resources, data integrity, performance, protocol compatibility and test gaps. Record evidence, impact, fix, risk and verification for each finding. Resolve blockers and get owner approval for changes.
3. Run regressions, stress scenarios, migration, both UI languages and performance comparisons. Record untested cases explicitly. Keep all automation silent from startup, including child processes. Never change system sound or player settings. Run listening checks separately with advance notice.
4. Update [release notes](../CHANGELOG.md), user and developer documentation. Put the newest version first. The heading for the initial release is “## 1.0.0 – Initial Public Release”. For later releases use “## X.Y.Z” and list changes since the last public version. Setup reads only the matching section and formats its bullets. Set bundleVersion in LunarArena/ProjectSettings/ProjectSettings.asset. The Windows build, installer, candidate checks and balance tools read that value. Keep the README heading in sync.
5. Produce clean builds and run checks against the exact release player. Rebuild after runtime changes. Only package on explicit request. Validate both distribution formats, repair, upgrade and removal.
6. Archive source, results, findings, packages and hashes. Verify recovery. Record the verdict, known issues and performance comparison. Create the single release commit and matching version tag only with explicit owner approval for each. Push and GitHub Release publication each require separate approval. Inspect the intended files and destination first. Verify the remote revision after an authorized transfer.
7. Measure the workspace. Remove only verified disposable duplicates after archiving. Keep source, Library, previous releases, evidence and rollback data.

## Prepare a distribution build

Build from a fresh copy of the exact candidate inputs in a short, neutral folder. Keep the original working tree unchanged. Use a simple absolute path with no personal names, spaces or commas. Verify that the copy includes Assets and all its metadata, Packages and ProjectSettings. The following example starts in the repository root and refuses to reuse an existing build folder.

~~~powershell
$stage = 'C:\Build\Arena'
$stage = (New-Item -ItemType Directory -Path $stage -ErrorAction Stop).FullName
$project = New-Item -ItemType Directory -Path "$stage\LunarArena"
foreach ($folder in 'Assets','Packages','ProjectSettings') {
    Copy-Item -LiteralPath "./LunarArena/$folder" -Destination $project.FullName -Recurse -ErrorAction Stop
}
$rsp = Join-Path $project.FullName 'Assets/csc.rsp'
if (Test-Path $rsp) { throw 'Review existing compiler options before staging' }
Set-Content -LiteralPath $rsp -Value "-pathmap:$stage=." -Encoding ascii
Set-Content -LiteralPath "$rsp.meta" -Value @('fileFormatVersion: 2', "guid: $([guid]::NewGuid().ToString('N'))") -Encoding ascii
~~~

Run the next section with the staged LunarArena folder as the project path. For example, replace the project assignment with $project = "$stage\LunarArena". Read the new build folders from the log under the staging root. Return to the source repository root for test and packaging scripts. Always test this exact player before packaging. A new compilation requires a fresh test record. Never include the scratch response file or local logs in the repository.

## Silent editor run

Close the project in other Unity instances. Use the project setting that disables domain reload. Run this from the repository root in PowerShell 7. The validator exits the editor itself after two Play sessions and two builds. Do not pass -quit.

~~~powershell
$unity = "$env:ProgramFiles\Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe"
$project = (Resolve-Path ./LunarArena).Path
$run = Join-Path $PWD ("work/validation-" + [guid]::NewGuid().ToString("N"))
$null = New-Item -ItemType Directory -Path $run
$log = Join-Path $run "unity.log"
$previousPlayer = $env:LUNAR_PLAYER_DIR
try {
    $env:LUNAR_PLAYER_DIR = $null
    $arguments = '-projectPath "{0}" -batchmode -noaudio -silentTest -diag-job-temp-memory-leak-validation -executeMethod ReleaseValidation.Run -logFile "{1}"' -f $project, $log
    $editor = Start-Process -FilePath $unity -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
    if ($editor.ExitCode -ne 0) { throw "Unity validation failed. See $log" }
    foreach ($marker in 'PLAY RESET OK','LAN BUILD OK','RELEASE VALIDATION OK') {
        $count = if ($marker -eq 'RELEASE VALIDATION OK') { 1 } else { 2 }
        if (@(Select-String -LiteralPath $log -SimpleMatch $marker).Count -ne $count) {
            throw "Check $marker in $log"
        }
    }
} finally {
    $env:LUNAR_PLAYER_DIR = $previousPlayer
}
~~~

Review the log for the project path, a single listener and silent mode on both starts. Investigate shutdown allocation warnings separately. If licensing fails, confirm that Unity Hub has a valid license for the current Windows user. Keep logs local because they can contain paths and account details. Run interactive checks separately after indexing finishes.

Use the new timestamped folders under work/Diagnostics and work/CleanWindows. For a single release build the editor menu also offers Lunar Arena → Clean Windows Build. Keep the executable, data and runtime files together.

## Isolated test paths

Set absolute paths in the test shell only. Use separate, fresh locations for each attempt.

| Variable | Purpose |
|---|---|
| LUNAR_PLAYER_DIR | Exact release player folder containing LunarArena.exe |
| LUNAR_PRIOR_DIR | Verified earlier public player for optional upgrade tests only |
| LUNAR_TEMP_DIR | Writable scratch root outside the player |
| LUNAR_OUTPUT_DIR | New, nonexistent distribution folder outside the player |

Use the two timestamped folders reported by the same validation run. Replace both placeholders below before running the commands. Keep scratch paths short.

~~~powershell
$env:LUNAR_PLAYER_DIR = (Resolve-Path './work/CleanWindows/<clean timestamp>').Path
$diagnosticBuild = (Resolve-Path './work/Diagnostics/<diagnostic timestamp>').Path
$env:LUNAR_TEMP_DIR = (New-Item -ItemType Directory -Path (Join-Path $run 'tests')).FullName
$env:LUNAR_OUTPUT_DIR = Join-Path $run 'distribution'
~~~

Run these checks on a trusted machine. The Unity Mono toolchain supplies the test compiler.

~~~powershell
$build = $env:LUNAR_PLAYER_DIR
$tmp = $env:LUNAR_TEMP_DIR
./Tests/Verify.ps1 -Full
./Tests/Modules.ps1 -Build $build
./Tests/compile-test.ps1 -Player $build
./Tests/compile-test.ps1 -Player $build -Editor
./Tests/Analyze.ps1 -Player $build -Output "$tmp/analysis"
./Tests/Run.ps1 -CoverageDir "$tmp/coverage"
./Tests/Windows.ps1 -Build $build -Version 1.3.0
./Tests/Candidate.ps1 -Build $build -Version 1.3.0
./Tests/UiBoundary.ps1 -Build $build
./Tests/Branches.ps1 -Build $build -Version 1.3.0 -Output "$tmp/branches"
./Tests/Publish.ps1 -Output "$tmp/publish-check"
./Tests/ReleaseChecks.ps1 -Player "$build/LunarArena.exe"
./Tests/Signing.ps1 -Build $build
foreach ($language in 'Original','CS','EN') {
    ./Tests/SaveUpgrade.ps1 -Prior $env:LUNAR_PRIOR_DIR -PriorVersion 1.2.0 -Build $build -Version 1.3.0 -Language $language -Logs "$tmp/upgrade-$language"
}
~~~

Before running the tests, set LUNAR_PRIOR_DIR to the extracted public 1.2.0 ZIP after verifying its hash against the [1.2.0 release](https://github.com/pavelalbert-coder/lunar-arena/releases/tag/v1.2.0). The old player must match the published build ID in Installer/Builds.txt. For installer upgrade tests set LUNAR_PRIOR_DIR and pass -Prior explicitly. Without -Prior the installer test covers first installation, repair, reinstallation, downgrade prevention and removal. With -Prior it checks the input files and version before installing anything.

Windows.ps1 records version, GUID, content fingerprint and public release channel in a sibling .tested.txt file. Retest after any change. Review the separate local, host, guest, co-op and stress logs. Two clients on one PC do not establish physical LAN compatibility. Test two actual PCs on a trusted LAN before publication.

SaveUpgrade starts the released writer, populates nonzero statistics and history in isolated data and validates the entire original profile with two negative controls. Check the same migration against the installed player. SaveProcesses exercises competing readers and writers. Scratch cleanup is limited to owned paths.

Analyze uses Unity Roslyn and produces analysis.sarif. Verify assembly dependencies independently. Mono.Cecil coverage probes selected methods and branches. Replay tests run without instrumentation. UnityModules compares local files against a known editor baseline. Missing package fingerprints require independent review. A local baseline alone does not establish provenance.

Run and Balance share the source inventory in Tests/SimulationSources.ps1. Update it when moving logic into new source files used by the headless simulation. Verify checks the inventory without starting Unity. The Windows checks compare each loaded tank configuration with Spec.Default and check the lengths and selected positions of localized choices. When tuning a tank, keep the Unity asset and headless defaults in sync.

The balance simulation uses the same initial mine count as the default match. Use `Tests/Balance.ps1 -LegacyMines` only to repeat the historical mine settings. Keep its separate CSV out of comparisons with the new default.

## Visual and performance tests

Review the controls, binding prompt and reset summary in both languages. The capture opens the first player's fire binding and checks that cancellation preserves the key and focus. On a keyboard, hold actions for both players and check that the corresponding keys light up and clear on release. Check long player names and five-digit ports in the LAN browser and player cards. The Windows checks cover all team splits with two to eight tanks.

Automated UI capture uses synthetic rooms, adapter details and documentation addresses without listening on the LAN. Review the full and closed rooms, the single remaining seat and the hosting port after leaving the join screen. The discovery test sends and receives on loopback. Normal play still uses live discovery. Unity development builds can start PlayerConnection before the game runs, so rendered benchmarks use a fixed executable path under `work/Performance/Player/Game`. Captures use `work/Capture/Player/Game` across languages. Use a separate output directory for each run. Each suite owns its temporary player exclusively and removes it on exit. Windows may prompt on first use of a path. These local checks do not require a firewall exception for the physical LAN.

Keep the visible player in focus throughout capture. Run each test sequentially. Capture verifies the tested player identity, required log markers and each of the 57 expected PNGs. Use the default 1280 × 720 and repeat with `-Height 1080` for 1920 × 1080, using separate output folders. Check readability in both languages, including the first profile, read-only and retry dialogs, pending changes, reset and the bomb countdown. Test fresh English startup before overriding language for screenshots.

Check the update badge in `HomeUpdate` and `NetworkUpdate`. These captures use a synthetic version. Tests exercise failed requests, manual checks, cache expiry, version ordering and the destination URL without network access or browser interaction.

The UI checks cover color-only profile edits, save and discard from pause, blocked first profiles and repeated failures followed by a successful retry. They also verify that typing in the room field takes precedence over the mute shortcut and that surrounding spaces in a host address preserve the selected room's seat limit.

~~~powershell
./Tests/Capture.ps1 -Build $build -Language EN -Output "$tmp/ui-en"
./Tests/Capture.ps1 -Build $build -Language CS -Output "$tmp/ui-cs"
./Tests/Performance.ps1 -Build $build -Output "$tmp/release-perf"
./Tests/Performance.ps1 -Build $diagnosticBuild -Output "$tmp/render-compare" -CompareCounters
./Tests/Performance.ps1 -Build $diagnosticBuild -Output "$tmp/long" -CompareCounters -LongRun
~~~

Compare the same hardware, scene, settings and inputs. Separate hidden and rendered results. Check frame median, P95/P99, CPU, memory, GPU, draw calls, allocations and GC. CompareCounters alternates instrumented and baseline runs. LongRun checks six rounds in one process. Record missing measurements and distinguish short-term stability from proof of leak freedom.

## Windows distribution

Use 64-bit Windows with .NET Framework 4.8 and PowerShell 7.6 or later for the package checks. Run the privacy rejection tests in a fresh folder.

~~~powershell
./Tests/Privacy.ps1 -Output "$tmp/privacy"
./Tests/SetupUi.ps1
./Tests/DistributionChecks.ps1
./Tests/LanRules.ps1
./Tests/Uninstall.ps1
~~~

The hidden Setup form test uses synthetic destinations and adapters. On disposable Windows, also verify the registered path and shortcut in Express, switch to Expert to choose a folder and LAN adapter, then switch back. Express must restore the original path and request no firewall changes. Use Expert for the separate LAN checks below.

For an upgrade check, supply the original published Setup and its independently verified SHA-256. The test runs its package methods in two fresh scratch directories, once for each folder selection. It checks the original and replacement uninstallers, shortcut, repair, removal and preservation of an unrelated file. It never starts the Setup UI or changes the live registry or firewall. The local probe uses a small synthetic target and a simulated registry.

~~~powershell
./Tests/Uninstall.ps1 -PriorSetup $previousSetup -PriorSetupSha256 $publishedHash
~~~

Both packaging and distribution verification inspect PE CodeView paths, local identifiers, the Setup resources and the contents of both archives. Missing or unreadable data stops packaging. VendorDebug.txt pins the SHA-256 hashes of runtime files with vendor build paths. The launcher has an independent CodeView path and GUID check because its icon and version are stamped. After changing Unity versions, independently compare each vendor file with the installed editor and review the launcher record before changing the inventory. Keep local identities out of reports. Check artwork, license notices and embedded content manually as well.

For an authorized release only, use the tested player and a fresh destination.

~~~powershell
./Installer/Build.ps1 -Version 1.3.0 -Portable
./Tests/Distribution.ps1 -Build $build -Distribution $env:LUNAR_OUTPUT_DIR -Version 1.3.0
./Installer/Test.ps1 -Version 1.3.0
./Installer/Test.ps1 -Version 1.3.0 -Prior 1.2.0
./Installer/Test.ps1 -Version 1.3.0 -PriorSetup $previousSetup -PriorSetupSha256 $publishedHash
Get-FileHash "$env:LUNAR_OUTPUT_DIR/LunarArena-1.3.0-Setup.exe","$env:LUNAR_OUTPUT_DIR/LunarArena-1.3.0-Windows-x64.zip" -Algorithm SHA256
~~~

Compare each artifact to its .sha256 file. Build verifies installation identity against a simulated registry, stamps a copy, scans the files and verifies the staged output before renaming the folder and updating a temporary copy of Installer/Builds.txt. Rehearsals embed the new build ID in Setup without changing the tracked catalog. Only for an approved release, add -RecordRelease to Build.ps1 and retain the updated Installer/Builds.txt. The first public entry must be the approved 1.0.0 build. A failed transfer must preserve prior files. Publish.ps1 tests local folder handling only.

The LAN rule tests simulate adapters and firewall rules in memory. Setup and the standalone uninstaller embed the same policy. Check the optional LAN path on a disposable Windows machine before release, including UAC cancellation, repair, an existing block, both removal modes and preservation of manual rules. Avoid changing the developer machine's firewall for automated checks.

Keep the `.tested.txt` stamp and the adjacent `.packaged` folder with the tested build. The local packaging record identifies the transformed executables. Distribution checks compare the complete runtime file lists and hashes in both payloads with the tested build and these inputs. Never ship this record.

Keep the fast ZIP-based `-Prior` check. The separate `-PriorSetup` check uses the previous Setup with its embedded uninstaller and the actual release candidate. Pass the immediately preceding public version's Setup, 1.2.0 for this release. The candidate must be newer. Use the same verified file for the following checks on disposable Windows.

1. Install the original release with a desktop shortcut. Create a test profile, play a match and change the display settings. Close the game.
2. Update through the installation root. Repeat from a fresh original installation through **Game**. Verify the default path, version and build in the Setup registration, both shortcuts, the matching uninstaller and the previous profile, settings and history. Repair the updated installation.
3. Check LAN with administrator approval declined and accepted. Narrow one rule's remote subnet while keeping its description. Repair must flag the mismatch without changing either rule. Check that removal preserves the modified rule and independent manual rules.
4. Use **Uninstall.exe** to keep data in one run and erase it in the other. Verify registration and shortcut cleanup, retained profiles after reinstall and removal of only the expected player data when erasing.

### Windows publisher identity

For distribution without a signing certificate, keep the same verified files for each release. Publish the exact SHA-256 values printed by Tests/Distribution.ps1 alongside the matching .sha256 files. Label unsigned downloads clearly. Never substitute hashes from a local rebuild for the original public hashes.

For future releases, the owner can enable [GitHub immutable releases](https://docs.github.com/en/code-security/concepts/supply-chain-security/immutable-releases). After explicit authorization, attach the complete, verified set to a draft before publishing. GitHub then locks the assets and tag and creates a release attestation. Verify both downloaded artifacts with [gh release verify-asset](https://cli.github.com/manual/gh_release_verify-asset) when an attestation is available. These checks complement Windows publisher verification. They cannot change SmartScreen's verdict.

The commands above produce an unsigned rehearsal. File properties such as CompanyName do not authenticate the publisher. For an authorized signed distribution, use a publicly trusted code signing certificate with its private key available through the current user's Personal store, Windows SDK SignTool and the provider's RFC 3161 timestamp service. Confirm the certificate's public identity before signing. Keep keys and credentials out of the repository.

Use the following commands instead of the unsigned build and verification commands. Supply the certificate thumbprint and timestamp URL in the local shell.

~~~powershell
. ./Installer/Candidate.ps1
$version = Get-LunarProjectVersion
./Installer/Build.ps1 -Version $version -Portable -CertificateThumbprint $thumbprint -TimestampUrl $timestampUrl
./Tests/Distribution.ps1 -Build $build -Distribution $env:LUNAR_OUTPUT_DIR -Version $version -CertificateThumbprint $thumbprint
~~~

Setup, Uninstall.exe, the game and the portable LAN launcher use the same signing identity. Both LAN filenames carry identical bytes. The launcher chooses its mode by filename. The .cmd scripts in Distribution are for local development only. Keep the original Unity signature on UnityCrashHandler64.exe. Verify the signed files before publication, including the game embedded in Setup and the portable ZIP. Passing the expected thumbprint to Distribution.ps1 rejects an unsigned distribution or a different signer.

A trusted signature identifies the publisher. [Microsoft Defender SmartScreen](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation) can still warn about a new download while it gains reputation.

Setup remembers the folder under HKCU\Software\Lunar Arena Project\Setup. New installs use Game/LunarArena.exe and Uninstall.exe at the installation root. Run the matching Setup to reinstall or uninstall. For a portable copy select the folder containing LunarArena.exe. Close the game first. Setup supports repair and upgrades, rejects unknown destinations and downgrades and replaces only packaged files. The portable ZIP includes both launchers and the player guide, without the uninstaller.

Setup and Uninstall.exe share the [removal options](PLAYING.md#repair-or-uninstall) and a SHA-256 inventory of the final payload. Both preserve modified files and remove only matching shortcuts and Setup values. The standalone tool uses Windows PowerShell to check its own hash and remove its locked executable after exit. Tests/Uninstall.ps1 exercises both modes with synthetic files, an isolated profile folder and an in-memory registry. It does not need a Unity build.

Verify launch from the installed folder and the extracted ZIP. Keep user saves when removing a test installation.

## Player data on Windows

Keep the Unity company name (Lunar Arena Project) and product name (Lunar Arena) stable across public updates. The player uses %USERPROFILE%\AppData\LocalLow\Lunar Arena Project\Lunar Arena\Saves\player-1.json through player-8.json. Editor saves use EditorSaves. Unity preferences use HKCU\Software\Lunar Arena Project\Lunar Arena. Setup records its own path, version and build in a separate key. Only the separately confirmed data removal option clears player preferences, slots, their lock files and generated backups and temporary files, Player.log and Player-prev.log. Keep the removal list in sync with SaveRepository.

The installed and portable editions share the same per-user data. On first launch the game opens profile creation in English. A missing slot starts with defaults. Keep existing saves and preferences when upgrading. Automated runs use memory or isolated test directories.
