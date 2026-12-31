# Expanded Retinue 0.4.10 compatibility notes

For Rogue Trader PC 1.7.2.2639, single-player. This lists the Harmony targets in the distributed build. Two mods can patch the same method successfully. The main risks are competing party limits, replacing the same method body, or writing different values to the same formation or portrait order.

## For players

- Use one party-size mod and one formation implementation. Expanded Retinue includes both. Disable overlapping features in other mods when investigating a problem.
- A character held in reserve stays in the exploration party. Mods that pick targets directly from that roster can still see them. A larger roster alone does not mean everyone is fighting.
- The optional location banter feature worked alongside Banters Diversity 1.6 in Deadly Gardens. This was a specific test, not a guarantee for every dialogue mod.
- If reporting a conflict, include the game and mod versions, the encounter, your active and reserve characters, and what happened. Copy GameLogFull.txt and Player.log before restarting. For a repeatable issue, enable extended diagnostics and restart before reproducing it.

## Party selection and recruitment

| Harmony targets | Why |
|---|---|
| `GroupChangerCommonVM` eight-argument constructor, `GroupChangerVM.CanMoveCharacterFromRemoteToParty` | Transpilers adjust the picker limit and restore eligible selections. Other transpilers changing the same limit checks may interfere. |
| `GroupChangerVM.HandleAcceptChangeGroup` (explicit interface implementation) | Two prefixes remember the confirmed roster and capture quest-required companions for combat. |
| `Recruit.RunAction`, `Recruit.ShowPartyInterface` | Transpilers apply the configured limit when recruiting or opening the picker during recruitment. |

## Combat and targeting

| Harmony targets | Why |
|---|---|
| `TurnController.EnterTb`, `Tick`, `ExitTb`, `OnAreaBeginUnloading`, `OnAreaDidLoad` | Manage combat transitions, portrait refresh, reserve release and cabin pet recovery. Combat exit clears temporary portrait edits independently of reserve patch availability. |
| `UnitCombatJoinController.CanJoinCombat`, `ShouldStartCombat`, `PartUnitCombatState.JoinCombat` | Keep reserved companions and their pets from triggering or joining fights. Quest overrides can keep a companion active. |
| `CustomGridNodeController.GetUnitNodes` | Return an empty footprint for held noncombatants so their tiles remain usable. |
| `ContextActionOnAllUnitsInCombat.FilterTargetsByStat` | Before stat comparison and the random draw, remove held units from the temporary candidate list when both `OnlyParty` and `ActionsOnRandomTarget` are true. This covers Challenge Issued, At Gunpoint and Tactical Analyser. It leaves group effects, cleanup and ordinary AI targeting alone. |

**For AI and ability authors** Check the native `IsIgnoredByCombat` flag when building combat target lists directly from the party. Expanded Retinue also sets `IsUntargetable` and `Hidden` while holding a unit. The mod does not replace the party getters. The random filter also applies to modded actions using the same two flags. Tactical Analyser passed repeated live tests. The Vigil Castle fight still needs live verification.

## Portrait bar

| Harmony targets | Why |
|---|---|
| `PartyPCView.BindViewImplementation`, `HandleSwitchPartyCharacters` | Restore portrait order and synchronize visible slots after swaps. Combat reordering stays in memory until combat ends or the area unloads. |
| `PartyCharacterPCView.OnBeginDrag`, `OnEndDrag`, `PartyCharacterVM.HandleUnitClick` | Track dragging and keep clicks associated with the displayed unit. |
| `PartyVM.StartIndex` setter, `PartyVM.SelectShiftedCharacter` | Transpilers make scrolling and keyboard selection use the visible roster. Keyboard cycling skips pets outside deployment and applies the saved portrait order before the game's selection checks. Pet portraits remain on the bar. The setter synchronizes the layout and refreshes owner and pet references and number icons on the PC and controller HUD. |
| `PartyConsoleView.BindViewImplementation`, `UpdatePartySizeAndLayout` | Identify the controller HUD for the shared reserve filter, keep the selected unit on screen and align page arrows with the outer portraits. |
| `PartyVM.SetGroup`, `GetNeighbour` | Refresh the bound controller HUD after roster updates. During deployment, choose an eligible unit across the filtered roster and return its portrait for the native click. |
| `PartyVM.UpdateConsoleGroup` | Transpiler supplies the saved order to the field selector without changing the game's party list or hub grouping. |
| `PartySelectorConsoleView.MoveCharacter` | In exploration, move the focused portrait across the full selector and save the shared order instead of queuing the page-based native swap. |
| `PartySelectorConsoleView.OnFocusChanged`, `DestroyViewImplementation` | Shift grid padding and apply a RectMask2D to keep whole portraits within the selector frame, including the initial focus. Restore padding and disable the mask on close. Leave existing third-party masks alone. |

