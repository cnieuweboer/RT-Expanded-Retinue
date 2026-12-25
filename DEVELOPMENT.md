# Expanded Retinue development

Version 0.3.27 was tested on Rogue Trader PC 1.7.2.2549. Check [Info.json](src/Info.json) and the installed build before relying on these findings. See the [player guide](src/README.md) and [changelog](src/README.txt).

Work from the directory containing `src`. The original workspace also contains historical release directories, including `release0326`. Check the Git root, branch and staged changes before publishing. Include this document at the repository root when preparing a source snapshot.

## Build and verification

Run from the project root with a .NET SDK and Unity Mod Manager installed. Adjust the example path for the local Steam library.

```powershell
$game = 'C:\Users\Public\Games\Steam\steamapps\common\Warhammer 40,000 Rogue Trader'
.\src\build.ps1 -Game $game
.\src\verify.ps1 -Game $game
```

Pass `-UMM` to [build.ps1](src/build.ps1) for a custom loader directory. [verify.ps1](src/verify.ps1) uses an offline test stub. Keep `test` out of the release. Repeat the relevant live checks below after patching game hooks.

**Offline** A separate Roslyn build reproduced the installed 0.3.26 DLL byte for byte with the source order in `build.ps1`. Sorting the files alphabetically changed the hash.

## Behavior and regression tests

**Inspected** describes code or blueprint behavior. **Observed** describes specific playthroughs. Treat offline tests and user reports as separate evidence.

### Party, recruitment and formations

**Inspected** [`Main.cs`](src/Main.cs), [`Recruitment.cs`](src/Recruitment.cs) and [`Formations.cs`](src/Formations.cs). Party size includes RT, default 12, range 6–24. Over 16 experimental since 0.3.24. Formation capacity 48 including pets. No corresponding increase to pet numbering or guaranteed cinematic capacity. Test lowered limits, forced recruits and existing formation layouts. Picker overflow and space reservation changed. The separate guard above five mandatory recruits and Act 3 quest logic stayed native. Extra diagnostic entries cannot establish every rescue path.

### Portrait order and scrolling

**Observed** [`Portraits.cs`](src/Portraits.cs). Early forced refresh snapped drags back. Recycling after scrolling could show Jae while selecting Lavinia highlighted that slot. Verify drag, scroll away and back, world selection, clicks and identity. Save-specific order added in 0.3.7, combat filtering in 0.3.8. Transitions, save reload and mid-fight reload were replayed. Keep the full order through filtering. Names in [`Verify.cs`](src/Verify.cs) are fixtures.

### Combat exclusions

**Inspected and replayed** [`Combat.cs`](src/Combat.cs). Keep pets with owners, protect RT, leave unrelated story NPCs alone, restore automatically. Quest override defaults on. `RE_Unique_SoloStart` (`a202470659314ddaa19acbab848e675a`) treats scripted arrivals as required while applicable. Round 3 arrivals and ordinary exclusions in the next fight were observed. Test both override states. Janus exposed separate stuck weapon poses and invisible blockers. Check empty tiles, end-of-fight sheathing and unloading. CompanionAI's `CombatAPI.GetAllies()` is a possible integration point for IsIgnoredByCombat. No guarantee that external versions honor it.

### Ladders and stairs

**Inspected** [`BirdTraversal.cs`](src/BirdTraversal.cs) caps raven/eagle entry and exit at 0.75 s each. Uphill normalization is configurable, downhill bird timing is independent. [`Ascent.cs`](src/Ascent.cs) replaced fixed subtraction with a maximum uphill wait, default 1 s, 0.20–2.00 in 0.05 s steps or Off. Native general downhill spacing remains. **Observed** short and long ladder tests included 0.4 and 0.2 s. A lower-platform target explained one late raven. No proof this fixes intermittent mastiff stalls.

### Cutscene placement

**Inspected** [`Scenes.cs`](src/Scenes.cs). Follow both delegates in `CommandTranslocateParty.Distribute`, named actors and recycled positions, plus CommandMoveParty and translocation callbacks. Preserve authored non-overlaps. Platform markers in the same or following step and ForgeWorld PartyLiftUp/PartyLiftDown use interpolation among first-six targets, with scripted fallback. Raised Survivor Camp markers require floor-aware checks. Test both elevator directions and skipping. A requested target does not prove the actor walked there.

### The Lure first blast door (0.3.27)

