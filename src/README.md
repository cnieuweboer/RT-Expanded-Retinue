# Expanded Retinue 0.4.10

A single-player Unity Mod Manager mod for Warhammer 40,000 Rogue Trader on PC. Keep a separate save from before expanding your party.

## Compatibility

See [Compatibility notes](COMPATIBILITY.md) for the patched methods, what they change and where other mods may overlap.

Version 0.4.8 passed offline tests on Rogue Trader PC 1.7.2.2639. All five editable presets generated 13 positions each during in-game reset tests. Offline checks covered 7 through 48 positions. In-game tests of 0.4.7 covered keyboard and controller cycling, combat reserve visibility and controller portrait order across saves and reloads. Version 0.4.6 also loaded successfully on that build. In repeated 0.4.6 in-game tests on 1.7.2.2549, both active companions received Teamwork from Tactical Analyser with the rest of the party in reserve. The Vigil Castle encounter still needs live verification. On 0.4.5, both Deadly Gardens entrance conversations played in sequence with Banters Diversity 1.6 installed. Version 0.4.4 was tested in game for formation movement and the PC formation editor. Earlier tests on 0.4.1 covered save reloads and returning companions. Restoring multiple Navigators still needs in-game verification. It uses the tile blocker changes introduced in 1.7.2.2442. If you are still on the game build immediately before 1.7.2.2442, keep Expanded Retinue 0.3.8. Existing settings and saves require no conversion.

## Install

With the game closed, drag the downloaded release ZIP into ModFinder RT. Use the instructions below for manual installation.

Close Rogue Trader. Extract the ExpandedRetinue folder into the game's UnityModManager directory. Info.json and ExpandedRetinue.dll must sit directly inside ExpandedRetinue. The standard Windows path is

    %USERPROFILE%\AppData\LocalLow\Owlcat Games\Warhammer 40000 Rogue Trader\UnityModManager\ExpandedRetinue

Disable More Party Slots RT, separate formation expanders and any other mod that patches the party limit. Dynamic Formation Grid is built in. Disable any standalone copy before launching. When upgrading, replace the DLL, Info.json and README.md with the game closed. Leave Settings.xml in place.

## Exploration

**Play all eligible location-specific banters (experimental)** is off by default. Enable it before entering a trigger. The game makes its normal first choice, including generic banter. Other eligible conversations from recognized area lists at the winning priority follow one at a time. Each conversation keeps its normal choice of reply. Generic alternatives, chapter reactions and scripted scenes are excluded from the queue.

New game banters take priority over added conversations. Interruptions, leaving the area or moving more than 30 metres from the starting point can end the sequence. A conversation counts as played when it starts, even if interrupted. Unstarted entries are never marked played by the queue. Saves do not store the queue. Locations sharing a list may run out of new dialogue sooner.

## Recruitment and Act 3

Recruitment now uses the configured limit when deciding whether to show the party picker and how many spaces to leave for required recruits. With a limit of 16, adding a seventh character should no longer trigger the six-character overflow path. Scripts can still request party changes. The game's separate guard for more than five mandatory recruits in one action is unchanged.

The mod does not change capture, rescue timing, quest objectives or spawning. Keep a separate save before Act 3. If someone goes missing, keep the log before restarting. Search GameLogFull.txt for ExpandedRetinue and look for the following entries.

- **Recruit** shows recruitment attempts, picker requests, roster additions and removals, including temporary removals. Check the party size before and after the picker.
- **Act3** shows selected story state transitions, Reunion objective events and area-load summaries when tracked states are active. A completed state alone does not prove a companion rejoined. Check the roster lines too.

Select **Enable extended diagnostics** under Troubleshooting for keyboard and controller cycling, recruitment and Act 3 events. Restart the game before reproducing the issue. Logs remain local. The mod does not write diagnostic data into saves.

## Party portrait order

Version 0.4.9 refreshes pet and owner links on portrait page changes. For controller issues, enable extended diagnostics and look for `Pad links` in GameLogFull.txt. Combat portrait edits stay temporary if reserve patches are unavailable. If the game cannot report combat exit reliably, the mod skips saving combat edits.

Drag portraits into your preferred order on the standard PC bar, then save the game normally. The order includes off-screen portraits and follows that save across areas and reloads. Saves from earlier versions start with the game's order. Loading an older save restores its own preferences. The portrait setting is independent of remembered party selection, combat participation and formations.

Absent companions keep their places for when they return. New faces appear after remembered ones. A pet's position belongs to its owner's pet slot, so a replacement pet inherits that slot. The bar uses the game's order in special sequences without the Rogue Trader.

