using System;
using System.Linq;
using HarmonyLib;
using Kingmaker;
using Kingmaker.GameModes;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Pathfinding;
using Kingmaker.UnitLogic;
using UnityEngine;
using Link = Kingmaker.Pathfinding.WarhammerNodeLinkTraverser;
using Stage = Kingmaker.Pathfinding.WarhammerNodeLinkTraverser.State;

namespace ExpandedRetinue
{
    internal static class Ascent
    {
        // Only change the answer inside an eligible entrant's admission check.
        // Leave the native list, connected-lane checks and all other callers intact.
        [ThreadStatic] static Link waiting;
        static bool ready,failed;
        // Each tick is 0.05 seconds. The final position restores native timing.
        const int MinimumSteps=4;
        internal static float Limit => Main.S.AscentLimitSteps>=41 ? float.PositiveInfinity :
            Math.Max(MinimumSteps,Main.S.AscentLimitSteps)/20f;
        internal static string LimitText => float.IsInfinity(Limit) ? "Off" : $"{Limit:F2} s";

        internal static void Install(Harmony h)
        {
            h.Patch(AccessTools.PropertyGetter(typeof(Link),nameof(Link.AllowOtherToUseLink)),
                postfix:new HarmonyMethod(typeof(Ascent),nameof(Allow)));
            h.Patch(AccessTools.DeclaredMethod(typeof(WarhammerNodeLink),"CanStartTraverse",new[]{typeof(ILinkTraversalProvider)}),
                prefix:new HarmonyMethod(typeof(Ascent),nameof(Enter)),
                finalizer:new HarmonyMethod(typeof(Ascent),nameof(Leave)));
            ready=true;
        }

        internal static void Draw()
        {
            if(!ready || failed) { GUILayout.Label("Stair timing unavailable. See GameLogFull.txt."); return; }
            GUILayout.Label($"Maximum wait between characters ascending stairs and ladders ({LimitText})");
            Main.S.AscentLimitSteps=Mathf.RoundToInt(GUILayout.HorizontalSlider(
                Mathf.Clamp(Main.S.AscentLimitSteps,MinimumSteps,41),MinimumSteps,41f,GUILayout.Width(320)));
        }

        static void Enter(ILinkTraversalProvider __0,out Link __state)
        {
            __state=waiting;
            waiting=__0 as Link;
        }
        static void Leave(Link __state) { waiting=__state; }

        static bool PartyClimber(Link link,Player player)
        {
            if(link.IsOnlyHorizontalTraverse || !link.IsUpTraverse ||
               !(link.Traverser is BaseUnitEntity unit) || unit.IsInCombat ||
               unit.CutsceneControlledUnit?.GetCurrentlyActive()!=null) return false;
            var owner=unit.IsPet ? unit.Master : unit;
            return owner!=null && player.Party.Contains(owner);
        }

        // The phase timer resets when vertical movement begins. Count the
        // completed entry animation once, regardless of the length of the climb.
        internal static bool LimitReached(float entry,float timer,bool inTravel,float limit)
        {
            if(!(timer>=0f && entry>=0f && limit>=MinimumSteps/20f) || float.IsInfinity(limit) ||
               float.IsInfinity(timer) || float.IsInfinity(entry)) return false;
            return timer+(inTravel?entry:0f)+0.00001f>=limit;
        }

        static void Allow(Link __instance,float ___m_TraverseTimer,ref bool __result)
        {
            if(__result || waiting==null || failed || float.IsInfinity(Limit)) return;
            try
            {
                var stage=__instance.LastState;
                if(stage!=Stage.TraverseIn && stage!=Stage.Traverse) return;
                var game=Game.Instance;
                var player=game?.Player;
                if(player==null || game.CurrentMode!=GameModeType.Default || player.IsInCombat ||
                   game.TurnController.TurnBasedModeActive || !PartyClimber(waiting,player) ||
                   !PartyClimber(__instance,player)) return;
                if(LimitReached(__instance.InUpVerticalClipDuration,___m_TraverseTimer,stage==Stage.Traverse,Limit))
                    __result=true;
            }

            catch(Exception e)
            {
                failed=true;
                Main.Mod.Logger.Error("Ascent wait cap disabled. "+e);
            }
        }
    }
}
