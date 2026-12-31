# Expanded Retinue development

Version 0.4.8 passed offline tests on Rogue Trader PC 1.7.2.2639. All five editable presets generated 13 positions each during in-game reset tests. Offline checks covered 7 through 48 positions. In-game tests of 0.4.7 covered keyboard and controller cycling, combat reserve visibility and controller portrait order across saves and reloads. Version 0.4.6 also loaded successfully on that build. In repeated 0.4.6 in-game tests on 1.7.2.2549, both active companions received Teamwork from Tactical Analyser with the rest of the party in reserve. The Vigil Castle encounter still needs live verification. On 0.4.5, both Deadly Gardens entrance conversations played in sequence with Banters Diversity 1.6 installed. Version 0.4.4 was tested in game for formation movement and the PC formation editor. Earlier tests on 0.4.1 covered save reloads and returning companions. Restoring multiple Navigators still needs in-game verification. Check [Info.json](src/Info.json) and the installed build before relying on these findings. See the [player guide](src/README.md) and [changelog](src/README.txt).

Work from the directory containing `src`. The original workspace also contains historical release directories, including `release0326`. Check the Git root, branch and staged changes before publishing. Include this document at the repository root when preparing a source snapshot.

## Build and verification

Run from the project root with PowerShell 7, a .NET SDK and Unity Mod Manager installed. Adjust the example path for the local Steam library.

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

**Compact presets (0.4.8)** On 1.7.2.2639, Root/Formations contains 12 native positions per editable preset. Custom_01 places two rows only 1.05 blueprint units apart. ResetCustomFormation removes the dictionary entry, calls SureCustomFormation, then raises CurrentFormationChanged. Check dictionary membership before that call and generate only on a fresh instance with no saved identity mapping. A newly registered session alone can represent a loaded save. Never edit blueprint arrays. Use the existing three-step pitch and at most four intervals across the party. Test Reset on each preset at 13 and 24, then edit, reload and verify that the saved instance survives. The editor detects a replacement even if the preset index is unchanged.

**0.3.32** `SelectOptional` logs the roster source. Confirmed and Previous preserve multiple Navigators. Only Default (no remembered roster and at most one previous unit) limits optional Navigators, counting mandatory ones first. Playable X 1.2.1 bypassed manual admission with a hardcoded six when allowing multiple Navigators. Its 1.2.2 transpiler replaces only the Navigator check in `GroupChangerVM.CanMoveCharacterFromRemoteToParty`. Keep roster restoration independent of that mod. For live verification, confirm two Navigators, reopen the picker and check both remain selected across a reload.

**Inspected** [`Main.cs`](src/Main.cs), [`Recruitment.cs`](src/Recruitment.cs) and [Grid](src/Grid). Party size includes RT, default 12, range 6â€“24. Over 16 experimental since 0.3.24. Formation geometry tested through 48 positions. The editor uses directly controllable units. No corresponding increase to pet numbering or guaranteed cinematic capacity. Test lowered limits, forced recruits and existing formation layouts. Picker overflow and space reservation changed. The separate guard above five mandatory recruits and Act 3 quest logic stayed native. Extra diagnostic entries cannot establish every rescue path.

### Dynamic Formation Grid (0.4.1)

Integrated the user-supplied independent DynamicFormationGrid-0.4.0-source.zip (SHA256 976CBB085BEBB530205C34D0C7A38C93E0EA7EEEA303D385C8E5D626607DCEC6) in src/Grid, excluding its standalone adapter and manifest. The prior formation module and associated tests were removed. The host calls DynamicFormationGrid.Main.Install once. Never load the standalone version alongside this build. The geometry and native settings tests run through verify.ps1. Supply -Cecil with the path to Mono.Cecil.dll to check all 18 hook signatures.

PartyFormationCustom stores coordinates. Binding.cs associates unit IDs with slots under DynamicFormationGrid.v1. plus the preset GUID in player settings. A legacy save cannot identify absent owners from coordinates alone. Test the first save with the usual party, reorder, remove and restore a companion, then reload. Reset should affect only the selected preset.

