# Expanded Retinue

Expanded Retinue is a single-player Unity Mod Manager mod for Warhammer 40,000 Rogue Trader on PC. Bring up to 24 characters on expeditions, choose who joins combat, and keep your party and portrait order across transitions. The mod also expands formations, adjusts cutscene placement, and lets you set the maximum wait between climbers on stairs and ladders.

[Download on Nexus Mods](https://www.nexusmods.com/warhammer40kroguetrader/mods/795) · [Installation, settings and troubleshooting](src/README.md) · [Changelog](src/README.txt)

[Compatibility notes and patched methods](src/COMPATIBILITY.md)

Party limits above 16 are experimental. Custom formations remember positions by character. The editor uses the directly controllable roster. Modded companions have not been tested in-game.

Under **Exploration**, enable **Play all eligible location-specific banters (experimental)** to hear additional conversations at ambient triggers. This option is off by default.

## Build and test

Version 0.4.8 passed offline tests on Rogue Trader PC 1.7.2.2639. All five editable presets generated 13 positions each during in-game reset tests. Offline checks covered 7 through 48 positions. In-game tests of 0.4.7 covered keyboard and controller cycling, combat reserve visibility and controller portrait order across saves and reloads. Version 0.4.6 also loaded successfully on that build. In repeated 0.4.6 in-game tests on 1.7.2.2549, both active companions received Teamwork from Tactical Analyser with the rest of the party in reserve. The Vigil Castle encounter still needs live verification. On 0.4.5, both Deadly Gardens entrance conversations played in sequence with Banters Diversity 1.6 installed. Version 0.4.4 was tested in game for formation movement and the PC formation editor. Earlier tests on 0.4.1 covered save reloads and returning companions. Restoring multiple Navigators still needs in-game verification. Install PowerShell 7, a .NET SDK and Unity Mod Manager for Rogue Trader. From the repository root, run these commands in PowerShell, replacing the example path with the folder containing `WH40KRT.exe`.

```powershell
$game = 'D:\Games\Warhammer 40,000 Rogue Trader'
.\src\build.ps1 -Game $game
.\src\verify.ps1 -Game $game
```

If Unity Mod Manager is in a custom location, pass `-UMM` with that directory to the build script. The build writes the installable mod to `package/ExpandedRetinue/`. The offline tests check the game hooks and mod logic without launching Rogue Trader.
