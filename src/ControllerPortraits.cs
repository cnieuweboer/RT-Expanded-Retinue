using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Code.UI.MVVM.View.Party.Console;
using Kingmaker.Code.UI.MVVM.VM.Party;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UI.Common;
using Kingmaker.UI.Models;
using Owlcat.Runtime.UniRx;
using UnityEngine;

namespace ExpandedRetinue
{
    internal static partial class Portraits
    {
        const int PadSize=12;
        static WeakReference<PartyConsoleView> pad;
        static Action<PartyConsoleView> refreshPad;
        static AccessTools.FieldRef<PartyConsoleView,PartyCharacterConsoleView[]> padViews;
        static AccessTools.FieldRef<PartyConsoleView,GameObject> leftArrow,rightArrow;
        static int padRequest;
        static AccessTools.FieldRef<PartyCharacterVM,PartyCharacterVM> masterSlot,petSlot;
        static int linkSample;
        sealed class ArrowHome { internal float x; }
        static readonly ConditionalWeakTable<RectTransform,ArrowHome> homes=new ConditionalWeakTable<RectTransform,ArrowHome>();

        static void InstallPad(Harmony h)
        {
            var view=typeof(PartyConsoleView);
            padViews=AccessTools.FieldRefAccess<PartyConsoleView,PartyCharacterConsoleView[]>("m_CharacterViews");
            leftArrow=AccessTools.FieldRefAccess<PartyConsoleView,GameObject>("m_LeftArrow");
            rightArrow=AccessTools.FieldRefAccess<PartyConsoleView,GameObject>("m_RightArrow");
            var layout=AccessTools.DeclaredMethod(view,"UpdatePartySizeAndLayout");
            h.Patch(layout,postfix:Patch(nameof(PadLayout)));
            refreshPad=(Action<PartyConsoleView>)layout.CreateDelegate(typeof(Action<PartyConsoleView>));
            h.Patch(AccessTools.DeclaredMethod(view,"BindViewImplementation"),postfix:Patch(nameof(PadAttach)));
            h.Patch(AccessTools.DeclaredMethod(typeof(PartyVM),"SetGroup"),postfix:Patch(nameof(PadGroupChanged)));
            h.Patch(AccessTools.DeclaredMethod(typeof(PartyVM),"GetNeighbour",new[]{typeof(bool),typeof(int)}),
                prefix:Patch(nameof(PadNeighbour)));
        }

        internal static void InstallPadDiagnostics(Harmony h)
        {
            masterSlot=AccessTools.FieldRefAccess<PartyCharacterVM,PartyCharacterVM>("m_Master");
            petSlot=AccessTools.FieldRefAccess<PartyCharacterVM,PartyCharacterVM>("m_Pet");
            h.Patch(AccessTools.DeclaredMethod(typeof(PartyVM),"SelectNeighbour",new[]{typeof(bool)}),
                prefix:Patch(nameof(PadBegin)),postfix:Patch(nameof(PadEnd)));
        }

        static void TracePadLinks(PartyVM vm)
        {
            if(masterSlot==null || petSlot==null) return;
            // Sample the final page after the game's reactive linked-state update.
            int ticket=++linkSample;
            DelayedInvoker.InvokeInFrames(()=>
            {
                try
                {
                    if(ticket!=linkSample || !PadHud(vm,out _)) return;
                    var map=labels(vm);
                    var slots=vm.CharactersVM;
                    string Describe(PartyCharacterVM m)
                    {
                        int number=0;
                        var unit=m.UnitEntityData;
                        if(unit!=null) map.TryGetValue(unit,out number);
                        int Slot(PartyCharacterVM related) => related==null ? 0 : slots.IndexOf(related)+1;
                        return $"{unit?.CharacterName ?? "-"}(label={number} master={Slot(masterSlot(m))} pet={Slot(petSlot(m))} linked={m.IsLinked.Value})";
                    }
                    Main.Trace($"Pad links start={start(vm)} "+string.Join(", ",slots.Select((m,i)=>$"{i+1}={Describe(m)}")));
                }
                catch(Exception e) { Main.ReportOnce("Controller link diagnostics",e); }
            },2);
        }

        static void PadAttach(PartyConsoleView __instance)
        {
            pad=new WeakReference<PartyConsoleView>(__instance);
            // The game schedules UpdatePartySizeAndLayout two frames after binding.
        }

        static bool PadHud(PartyVM vm,out PartyConsoleView bar)
        {
            bar=null;
            return Game.Instance.IsControllerGamepad && vm!=null &&
                vm.ModalWindowUIType==ModalWindowUIType.Unknown &&
                Game.Instance.RootUiContext?.FullScreenUIType==FullScreenUIType.Unknown &&
                pad!=null && pad.TryGetTarget(out bar) && bar!=null &&
                ReferenceEquals(bar.GetViewModel(),vm) && vm.CharactersVM.Count==PadSize &&
                padViews(bar)?.Length==PadSize;
        }