**0.4.1** Keep native pet movement. FormationVM and UnitCommandsRunner.MoveSelectedUnitsToPointRT filter directly controllable units. The inspected mastiff, eagle, raven and servo-skull blueprints grant ForceAIControl. UnitPartPetOwner.StartFollowing uses UnitPartFollowUnit. Do not infer the formation roster from the portrait bar. The editor has no pet controls.

Keep the v1 record layout for compatibility. Book.Decode consumes the retired fields without applying them. Book.Encode writes empty defaults. Never compact the slot list on load. Grid/Test.ps1 uses a 0.4.0 fixture with an absent ID and non-default fields. Regression checks cover old coordinates, reorder, edits, new arrivals, reload and returning units. Check both device layouts, snapped and precise movement, zoom, focus and Reset. Auto balances role rows above six. Fixed positions are virtual.

**Observed on 0.4.1** A 13-character formation retained all 13 slot assignments across two different 11-character rosters. Both autosaves contained identical native position arrays. The player confirmed the positions after rejoining and after a main-menu reload. Controller input remains unverified.

**Formation guides** On PC 1.7.2.2549 the editor's AreaBackgroundImage uses ModalWindow_HoloGrid. Its sibling AreaBackgroundImage (1) is the frame. FormationGuides samples the native sprite at runtime, using the center and repeating groups of four intervals (about 111 pixels of 512). The local origin and 23-unit pitch match FormationCharacterDragComponent. The viewport clips the artwork independently of the available drag area. Check the linked sprite in the debug log and test snapped drops near each edge after Fit, zoom and pan. Shift bypasses snapping.

### Portrait order and scrolling

**Observed** [`Portraits.cs`](src/Portraits.cs). Early forced refresh snapped drags back. Recycling after scrolling could show Jae while selecting Lavinia highlighted that slot. Verify drag, scroll away and back, world selection, clicks and identity. Save-specific order added in 0.3.7, combat filtering in 0.3.8. Transitions, save reload and mid-fight reload were replayed. Keep the full order through filtering. Names in [`Verify.cs`](src/Verify.cs) are fixtures.

**Temporary combat order (0.4.7)** The deployment trace showed Abelard in slot 4 after a drag while cycling still used slot 7. Both Sync and CycleGroup read the exploration order until the first accepted combat edit. Swap and drop then merge only the visible page into a temporary order, including pets. Never write combat edits to the save. Clear on exit even without held units, and on unload or load. Test paging, a mid-combat reload and exploration restoration with and without reserves.

**Keyboard diagnostics** Search for `Cycle #`. A positive shift means next, a negative shift means previous. Recursive pet skips share the input ID. Compare the page slots and X positions with saved IDs, supplied order and the actual selectable list. The expected candidate precedes pet handling. Repeated attempts can show a pet redirecting to its owner. A later request can supersede a next-frame sample, so check the latest ID. The keyboardLog group is isolated and disabled by default.

### Portrait links and combat order (0.4.9)

PartyVM.StartIndex reassigns existing slots without clearing m_Master and m_Pet. PartyCharacterVM reads the master during its frequent IsLinked update. Run RefreshPetLinks after controller page assignment even if PadPage finds the slots correct, and after PC synchronization. Clear both references and reset label numbers on unused slots too. Use the native LinkPetsAndMasters only on occupied slots. Leave the selector's separate UpdateConsoleGroup linking intact.

PetLinkTests uses native portrait instances and reference setters with substitutes for sprite assignment and live pet lookup. In game move an owner and pet across the 12th slot, change the page, reorder and repeat with the owner in reserve. In extended mode compare `Pad links` with the displayed portraits. Master and pet indices are one-based within the page. Zero means no related slot. The label is the game's assigned number. Check the actual icons in game.

### Controller HUD (0.4.7)

In 1.7.2.2639 SurfaceHUDConsoleView.AddCombatInput enables PartyConsoleView.AddInput during deployment. SelectNeighbour calls GetNeighbour with index -1, then clicks the returned slot. Native lookup searches only the current page. A held unit can reach our Clicked guard and be rejected before the old click trace. The previous logs cannot establish the cause of every missed press.