The controller HUD and exploration selector share the mouse portrait order. Hold L2 or LT and use the D-pad to focus a portrait. The row scrolls to keep it visible. While holding the trigger, tap L1/R1 or LB/RB to move that portrait. Release the trigger, then save normally to keep the order. The bridge selector keeps its native grouping. Inventory and augmentations keep their own layouts.

The controller HUD hides reserves and their pets in combat. During preparation, tap L1/R1 or LB/RB to move through eligible units across pages. Arrows mark additional portraits beyond the displayed page. Extended diagnostics log controller requests under Pad #.

To test, drag a portrait, save, change areas, reload that save, scroll right and back left, then select the Rogue Trader in the world and click the highlighted portrait. Check both actions select the same character. Repeat with a pet and its owner visible. With diagnostics enabled, search GameLogFull.txt for "Portraits swap", "Portraits drop" and "Portraits page". Each entry lists character names in visible order. Look for saved=True on a page or attach entry after loading. A mismatch count of zero means the portrait views report the expected units. After scrolling, the bar recalculates positions and checks them again after 0.25 seconds unless another drag or refresh begins. "Portraits settled" lists horizontal positions in local UI coordinates. "Portraits click" and "Portraits highlight" identify the units receiving input and selection events. For keyboard issues, search for "Cycle #" to compare the displayed slots, saved order, eligible units, selection attempts and final selection per key press. The log cannot verify the rendered images.

## Ascending stairs and ladders

Under Movement, the maximum wait between characters ascending stairs and ladders defaults to 1.00 second, including the entry animation. The game can still release the next climber sooner. Queueing, space and simulation ticks can delay the actual start.

Choose 0.20 to 2.00 seconds in 0.05-second steps. Raise the maximum if climbers overlap. Move the slider fully right to select Off and restore native spacing. This replaces the old subtraction setting. Descents, level crossings, combat and scripted movement retain their normal spacing.

## Bird movement

Under Movement, **Normalize bird animation speed for ascending stairs** is on by default. Turn it off to restore the original uphill animations without changing downhill timing or the wait slider. With normalization enabled, the Psyber Raven and Cyber Eagle spend at most 0.75 seconds each on their long entry and exit animations. The mod speeds up those clips to fit. Flight speed and the game's queue rules stay unchanged. This works independently of party size and requires no diagnostic mod.

## Large formations

Select one of the five editable presets and press **Reset** to rebuild it for the current party. Above six characters, new and reset presets use two files, a wedge, staggered ranks, linked diamonds or a hollow perimeter. They grow toward the rear with at most five characters across. You can still drag characters farther apart. Changing the roster preserves edits, so reset again if you want to rebalance the rows.

The party limit is adjustable from 6 to 24 selectable characters including the Rogue Trader. The default is 12. Limits above 16 are experimental. Modded companions have not been tested in-game. The grid accommodates 48 positions. The editor uses the game’s directly controllable roster. Pets follow their owners through the game’s own movement system. Auto keeps the game's role assignments and balances crowded rows. Fixed and custom presets gain extra positions as needed.

On PC, drag to move, hold Shift for precise positioning, scroll to zoom and drag empty space to pan. Fit shows the full formation. On gamepad, Confirm cycles portraits.

**Upgrading an existing save** — Version 0.4.1 reads the character assignments from 0.4.0. Older saves have coordinates without character IDs. For those saves, assemble your usual roster and check each Custom preset before its first edit or save. Save in a new slot with that preset active. Returning units then keep their assigned positions despite roster changes. Reset clears that preset’s positions, including absent characters.

Start with seven or more controllable characters. Try both Auto and a custom preset. Move the last portrait, close and reopen the editor, save, reload, and change areas. Check that the added unit has its own position in open terrain. Narrow passages and scripted scenes can still compress the group. The installed game's area-entry and walking buffers are sized from the group count. Live transitions with 21 to 48 units remain unverified. Keep a separate save before trying them.

## Combat party

Random party effects such as Challenge Issued and Tactical Analyser now skip companions and pets held in reserve. Quest-required companions who join combat remain eligible.

With special cutscene handling enabled, **Always include quest-locked companions in combat** also applies to arriving reinforcements and their pets in the cabin ambush. The game still decides who arrives each round. If either setting is disabled, a round assigned to a reserve can pass without a visible arrival. The exception ends when you leave this encounter and never changes your saved combat roster.

