using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Kingmaker.Blueprints.Root;
using Kingmaker.Formations;
using Kingmaker.Code.UI.MVVM.VM.Formation;
using Kingmaker.Code.UI.MVVM.View.Formation;
using Kingmaker.Code.UI.MVVM.View.Formation.Base;
using Kingmaker.Mechanics.Entities;
using Kingmaker.EntitySystem.Entities.Base;
using UnityEngine;
using Slot = System.Collections.Generic.KeyValuePair<Kingmaker.EntitySystem.Entities.Base.EntityRef<Kingmaker.Mechanics.Entities.AbstractUnitEntity>,UnityEngine.Vector2>;

namespace ExpandedRetinue
{
    internal static class Formations
    {
        internal const int Capacity=2*Main.PartyCapacity;
        static readonly FieldInfo Positions=AccessTools.Field(typeof(PartyFormationCustom),"m_Positions");
        static readonly FieldInfo AutoPositions=AccessTools.Field(typeof(PartyFormationAuto),"m_Positions");
        static readonly FieldInfo Container=AccessTools.Field(typeof(FormationBaseView),"m_CharacterContainer");
        static bool warned;
        static void Report(Exception e)
        {
            if(warned) return;
            warned=true;
            Main.Mod.Logger.Error("Formation adjustment failed: "+e);
        }

        internal static void Install(Harmony h)
        {
            if(Positions?.FieldType!=typeof(Vector2[]) || AutoPositions?.FieldType!=typeof(List<Slot>) ||
                Container?.FieldType!=typeof(RectTransform)) throw new MissingFieldException("Formation data changed");
            void Add(Type t,string name,string patch,bool before=false)
            {
                var method=AccessTools.DeclaredMethod(t,name) ?? throw new MissingMethodException(t.Name,name);
                var hook=new HarmonyMethod(typeof(Formations),patch);
                if(before) h.Patch(method,prefix:hook); else h.Patch(method,postfix:hook);
            }
            Add(typeof(PartyFormationCustom),"GetOffset",nameof(Custom),true);
            Add(typeof(PartyFormationCustom),"SetOffset",nameof(Custom),true);
            Add(typeof(BlueprintPartyFormation),"GetOffset",nameof(Preset),true);
            Add(typeof(PartyAutoFormationHelper),"Setup",nameof(Auto));
            Add(typeof(FormationBaseView),"OnFormationPresetChanged",nameof(Fit));
            Add(typeof(FormationBaseView),"DestroyViewImplementation",nameof(Restore),true);
            Add(typeof(FormationCharacterDragComponent),"Initialize",nameof(Bounds));
            Add(typeof(FormationVM),"CurrentFormationChanged",nameof(Refresh));
            h.Patch(AccessTools.DeclaredMethod(typeof(FormationCharacterBaseView),"SetupPosition"),
                transpiler:new HarmonyMethod(typeof(Formations),nameof(KeepOffsets)));
        }

        // The stock view snaps on display and sends that result back to the game.
        // Keep full precision on display. Actual drag and controller snapping are separate.
        internal static IEnumerable<CodeInstruction> KeepOffsets(IEnumerable<CodeInstruction> instructions)
        {
            var il=instructions.ToList();
            var rem=Enumerable.Range(1,il.Count-1).Where(i=>il[i].opcode==OpCodes.Rem &&
                il[i-1].operand is float step && step==23f).ToArray();
            if(rem.Length!=2) throw new InvalidOperationException("Formation editor snapping changed");
            foreach(int i in rem)
            {
                il[i].opcode=OpCodes.Call;
                il[i].operand=AccessTools.Method(typeof(Formations),nameof(Remainder));
            }
            return il;
        }
        static float Remainder(float value,float step) => FormationVM.Instance?.Characters.Count>6 ? 0f : value%step;

        // Grow on the first overflow read or write, including a deserialized or reset preset.
        // Blueprint coordinates are stored before FormationsScale is applied.
        internal static Vector2[] Extend(Vector2[] src,float scale)
        {
            if(src.Length>=Capacity) return src;
            var dst=new Vector2[Capacity];
            Array.Copy(src,dst,src.Length);
            float step=69f/40f/Math.Max(0.01f,scale); // three 23-pixel editor steps
            float back=src.Length==0 ? step : src.Min(v=>v.y);
            float mid=src.Length==0 ? 0 : (src.Min(v=>v.x)+src.Max(v=>v.x))*0.5f;
            for(int i=src.Length;i<Capacity;i++)
            {
                int n=i-src.Length;
                int width=Math.Min(6,Capacity-src.Length-(n/6)*6);
                dst[i]=new Vector2(mid+(n%6-(width-1)/2f)*step,back-(1+n/6)*step);
            }
            return dst;
        }
        internal static void Grow(PartyFormationCustom formation,float scale)
        {
            var old=(Vector2[])Positions.GetValue(formation);
            if(old!=null && old.Length<Capacity) Positions.SetValue(formation,Extend(old,scale));
        }
        static void Custom(PartyFormationCustom __instance,int __0,Vector2[] ___m_Positions)
        {
            if(___m_Positions==null || __0<___m_Positions.Length || __0>=Capacity) return;
            try
            {
                Grow(__instance,BlueprintRoot.Instance.Formations.FormationsScale);
                Main.Trace($"Extended custom formation to {Capacity} positions.");
            }
            catch(Exception e) { Report(e); }
        }
        static void Preset(BlueprintPartyFormation __instance,int __0)
        {
            try
            {
                var old=__instance.Positions;
                if(old!=null && __0>=old.Length && __0<Capacity)
                    __instance.Positions=Extend(old,BlueprintRoot.Instance.Formations.FormationsScale);
            }
            catch(Exception e) { Report(e); }
        }