Use the shared StartIndex filter only for the bound gamepad HUD. Inventory and augmentations use six slots and retain native layout. On the bridge to Reliquary transition the layout trace stopped at 6 until L2 closed with 17. PartyVM.SetGroup sets StartIndex without raising UpdateViewLayout. Schedule a coalesced two-frame refresh on the still-bound HUD when that happens.

PartyVM.UpdateConsoleGroup fills SelectorCharactersVM from the full party. PartySelectorConsoleView.MoveCharacter normally calls SwitchCharacter, which looks up neighbours in the 12 HUD slots. For field exploration use PadRoster for both views, rebind the two selector items, focus the moved unit and merge stable IDs into the existing order. Never write ActualGroup. Keep the hub's remote row grouping. The surfaceconsoleview.res Panel has a VerticalLayoutGroup that recentres Content, overwriting the first anchoredPosition change. Shift the grid's opposite padding values equally on initial focus and recheck two frames later. Clip to complete columns inside the FlexibleWidth frame. Confirm Lavinia is visible before a D-pad input, wrap to the last entry, reorder and reopen.

In game check `Pad roster refresh` after the transition without opening L2. Compare `Pad page` with `Pad selector roster`. Use the D-pad to both ends, move across slot 12 in both directions, release, reopen, save and reload with mouse input. Look for `Pad selector request`, `move`, `focus` and any `stale` lines. Confirm the selected portrait remains visible and the inventory bar keeps its original layout.

Test a roster above 12, then deploy with reserves and cycle both ways across a pet and wrap. Compare `Pad #` target indices with the filtered roster and next frame selection. These requests start at SelectNeighbour, so undelivered hardware events are invisible. Check `Pad page`, `Pad arrow` and the rendered edges before and after combat. Offline tests cover indices and hook signatures. Arrow geometry needs in-game confirmation.

The first HUD arrow test measured a +448.1 UI unit shift from the prefab position. Aligning the RectTransform to the edge left visible artwork overlapping the last portrait. The inventory reference and HUD screenshot differ by six 112-pixel slots. Use the live six-slot span (+504 UI units at the tested scale) relative to the original anchor on the right only. Both ArrowLeft and ArrowRight are anchored to the left edge in surfaceconsoleview.res. Mirroring the correction moved ArrowLeft from -35.3 to -539.3 and off screen. Keep the native left anchor and restore the original right anchor outside the HUD.

### Reliability checks (0.4.7)

- In 1.7.2.2639, FeatureCountableFlag.Retain increments Count before raising the feature event. SubscriptionManager normally catches subscriber exceptions. Fault injection covers escaping failures on both sides of the increment and preserves existing references. Never clear a shared flag wholesale.
- Cache only the newline-delimited picker IDs by serialized value. Check live locks separately. Sync reuses party lists within one pass. Keep blocker and equipment recovery active each tick.
- FormationCharacterVM.MoveCharacter queues PartyFormationOffsetGameCommand. Its execution may see a changed roster. Recheck membership for edits and saves even within a frame. Only unmanaged writes may fall back to the supplied index. Preserve native reads and the existing identity format. Test an absent companion returning after an edit and a preset switch.
- Unexpected portrait and reserve failures are logged once per operation per session with diagnostics off. Keyboard cycling uses CycleGroup for SelectShiftedCharacter only. Filter reserves first, then use the same Ordered helper as Sync across the full roster before GetSelectableUnits. Keep the StartIndex setter on VisibleGroup and never reorder ActualGroup. Verify both directions after dragging a companion, reloading, crossing a page boundary and entering deployment.

**Observed on 1.7.2.2639** During exploration, SelectionManagerPC.SelectUnit redirects a pet to its owner. The 33-request trace showed Heinrix to Zenith to Cassia and a repeated Solomorne to Abelard to Glaito to Solomorne loop. Filter pets only for keyboard cycling, even with no saved order. Mirror the native exception when TbActive and IsPreparationTurn are both true. Keep pets in saved order and paging.

