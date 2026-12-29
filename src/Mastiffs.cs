using System;
using System.Linq;

using Kingmaker;
using Kingmaker.Enums;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.GameModes;
using Kingmaker.UnitLogic.Parts;
using UnityEngine;
using Entry=UnityModManagerNet.UnityModManager.ModEntry;


namespace ExpandedRetinue
{
    internal static class Mastiffs
    {
        static Recovery gate;
        static object cabin;
        static float deadline;

        // Arm only from a real turn-based encounter, including a mid-fight load.
        internal static void ObserveCombat(Game game)
        {
            try
            {
                if(!Main.S.SpecialCutscenes || !Main.Mod.Active || game?.LoadedAreaState==null ||
                   ReferenceEquals(cabin,game.LoadedAreaState) ||
                   !Combat.ScriptedReinforcements(game.CurrentlyLoadedArea?.AssetGuid)) return;
                cabin=game.LoadedAreaState;
                gate=new Recovery();
                deadline=0;
                Main.Trace("Cabin combat observed. Waiting for the party to return.");
            }
            catch(Exception e) { Warn(Main.Mod,e); }
        }

        internal static void Disarm()
        {
            cabin=null;
            gate=null;
        }
        static float next;
        static bool warned;
        static ManualRun manual;
        static bool showRestore;

        // Hiding the controls must not cancel recovery already requested by the player.
        internal static void HideRestore() => showRestore=false;
        static string status="";

        sealed class ManualRun
        {
            internal readonly Recovery Pets=new Recovery();
            internal readonly object Area;
            internal readonly float Deadline=Time.realtimeSinceStartup+15f;
            internal bool Scan=true;
            internal int Pending,Verified,Skipped,Failed,Present;
            internal ManualRun(object area) { Area=area; }
        }

        internal static void Reset()
        {
            Disarm();
            manual=null;
            status="";
            HideRestore();
            next=0;
        }
        static bool Exploring(Game game)
        {
            return game?.LoadedAreaState!=null && game.CurrentlyLoadedArea!=null &&
                !Combat.HasReserves && game.CurrentMode==GameModeType.Default && game.Player?.MainCharacterEntity!=null &&
                !game.Player.IsInCombat && game.TurnController!=null &&
                !game.TurnController.InCombat && !game.TurnController.TurnBasedModeActive;
        }

        internal static void DrawRecovery(Entry entry)
        {
            if(!entry.Active) return;
            if(manual==null)
                showRestore=GUILayout.Toggle(showRestore,"Show pet recovery button");
            if(showRestore && manual==null)
            {
                GUILayout.Label("Checks all active party pets and logs their state in GameLogFull.txt.");
                GUILayout.Label("Save first. Use during normal exploration only when pets should be following their owners.");
                if(GUILayout.Button("Restore missing pets",GUILayout.Width(320)))
                {
                    HideRestore();
                    var game=Game.Instance;
                    entry.Logger.Log($"[PetRecovery] requested area={game?.CurrentlyLoadedArea?.AssetGuid} mode={game?.CurrentMode} combat={game?.Player?.IsInCombat} turnBased={game?.TurnController?.TurnBasedModeActive} reserves={Combat.HasReserves}");
                    if(!Exploring(game)) Finish(entry,"Return to normal exploration outside combat and try again.");
                    else
                    {
                        manual=new ManualRun(game.LoadedAreaState);
                        status="Checking the active party. Close the menu and let the game run.";
                    }
                }
            }
            if(status.Length>0) GUILayout.Label(status);
        }

        static void Finish(Entry entry,string message)
        {
            status=message;
            manual=null;
            entry.Logger.Log("[PetRecovery] "+message);
        }

        internal static void Update(Entry entry,float dt)
        {
            if(manual==null && gate==null) return;
            if(!entry.Active)
            {
                Reset();
                return;
            }
            float now=UnityEngine.Time.realtimeSinceStartup;
            if(now<next) return;
            next=now+0.2f;
            try
            {
                var game=Game.Instance;
                if(gate!=null && (!Main.S.SpecialCutscenes || !ReferenceEquals(cabin,game?.LoadedAreaState) ||
                    !Combat.ScriptedReinforcements(game?.CurrentlyLoadedArea?.AssetGuid))) Disarm();
                if(manual!=null)
                {
                    if(!Exploring(game) || !ReferenceEquals(manual.Area,game.LoadedAreaState))
                        Finish(entry,"Recovery stopped because the area or game mode changed.");
                    else if(now>=manual.Deadline)
                    {
                        Snapshot(entry,game,"timeout");
                        Finish(entry,"Recovery timed out. Check the party before trying again.");
                    }
                    else
                    {
                        if(manual.Scan) Snapshot(entry,game,"before");
                        ProcessParty(entry,game,now,manual);
                        manual.Scan=false;
                        if(manual.Pending==0)
                        {
                            if(manual.Verified+manual.Failed>0) Snapshot(entry,game,"after");
                            Finish(entry,$"Reactivated {manual.Verified}. Already present {manual.Present}. Skipped {manual.Skipped}. Failed {manual.Failed}.");
                        }
                        return;
                    }
                }
                if(gate==null) return;
                // Allow a late activation to finish placement and verification.
                if(deadline>0 && now>=deadline && (!gate.HasPending || now>=deadline+5f))
                {
                    if(gate.HasPending) entry.Logger.Log("Cabin recovery timed out before placement or verification.");
                    Disarm();
                    return;
                }
                if(!Exploring(game)) return;
                // Start the bounded window on return to exploration, after reserve cleanup.
                if(deadline==0) deadline=now+20f;
                ProcessParty(entry,game,now,null);
            }
            catch(Exception e)
            {
                if(manual!=null) Finish(entry,"Recovery interrupted. Check the game log.");
                Warn(entry,e);
            }
        }

