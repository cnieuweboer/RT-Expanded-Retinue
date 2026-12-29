using Kingmaker;
using Kingmaker.Formations;
using Kingmaker.Mechanics.Entities;
using Kingmaker.UI.Common;
using UnityEngine;

namespace DynamicFormationGrid
{
    public static partial class Main
    {
        static bool Metrics(Vector2[] src,out float length,out AbstractUnitEntity tank,bool resolve)
        {
            length=0; tank=null;
            var party=Game.Instance?.Player?.PartyAndPets;
            if(party==null || party.Count==0 || src==null || !(Scale>0)) return false;
            int n=0;
            for(int i=0;i<party.Count;i++)
                if(UINetUtility.IsDirectlyControllable(party[i])) n++;
            if(n==0) return false;
            var active=src.Length>=n ? src : Extended(src,n-1);
            length=Geometry.Measure(active,n,Scale,out int slot);
            if(resolve)
            {
                for(int i=0;i<party.Count;i++)
                    if(UINetUtility.IsDirectlyControllable(party[i]) && slot--==0)
                    { tank=party[i]; break; }
            }
            return true;
        }

        static bool FixedLength(BlueprintPartyFormation __instance,ref float __result)
            => !Metrics(__instance.Positions,out __result,out _,false);
        static bool CustomLength(PartyFormationCustom __instance,Vector2[] ___m_Positions,ref float __result)
            => !EffectiveMetric(__instance,out __result,out _) && !Metrics(___m_Positions,out __result,out _,false);
        static bool FixedTank(BlueprintPartyFormation __instance,ref AbstractUnitEntity __result)
            => !Metrics(__instance.Positions,out _,out __result,true);
        static bool CustomTank(PartyFormationCustom __instance,Vector2[] ___m_Positions,ref AbstractUnitEntity __result)
            => !EffectiveMetric(__instance,out _,out __result) && !Metrics(___m_Positions,out _,out __result,true);
    }
}