### Combat exclusions

**Inspected and replayed** [`Combat.cs`](src/Combat.cs). Keep pets with owners, protect RT, leave unrelated story NPCs alone, restore automatically. Quest override defaults on. `RE_Unique_SoloStart` (`a202470659314ddaa19acbab848e675a`) treats scripted arrivals as required while applicable. Round 3 arrivals and ordinary exclusions in the next fight were observed. Test both override states. Janus exposed separate stuck weapon poses and invisible blockers. Check empty tiles, end-of-fight sheathing and unloading. CompanionAI's `CombatAPI.GetAllies()` is a possible integration point for IsIgnoredByCombat. No guarantee that external versions honor it.

### Random party targeting (0.4.6)

**Inspected** In PC 1.7.2.2549, `ContextActionOnAllUnitsInCombat.RunAction` copies Party or PartyAndPets directly for OnlyParty, bypassing normal combat and untargetable checks. It calls FilterTargetsByStat even for None, then checks for an empty list before drawing. The independent `expandedretinue.randomtargets` prefix removes actual holds from that copy before stat filtering only for random party draws. Keep group grants and cleanup intact. The template has ten matching actions across six VC2 mercenaries, two FW True Governor blueprints and Tactical Analyser (two draws). Prefect accusations use AI targeting and the cannon uses OnlyParty=false.

**Observed in 0.4.6** The log showed the random targeting hook loaded and Lavinia, Kibellah and Abelard in the opening initiative. The player confirmed Teamwork on both companions across repeated attempts. The logs do not show the actual candidate lists or draws.

**Live checks pending** Check At Gunpoint timing against reserve holds, retarget after unconsciousness, and challenge rounds with fewer than six active characters. Check that quest overrides stay eligible and that the cannon resolves normally.

### Reserve equipment refresh (0.3.31)

**Reported** Heinrix's cloak and back equipment remained visible on his reserve tile after restarting and loading a mid-battle save. The reserve log and save confirmed the tile behind the Rogue Trader. An attachment error at area load alone does not establish the cause.

**Inspected** On 1.7.2.2549, AbstractUnitEntityView.MarkRenderersAndCollidersAreUpdated schedules UpdateCachedRenderersAndColliders in DoLateUpdate. EntityViewBase reapplies hidden visibility. EntityFader.Force can enable renderers during a dissolve. Wait for the configured lifetime plus a short margin before requesting a refresh. Keep scheduling scoped to the current non-pet hold and view. Do not modify equipment preferences or take ownership of individual renderers.

**Observed** On a mid-combat reload, Heinrix alone had two enabled renderers missing from the cache (CP_CloakNormalSquashed_M_HM and BP_FootfallWorker1). Both were disabled at the next check 287 ms later. The player confirmed both disappeared during combat and returned after combat. The logs confirmed all ten reserves returned. The trigger for the stale cache remains unknown.

Test a mid-combat reload and a fresh encounter. With debug logging on compare `Reserve renderer refresh requested` and `after` for the same companion. Enabled child renderers missing from the cached list support the stale-cache hypothesis. Check actual visuals, tile occupancy and equipment return after combat. No enabled children does not rule out detached objects.

### Cyber-Mastiff recovery (0.3.28)

The cabin etude `Unique_SoloStart` (`233b23134dd142dab6c93676ebfd254a`) hides AllDetachedUnits including pets. Its AmbushStage02 summon-pool trigger reattaches and unhides PartyCharacters, excluding pets. This can happen during combat. The eagle, raven and skull swarm idle exits use HideUnit with Unhide enabled. The mastiff exit (`33d3f432176b4104b5e8f217f9428b31`) stops the idle scene without that action. Avoid changing it globally because bridge unfollow and unrelated quest sequences share it.