        // Capture every owner before any activation can change the roster. A visible
        // view is evidence about the view, not proof that its model renders.
        static void Snapshot(Entry entry,Game game,string phase)
        {
            foreach(var owner in game.Player.Party.ToArray())
            {
                if(owner==null || owner.IsDisposed) continue;
                try
                {
                    var part=owner.GetOptional<UnitPartPetOwner>();
                    string line=$"[PetRecovery] {phase} owner={owner.Blueprint?.name}/{owner.UniqueId}";
                    if(part==null) { entry.Logger.Log(line+" no pet controller"); continue; }
                    var pet=part.PetUnit;
                    line+=$" type={(part.PetBlueprint==null ? "unknown" : part.PetType.ToString())} hasRef={part.HasPet} enabled={part.PetIsInGame?.ToString() ?? "unset"} following={part.IsPetFollowing} shouldUnhide={part.ShouldUnhidePet}"+
                        $" ownerInGame={owner.IsInGame} ownerDead={owner.IsDead} ownerDetached={owner.IsDetached} ownerBusy={Busy(owner)} idle={Idle(owner)} ownerNode={owner.CurrentUnwalkableNode!=null}";
                    if(pet==null || pet.IsDisposed) { entry.Logger.Log(line+" pet missing or disposed"); continue; }
                    line+=$" pet={pet.Blueprint?.name}/{pet.UniqueId} paired={pet.Master==owner} inGame={pet.IsInGame} dead={pet.IsDead} detached={pet.IsDetached} busy={Busy(pet)} hidden={pet.Features.Hidden.Count}"+
                        $" agent={pet.MaybeMovementAgent!=null} hasView={pet.View!=null} visible={pet.View?.IsVisible} active={pet.View?.gameObject.activeInHierarchy} inRoster={game.SelectionCharacter?.ActualGroup?.Contains(pet)}"+
                        $" distance={(pet.Position-owner.Position).magnitude:F1}m";
                    entry.Logger.Log(line);
                }
                catch(Exception e) { entry.Logger.Error($"[PetRecovery] {phase} snapshot incomplete for {owner.UniqueId}: {e}"); }
            }
        }

        static bool Busy(BaseUnitEntity unit) => unit.IsInCombat || unit.CutsceneControlledUnit?.GetCurrentlyActive()!=null;
        static bool Idle(BaseUnitEntity owner) => owner.GetOptional<UnitPartNotMoveTrigger>()?.Triggered==true;

        static void ProcessParty(Entry entry,Game game,float now,ManualRun run)
        {
            var trader=game.Player.MainCharacterEntity;
            if(trader==null) return;
            bool refresh=false;
            foreach(var unit in game.Player.Party.ToArray())
            {
                if(unit==null || unit.IsDisposed || (run==null && !unit.IsInGame)) continue;
                // Only the automatic ambush fix excludes the Rogue Trader.
                if(run==null && unit==trader) continue;
                try { refresh |= Recover(entry,game,unit,now,run); }
                catch(Exception e)
                {
                    if(run!=null && run.Scan) run.Failed++;
                    if(run!=null && run.Scan) entry.Logger.Error($"[PetRecovery] owner={unit.UniqueId} failed: {e}");
                    else Warn(entry,e);
                }
            }
            if(refresh) game.SelectionCharacter?.HandleCompanionActivated();
        }

        static void Warn(Entry entry,Exception e)
        {
            if(!warned) entry.Logger.Error("Cabin check failed. "+e);
            warned=true;
        }