        // Retain the game's tank and role order. Wrap long lines and move later lines behind them.
        internal static Vector2[] Wrap(Vector2[] src,float dx,float dy)
        {
            var result=(Vector2[])src.Clone();
            var lines=Enumerable.Range(0,src.Length).GroupBy(i=>src[i].y).OrderByDescending(g=>g.Key);
            int extra=0;
            foreach(var line in lines)
            {
                var ids=line.OrderBy(i=>src[i].x).ToArray();
                for(int j=0;j<ids.Length;j++)
                {
                    int row=j/6, width=Math.Min(6,ids.Length-row*6);
                    float x=ids.Length<=6 ? src[ids[j]].x : (j%6-(width-1)*0.5f)*dx;
                    result[ids[j]]=new Vector2(x,line.Key-(extra+row)*dy);
                }
                extra+=(ids.Length-1)/6;
            }
            return result;
        }
        static void Auto(PartyFormationAuto __0)
        {
            try
            {
                var slots=(List<Slot>)AutoPositions.GetValue(__0);
                if(slots.Count<=6 || slots.Count>Capacity) return;
                var config=BlueprintRoot.Instance.Formations.AutoFormation;
                var next=Wrap(slots.Select(s=>s.Value).ToArray(),Math.Max(1.5f,config.SpaceX),Math.Max(1.5f,config.SpaceY));
                for(int i=0;i<slots.Count;i++) slots[i]=new Slot(slots[i].Key,next[i]);
            }
            catch(Exception e) { Report(e); }
        }

        sealed class Panel
        {
            public Vector2 Origin,Shift;
            public float Scale=1;
        }
        static readonly ConditionalWeakTable<RectTransform,Panel> Panels=new ConditionalWeakTable<RectTransform,Panel>();
        static RectTransform active;
        static void Fit(RectTransform ___m_CharacterContainer)
        {
            active=___m_CharacterContainer;
            Refresh();
        }
        static void Restore(RectTransform ___m_CharacterContainer)
        {
            var rect=___m_CharacterContainer;
            if(rect!=null && Panels.TryGetValue(rect,out var p))
            {
                rect.anchoredPosition=p.Origin;
                rect.localScale=Vector3.one;
                Panels.Remove(rect);
            }
            if(active==rect) active=null;
        }
        internal static float Zoom(Vector2 size,Vector2 extent) =>
            Math.Min(0.85f,Math.Min(size.x/(extent.x+84),size.y/(extent.y+84)));

        static void Refresh()
        {
            try
            {
                var rect=active;
                var vm=FormationVM.Instance;
                if(rect==null || vm==null || vm.Characters.Count<=6 || rect.rect.width<1 || rect.rect.height<1) return;
                var p=Panels.GetValue(rect,r=>new Panel{Origin=r.anchoredPosition});
                var points=vm.Characters.Select(c=>(Vector2)c.GetLocalPosition()).ToArray();
                Vector2 min=points.Aggregate(Vector2.Min),max=points.Aggregate(Vector2.Max);
                // Keep a stable editing surface while dragging within an existing preset.
                if(p.Scale!=1 && points.All(v=>rect.rect.Contains(v*p.Scale+p.Shift)) &&
                    rect.localScale.x==p.Scale) return;
                p.Scale=Zoom(rect.rect.size,max-min);
                p.Shift=rect.rect.center-(max+min)*(0.5f*p.Scale);
                rect.localScale=new Vector3(p.Scale,p.Scale,1);
                rect.anchoredPosition=p.Origin+p.Shift;
                foreach(var drag in rect.GetComponentsInChildren<FormationCharacterDragComponent>(true))
                    drag.Initialize(rect);
            }
            catch(Exception e) { Report(e); }
        }
        // Keep mouse and controller drag limits in sync with the scaled parent.
        static void Bounds(RectTransform __0,ref Vector2 ___m_MinPosition,ref Vector2 ___m_MaxPosition)
        {
            if(__0==null || !Panels.TryGetValue(__0,out var p)) return;
            var area=__0.rect;
            ___m_MinPosition+=(area.min-p.Shift)/p.Scale-area.min;
            ___m_MaxPosition+=(area.max-p.Shift)/p.Scale-area.max;
        }
    }
}