[Mastiffs.cs](src/Mastiffs.cs) adapts the Gameplay Tweaks recovery. Existing EnterTb and Tick hooks arm it only for the cabin, including a mid-fight load. UMM OnUpdate waits for exploration and reserve cleanup. Scan for 20 seconds, then allow up to five more seconds only for pending placements and checks. Unload or session replacement clears the work. The automatic path requires an explicitly disabled, absent following mastiff and skips the Rogue Trader. Manual recovery includes the trader and accepts absent dogs even if the owner's flag is unset or stale. Never create replacements. Wait for the agent before PlacePet, refresh the roster once per batch and verify after 0.75 seconds.

[MastiffTests.cs](src/MastiffTests.cs) uses offline doubles. Replay with one automatic fix enabled, both quest override states, a late arrival and a mid-combat reload. For a post-combat save test the temporary reveal toggle, an already active dog and a missing dog. Confirm both the model and portrait in game. A successful state check alone cannot verify rendering.

### Manual pet recovery (0.3.30)

**Observed in game** Automatic recovery in 0.3.28 restored Glaito after the cabin ambush. In a separate 0.3.30 manual test, Glaito was still paired and following but disabled, absent and missing from the roster. The button restored him beside Solomorne, and the roster grew from 16 to 17 with zero portrait mismatches. The eagle, raven and servo-skull swarm were already active and remained unchanged. Both birds were roughly 20 m from their owners. Distance alone is insufficient evidence of a missing pet. Idle flight is a possible explanation.

The manual path in `Mastiffs.cs` uses UnitPartPetOwner for all five PetType values on 1.7.2.2549. Keep the Mastiff filter on automatic cabin runs. The manual path snapshots the whole party before activation, checks existing follower identity and excludes active, hidden, idle, detached, dead or scripted pairs. No clearing counted flags, creating entities or forcibly starting follow. PlacePet can return without a free node. Compare distance, roster membership and view flags with the player's report before claiming visual success.

Search GameLogFull.txt for `[PetRecovery]`. Correlate owner and pet IDs with earlier scene, idle, area and reserve transitions. A snapshot identifies current state but cannot reconstruct an unlogged change. Request logs before the next game launch. Verify on a healthy party first, then test an absent pet and a view-only disappearance separately. Offline tests simulate all five pet types and verify that the automatic cabin path still ignores an absent eagle.

### Ladders and stairs

**Inspected** [`BirdTraversal.cs`](src/BirdTraversal.cs) caps raven/eagle entry and exit at 0.75 s each. Uphill normalization is configurable, downhill bird timing is independent. [`Ascent.cs`](src/Ascent.cs) replaced fixed subtraction with a maximum uphill wait, default 1 s, 0.20â€“2.00 in 0.05 s steps or Off. Native general downhill spacing remains. **Observed** short and long ladder tests included 0.4 and 0.2 s. A lower-platform target explained one late raven. No proof this fixes intermittent mastiff stalls.

### Cutscene placement

**Inspected** [`Scenes.cs`](src/Scenes.cs). Follow both delegates in `CommandTranslocateParty.Distribute`, named actors and recycled positions, plus CommandMoveParty and translocation callbacks. Preserve authored non-overlaps. Platform markers in the same or following step and ForgeWorld PartyLiftUp/PartyLiftDown use interpolation among first-six targets, with scripted fallback. Raised Survivor Camp markers require floor-aware checks. Test both elevator directions and skipping. A requested target does not prove the actor walked there.

### Special cutscene toggle (0.3.29)

The shared setting uses the old XML key CabinAmbushFix to preserve opt-outs. Gate scene recognition before placement. With SpecialCutscenes off, both the Lacerax translocation and The Lure walk must reach the ordinary Position logic, including rear rows. Never force scripted markers just because the user opted out. Platform handling remains part of general positioning. Cached Lacerax wrappers must forward once, and disabling releases owned pet holds and clears playback state.

In the cabin, disabling removes both the extra required-reinforcement rule and automatic mastiff recovery. Normal quest locks and manual recovery remain independent. Test all four setting combinations, including disabling after a Lacerax replay without restarting.

### The Lure first blast door (0.3.27)