        static bool TryRefreshPad()
        {
            if(pad==null || !pad.TryGetTarget(out var bar) || bar==null ||
               !PadHud(bar.GetViewModel() as PartyVM,out _)) return false;
            refreshPad(bar);
            return true;
        }

        // SetGroup rebinds slots as the area populates, but doesn't raise
        // UpdateViewLayout. Coalesce bursts and discard callbacks for old views.
        static int padGeneration;
        static void PadGroupChanged(PartyVM __instance)
        {
            try
            {
                if(!Game.Instance.IsControllerGamepad || pad==null || !pad.TryGetTarget(out var bar) ||
                   bar==null || !ReferenceEquals(bar.GetViewModel(),__instance)) return;
                int ticket=++padGeneration;
                DelayedInvoker.InvokeInFrames(()=>
                {
                    try
                    {
                        if(ticket!=padGeneration || !PadHud(__instance,out var current) || current!=bar) return;
                        if(Main.S.DebugLog) Main.Trace("Pad roster refresh count="+Game.Instance.SelectionCharacter.ActualGroup.Count);
                        refreshPad(current);
                    }
                    catch(Exception e) { Main.ReportOnce("Controller roster refresh",e); }
                },2);
            }
            catch(Exception e) { Main.ReportOnce("Controller roster changed",e); }
        }

        static List<BaseUnitEntity> PadRoster(List<BaseUnitEntity> roster)
        {
            var units=Combat.HasReserves ? Participating(roster,Combat.IsHeld) : roster;
            var player=Game.Instance.Player;
            if(player==null || !units.Contains(player.MainCharacterEntity) ||
               units.Any(u=>u==null || u.IsDisposed)) return units;
            string saved=ReadOrder(player.Settings?.List,Combat.InPortraitCombat);
            return string.IsNullOrEmpty(saved) ? units : Ordered(units,saved,Id) ?? units;
        }

        internal static int PadStart(int count,int index,int previous)
        {
            int last=Math.Max(0,count-PadSize);
            if(index<0 || index>=count) return Math.Min(last,Math.Max(0,previous));
            return Math.Min(last,index/PadSize*PadSize);
        }

        internal static int PadStep(int count,int index,bool next,Func<int,bool> eligible)
        {
            if(count<=0) return -1;
            if(index<0 || index>=count) index=next ? count-1 : 0;
            for(int i=0;i<count;i++)
            {
                index=(index+(next?1:count-1))%count;
                if(eligible(index)) return index;
            }
            return -1;
        }

        static BaseUnitEntity PadSelected()
        {
            var selection=Game.Instance.SelectionCharacter;
            return selection.SelectedUnitPetsAllowed.Value ?? selection.SelectedUnitInUI.Value;
        }

        // Leave the actual click to SelectNeighbour. SwitchCharacter supplies an
        // explicit index for L2 swaps and must never take this path.
        static bool PadNeighbour(PartyVM __instance,bool __0,int __1,ref PartyCharacterVM __result)
        {
            try
            {
                if(__1!=-1 || !PadHud(__instance,out var bar) ||
                   Game.Instance.TurnController?.IsPreparationTurn!=true) return true;
                var group=PadRoster(Game.Instance.SelectionCharacter.ActualGroup);
                int current=group.IndexOf(PadSelected());
                int target=PadStep(group.Count,current,__0,i=>{
                    var u=group[i];
                    return u!=null && !u.IsDisposed && u.IsInGame && (u.IsPet || u.IsDirectlyControllable());
                });
                if(Main.S.DebugLog) Main.Trace($"Pad #{padRequest} current={current} target={target} roster={Names(group)}");
                __result=null;
                if(target<0) return false;
                PadPage(bar,__instance,group,target);
                var model=__instance.CharactersVM[target-start(__instance)];
                if(model.UnitEntityData!=group[target]) throw new InvalidOperationException("Controller target changed during paging");
                __result=model;
                return false;
            }
            catch(Exception e) { Main.ReportOnce("Controller neighbour",e); return true; }
        }