This single-player feature is experimental and off by default. While exploring with the Rogue Trader, open Expanded Retinue in Unity Mod Manager. Turn on **Choose combat participants for this save**. Uncheck the companions who should sit out. Save the game to keep the selection. You can change it outside combat.

The Rogue Trader always fights. Pets follow their owner automatically. **Rogue Trader only** reserves the current companions. **Select all** clears all reserve preferences. Newly recruited characters participate until you uncheck them. The mod stores the excluded IDs and leader in the save's ExpandedRetinue.Combat.v1 setting. The separate Forget roster button affects only exploration preselection.

**Always include quest-locked companions in combat** is on by default for each save. A companion marked **required in combat** and their pet can fight even if the companion is unchecked. The checkbox remains your usual preference. Turn the override off to apply your choices even during quest locks. This affects combat only. It cannot remove a required companion from the exploration party.

The mod checks live party locks and permanent companion locks. It also records the required list from each confirmed normal party selection, including ground missions and recruitment prompts. The next confirmed selection replaces that list. Returning to a ship or capital area clears it. A picker-only requirement may therefore last beyond a quest objective, and one from before installation is unknown until another selection. A scripted scene that never marks a companion as required cannot be detected this way.

During ground combat the standard PC portrait bar automatically omits companions and pets held in reserve. The remaining portraits keep their relative order. Scroll buttons use the visible count. Next Character and Previous Character follow the saved portrait order across pages in exploration and deployment. They skip reserves. During exploration they skip pets because selecting a pet redirects to its owner. During deployment they include selectable pets. Dragging during combat changes paging and keyboard order for that battle only. Ending combat or reloading a save discards those changes and restores your exploration order. The full bar returns when reserves are released. No extra setting is needed.

Reserves stay on the exploration roster. During ground battles the mod blocks combat entry, temporarily hides reserves, marks them untargetable and updates their tile blockers. It releases those changes on combat exit and area unload. The setting is bypassed in space, in capital party mode, and when the original Rogue Trader is absent or replaced. Story guests outside the normal roster are left alone.

During combat, held reserves and their pets return an empty footprint to the grid used by the mouse and targeting. If movement scripts register a new blocker for a reserve, the mod removes that blocker. If another unit occupies the return tile at combat end, the reserve uses the game grid placement routine. For testing, try moving onto a reserve square after loading a mid-combat save. Check the log for "Reserve grid" and verify that both characters have separate tiles after combat.

Returning companions who entered reserve with a persistent weapon pose can now sheathe their weapons at combat end. The mod skips pets, ongoing fights, active cutscene control and overlapping pose requests. This runs when reserves return, so loading a post-battle save alone does not reset a stuck pose. Search GameLogFull.txt for "Reserve stance" to inspect the result.

For the first test, keep a separate pre-combat save. Reserve one companion with a pet, keep another pet owner active if available, then enter an ordinary battle. Check deployment, initiative and occupied tiles. Verify the reserve pair disappears from the top bar and the active pair stays visible. Check portrait hotkeys and scrolling, especially when 12 or fewer portraits remain. Save and reload during combat, finish the fight and check that all reserves and pets return in the original portrait order. With diagnostics on, compare the combat=True and combat=False portrait page entries. Repeat with the owners swapped. Check GameLogFull.txt for ExpandedRetinue messages. Scripted battles, passive party bonuses, area effects and mid-combat loading need live testing. If a quest needs a specific combatant, include them before triggering the scene.

## Pet recovery

**Special case handling and bugfixes for cutscenes** includes automatic Cyber-Mastiff recovery after the cabin ambush. It works independently of combat exclusions and the quest override. After the fight, allow the party to return in normal exploration. Automatic recovery checks returning companions and mercenaries, excluding the Rogue Trader. If you already finished the encounter or loaded a save made after combat, use manual recovery.

Manual recovery checks all active party members, including the Rogue Trader, even with special cutscene handling off. It covers Cyber-Mastiffs, Cyber-Eagles, Psyber-Ravens, servo-skull swarms and servitors.

1. Save separately. Use this during normal exploration on foot when pets should be following their owners. Avoid quests that deliberately hide pets.
2. Before reloading or returning to the bridge, open Troubleshooting, enable **Show pet recovery button** and click **Restore missing pets**. The button hides after a click or when the settings close.
3. Close the menu and let the game run for up to 15 seconds. Check the pets and portraits. Reopen settings for the result.
4. For a bug report, copy `GameLogFull.txt` before restarting. Include the affected owner, pet, area and what happened immediately before the disappearance. Search for `[PetRecovery]`. These entries are written even with debug logging off.