**Inspected** In `TheLure_FirstDoorClose` (`ee459c96db5f43018da96730b6f3775d`), the same track runs `CommandMoveParty` (`30df61a5209e476485e7eda4d805294f`) then `SwitchDoor` via command `704ddf63c9ba4e03b9a1b13161e00ec6`. In `lair4_mechanics.scenes`, the six AmbushDoorClose markers span Z 58.725â€“61.427. FinalBlastDoor (`044c91af-b674-4483-879e-2e3dcc5e49e4`) is at Z 62.775. Walkability while the door is open cannot tell which side remains accessible.

**Observed on 0.3.26** After a mastiff idle interruption, the resumed walk assigned six of seven extras to Z 62.78â€“66.83. Check the last batch on replay. The 0.3.27 rule matches both IDs, tries the flanks and then the room ahead, checks snapped coordinates and falls back to the original marker. Keep normal completion, followers and door timing native.

**Observed on 0.3.27** A 13-character replay included a pause for the raven and eagle. Both passes kept the six scripted targets and assigned all seven extras inside the room. The resumed walk placed extras at Z 56.03â€“57.38. The player confirmed everyone made it through. Skipping remains unverified.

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

### Optional diagnostics (0.4.2)

`Settings.CaptureDiagnostics` captures the extended diagnostics setting at startup. The old XML fields `DebugLog` and `RecoveryLog` previously defaulted to true. Only `ExtendedDiagnostics` persists now. Ignore the retired `Act3Diagnostics` field from the two-toggle test build. Keep the active session separate from pending UI changes.

Register observer-only hooks through `Main.InstallDiagnostics` with independent Harmony IDs. Extended mode adds portrait highlighting, keyboard and controller cycling traces, four recruitment callbacks and eight Act 3 callbacks. Keep gameplay patches, error reporting and manual recovery independent. Guard expensive trace arguments before evaluating them.

For a live check, restart after each change and inspect GameLogFull.txt for `portraitLog`, `keyboardLog`, `controllerLog`, `recruitmentLog` and `recoveryLog` in extended mode. Expect none of those groups by default. Check ordinary recruitment and portrait synchronization in all modes.

### Patch isolation (introduced in 0.4.3, updated for 0.4.4)

The 18 formation registrations have five independent Harmony owners. Auto (1) compacts native slots independently. Core (6) supplies capacity and identity mapping. Editor (4) requires Core. PC (3) and Gamepad (4) each require Editor. Only suppress native position setup and teardown for a view whose input hooks succeeded. Without input tracking the replacement cannot commit edits. Keep the two portrait diagnostic and gameplay owners separate.

The turns group (5) owns combat entry and exit, area lifecycle, cabin observation and pending portrait refresh. Combat reserves (5) depend on it. Keep temporary order cleanup and refresh available if reserve registration fails. Detect combat independently and reject combat edits when the turn group is unavailable. IsolationTests injects both failures and checks that repeated exit clears temporary order and requests one refresh.

`IsolationTests.cs` runs only in the offline verifier. It resolves the compiled registrations, redirects Harmony to stand-in methods and throws at the last registration of each owner. Check rollback, dependencies, native editor fallback and repeat initialization. Desktop CLR cannot emit all native UI targets due to default interface methods. Run the separate Cecil signature checks and confirm successful registration in Unity.

### Native formation metrics (0.4.4)

Removed the four Harmony prefixes for `BlueprintPartyFormation.Length`, `BlueprintPartyFormation.Tank`, `PartyFormationCustom.Length` and `PartyFormationCustom.Tank`. Leave these getters under native control. They are separate from automatic formation role placement and the active preset index.

**Inspected on PC 1.7.2.2549** A Mono.Cecil scan of 320 game assemblies, 42 managed UMM assemblies and 12 Owlcat mod assemblies found no direct callers of these getters, including calls through `IImmutablePartyFormation`. In `Code.dll`, `PartyFormationHelper.FillFormationPositions` and its local anchor, center and front functions use `GetOffset`. The front calculation takes the largest selected Y offset. `FormationCharacterVM` also reads offsets. Preserve the existing offset hooks and character-to-slot mapping.

