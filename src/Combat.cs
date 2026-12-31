using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Code.UI.MVVM.VM.GroupChanger;
using Kingmaker.Controllers;
using Kingmaker.Controllers.Combat;
using Kingmaker.Controllers.TurnBased;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Pathfinding;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Mechanics.Actions;
using Kingmaker.UnitLogic.Parts;
using Kingmaker.Utility.CountingGuard;
using Kingmaker.View.Equipment;
using UnityEngine;

namespace ExpandedRetinue
{
    internal static class Combat
    {
        const string Key="ExpandedRetinue.Combat.v1";
        const string RequiredKey="ExpandedRetinue.Required.v1";
        const string OverrideKey="ExpandedRetinue.IgnoreLocks.v1";
        static bool turnsReady, reservesReady, busy, unloading;
        static string previous, leader;
        static readonly HashSet<string> reserves=new HashSet<string>(StringComparer.Ordinal);
        static readonly Dictionary<BaseUnitEntity,Hold> held=new Dictionary<BaseUnitEntity,Hold>();
        // The bar follows actual holds, including quest overrides and pets.
        internal static bool HasReserves => !unloading && held.Count!=0;
        // A deployment drag is temporary even when the entire party fights.
        internal static bool InPortraitCombat => HasReserves || Game.Instance?.TurnController?.TurnBasedModeActive==true;
        // Without exit/area cleanup we cannot safely retain a temporary order.
        internal static bool CanEditOrder(bool combat) => !unloading && (!combat || turnsReady);
        internal static bool IsHeld(BaseUnitEntity unit) => unit!=null && held.ContainsKey(unit);
        static readonly List<BaseUnitEntity> release=new List<BaseUnitEntity>();

        internal static void Install()
        {
            // Cabin recovery and queued portrait refreshes share the turn lifecycle.
            // Neither requires the reserve admission, quest or occupancy hooks.
            turnsReady=Main.TryGroup("expandedretinue.turns",Turns,Main.Mod.Logger.Log,Main.Mod.Logger.Error);
            reservesReady=turnsReady && Main.TryGroup("expandedretinue.combat",Reserves,Main.Mod.Logger.Log,Main.Mod.Logger.Error);
            if(reservesReady)
                Main.TryGroup("expandedretinue.randomtargets",
                    h=>Add(h,typeof(ContextActionOnAllUnitsInCombat),"FilterTargetsByStat",nameof(FilterRandomParty)),
                    Main.Mod.Logger.Log,Main.Mod.Logger.Error);
        }
        // RunAction passes its private candidate copy here even with StatFilter.None.
        // Keep the native stat comparison, empty-list handling and single random draw.
        static void FilterRandomParty(ContextActionOnAllUnitsInCombat __instance,List<BaseUnitEntity> __0)
        {
            if(__instance.OnlyParty && __instance.ActionsOnRandomTarget && HasReserves)
                __0.RemoveAll(IsHeld);
        }
        static void Add(Harmony h,Type t,string method,string hook,bool after=false)
        {
            var target=AccessTools.DeclaredMethod(t,method) ?? throw new MissingMethodException(t.Name,method);
            var patch=new HarmonyMethod(typeof(Combat),hook);
            if(after) h.Patch(target,postfix:patch); else h.Patch(target,prefix:patch);
        }
        static void Turns(Harmony h)
        {
            Add(h,typeof(TurnController),"EnterTb",nameof(Enter));
            Add(h,typeof(TurnController),"ExitTb",nameof(Exit),true);
            Add(h,typeof(TurnController),"OnAreaBeginUnloading",nameof(Unload));
            Add(h,typeof(TurnController),"OnAreaDidLoad",nameof(Loaded),true);
            Add(h,typeof(TurnController),"Tick",nameof(Tick));
        }
        static void Reserves(Harmony h)
        {
            Add(h,typeof(UnitCombatJoinController),"CanJoinCombat",nameof(Eligible),true);
            Add(h,typeof(UnitCombatJoinController),"ShouldStartCombat",nameof(Detect),true);
            Add(h,typeof(PartUnitCombatState),"JoinCombat",nameof(Join));
            Add(h,typeof(CustomGridNodeController),"GetUnitNodes",nameof(ReserveNodes));
            var accepted=AccessTools.GetDeclaredMethods(typeof(GroupChangerVM)).Single(m=>m.Name.EndsWith(".HandleAcceptChangeGroup"));
            h.Patch(accepted,prefix:new HarmonyMethod(typeof(Combat),nameof(CaptureRequired)));
        }