The button reactivates existing, absent pets set to follow their owners. It cannot recreate deleted pets or repair a missing model on a pet already in the game. It records those states to help diagnose the problem. A reactivation count confirms the game state only. Use one automatic cabin fix at a time.

## Playtest

1. Launch the game and check that Expanded Retinue appears in Unity Mod Manager. Settings are available through the mod's options. The default cap is 12 characters including the Rogue Trader. Set the slider to 16 for a full retinue.
2. Select eight characters at an ordinary party picker. Leave other available companions in reserve. Confirm and enter the area. Check portraits, movement and deployment.
3. At the next party picker, check that the same eight are selected. Change one companion and cancel. Check again, then confirm a change, save and reload. The next ordinary picker should use the new group.
4. Watch a cutscene with the larger group. Test both normal playback and skipping. Check that control returns and everyone can move afterward.

The game assigns required characters first. The mod restores eligible optional companions up to the cap, including multiple Navigators from a confirmed or previous party. Automatically generated defaults retain the single-Navigator limit. Manual selection follows the game's rules and any changes made by other mods. It does not force absent characters into the game or change the separate detachment picker. A confirmed ordinary selection replaces the remembered list. The game controls picker order. If a preference becomes stale, open Troubleshooting and click **Forget roster in current game**. This clears the remembered selection without changing your active party.

By default, the mod writes a newline-separated list of unit IDs under ExpandedRetinue.Roster.v1 in the game's existing per-save settings when a party is confirmed. No new game types are serialized. Turning off per-save memory keeps selections in memory and removes the stored preference on the next confirmation. Existing save files are untouched until the game saves.

## Cutscenes and diagnostics

**Special case handling and bugfixes for cutscenes** sits above Troubleshooting. It controls Lacerax spectator placement, seating and pet visibility, the first blast door in The Lure, and cabin reinforcements and Cyber-Mastiff recovery. It defaults to on and inherits the previous cabin fix setting when upgrading from 0.3.28.

Turn it off before replaying to use ordinary placement and combat rules in all three encounters. If **Separate overlapping extras in cutscenes** remains on, its usual rows still apply. This can leave companions behind the blast door. Manual recovery remains available under Troubleshooting.

The experimental fix handles the shared marker assignment routine for scripted movement and teleports. It leaves named assignments and the first six placements alone. Later ordinary party members reusing an occupied marker get a nearby unoccupied navigation tile when one is available. Height checks use the walkable ground beneath the marker. Nearby tiles must be within 0.85 meters of that elevation. If none qualifies they keep their original target. The setting can be switched off independently before replaying a scene. Formation moves, separate one-actor scripts, pets and bespoke staging may still overlap. A valid tile does not guarantee a good camera angle or an unobstructed path.

When the game marks the party as boarding a platform in the same or following step, overlapping extras use gaps inside the first six positions. The ForgeWorld PartyLiftUp and PartyLiftDown scenes also use this rule by name. When space runs out the mod keeps the scripted target. Test both directions with normal playback and skipping. Check that everyone boards, rides and exits. Search for "Platform PartyLiftUp" in the log to see requested targets. Actual movement can differ.

Under Cutscenes, enable **Separate overlapping extras in cutscenes** to show the row size and spacing controls. Spacing is in meters, adjustable from 1.2 to 2.5 in 0.1 increments.

Under Troubleshooting, **Enable extended diagnostics** controls all optional logging. It defaults to off. Restart the game after changing it. Startup messages, errors and manual pet recovery reports remain available with diagnostics off. Search for ExpandedRetinue in the game's GameLogFull.txt, one directory above UnityModManager. The startup messages should report party patches, movement and teleport patches, and separate DynamicFormationGrid groups for Core, Auto, Editor, PC and Gamepad. If Core fails, stay within 12 total units including pets. If your editor is unavailable, avoid editing custom presets until support is restored. For a missed scene, keep the lines around the event before relaunching, the area, quest, party size, whether you skipped, and a screenshot if possible. No matching placement lines is useful information too.

## Remove

Finish combat, disable combat selection, return to six or fewer characters, forget the roster, and save in a new slot. Exit and remove only the ExpandedRetinue folder. To revert without saving changes, load your pre-mod save with the mod removed.

## Source build

With a .NET SDK installed, run the included build.ps1 from the source archive, passing -Game followed by the path to the folder containing WH40KRT.exe. Use -UMM for an alternate UnityModManager folder. The DLL is compiled against the local game and manager. The script writes the mod folder under package. Verify.cs is an offline test harness for the assembly hooks, roster rules and geometry. No game binaries are distributed.
