using System;
using System.Collections.Generic;
using HarmonyLib;
using Kingmaker;
using Kingmaker.BarkBanters;
using Kingmaker.Blueprints.Area;
using Kingmaker.Controllers;
using Kingmaker.Designers.EventConditionActionSystem.Actions;
using Kingmaker.GameModes;
using Kingmaker.PubSubSystem;
using Kingmaker.PubSubSystem.Core;
using UnityEngine;
using Bark=Kingmaker.BarkBanters.BlueprintBarkBanter;
using ListEvaluator=Kingmaker.Designers.EventConditionActionSystem.Evaluators.BarkBanters.ListBarkBanterEvaluator;

namespace ExpandedRetinue
{
    internal static partial class Banters
    {
        static bool installed,failed;
        static Sequence active;
        [ThreadStatic] static Capture scope;
        [ThreadStatic] static Bark sending;

        sealed class Capture
        {
            internal HashSet<Bark> pool;
            internal readonly List<Bark> local=new List<Bark>();
        }

        sealed class Sequence
        {
            internal BarkBanterController controller;
            internal BarkBanterPlayer player;
            internal List<Bark> pending;
            internal int index;
            internal object area;
            internal Player party;
            internal Vector3 start;
            internal bool extra;
        }

        internal static void Enable()
        {
            if(installed || failed || !Main.S.LocationBanters) return;
            installed=Main.TryGroup("expandedretinue.banters",Install,Main.Mod.Logger.Log,Main.Mod.Logger.Error);
            failed=!installed;
        }

        internal static void Draw()
        {
            GUILayout.Label("Exploration");
            bool next=GUILayout.Toggle(Main.S.LocationBanters,"Play all eligible location-specific banters (experimental)");
            if(next!=Main.S.LocationBanters)
            {
                Main.S.LocationBanters=next;
                if(next) Enable();
                else Cancel("disabled");
                Main.S.Save(Main.Mod);
            }
            if(failed) GUILayout.Label("Location banters unavailable. See GameLogFull.txt.");
        }

        static void Install(Harmony h)
        {
            HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(Banters),name);
            h.Patch(AccessTools.DeclaredMethod(typeof(ShowBanter),"RunAction"),
                prefix:Hook(nameof(Begin)),finalizer:Hook(nameof(End)));
            h.Patch(AccessTools.DeclaredMethod(typeof(ListEvaluator),"GetWeightedBarkBanters"),
                postfix:Hook(nameof(Candidates)));
            h.Patch(AccessTools.DeclaredMethod(typeof(BarkBanterController),"HandleBarkBanter"),
                prefix:Hook(nameof(Incoming)),postfix:Hook(nameof(Accepted)));
            h.Patch(AccessTools.DeclaredMethod(typeof(BarkBanterController),"Tick"),postfix:Hook(nameof(Advance)));
        }

        static bool Enabled => installed && Main.S.LocationBanters && Main.Mod.Active;

        // Only observe selection inside this specific synchronous ShowBanter action.
        // Nested actions restore the outer capture even if native code throws.
        static void Begin(ShowBanter __instance,out Capture __state)
        {
            __state=scope;
            scope=null;
            if(Enabled && __instance.Owner is BlueprintScriptZone && __instance.m_BarkBanterEvaluator is ListEvaluator)
                scope=new Capture();
        }
        static void End(Capture __state) => scope=__state;

        // Never rerun the picker. Even eligibility checks can consume response RNG.
        static void Candidates(IEnumerable<BlueprintBarkBanterList> __0,List<Bark> __result)
        {
            var c=scope;
            if(c==null || c.pool!=null || __result==null || __result.Count<2) return;
            try
            {
                c.pool=new HashSet<Bark>(__result);
                float best=float.MinValue;
                var seen=new HashSet<Bark>();
                foreach(var list in __0)
                {
                    if(list==null || list.Weight<best) continue;
                    bool local=LocalLists.Contains(list.AssetGuid);
                    foreach(var bark in list.GetBarkBanters())
                    {
                        if(bark==null || !c.pool.Contains(bark)) continue;
                        // The same bark can belong to a lower-priority local list.
                        if(list.Weight>best)
                        {
                            best=list.Weight;
                            c.local.Clear();
                            seen.Clear();
                        }
                        if(local && seen.Add(bark)) c.local.Add(bark);
                    }
                }
                if(Main.S.DebugLog)
                    Main.Trace($"Location banters: {c.pool.Count} distinct candidates, {c.local.Count} local.");
            }
            catch(Exception e) { scope=null; Error(e); }
        }