        static void PadLayout(PartyConsoleView __instance)
        {
            try
            {
                if(__instance==null || !(__instance.GetViewModel() is PartyVM vm)) return;
                if(!PadHud(vm,out var bar))
                {
                    if(Main.S.DebugLog)
                        Main.Trace($"Pad layout skipped modal={vm.ModalWindowUIType} screen={Game.Instance.RootUiContext?.FullScreenUIType} views={padViews(__instance)?.Length} models={vm.CharactersVM.Count}");
                    RestoreArrow(leftArrow(__instance));
                    RestoreArrow(rightArrow(__instance));
                    return;
                }
                var group=PadRoster(Game.Instance.SelectionCharacter.ActualGroup);
                PadPage(bar,vm,group,group.IndexOf(PadSelected()));
            }
            catch(Exception e) { Main.ReportOnce("Controller layout",e); }
        }

        static void PadPage(PartyConsoleView bar,PartyVM vm,List<BaseUnitEntity> group,int index)
        {
            int first=PadStart(group.Count,index,start(vm));
            var models=vm.CharactersVM;
            bool stale=start(vm)!=first;
            for(int i=0;!stale && i<PadSize;i++)
                stale=models[i].UnitEntityData!=(first+i<group.Count ? group[first+i] : null);
            if(stale) vm.SetStartIndex(first);
            bool left=first>0,right=first+PadSize<group.Count;
            var l=leftArrow(bar);
            var r=rightArrow(bar);
            l.SetActive(left);
            r.SetActive(right);
            var views=padViews(bar);
            // Both arrows are anchored to the bar's left edge. Only the right
            // arrow needs to travel when growing from six to twelve slots.
            if(left && Main.S.DebugLog) Main.Trace($"Pad left arrow active={l.activeInHierarchy} x={((RectTransform)l.transform).anchoredPosition.x:F1}");
            if(right) PlaceArrow(r,views[PadSize-1],views[5]); else RestoreArrow(r);
            if(Main.S.DebugLog)
                Main.Trace($"Pad page start={start(vm)} total={group.Count} held={Combat.HasReserves} left={left} right={right} slots="+
                    string.Join(", ",views.Where(v=>v!=null && v.UnitEntityData!=null)
                        .Select(v=>$"{v.UnitEntityData.CharacterName}@{v.transform.localPosition.x:F1}")));
        }

        static void RestoreArrow(GameObject arrow)
        {
            if(arrow==null || !(arrow.transform is RectTransform icon) || !homes.TryGetValue(icon,out var home)) return;
            icon.anchoredPosition=new Vector2(home.x,icon.anchoredPosition.y);
            homes.Remove(icon);
        }

        // The six-slot inventory arrow has the right artwork clearance. Translate
        // from that baseline by six live slot pitches, independent of UI scale.
        internal static float ArrowX(float home,float edge,float reference) => home+(edge-reference);
        static void PlaceArrow(GameObject arrow,PartyCharacterConsoleView edge,PartyCharacterConsoleView reference)
        {
            if(!(arrow.transform is RectTransform icon) || edge==null || reference==null ||
               icon.parent==null || !edge.isActiveAndEnabled || !reference.isActiveAndEnabled) return;
            var parent=icon.parent;
            float home=homes.GetValue(icon,t=>new ArrowHome{x=t.anchoredPosition.x}).x;
            float outer=parent.InverseTransformPoint(edge.transform.position).x;
            float inner=parent.InverseTransformPoint(reference.transform.position).x;
            float x=ArrowX(home,outer,inner);
            icon.anchoredPosition=new Vector2(x,icon.anchoredPosition.y);
            if(Main.S.DebugLog) Main.Trace($"Pad arrow home={home:F1} edge={outer:F1} reference={inner:F1} shift={x-home:F1} x={x:F1}");
        }

        static void PadBegin(PartyVM __instance,bool __0,out int __state)
        {
            __state=0;
            try
            {
                if(!Game.Instance.IsControllerGamepad) return;
                __state=++padRequest;
                Main.Trace($"Pad #{__state} next={__0} frame={Time.frameCount} hud={PadHud(__instance,out _)} prep={Game.Instance.TurnController?.IsPreparationTurn} selected={Label(PadSelected())}");
            }
            catch(Exception e) { Main.ReportOnce("Controller trace begin",e); }
        }
        static void PadEnd(PartyVM __instance,int __state)
        {
            if(__state==0) return;
            try
            {
                Main.Trace($"Pad #{__state} end={Label(PadSelected())}");
                if(PadHud(__instance,out var bar) && bar.isActiveAndEnabled) bar.StartCoroutine(PadAfter(__state));
            }
            catch(Exception e) { Main.ReportOnce("Controller trace end",e); }
        }
        static IEnumerator PadAfter(int n)
        {
            yield return null;
            try { Main.Trace($"Pad #{n} nextFrame={Label(PadSelected())} latest={padRequest}"); }
            catch(Exception e) { Main.ReportOnce("Controller trace frame",e); }
        }
    }
}