**Reasoning** Native `BlueprintPartyFormation.GetLength` computes a maximum squared distance over stored coordinates. `GetTankIndex` picks the minimum of abs(x) minus y. The former patches used active, scaled positions and could change results even for small parties. Spare slots and absent characters can make the values differ. With no identified consumer, overriding these API semantics adds compatibility and maintenance risk. No measurable performance gain is assumed.

**Limits and recheck** Static analysis cannot exclude dynamic reflection or future consumers. If movement changes, inspect the installed game's call sites for `get_Length` and `get_Tank` on both concrete types and their interfaces. Establish the caller's coordinate units and roster assumptions before restoring any override. Run the formation suite and verify movement with front, center and selected-unit anchors in game.

### Location banters (0.4.5, experimental)

`BanterLists.cs` contains 105 list GUIDs from `World/Dialogs/BantersList/Areas/` in the 1.7.2.2549 template, including DLC subfolders. Match the list, never a speaker or a banter name. The same banter can appear in both area and reactivity lists. Do not copy membership into the mod. Banters Diversity 1.6 changes triggers, eligibility and priority at runtime. Review newly shipped lists before adding them.

Four Harmony targets share the optional expandedretinue.banters owner. Register on first enable or at startup if opted in. Turning off clears pending work immediately. The hooks stay installed but inactive until relaunch. Scope the synchronous `ShowBanter.RunAction` to list evaluators owned by `BlueprintScriptZone`. Capture the result of `ListBarkBanterEvaluator.GetWeightedBarkBanters` before the native draw. Weight is a priority tier. Intersect with known local entries in the winning tier, including when a generic opener wins a tie. Avoid rerunning selection since `CanBePlayed` may consume random response draws.

`BarkBanterController.HandleBarkBanter` ignores requests while busy and marks playback at start. Observe actual acceptance. Yield only a mod-started extra to a competing native request. After `Tick` clears the player, require its Finished flag. InterruptBark does not set Finished. The native player has a delay at both ends. Recheck context, 30 m displacement, played state and eligibility before dispatch through IBarkBanterPlayedHandler. No save keys or blueprint edits. The existing area-unload callback clears retained references, with independent area and player checks in the queue.

**Offline** Verify.cs checks four Harmony targets against Code.dll. BanterTests.cs uses stand-ins for native playback. **Live test** Enter Deadly Gardens in Chapter 2 before either unique entry has played with Yrliet, Argenta, Idira and Abelard. Check GameLogFull.txt for a Location banters queue and both Play bark banter DeadlyGardens_Entrance entries in either order. Repeat without both initiators for generic fallback. Check interruption, a second trigger and reload. The log shows playback starts. Verify audio and timing in game.

**Verified in game on 0.4.5** With Banters Diversity 1.6, enabling the option during play registered the hooks. The Deadly Gardens entrance started the Yrliet and Argenta exchange, queued one extra and played Idira and Abelard next. The log reported normal completion. Competing triggers, interruptions and a generic opener winning a tie still need in-game checks.

### Party pet teleport recovery (0.4.10)

Observed in PrisonLabBottom with Glaito. After Player.MoveCharacters the exact target was reached, then Y shifted by +0.065 m outbound and -0.016 m on return. The first order cleared during a cutscene. The second persisted across 193 samples with no movement order. FollowersFormationController.TickOnUnit skips an outstanding Teleport whose target differs from the current position even when ShouldSkipProcessing returns false. This can happen with three characters. Obstacle jitter had resolved before the return jump.

PetTeleport checks only active party pets during exploration. Require identical X/Z, a native vector mismatch under 0.10 m vertically and a stable landing for 0.30 game seconds. Remove only that pet's FollowerDesiredActions entry and request ForceRefresh. Do not clear the whole owner cache or change position. Test both Athletics crossings with the standalone Glaito log and continue walking. Look for a fresh Move after a sustained mismatch. Verify combat, cutscenes, intentional separation and other followers remain unaffected. In a 0.4.10 replay, both offsets recurred. Each crossing logged one [PetTeleport] clearance followed by a Move order and movement on a valid path. Other pet types remain untested in game.