## Formations

| Harmony targets | Why |
|---|---|
| `PartyAutoFormationHelper.Setup` | Compact automatic formations for larger groups. |
| `PartyFormationManager.SureCustomFormation`, `ResetCustomFormation`, `Player.OnPreSave` | Generate compact positions on creation or reset of the five standard editable presets for larger parties. Expand storage, reset only the selected mapping and save positions by character. Mods replacing defaults on these same blueprints can compete for the initial positions. |
| `PartyFormationCustom.GetOffset`, `SetOffset`, `BlueprintPartyFormation.GetOffset` | Read and write custom positions and provide offsets beyond the built-in preset slots. Skip managed edits if the character slot cannot be verified. |
| `FormationCharacterBaseView.SetupPosition`, `DestroyViewImplementation`, `FormationVM.CurrentFormationChanged`, `OnFormationSelectedEntityChange` | Display scaled positions and preserve edits across formation changes. |
| `FormationPCView.BindViewImplementation`, `DestroyViewImplementation`, `FormationCharacterDragComponent.OnDrag` | Manage PC zoom controls, grid scaling and drag coordinates. |
| `FormationConsoleView.BindViewImplementation`, `DestroyViewImplementation`, `FormationCharacterConsoleView.GetPosition`, `MoveCharacter` | Keep gamepad navigation and position edits aligned with the scaled grid. |

## Movement and cutscenes

| Harmony targets | Why |
|---|---|
| `FollowersFormationController.TickOnUnit` (prefix) | Retire a party pet's stale teleport after a stable, height-only landing mismatch. Requests a native refresh without moving the pet or clearing other followers' orders. |
| `WarhammerNodeLink.CanStartTraverse`, `WarhammerNodeLinkTraverser.AllowOtherToUseLink` getter | Limit the delay before the next climber can ascend. Descent timing stays native. |
| `UnitAnimationActionTraverseNodeLink.OnStart`, `StartClip` | Adjust bird ascent playback per traversal without editing shared animation clips. |
| `CommandTranslocateParty.Distribute`, `CommandTranslocateParty.OnRun`, `CommandMoveParty.OnRun` and the generated per-unit callback inside each `OnRun` | Track the scene and adjust overlapping destinations, including platform boarding. Transpilers modify distribution and the callbacks. |

**Scene-specific handling** The optional workarounds cover the Lacerax banquet, the first closing door in The Lure and Cyber-Mastiff recovery after the cabin ambush. Lacerax also uses dialogue events and an on-demand in-memory edit to `CommandAction` asset `56c23fb8dd324b7f9932ad2dd5dd29b7`. Mods replacing that seating branch may overlap. The mod does not globally patch chair animations or edit pet idle blueprints.

## Optional hooks

**Location banters** These hooks install when the experimental setting is first enabled. Switching it off cancels the queue. Restart with it off to leave the hooks unloaded.

- `ShowBanter.RunAction` and `ListBarkBanterEvaluator.GetWeightedBarkBanters` capture eligible location choices while preserving the original first selection.
- `BarkBanterController.HandleBarkBanter` and `Tick` track playback and schedule remaining eligible conversations. Generic banters are outside the queue.

**Extended diagnostics** Disabled by default. Restart after changing the setting. The following diagnostic groups log events. Turning them off leaves the gameplay patches on shared methods in place.

- `PartyVM.SelectShiftedCharacter` and `SelectionManagerPC.SelectUnit` trace keyboard requests, the two lists around the native selection filter, pet redirects and the resulting selection. A separate diagnostic transpiler observes the lists without changing them.
- `PartyVM.SelectNeighbour` traces controller requests and selection immediately and one frame later. The controller HUD also logs page contents, arrow placement and eligible target indices in extended mode.
- `PartyCharacterPCView.SetSelected` tracks portrait highlighting.
- `Player.AddCompanion`, `RemoveCompanionInternal`, `Recruit.RunAction` and `Recruit.ShowPartyInterface` trace roster changes and recruitment.
- `EtudesSystem.StartEtudeInternal`, `InternalMarkCompleted`, `UnstartEtude`, `HandleQuestObjectiveStarted`, `HandleQuestObjectiveBecameVisible`, `HandleQuestObjectiveCompleted`, `HandleQuestObjectiveFailed` and `TurnController.OnAreaDidLoad` trace relevant story and objective changes during companion recovery.