        static bool Recover(Entry entry,Game game,BaseUnitEntity unit,float now,ManualRun run)
        {
            var part=unit.GetOptional<UnitPartPetOwner>();
            if(part==null) return false;
            if(run==null && (part.PetBlueprint==null || part.PetType!=PetType.Mastiff)) return false;
            var follower=part.PetUnit;
            bool Skip(string reason)
            {
                if(run!=null && run.Scan)
                {
                    run.Skipped++;
                    entry.Logger.Log($"[PetRecovery] owner={unit.UniqueId} skipped: {reason}");
                }
                return false;
            }
            if(part.PetBlueprint==null) return Skip("no pet blueprint");
            if(follower==null || follower.IsDisposed || string.IsNullOrEmpty(follower.UniqueId))
                return Skip("no existing pet entity");
            if(!unit.IsInGame || unit.IsDead || follower.IsDead || unit.IsDetached || follower.IsDetached)
                return Skip("absent owner or dead/detached pair");
            // Only the first manual tick may select a new candidate.
            var recovery=run?.Pets ?? gate;
            bool scan=run!=null ? run.Scan : now<deadline;
            var pet=scan ? recovery.ForPet(follower.UniqueId) : recovery.Pending(follower.UniqueId);
            if(pet==null) return false;
            if(run!=null && run.Scan)
            {
                if(follower.Master!=unit) return Skip("owner mismatch");
                if(Busy(unit) || Busy(follower)) return Skip("combat or cutscene control");
                if(!part.IsPetFollowing) return Skip("not following");
                if(Idle(unit)) return Skip("owner idle animation");
                if(follower.Features.Hidden.Count>0) return Skip("hidden by an active effect");
                if(follower.IsInGame)
                {
                    run.Present++;
                    entry.Logger.Log($"[PetRecovery] owner={unit.UniqueId} already in game, unchanged");
                    return false;
                }
                if(unit.CurrentUnwalkableNode==null) return Skip("owner has no placement node");
            }
            var step=pet.Next(follower.Master==unit,part.IsPetFollowing,part.PetIsInGame,follower.IsInGame,
                Idle(unit),Busy(unit) || Busy(follower),unit.CurrentUnwalkableNode!=null,
                follower.MaybeMovementAgent!=null,now,run!=null);
            if(step==Step.Wait) return Skip("not eligible");
            string label=(run==null ? "" : "[PetRecovery] ")+$"{unit.Blueprint?.name} / {follower.Blueprint?.name} ({follower.UniqueId})";
            switch(step)
            {
                case Step.Done:
                    if(run!=null) run.Present++;
                    pet.Finish();
                    if(Main.S.DebugLog) Main.Trace(label+" already active. No change.");
                    break;
                case Step.Activate:
                    var previous=part.PetIsInGame;
                    part.PetIsInGame=true;
                    try { part.SyncPetInGameToOwner(); }
                    finally { if(!follower.IsInGame) part.PetIsInGame=previous; }
                    if(!follower.IsInGame)
                    {
                        pet.Finish();
                        if(run!=null) run.Failed++;
                        entry.Logger.Error(label+" activation failed. Restored the previous flag.");
                        break;
                    }
                    pet.Activated();
                    if(run!=null) run.Pending++;
                    follower.View?.UnFade();
                    entry.Logger.Log(label+" activated. Waiting for the movement agent.");
                    break;
                case Step.Place:
                    part.PlacePet();
                    follower.View?.UnFade();
                    follower.View?.UpdateViewActive();
                    pet.Placed(now);
                    entry.Logger.Log(label+" placed. Requesting portrait roster refresh.");
                    return true;
                case Step.Verify:
                    pet.Finish();
                    if(run!=null)
                    {
                        run.Pending--;
                        if(part.PetIsInGame==true && follower.IsInGame && part.IsPetFollowing) run.Verified++;
                        else run.Failed++;
                    }
                    var group=game.SelectionCharacter?.ActualGroup;
                    entry.Logger.Log($"{label} recovery check: enabled={part.PetIsInGame} inGame={follower.IsInGame} following={part.IsPetFollowing} visible={follower.View?.IsVisible} active={follower.View?.gameObject.activeInHierarchy} inRoster={group?.Contains(follower)} rosterCount={group?.Count} distance={(follower.Position-unit.Position).magnitude:F1} m.");
                    break;
            }
            return false;
        }
    }

    internal sealed class Recovery
    {
        readonly System.Collections.Generic.Dictionary<string,PetRecovery> pets=
            new System.Collections.Generic.Dictionary<string,PetRecovery>();

        internal PetRecovery ForPet(string id)
        {
            if(!pets.TryGetValue(id,out var pet)) pets.Add(id,pet=new PetRecovery());
            return pet;
        }

        internal PetRecovery Pending(string id) =>
            pets.TryGetValue(id,out var pet) && pet.Pending ? pet : null;
        internal bool HasPending => pets.Values.Any(p=>p.Pending);
    }

    internal enum Step { Wait, Activate, Place, Verify, Done }

    internal sealed class PetRecovery
    {
        Step phase;
        float checkAt;
        internal bool Pending => phase==Step.Place || phase==Step.Verify;
        internal Step Next(bool paired,bool following,bool? enabled,bool present,bool idle,
            bool busy,bool hasNode,bool hasAgent,float now,bool manual=false)
        {
            if(phase==Step.Done || !paired || busy) return Step.Wait;
            if(phase==Step.Verify) return now>=checkAt ? Step.Verify : Step.Wait;
            if(!following || idle) return Step.Wait;
            if(phase==Step.Place)
                return enabled==true && present && hasNode && hasAgent ? Step.Place : Step.Wait;
            if(enabled==true && present) return Step.Done;
            return (manual || enabled==false) && !present && hasNode ? Step.Activate : Step.Wait;
        }
        internal void Activated() => phase=Step.Place;
        internal void Placed(float now) { phase=Step.Verify; checkAt=now+0.75f; }
        internal void Finish() => phase=Step.Done;
    }
}
