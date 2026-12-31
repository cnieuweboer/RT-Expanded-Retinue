using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using Kingmaker;
using Kingmaker.Mechanics.Entities;
using Kingmaker.Blueprints.Root;
using Kingmaker.Formations;
using Kingmaker.Code.UI.MVVM.VM.Formation;
using UnityEngine;

namespace DynamicFormationGrid
{
    public static partial class Main
    {
        static FieldInfo positions;
        static float Scale => BlueprintRoot.Instance.Formations.FormationsScale;

        // Movement previews may query each slot repeatedly. Cache by array
        // identity and check its contents to catch in-place edits.
        sealed class Extra
        {
            public Vector2[] snapshot,slots;
            public float scale;
            public Extra() {}
        }
        static readonly ConditionalWeakTable<Vector2[],Extra> cache=new ConditionalWeakTable<Vector2[],Extra>();
        static Vector2[] Extended(Vector2[] source,int index)
        {
            var extra=cache.GetOrCreateValue(source);
            float scale=Scale;
            bool rebuild=extra.slots==null || extra.slots.Length<=index || extra.scale!=scale;
            for(int i=0;!rebuild && i<source.Length;i++)
                rebuild=!source[i].Equals(extra.snapshot[i]);
            if(rebuild)
            {
                extra.snapshot=(Vector2[])source.Clone();
                extra.scale=scale;
                extra.slots=Geometry.Reserve(source,checked(index+16),scale);
            }
            return extra.slots;
        }

        static bool ReadPreset(BlueprintPartyFormation __instance,int __0,ref Vector2 __result)
        {
            var a=__instance.Positions;
            if(__0<0 || __0<a.Length || !(Scale>0)) return true;
            __result=Extended(a,__0)[__0]*Scale;
            return false;
        }

        static bool ReadCustom(PartyFormationCustom __instance,Vector2[] ___m_Positions,int __0,AbstractUnitEntity __1,ref Vector2 __result)
        {
            var s=Resolve(__instance);
            if(s!=null && __1!=null && s.roster.active.TryGetValue(__1.UniqueId,out int index))
            {
                __result=s.roster.world[index];
                return false;
            }
            var a=___m_Positions;
            if(__0<0 || __0<a.Length || !(Scale>0)) return true;
            __result=Extended(a,__0)[__0]*Scale;
            return false;
        }

        static bool WriteCustom(PartyFormationCustom __instance,ref int __0,AbstractUnitEntity __1)
        {
            // Only unmanaged formations may fall back to a positional write.
            // A stale numerical index can belong to a temporarily absent companion.
            try
            {
                bool managed=sessions.TryGetValue(__instance,out var session);
                if(!managed && (__0<0 || !(Scale>0))) return true;
                int slot=__0;
                var roster=managed && __0>=0 && __1!=null && session.Prepare(__instance,true) ? session.roster : null;
                var edit=MapEdit(managed,roster,__1?.UniqueId,ref slot);
                if(edit==EditResolution.Unavailable)
                {
                    ExpandedRetinue.Main.ReportOnce("Custom formation edit",
                        new InvalidOperationException("Character slot unavailable. Edit ignored to preserve saved positions."));
                    return false;
                }

                // Prepare capacity before committing any identity or position changes.
                var a=(Vector2[])positions.GetValue(__instance);
                int visible=FormationVM.Instance?.Characters.Count ?? 0;
                if(visible==0)
                {
                    var party=Game.Instance?.Player?.PartyAndPets;
                    if(party!=null)
                        for(int i=0;i<party.Count;i++) if(party[i].IsDirectlyControllable) visible++;
                }
                int required=edit==EditResolution.Mapped ? session.book.Count : 0;
                int count=Math.Max(required,Math.Max(slot+1,visible));
                var next=count>a.Length ? Geometry.Reserve(a,count,Scale) : a;
                if(edit==EditResolution.Mapped)
                {
                    session.Save();
                    session.dirty=true;
                }
                if(next!=a) positions.SetValue(__instance,next);
                __0=slot;
                return true;
            }
            catch(Exception e)
            {
                ExpandedRetinue.Main.ReportOnce("Custom formation write",e);
                return false;
            }
        }
    }
}