        // Native playback has one slot. Only yield an extra that we started ourselves.
        static void Incoming(BarkBanterController __instance,Bark __0,ref BarkBanterPlayer ___m_BarkBanterPlayer,out bool __state)
        {
            __state=false;
            try
            {
                var s=active;
                if(s!=null && !ReferenceEquals(__0,sending))
                {
                    Cancel("new native banter");
                    if(s.extra && ReferenceEquals(s.controller,__instance) && ReferenceEquals(s.player,___m_BarkBanterPlayer))
                    {
                        s.player.InterruptBark();
                        ___m_BarkBanterPlayer=null;
                    }
                }
                __state=___m_BarkBanterPlayer==null;
            }
            catch(Exception e) { Error(e); }
        }

        static void Accepted(BarkBanterController __instance,Bark __0,BarkBanterPlayer ___m_BarkBanterPlayer,bool __state)
        {
            if(!__state || ___m_BarkBanterPlayer==null || !Enabled) return;
            try
            {
                if(ReferenceEquals(__0,sending))
                {
                    if(active!=null && ReferenceEquals(active.controller,__instance))
                    {
                        active.player=___m_BarkBanterPlayer;
                        active.extra=true;
                    }
                    return;
                }
                var c=scope;
                if(c?.pool==null || !c.pool.Contains(__0) || c.local.Count==0) return;
                var pending=c.local;
                pending.Remove(__0);
                if(pending.Count==0) return;
                var game=Game.Instance;
                if(game?.LoadedAreaState==null || game.Player?.MainCharacterEntity==null) return;
                active=new Sequence { controller=__instance,player=___m_BarkBanterPlayer,pending=pending,
                    area=game.LoadedAreaState,party=game.Player,start=game.Player.MainCharacterEntity.Position };
                Main.Mod.Logger.Log($"Location banters: {__0.name} started, {pending.Count} queued.");
            }
            catch(Exception e) { Error(e); }
        }

        static void Advance(BarkBanterController __instance,BarkBanterPlayer ___m_BarkBanterPlayer)
        {
            var s=active;
            if(s==null || sending!=null) return;
            try
            {
                var game=Game.Instance;
                if(!Enabled || !ReferenceEquals(s.controller,__instance) || !ReferenceEquals(game?.LoadedAreaState,s.area) ||
                    !ReferenceEquals(game.Player,s.party) || game.Player.IsInCombat || game.TurnController.TurnBasedModeActive)
                { Cancel("context changed"); return; }
                if(ReferenceEquals(___m_BarkBanterPlayer,s.player)) return;
                if(___m_BarkBanterPlayer!=null || !s.player.Finished) { Cancel("interrupted"); return; }
                if(s.index>=s.pending.Count) { Cancel("finished"); return; }
                // Native playback already waits one second after the last line and
                // another before the next opener. Don't estimate voice durations.
                if(game.CurrentMode!=GameModeType.Default || game.Player.MainCharacterEntity==null ||
                    (game.Player.MainCharacterEntity.Position-s.start).sqrMagnitude>30f*30f)
                { Cancel("left the scene"); return; }
                while(s.index<s.pending.Count)
                {
                    var next=s.pending[s.index++];
                    if(game.Player.PlayedBanters.Contains(next) || !next.CanBePlayed()) continue;
                    var previous=s.player;
                    sending=next;
                    try { EventBus.RaiseEvent<IBarkBanterPlayedHandler>(h=>h.HandleBarkBanter(next)); }
                    finally { sending=null; }
                    if(active==s && ReferenceEquals(previous,s.player)) Cancel("playback declined");
                    return;
                }
                Cancel("no remaining eligible banters");
            }
            catch(Exception e) { Error(e); }
        }

        internal static void AreaUnloading() => Cancel("area unloading");

        static void Cancel(string reason)
        {
            if(active==null) return;
            active=null;
            Main.Mod.Logger.Log("Location banters: "+reason+".");
        }
        static void Error(Exception e)
        {
            active=null;
            Main.Mod.Logger.Error("Location banters stopped. "+e);
        }
    }
}