        // Only explicit exclusions are stored. Unknown companions and guests default to normal play.
        internal static bool Read(string data,HashSet<string> ids,out string rt)
        {
            ids.Clear();
            rt=null;
            if(string.IsNullOrEmpty(data)) return false;
            var parts=data.Split(new[]{'\n'});
            if(parts.Length<2 || string.IsNullOrEmpty(parts[1])) return false;
            rt=parts[1];
            foreach(string id in parts.Skip(2))
                if(!string.IsNullOrEmpty(id)) ids.Add(id);
            return parts[0]=="on";
        }
        internal static string Encode(bool enabled,HashSet<string> ids,string rt) =>
            (enabled?"on\n":"off\n")+rt+"\n"+string.Join("\n",ids.OrderBy(x=>x,StringComparer.Ordinal));
        static bool Enabled(Player p)
        {
            if(p==null || p.Settings?.List==null || !p.Settings.List.TryGetValue(Key,out var obj) || !(obj is string s))
            {
                if(previous!=null || reserves.Count!=0) { previous=leader=null; reserves.Clear(); }
                return false;
            }
            if(previous!=s) { previous=s; return Read(s,reserves,out leader); }
            return leader!=null && s.StartsWith("on\n",StringComparison.Ordinal);
        }
        static bool Normal(Player p)
        {
            if(p==null || Game.Instance.LoadedAreaState==null || Game.Instance.IsSpaceCombat || p.CapitalPartyMode) return false;
            var rt=p.MainCharacterOriginalEntity;
            return rt!=null && (leader==null || leader==rt.UniqueId) && rt==p.MainCharacterEntity && rt.IsInGame && p.Party.Contains(rt);
        }
        static bool Member(Player p,BaseUnitEntity u,List<BaseUnitEntity> party) => u!=null && !u.IsPet && u!=p.MainCharacterEntity &&
            u.GetCompanionState()==CompanionState.InParty && party.Contains(u);
        // The picker has a separate required list which is discarded when it closes.
        // Never cache dynamic PartPartyLock flags here. Those must follow quest unlocks immediately.
        static void CaptureRequired(GroupChangerVM __instance,List<BlueprintUnit> ___RequiredUnits)
        {
            if(!(__instance is GroupChangerCommonVM)) return;
            try
            {
                var settings=Game.Instance.Player.Settings.List;
                var ids=__instance.PartyCharacterRef.Where(r=>r.Entity is BaseUnitEntity u &&
                    !u.IsPet && ___RequiredUnits.Contains(u.Blueprint)).Select(r=>r.Id).Distinct().ToArray();
                if(ids.Length==0) settings.Remove(RequiredKey);
                else settings[RequiredKey]="\n"+string.Join("\n",ids)+"\n";
                if(Main.S.DebugLog) Main.Trace("Party picker required "+ids.Length+" characters.");
            }
            catch(Exception e) { Main.ReportOnce("Combat required roster capture",e); }
        }
        static bool Override(Player p) => !p.Settings.List.ContainsKey(OverrideKey);
        // RE_Unique_SoloStart repeatedly rebuilds the party in Run2Help.
        // Check the live area on each query, including after a mid-fight load.
        // Never add these temporary reinforcements to the saved picker list.
        internal static bool ScriptedReinforcements(string areaId) =>
            Main.S.SpecialCutscenes && string.Equals(areaId,"a202470659314ddaa19acbab848e675a",StringComparison.OrdinalIgnoreCase);
        static bool Required(Player p,BaseUnitEntity owner)
        {
            if(ScriptedReinforcements(Game.Instance?.CurrentlyLoadedArea?.AssetGuid)) return true;
            if(PartPartyLock.IsLocked(owner) || owner.Blueprint.GetComponent<LockedCompanionComponent>()!=null) return true;
            p.Settings.List.TryGetValue(RequiredKey,out var value);
            return InRequiredList(value as string,owner.UniqueId);
        }
        // Cache only the picker's serialized IDs. Identical strings in two saves
        // describe the same set. Live locks and the cabin override stay dynamic.
        static string requiredRoster;
        static readonly HashSet<string> requiredIds=new HashSet<string>(StringComparer.Ordinal);
        internal static bool InRequiredList(string roster,string id)
        {
            if(roster!=requiredRoster)
            {
                requiredIds.Clear();
                if(roster!=null)
                {
                    var lines=roster.Split(new[]{'\n'});
                    // Only accept complete newline-delimited IDs, as before.
                    for(int i=1;i<lines.Length-1;i++)
                        if(lines[i].Length!=0) requiredIds.Add(lines[i]);
                }
                requiredRoster=roster;
            }
            return !string.IsNullOrEmpty(id) && requiredIds.Contains(id);
        }
        internal static bool SelectedReserve(HashSet<string> ids,string unit,string master,bool pet)
            => ids.Contains(pet?master:unit);
        internal static bool Excluded(bool member,bool respectLocks,bool required)
            => member && !(respectLocks && required);
        static bool Reserved(Player p,BaseUnitEntity unit,List<BaseUnitEntity> party,bool respect)
        {
            if(unit==null || reserves.Count==0) return false;
            var owner=unit.IsPet?unit.Master:unit;
            if(owner==null || !SelectedReserve(reserves,unit.UniqueId,owner.UniqueId,unit.IsPet)) return false;
            // Admission hooks run for unrelated units too. Check the ID first.
            // Sync supplies its already validated party and override setting.
            if(party==null)
            {
                if(!Normal(p)) return false;
                party=p.Party;
                respect=Override(p);
            }
            bool member=Member(p,owner,party);
            return Excluded(member,respect,member && respect && Required(p,owner));
        }
        static bool Block(BaseUnitEntity unit)
        {
            if(!reservesReady || unloading || unit==null) return false;
            try
            {
                var p=Game.Instance?.Player;
                return Enabled(p) && Reserved(p,unit,null,false);
            }
            catch(Exception e) { Main.ReportOnce("Combat eligibility",e); return false; }
        }
        static void Eligible(BaseUnitEntity __0,ref bool __result)
        {
            if(__result && Block(__0)) __result=false;
        }
        static void Detect(BaseUnitEntity __0,BaseUnitEntity __1,ref bool __result)
        {
            if(__result && (Block(__0)||Block(__1))) __result=false;
        }
        static bool Join(PartUnitCombatState __instance) => !Block(__instance.Owner);

