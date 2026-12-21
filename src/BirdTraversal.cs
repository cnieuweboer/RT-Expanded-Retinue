using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Kingmaker.Visual.Animation.Kingmaker;
using Kingmaker.Visual.Animation.Kingmaker.Actions;
using Link = Kingmaker.Pathfinding.WarhammerNodeLinkTraverser;
using Stage = Kingmaker.Pathfinding.WarhammerNodeLinkTraverser.State;

namespace ExpandedRetinue
{
    internal static class BirdTraversal
    {
        const float Limit = 0.75f;
        // Keep original lengths per animation handle. Clips are shared assets.
        static readonly ConditionalWeakTable<UnitAnimationActionHandle,Durations> active =
            new ConditionalWeakTable<UnitAnimationActionHandle,Durations>();

        internal static void Install(Harmony h)
        {
            var action=typeof(UnitAnimationActionTraverseNodeLink);
            var handle=typeof(UnitAnimationActionHandle);
            h.Patch(AccessTools.DeclaredMethod(action,"StartClip",new[]{handle,typeof(Stage)}),
                postfix:new HarmonyMethod(typeof(BirdTraversal),nameof(Playback)));
            h.Patch(AccessTools.DeclaredMethod(action,"OnStart",new[]{handle}),
                postfix:new HarmonyMethod(typeof(BirdTraversal),nameof(Prepare)));
        }

        static bool Applies(string blueprint,bool horizontal) => !horizontal &&
            (blueprint=="Master_PsykerPsyberRaven_PetUnit" || blueprint=="Master_CyberEagle_PetUnit");

        sealed class Durations
        {
            readonly float upIn,upOut,downIn,downOut;
            internal Durations(Link link,bool normalizeAscent)
            {
                upIn=normalizeAscent ? link.InUpVerticalClipDuration : 0f;
                upOut=normalizeAscent ? link.OutUpHorizontalClipDuration : 0f;
                downIn=link.InDownHorizontalClipDuration;
                downOut=link.OutDownVerticalClipDuration;
                if(normalizeAscent) link.InUpVerticalClipDuration=Math.Min(Limit,upIn);
                if(normalizeAscent) link.OutUpHorizontalClipDuration=Math.Min(Limit,upOut);
                link.InDownHorizontalClipDuration=Math.Min(Limit,downIn);
                link.OutDownVerticalClipDuration=Math.Min(Limit,downOut);
            }
            internal float Length(Stage stage,bool up)
            {
                if(up && stage==Stage.TraverseIn) return upIn;
                if(up && stage==Stage.TraverseUpHorizontalOut) return upOut;
                if(!up && stage==Stage.TraverseDownHorizontalIn) return downIn;
                if(!up && stage==Stage.TraverseOut) return downOut;
                return 0f;
            }
        }

        static void Prepare(UnitAnimationActionHandle __0)
        {
            active.Remove(__0);
            var link=__0.Unit?.MovementAgent?.NodeLinkTraverser;
            if(link==null || !Applies(link.Traverser?.Blueprint?.name,link.IsOnlyHorizontalTraverse)) return;
            active.Add(__0,new Durations(link,Main.S.NormalizeBirdAscent));
        }

        // StartClip sets a fresh SpeedScale for each phase. Its setter also
        // updates the playing clip, so the flight phase keeps its native speed.
        static void Playback(UnitAnimationActionHandle __0,Stage __1)
        {
            if(!active.TryGetValue(__0,out var durations)) return;
            float length=durations.Length(__1,__0.Unit.MovementAgent.NodeLinkTraverser.IsUpTraverse);
            if(length>Limit) __0.SpeedScale=Math.Max(__0.SpeedScale,length/Limit);
        }
    }
}
