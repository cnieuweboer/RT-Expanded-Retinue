EXPANDED RETINUE  0.4.10
Codex  |  Warhammer 40,000 Rogue Trader  |  PC, single-player

Bring up to 24 characters on expeditions and choose who fights. The Rogue
Trader counts toward the limit. Pets follow their owners automatically.

NEW IN 0.4.10

Fix party pets getting stuck after a jump when the ground height
differs slightly from their teleport destination.

NEW IN 0.4.9

Keep the controller selector inside its frame and show the focused
portrait when opening it. Fix the missing left arrow on the HUD.

Refresh owner and pet links and number icons when the controller bar
reuses portrait slots. Extended diagnostics now report those links.
Keep combat portrait changes temporary even if reserve patches fail.

NEW IN 0.4.8

The five editable formations now use compact layouts when first created
or reset with more than six characters. Rows are at most five across.
Reset also fits the new layout in the editor. Existing saved layouts
stay intact until you reset that preset. Auto is unchanged.

NEW IN 0.4.7

The controller HUD hides combat reserves. During deployment tap L1/R1
or LB/RB to cycle across pages, including participating pets. The arrows
indicate more portraits on either side. The HUD refreshes as units arrive.

During exploration hold L2 or LT and use the D-pad to scroll through
portraits. Tap L1/R1 or LB/RB while holding the trigger to move the
focused portrait. Controller and mouse share the same saved order.
The bridge selector retains the game's grouping.

Combat portrait changes apply to scrolling and keyboard cycling for the
current battle only. Exploration order returns after combat or a reload.

Next and previous character shortcuts follow the reordered PC portrait
bar across pages. They skip pets during exploration to prevent jumps and
loops, and include selectable pets during deployment. Extended diagnostics
can trace individual keyboard selection requests.

Protect saved custom positions when the formation editor cannot identify
a character. Improve cleanup if applying combat reserve flags fails.
Reduce repeated reserve checks and log unexpected portrait and reserve
errors once per operation even with extended diagnostics disabled.
Existing settings and formation data need no conversion.

NEW IN 0.4.6

Random party effects such as Challenge Issued and Tactical Analyser skip
companions and pets held in reserve. Party-wide effects are unchanged.

NEW IN 0.4.5

Added an optional experimental setting under Exploration to play the
remaining eligible location banters in sequence. The original conversation
plays first. The setting is off by default and can be changed in game.

NEW IN 0.4.4

Removed four unused formation patches. Expanded movement, editor controls
and saved formation assignments remain unchanged.

NEW IN 0.4.3

A game update that breaks one formation editor can leave the other
editor and expanded slots working. The settings panel lists unavailable
formation features. A failed combat reserve patch no longer disables
the turn hooks used by cabin pet recovery.

NEW IN 0.4.2

Extended diagnostics default to off. Enable them under Troubleshooting
and restart the game to capture detailed logs, including Act 3 events.
Restart again after disabling them to unload the extra hooks.
Manual pet recovery still logs its results.

NEW IN 0.4.1

Pets use the game's normal following behaviour. Removed the manual pet
placement option. Existing custom character positions are retained.

NEW IN 0.4.0

Dynamic Formation Grid replaces the formation editor changes. Supports
mouse and gamepad, adaptive Auto rows and custom slots by character.
Disable the standalone Dynamic Formation Grid before starting the game.

Old saves have positions without identities. Check each custom preset
with your usual party before editing or saving. Save to a fresh slot.

NEW IN 0.3.32

Keep multiple Navigators when restoring a confirmed or previous party.
Automatic default parties still follow the game's single-Navigator rule.

NEW IN 0.3.31

Refresh hidden reserve companions' equipment after the fade to address
floating cloaks and back equipment, including on mid-combat reloads.

NEW IN 0.3.30

The Troubleshooting recovery button now checks all party pet types.
It logs pet states and recovery decisions to GameLogFull.txt even when
debug logging is off. Automatic recovery still covers cabin mastiffs only.

NEW IN 0.3.29

One toggle above Troubleshooting controls special handling for Lacerax,
The Lure and the cabin ambush. Turning it off restores ordinary mod
behavior in those encounters. Manual recovery remains available.

NEW IN 0.3.28

Restore missing Cyber-Mastiffs when companions return after the cabin
ambush. For existing saves, reveal the recovery button in Troubleshooting.

NEW IN 0.3.27

Keep extra companions inside the room when the first blast door closes
in The Lure. Requires cutscene positioning to be enabled.

NEW IN 0.3.26

Pets skip the chair animation and stay hidden during the dialogue
before the Lacerax fight when cutscene positioning is enabled.

NEW IN 0.3.25

The Lacerax show now handles spectator animations within the scene.
Removed the global animation action patch. No additional mods required.

NEW IN 0.3.24

The party size slider now goes up to 24 including the Rogue Trader.
Limits above 16 are experimental. Formations support up to 48 units
including pets. Modded companions have not been tested in-game.

NEW IN 0.3.23

The Lacerax show checks each standing spot behind the Rogue Trader
independently so a shifted grid lookup cannot move a row into the wall.

NEW IN 0.3.22

Extra companions stand behind the Rogue Trader during the Lacerax show
on the Feudal World. The six scripted seat assignments are unchanged.

NEW IN 0.3.21

Cutscene placement now measures height from the ground beneath each
marker. This helps scenes with raised markers such as the central
dialogue in the Survivor Camp. Elevator placement is unchanged.