        // The cursor's grid cache uses physical footprints for noncombatants,
        // independently of the movement agent's pathfinding blocker.
        static bool ReserveNodes(BaseUnitEntity __0,ref NodeList __result)
        {
            if(!HasReserves || __0==null || !held.TryGetValue(__0,out var state) || __0.IsInCombat) return true;
            __result=NodeList.Empty;
            if(!state.GridSkipped && Main.S.DebugLog)
            {
                state.GridSkipped=true;
                Main.Trace($"Reserve grid: excluded {__0.CharacterName} at {__0.Position}, blocking={__0.MovementAgent?.Blocker?.IsBlocking}.");
            }
            return false;
        }

        // A reserve misses LeaveCombat. Only clear a single persistent weapon pose
        // carried into the battle, never decrement the real combat counter.
        internal static bool ShouldSheathe(bool enteredDrawn,bool stillDrawn,bool fighting,bool scripted,int requests)
            => enteredDrawn && stillDrawn && !fighting && !scripted && requests==1;

        // A view can arrive after the hold (loading a combat save), or be replaced.
        // Force() during a dissolve can enable renderers, so wait out the native fade.
        internal sealed class ReserveRefresh
        {
            object target;
            float due;
            bool requested;
            internal bool Track(object hiddenView)
            {
                if(ReferenceEquals(target,hiddenView)) return false;
                target=hiddenView;
                requested=false;
                due=float.PositiveInfinity;
                return target!=null;
            }
            internal void Schedule(float now,float fade) => due=now+Mathf.Max(0f,fade)+0.2f;
            internal bool Request(float now)
            {
                if(target==null || requested || now<due) return false;
                requested=true;
                due=now+0.3f;
                return true;
            }
            internal bool Check(float now)
            {
                if(!requested || now<due) return false;
                due=float.PositiveInfinity;
                return true;
            }
        }

