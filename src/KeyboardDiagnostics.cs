using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Code.UI.MVVM.VM.Party;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UI.Selection;
using Kingmaker.View;
using UnityEngine;

namespace ExpandedRetinue
{
    internal static partial class Portraits
    {
        // Pet skips re-enter SelectShiftedCharacter. Keep one ID per input.
        sealed class CycleTrace
        {
            internal CycleTrace parent;
            internal int number,shift;
            internal string Tag => $"Cycle #{number} frame={Time.frameCount} shift={shift:+0;-0;0}";
        }
        [ThreadStatic] static CycleTrace cycle;
        static int lastCycle;

        internal static void InstallKeyboardDiagnostics(Harmony h)
        {
            h.Patch(AccessTools.DeclaredMethod(typeof(PartyVM),"SelectShiftedCharacter",new[]{typeof(int)}),
                prefix:Patch(nameof(BeginCycle)),transpiler:Patch(nameof(ObserveLists)),finalizer:Patch(nameof(EndCycle)));
            h.Patch(AccessTools.DeclaredMethod(typeof(SelectionManagerPC),"SelectUnit",
                new[]{typeof(UnitEntityView),typeof(bool),typeof(bool),typeof(bool)}),prefix:Patch(nameof(Attempt)));
        }

        static string Label(BaseUnitEntity unit) => unit==null ? "-" : unit.CharacterName+"["+Id(unit)+"]";
        static string Names(IEnumerable<BaseUnitEntity> units) => string.Join(", ",units.Select(Label));
        static string Selected() => Label(Game.Instance.SelectionCharacter.SelectedUnit.Value);

        static void BeginCycle(PartyVM __instance,int __0,out CycleTrace __state)
        {
            __state=null;
            try
            {
                if(!Standard(__instance)) return;
                cycle=__state=new CycleTrace{parent=cycle,number=cycle?.number ?? ++lastCycle,shift=__0};
                Main.Trace($"{cycle.Tag} begin current={Selected()} preparation={Game.Instance.TurnController?.IsPreparationTurn}");
                if(cycle.parent!=null || !Bars.TryGetValue(__instance,out var bar) || bar==null) return;
                // Include pending layout frames. View order and actual X can disagree mid-drag.
                var page=children(bar).Where(v=>v!=null && v.isActiveAndEnabled)
                    .Select(v=>$"{Label(v.UnitEntityData)}@{v.RectTransform.localPosition.x:F1}");
                Main.Trace($"{cycle.Tag} start={start(__instance)} pending={Pending.TryGetValue(bar,out _)} slots={string.Join(", ",page)}");
            }
            catch(Exception e) { Main.ReportOnce("Keyboard diagnostics begin",e); }
        }

        static void TraceRoster(List<BaseUnitEntity> native,List<BaseUnitEntity> visible)
        {
            try
            {
                string saved=null;
                var settings=Game.Instance.Player?.Settings?.List;
                if(settings!=null && settings.TryGetValue(OrderKey,out var value)) saved=value as string;
                if(combatOrder!=null) Main.Trace($"{cycle.Tag} temporary={combatOrder.Replace('\n',',')}");
                Main.Trace($"{cycle.Tag} native={Names(native)} visible={Names(visible)} saved={saved?.Replace('\n',',') ?? "-"}");
            }
            catch(Exception e) { Main.ReportOnce("Keyboard diagnostics roster",e); }
        }

        // Observe the actual input and materialized output of the native filter.
        // Dup leaves the original collection on the stack. Never re-run eligibility.
        static IEnumerable<CodeInstruction> ObserveLists(IEnumerable<CodeInstruction> instructions)
        {
            var code=instructions.ToList();
            var filter=AccessTools.DeclaredMethod(typeof(PartyVM),"GetSelectableUnits");
            int index=code.FindIndex(i=>i.Calls(filter));
            if(index<0 || index+1>=code.Count || code.Count(i=>i.Calls(filter))!=1 ||
               !(code[index+1].operand is MethodInfo list) || list.DeclaringType!=typeof(Enumerable) ||
               list.Name!="ToList" || list.ReturnType!=typeof(List<BaseUnitEntity>))
                throw new MissingMethodException("Unexpected keyboard selection filter");
            code.InsertRange(index+2,new[]{new CodeInstruction(OpCodes.Dup),
                new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Portraits),nameof(Selectable)))});
            code.InsertRange(index,new[]{new CodeInstruction(OpCodes.Dup),
                new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Portraits),nameof(Supplied)))});
            return code;
        }

        static void Supplied(IEnumerable<BaseUnitEntity> units)
        {
            if(cycle==null) return;
            try { Main.Trace(cycle.Tag+" supplied="+(units is List<BaseUnitEntity> list ? Names(list) : "deferred")); }
            catch(Exception e) { Main.ReportOnce("Keyboard diagnostics order",e); }
        }

        static int CycleIndex(int current,int shift,int count)
        {
            if(count==0) return -1;
            int index=(current+shift)%count;
            return index<0?index+count:index;
        }

        static void Selectable(List<BaseUnitEntity> units)
        {
            if(cycle==null) return;
            try
            {
                int current=units.IndexOf(Game.Instance.SelectionCharacter.SelectedUnit.Value);
                int next=CycleIndex(current,cycle.shift,units.Count);
                Main.Trace($"{cycle.Tag} selectable={Names(units)} currentIndex={current} expectedBeforePetRules={(next<0?"-":Label(units[next]))}");
            }
            catch(Exception e) { Main.ReportOnce("Keyboard diagnostics candidates",e); }
        }

        static void Attempt(UnitEntityView __0)
        {
            if(cycle==null) return;
            try { Main.Trace($"{cycle.Tag} attempt={Label(__0==null?null:__0.EntityData)}"); }
            catch(Exception e) { Main.ReportOnce("Keyboard diagnostics attempt",e); }
        }

        static void EndCycle(PartyVM __instance,CycleTrace __state)
        {
            if(__state==null) return;
            cycle=__state.parent;
            try
            {
                Main.Trace($"{__state.Tag} end selected={Selected()}");
                if(cycle==null && Bars.TryGetValue(__instance,out var bar) && bar!=null && bar.isActiveAndEnabled)
                    bar.StartCoroutine(AfterCycle(__state.number));
            }
            catch(Exception e) { Main.ReportOnce("Keyboard diagnostics end",e); }
        }

        static IEnumerator AfterCycle(int number)
        {
            yield return null;
            try { Main.Trace($"Cycle #{number} frame={Time.frameCount} nextFrame selected={Selected()} latest=#{lastCycle}"); }
            catch(Exception e) { Main.ReportOnce("Keyboard diagnostics next frame",e); }
        }
    }
}