NEW IN 0.3.20

The Movement slider now sets a maximum wait between characters ascending
stairs and ladders. It defaults to 1.00 second. Shorter waits stay short.
Choose 0.20 to 2.00 seconds or move fully right for Off. Other movement
checks can still delay a start. Descending is unchanged.

NEW IN 0.3.17

In the cabin ambush where the Rogue Trader starts alone, the quest-lock
override now includes scripted reinforcements and their pets as they
arrive. Your usual combat choices resume when you leave the encounter.

NEW IN 0.3.15

The Movement slider now explicitly mentions stairs. Timing is unchanged.

NEW IN 0.3.14

Movement now includes an option to normalize bird animations on ascent.
It defaults to on. Descending stays unchanged. Cutscenes shows spacing
in meters. The extended diagnostics setting is under Troubleshooting.

NEW IN 0.3.13

Introduced uphill spacing controls, superseded in 0.3.19.

NEW IN 0.3.12

The Psyber Raven and Cyber Eagle play their long entry and exit animations
in at most 0.75 seconds each when climbing or descending. Vertical flight
speed stays the same. No separate diagnostics mod is required.

NEW IN 0.3.11

Hidden combat reserves no longer occupy squares in the cursor grid.
The mod checks for renewed movement blockers and asks the game to
find a free tile if a reserve returns to an occupied square.

NEW IN 0.3.10

Returning reserves can now put away weapons drawn in a pre-battle
cutscene, such as the first rebel attack on Janus. The mod leaves
active combatants and companions under cutscene control alone.

NEW IN 0.3.9

Updated for Rogue Trader 1.7.2.2442. This build uses the updated movement
blocker method when hiding and restoring combat reserves. Keep 0.3.8
if you are still on the previous game build.

NEW IN 0.3.8

The PC portrait bar hides reserves and their pets in ground combat.
Quest-required participants stay visible. Your full exploration order
returns after combat. This follows the existing combat party setting.

NEW IN 0.3.7

Drag portraits into your preferred order, then save normally. The PC bar
restores the full order across areas and when loading that save. Older
saves have no custom order until you rearrange the portraits and save.
Party selection, formations and combat settings remain independent.

NEW IN 0.3.6

The PC portrait bar recalculates positions after scrolling, then checks
them once drag animations have finished. Search GameLogFull.txt for
"Portraits settled" to compare character positions.

NEW IN 0.3.5

Fixes portraits snapping back after dragging. The PC bar keeps your
order while scrolling with over 12 entries including pets. Search the
diagnostic log for "Portraits" to check slot assignments.

NEW IN 0.3.3

On recognized lifts, the cutscene fix now fits overlapping companions
between the first six positions. If space runs out, they may overlap.
Search GameLogFull.txt for "Platform PartyLiftUp" on ForgeWorld.

NEW IN 0.3.2

Recruitment now uses the chosen party limit for overflow and mandatory
recruit slots. Act 3 rescue and quest scripts are unchanged. Keep a save
before Act 3. For issues, search GameLogFull.txt for ExpandedRetinue and
look for Recruit and Act3 entries. Both use extended diagnostics.

INSTALL WITH MODFINDER RT

1. Close Rogue Trader and keep a separate save from before installation.
2. Disable More Party Slots RT and separate formation or party-limit mods.
3. Drag the downloaded ZIP directly into ModFinder RT. Do not unpack it first.
4. Confirm Expanded Retinue is enabled. Launch the game and open the mod's
   settings in Unity Mod Manager.

MANUAL INSTALL

Extract the ExpandedRetinue folder into
%USERPROFILE%\AppData\LocalLow\Owlcat Games\Warhammer 40000 Rogue Trader\UnityModManager

Info.json and ExpandedRetinue.dll should sit directly inside ExpandedRetinue.
If updating manually, keep your Settings.xml.

GETTING STARTED

The default party limit is 12. Set the slider anywhere from 6 to 24.
Confirm your group at the usual party selection screen. The mod remembers
eligible companions for the next selection, with required characters first.

To field a smaller combat team, open Combat party during ground exploration.
Enable Choose combat participants for this save, then uncheck companions
who should sit out. Save the game to keep your choices. The Rogue Trader
always fights. Reserves and their pets return automatically after combat.

Quest-locked companions participate by default, even when unchecked. You
can disable this override. Requirements shown only in the party picker can
persist until the next confirmed selection or return to the ship. For a
scripted fight, include any companion the quest needs.

FORMATIONS AND CUTSCENES

Custom formations gain positions as needed. Auto balances long rows.
The grid supports 48 positions. Groups above 20 total units
have limited testing. Keep a separate save before trying large groups.

Cutscene spacing and combat reserves are experimental. Some scenes may
still overlap. Scripted battles, passive effects and mid-combat reloads
may behave unexpectedly. You can disable these features independently.

TROUBLESHOOTING AND REMOVAL

If the wrong group is preselected, use Forget roster in current game under
Troubleshooting. This leaves your active party and combat choices intact.
For diagnostics, search GameLogFull.txt for ExpandedRetinue in the game's
LocalLow folder. Include the area, quest, party size and relevant log lines
when reporting an issue.

Before removing the mod, finish combat, disable combat selection, reduce
the active party to six or fewer and save in a new slot. Close the game.
Uninstall through ModFinder RT or remove the ExpandedRetinue folder.
Keep your pre-mod save as a fallback.