        // Retain can throw after incrementing the engine counter. Include that
        // reference in Undo, but never consume a pre-existing story reference.
        internal static void Acquire<T>(T[] flags,ref int acquired,Func<T,int> count,Action<T> retain)
        {
            while(acquired<flags.Length)
            {
                T flag=flags[acquired];
                int before=count(flag);
                try { retain(flag); }
                catch
                {
                    if(count(flag)>before) acquired++;
                    throw;
                }
                acquired++;
            }
        }

        // Own exactly one reference to each transient feature. Never release a story script's hold.
        sealed class Hold
        {
            readonly BaseUnitEntity unit;
            readonly FeatureCountableFlag[] flags;
            readonly bool enteredDrawn;
            int acquired;
            public bool GridSkipped;
            bool reportedBlocker;
            readonly ReserveRefresh refresh=new ReserveRefresh();
            public Hold(BaseUnitEntity u)
            {
                unit=u;
                enteredDrawn=!u.IsPet && u.Body?.InCombatVisual==true;
                var f=u.Features;
                flags=new[]{f.IsIgnoredByCombat,f.IsUntargetable,f.Hidden};
            }
            public bool Current => ReferenceEquals(unit.Features.Hidden,flags[2]);
            public void Apply()
            {
                Acquire(flags,ref acquired,f=>f.Count,f=>f.Retain(null));
                unit.MovementAgent?.UpdateBlocker(ignoreHiddenFeature:false, forceUpdate:false);
            }
            public void CheckBlocker()
            {
                // Scripted movement can register a blocker after the initial hide.
                if(unit.IsInCombat || !unit.IsInGame) return;
                var blocker=unit.MovementAgent?.Blocker;
                if(blocker==null || !blocker.IsBlocking || !ReferenceEquals(blocker.OwnerUnit,unit)) return;
                blocker.Unblock();
                if(!Main.S.DebugLog || reportedBlocker) return;
                reportedBlocker=true;
                Main.Trace($"Reserve grid: renewed blocker for {unit.CharacterName}, blocking after removal={blocker.IsBlocking}.");
            }
            public void CheckEquipment()
            {
                if(unit.IsDisposed || unit.IsPet) return;
                var view=unit.View;
                if(!unit.IsInGame || unit.IsInCombat || !unit.Features.Hidden.Value ||
                   view==null || view.IsVisible || !view.gameObject.activeInHierarchy)
                {
                    refresh.Track(null);
                    return;
                }
                float now=Time.unscaledTime;
                if(refresh.Track(view))
                {
                    float fade=view.Fader!=null && !view.Fader.AnimationDisabled
                        ? Game.Instance.BlueprintRoot.Prefabs.FogOfWarDissolveSettings.Lifetime : 0f;
                    refresh.Schedule(now,fade);
                }
                if(refresh.Request(now))
                {
                    view.MarkRenderersAndCollidersAreUpdated();
                    if(Main.S.DebugLog) TraceEquipment(view,"requested");
                }
                else if(Main.S.DebugLog && refresh.Check(now)) TraceEquipment(view,"after");
            }
            void TraceEquipment(Kingmaker.View.EntityViewBase view,string stage)
            {
                var active=view.GetComponentsInChildren<Renderer>()
                    .Where(r=>r!=null && r.enabled && r.gameObject.activeInHierarchy).ToArray();
                int uncached=active.Count(r=>!view.Renderers.Contains(r));
                Main.Trace($"Reserve renderer refresh {stage} {unit.CharacterName}: enabled={active.Length}, uncached={uncached}, objects={string.Join(", ",active.Take(6).Select(r=>r.name))}");
            }
            public void CheckReturnTile()
            {
                if(unit.IsDisposed || !unit.IsInGame || unit.IsInCombat || !Current ||
                   unit.CutsceneControlledUnit?.GetCurrentlyActive()!=null || unit.Features.Hidden.Value) return;
                var blocker=unit.MovementAgent?.Blocker;
                var manager=WarhammerBlockManager.Instance;
                if(blocker==null || !blocker.IsBlocking || manager==null) return;
                foreach(var node in blocker.BlockedNodes)
                {
                    if(!manager.NodeContainsAnyExcept(node,blocker)) continue;
                    var old=unit.Position;
                    UnitHelper.SnapToGrid(unit);
                    if(Main.S.DebugLog) Main.Trace($"Reserve grid: occupied return tile for {unit.CharacterName}, {old} -> {unit.Position}.");
                    break;
                }
            }
            public void Undo()
            {
                while(acquired>0)
                {
                    try { flags[--acquired].Release(null); }
                    catch(Exception e) { Main.ReportOnce("Combat flag release",e); }
                }
                try { if(unit.IsInGame) unit.MovementAgent?.UpdateBlocker(ignoreHiddenFeature:false, forceUpdate:false); }
                catch(Exception e) { Main.ReportOnce("Combat blocker restoration",e); }
            }
            public void RestoreStance()
            {
                if(!enteredDrawn || unit.IsDisposed || !unit.IsInGame || !Current || unit.View==null) return;
                var hands=unit.View.HandsEquipment;
                if(hands==null) return;
                var visual=AccessTools.Field(typeof(UnitViewHandsEquipment),"m_ShouldBeInCombatVisual")
                    ?.GetValue(hands) as CountingGuard;
                bool scripted=unit.CutsceneControlledUnit?.GetCurrentlyActive()!=null;
                bool drawn=unit.Body?.InCombatVisual==true;
                if(!ShouldSheathe(enteredDrawn,drawn,unit.IsInCombat,scripted,visual?.GuardCount??0))
                {
                    if(Main.S.DebugLog) Main.Trace($"Reserve stance {unit.CharacterName} unchanged: drawn={drawn}, combat={unit.IsInCombat}, scripted={scripted}, requests={visual?.GuardCount}.");
                    return;
                }
                hands.SetCombatVisualState(inCombat:false,persistent:true);
                if(Main.S.DebugLog) Main.Trace($"Reserve stance {unit.CharacterName}: visual requests remaining={visual.GuardCount}.");
            }
        }
        static void Sync(bool active)
        {
            if(!turnsReady || busy) return;
            busy=true;
            bool ending=!active && !unloading;
            bool changed=ending && Portraits.ClearCombatOrder();
            try
            {
                // The finally block also refreshes a combat-only reorder without reserves.
                if(!reservesReady) return;
                var p=Game.Instance?.Player;
                active=active && !unloading && Enabled(p) && reserves.Count>0 && Normal(p);
                var party=active?p.Party:null;
                var all=active?p.PartyAndPets:null;
                bool respect=active && Override(p);
                release.Clear();
                foreach(var pair in held)
                    if(!active || !all.Contains(pair.Key) || !Reserved(p,pair.Key,party,respect) || !pair.Value.Current)
                        release.Add(pair.Key);
                    else
                    {
                        try { pair.Value.CheckBlocker(); }
                        catch(Exception e) { Main.ReportOnce("Combat blocker check",e); }
                        try { pair.Value.CheckEquipment(); }
                        catch(Exception e) { Main.ReportOnce("Combat equipment refresh",e); }
                    }
                foreach(var u in release)
                {
                    var state=held[u];
                    held.Remove(u);
                    state.Undo();
                    changed=true;
                    if(ending)
                    {
                        try { state.CheckReturnTile(); }
                        catch(Exception e) { Main.ReportOnce("Reserve return tile check",e); }
                        try { state.RestoreStance(); }
                        catch(Exception e) { Main.ReportOnce("Reserve stance",e); }
                    }
                }
                if(Main.S.DebugLog && release.Count>0) Main.Trace("Restored "+release.Count+" reserve units.");
                release.Clear();
                if(!active) return;
                int before=held.Count;
                foreach(var u in all)
                {
                    if(u==null || !u.IsInGame || u.IsInCombat || held.ContainsKey(u) || !Reserved(p,u,party,respect)) continue;
                    var state=new Hold(u);
                    try { state.Apply(); held.Add(u,state); changed=true; }
                    catch(Exception e) { state.Undo(); Main.ReportOnce("Combat flag acquisition",e); }
                }
                if(Main.S.DebugLog && held.Count!=before) Main.Trace("Combat reserves including pets: "+held.Count);
            }
            catch(Exception e) { Main.ReportOnce("Combat synchronization",e); }
            finally
            {
                busy=false;
                if(changed && !unloading) Portraits.ReservesChanged();
            }
        }
        static void Enter()
        {
            Sync(true);
            Mastiffs.ObserveCombat(Game.Instance);
        }
        static void Exit() => Sync(false);
        static void Unload() { unloading=true; Mastiffs.Reset(); Portraits.CancelRefresh(); Sync(false); Banters.AreaUnloading(); }
        static void Loaded()
        {
            unloading=false;
            Portraits.ClearCombatOrder();
            if(!reservesReady) return;
            try
            {
                var game=Game.Instance;
                if(game?.Player!=null && (game.CurrentlyLoadedArea?.IsShipArea==true || game.Player.CapitalPartyMode))
                    game.Player.Settings?.List?.Remove(RequiredKey);
            }
            catch(Exception e) { Main.ReportOnce("Combat area load",e); }
        }
        static void Tick(TurnController __instance)
        {
            if(unloading || busy) return;
            if((reservesReady && (__instance.TurnBasedModeActive || held.Count!=0)) ||
               (!__instance.TurnBasedModeActive && Portraits.HasCombatOrder)) Sync(__instance.TurnBasedModeActive);
            if(__instance.TurnBasedModeActive) Mastiffs.ObserveCombat(Game.Instance);
            Portraits.RefreshIfNeeded();
        }

