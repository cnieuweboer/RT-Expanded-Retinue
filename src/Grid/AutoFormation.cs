using System.Collections.Generic;
using System.Reflection;
using Kingmaker.Blueprints.Root;
using Kingmaker.Formations;
using UnityEngine;
using Slot=System.Collections.Generic.KeyValuePair<Kingmaker.EntitySystem.Entities.Base.EntityRef<Kingmaker.Mechanics.Entities.AbstractUnitEntity>,UnityEngine.Vector2>;

namespace DynamicFormationGrid
{
    public static partial class Main
    {
        static FieldInfo autoSlots;
        static void CheckAutoStorage()
        {
            autoSlots=HarmonyLib.AccessTools.Field(typeof(PartyFormationAuto),"m_Positions");
            if(autoSlots?.FieldType!=typeof(List<Slot>)) throw new System.MissingFieldException("Auto formation storage");
        }
        static void Arrange(PartyFormationAuto __0)
        {
            var slots=(List<Slot>)autoSlots.GetValue(__0);
            if(slots.Count<=6) return;
            var settings=BlueprintRoot.Instance.Formations.AutoFormation;
            var points=new Vector2[slots.Count];
            for(int i=0;i<points.Length;i++) points[i]=slots[i].Value;
            if(!Geometry.Compact(points,settings.SpaceX,settings.SpaceY)) return;
            for(int i=0;i<points.Length;i++)
                slots[i]=new Slot(slots[i].Key,points[i]);
        }
    }
}