**Inspected** In `TheLure_FirstDoorClose` (`ee459c96db5f43018da96730b6f3775d`), the same track runs `CommandMoveParty` (`30df61a5209e476485e7eda4d805294f`) then `SwitchDoor` via command `704ddf63c9ba4e03b9a1b13161e00ec6`. In `lair4_mechanics.scenes`, the six AmbushDoorClose markers span Z 58.725–61.427. FinalBlastDoor (`044c91af-b674-4483-879e-2e3dcc5e49e4`) is at Z 62.775. Walkability while the door is open cannot tell which side remains accessible.

**Observed on 0.3.26** After a mastiff idle interruption, the resumed walk assigned six of seven extras to Z 62.78–66.83. Check the last batch on replay. The 0.3.27 rule matches both IDs, tries the flanks and then the room ahead, checks snapped coordinates and falls back to the original marker. Keep normal completion, followers and door timing native.

**Observed on 0.3.27** A 13-character replay included a pause for the raven and eagle. Both passes kept the six scripted targets and assigned all seven extras inside the room. The resumed walk placed extras at Z 56.03–57.38. The player confirmed everyone made it through. Skipping remains unverified.

**Offline** `VerifyFirstDoor` checks scope, unsafe rows and 22 geometrically distinct candidates. Actual navigation and occupancy can reduce capacity. Replay normally and with skip from before the trigger. Compare `TheLure_FirstDoorClose targets:` with actual positions after closure, including pets and any reissued walk. Confirm the full team can move onward.

## Lacerax walkthrough

See [Lacerax.cs](src/Lacerax.cs) for the current implementation.

[0.3.26 snapshot](https://github.com/cnieuweboer/RT-Expanded-Retinue/blob/2741d05fc82d24bd3cc36635c103f9f24aac9b3b/src/Lacerax.cs). Scene `FW_HideAndSeek_Show_Start` (`b0dce4ccd81b49f49807875fc3ac7fa0`), placement `b3e17d13cabb47c08d68402ca71c0a28`. The authored party loop seated extra characters without chairs. Keep extras behind the later RT marker `Player_Point` (`6cb803b7-8fcc-4f10-85fd-55e260137dea`) to clear the camera. The 1.35 m world grid and per-point floor snapping are scene-specific. **Observed** 6/7 placed in 0.3.22, 7/7 in 0.3.23. Twelve candidate positions in simulation do not guarantee live capacity. Grid origin mismatch was an inferred explanation.

**Inspected** 0.3.25 replaced a global PlayCutscene.RunAction interception with an on-demand edit of CommandAction `56c23fb8dd324b7f9932ad2dd5dd29b7`. Inspect `Lacerax.Wrap`, Index, LoopId, BranchId, Chair, Eogunn and SpectatorAction.RunAction. Reuse matching wrappers on replay. Fall back for unknown layouts. Retain the Eogunn branch. 0.3.26 extends pet hiding through dialogue `7a1334b6b26743519fcf57af36e6ff88` via PetVisibility. A static-looking pose alone did not establish the animation cause.

**Observed in this test party** two same-process replays tested wrapping. The subsequent pet-fix run released four holds, skipped three pets in the seating loop while Solomorne was temporarily absent, preserved Eogunn, showed six seated instead of nine, nine combat portraits without mismatches and eight nonblocking exclusions. Pre-existing UnitFromSpawner errors were separate observations. Do not hardcode these counts.

### Replay checklist

1. Replay twice without restarting. Check that the second pass reuses the wrapper and leaves the authored actions intact.
2. Watch the floor between the tables before combat. Extras should stand behind the later RT marker, pets should stay out of the fight animation, and Eogunn should keep his special branch.
3. Start combat and verify that the scene releases its pet holds, the portraits match the active team and reserves leave their tiles free.

## Compatibility and distribution

- **Reported** repeatable 68% pre-menu failure with Expanded Retinue 0.3.24 versus 0.3.21. Removing the standalone Malice texture component SslythHQ reportedly resolved it. A final FlameProficiencyFeature log line did not establish the failing operation. The exact combination was unavailable for local reproduction. Treat the interaction and version boundary as leads. No proof of a specific Harmony conflict or gameplay branch running before the crash.

Disable overlapping party-limit and formation mods for a baseline. The blocker API changed in game build 1.7.2.2442. Check `UnitMovementAgentBase.UpdateBlocker` against the current assembly before changing the combat hooks.

For ModFinder RT, zip the clean `package/ExpandedRetinue` folder with `Info.json` and `ExpandedRetinue.dll` directly inside it. Inspect the archive before release. Close the game for installation and preserve `Settings.xml`. To uninstall, restore a vanilla-sized party, save separately outside combat, close the game and remove the mod. Use the troubleshooting recovery action only for stuck state.