        internal static void Draw()
        {
            GUILayout.Space(10);
            GUILayout.BeginVertical(GUI.skin.box);
            try
            {
                GUILayout.Label("Combat party");
                if(!reservesReady) { GUILayout.Label("Combat party patches unavailable. See GameLogFull.txt."); return; }
                var game=Game.Instance;
                var p=game?.Player;
                bool enabled=!unloading && p!=null && game.LoadedAreaState!=null && Enabled(p);
                if(unloading || p==null || game.LoadedAreaState==null || p.Settings?.List==null || !Normal(p))
                {
                    GUILayout.Label("Choose combatants while exploring with the Rogue Trader.");
                    return;
                }
                if(p.IsInCombat || game.TurnController.TurnBasedModeActive || held.Count>0)
                {
                    GUILayout.Label("Finish combat to change participants.");
                    return;
                }
                bool next=GUILayout.Toggle(enabled,"Choose combat participants for this save");
                bool changed=next!=enabled;
                if(next)
                {
                    var party=p.Party;
                    var members=party.Where(u=>Member(p,u,party)).ToList();
                    bool respect=Override(p);
                    if(GUILayout.Toggle(respect,"Always include quest-locked companions in combat")!=respect)
                    {
                        respect=!respect;
                        if(respect) p.Settings.List.Remove(OverrideKey);
                        else p.Settings.List[OverrideKey]="off";
                    }
                    var locked=new HashSet<string>();
                    if(respect) foreach(var u in members) if(Required(p,u)) locked.Add(u.UniqueId);
                    if(locked.Count>0) GUILayout.Label("Required companions fight even when unchecked. Your choice applies again after the lock ends.");
                    GUILayout.Label("Checked companions fight alongside the Rogue Trader. Pets follow their owners.");
                    GUILayout.Label("Unchecked companions return automatically after combat.");
                    GUILayout.Label("Combatants including the Rogue Trader: "+(1+members.Count(u=>!reserves.Contains(u.UniqueId)||locked.Contains(u.UniqueId))));
                    GUILayout.BeginHorizontal();
                    if(GUILayout.Button("Select all",GUILayout.Width(160))) { reserves.Clear(); changed=true; }
                    if(GUILayout.Button(locked.Count>0?"Reserve all optional":"Rogue Trader only",GUILayout.Width(220)))
                    {
                        foreach(var u in members) if(!locked.Contains(u.UniqueId)) reserves.Add(u.UniqueId);
                        changed=true;
                    }
                    GUILayout.EndHorizontal();
                    foreach(var u in members)
                    {
                        bool selected=!reserves.Contains(u.UniqueId);
                        string label=u.CharacterName+(locked.Contains(u.UniqueId)?"  (required in combat)":"");
                        if(GUILayout.Toggle(selected,label)==selected) continue;
                        if(selected) reserves.Add(u.UniqueId); else reserves.Remove(u.UniqueId);
                        changed=true;
                    }
                }
                if(changed)
                {
                    p.Settings.List[Key]=Encode(next,reserves,p.MainCharacterEntity.UniqueId);
                    previous=null;
                }
            }
            finally { GUILayout.EndVertical(); }
        }
    }
}
