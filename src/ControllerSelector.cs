using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Code.UI.MVVM;
using Kingmaker.Code.UI.MVVM.View.Party.Console;
using Kingmaker.Code.UI.MVVM.VM.Party;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UI.Common;
using Owlcat.Runtime.UI.ConsoleTools.NavigationTool;
using Owlcat.Runtime.UniRx;
using UnityEngine;
using UnityEngine.UI;

namespace ExpandedRetinue
{
    internal static partial class Portraits
    {
        static AccessTools.FieldRef<PartySelectorConsoleView,List<PartySelectorItemConsoleView>> items;
        static AccessTools.FieldRef<PartySelectorConsoleView,GridLayoutGroup> grid;
        static AccessTools.FieldRef<PartySelectorConsoleView,GridConsoleNavigationBehaviour> navigation;

        static void InstallSelector(Harmony h)
        {
            var view=typeof(PartySelectorConsoleView);
            items=AccessTools.FieldRefAccess<PartySelectorConsoleView,List<PartySelectorItemConsoleView>>("m_Characters");
            grid=AccessTools.FieldRefAccess<PartySelectorConsoleView,GridLayoutGroup>("m_Content");
            navigation=AccessTools.FieldRefAccess<PartySelectorConsoleView,GridConsoleNavigationBehaviour>("m_NavigationBehaviour");
            h.Patch(AccessTools.DeclaredMethod(typeof(PartyVM),"UpdateConsoleGroup"),transpiler:Patch(nameof(FilterReads)));
            h.Patch(AccessTools.DeclaredMethod(view,"MoveCharacter"),prefix:Patch(nameof(SelectorMove)));
            h.Patch(AccessTools.DeclaredMethod(view,"OnFocusChanged"),postfix:Patch(nameof(SelectorFocus)));
            h.Patch(AccessTools.DeclaredMethod(view,"DestroyViewImplementation"),prefix:Patch(nameof(SelectorClose)));
        }

        // Match PartySelectorConsoleView.IsInHub. Its remote row has different
        // eligibility rules and no MoveCharacter input.
        static bool FieldSelector() => Game.Instance.IsControllerGamepad &&
            !RootUIContext.Instance.IsSpace && !RootUIContext.Instance.IsProcessionalMap &&
            Game.Instance.LoadedAreaState?.Settings.CapitalPartyMode!=true;

        static List<BaseUnitEntity> SelectorRoster(List<BaseUnitEntity> roster,PartyVM vm,ref List<BaseUnitEntity> cached)
        {
            if(cached!=null) return cached;
            try
            {
                cached=FieldSelector() ? PadRoster(roster) : roster;
                if(Main.S.DebugLog) Main.Trace("Pad selector roster="+Names(cached));
                return cached;
            }
            catch(Exception e) { Main.ReportOnce("Controller selector roster",e); return cached=roster; }
        }

        internal static string SelectorSwap(string saved,List<string> ids,int from,int to)
        {
            if(from<0 || to<0 || from>=ids.Count || to>=ids.Count || from==to ||
               ids.Any(string.IsNullOrEmpty) || ids.Distinct().Count()!=ids.Count) return null;
            var order=new List<string>(ids);
            order[from]=ids[to];
            order[to]=ids[from];
            return Merge(saved,order);
        }

        // A native swap uses the current HUD page and changes ActualGroup.
        // Instead rebind the two fixed selector slots and keep focus on the
        // moved unit. The native D-pad grid and input layer remain intact.
        static bool SelectorMove(PartySelectorConsoleView __instance,bool __0)
        {
            bool editing=false;
            try
            {
                if(!FieldSelector() || Combat.InPortraitCombat) return true;
                var player=Game.Instance.Player;
                var settings=player?.Settings?.List;
                var row=items(__instance);
                var nav=navigation(__instance);
                if(settings==null || row.Count<2 || nav==null ||
                   !Game.Instance.SelectionCharacter.ActualGroup.Contains(player.MainCharacterEntity)) return true;
                editing=true;
                var focus=nav.CurrentEntity as PartySelectorItemConsoleView;
                int from=row.IndexOf(focus);
                if(Main.S.DebugLog) Main.Trace($"Pad selector request next={__0} from={from} count={row.Count}");
                if(from<0 || row.Any(v=>v==null || !v.IsBinded || v.UnitEntityData==null || v.UnitEntityData.IsDisposed))
                    return false;
                var units=row.Select(v=>v.UnitEntityData).ToList();
                var expected=PadRoster(Game.Instance.SelectionCharacter.ActualGroup);
                if(!units.SequenceEqual(expected))
                {
                    if(Main.S.DebugLog) Main.Trace($"Pad selector stale row={Names(units)} expected={Names(expected)}");
                    return false;
                }
                int to=PadStep(row.Count,from,__0,i=>units[i].InPartyAndControllable());
                var next=SelectorSwap(ReadOrder(settings,false),units.Select(Id).ToList(),from,to);
                if(next==null) return false;
                var other=row[to];
                if(!(focus.GetViewModel() is PartyCharacterVM a) || !(other.GetViewModel() is PartyCharacterVM b))
                    return false;
                try
                {
                    focus.Unbind();
                    other.Unbind();
                    focus.Bind(b);
                    other.Bind(a);
                    nav.FocusOnEntityManual(other,false);
                    if(!ReferenceEquals(nav.CurrentEntity,other) || other.UnitEntityData!=units[from] || focus.UnitEntityData!=units[to])
                        throw new InvalidOperationException("Controller selector failed to move focus");
                    WriteOrder(settings,false,next);
                }
                catch
                {
                    if(focus.IsBinded) focus.Unbind();
                    if(other.IsBinded) other.Unbind();
                    focus.Bind(a);
                    other.Bind(b);
                    nav.FocusOnEntityManual(focus,false);
                    throw;
                }
                if(Main.S.DebugLog) Main.Trace($"Pad selector move {from}->{to} unit={Label(units[from])} focus={Label((nav.CurrentEntity as PartySelectorItemConsoleView)?.UnitEntityData)} saved={next.Replace('\n',',')}");
                return false;
            }
            catch(Exception e) { Main.ReportOnce("Controller selector move",e); return !editing; }
        }

        sealed class ScrollState
        {
            internal float offset;
            internal bool pending;
        }
        static readonly ConditionalWeakTable<PartySelectorConsoleView,ScrollState> scrollStates=
            new ConditionalWeakTable<PartySelectorConsoleView,ScrollState>();

        internal static float Reveal(float left,float right,float min,float max)
        {
            if(right-left>max-min) return (min+max-left-right)*0.5f;
            return left<min ? min-left : right>max ? max-right : 0f;
        }

        static void SelectorFocus(PartySelectorConsoleView __instance)
        {
            try
            {
                var state=scrollStates.GetValue(__instance,_=>new ScrollState());
                if(state.pending) return;
                state.pending=true;
                // Wait for Unity's grid pass after a bind or a swap.
                DelayedInvoker.InvokeInFrames(()=>
                {
                    state.pending=false;
                    try
                    {
                        if(__instance==null || !__instance.IsBinded ||
                           !scrollStates.TryGetValue(__instance,out var current) || current!=state) return;
                        RevealFocus(__instance,state);
                    }
                    catch(Exception e) { Main.ReportOnce("Controller selector scroll",e); }
                },1);
            }
            catch(Exception e) { Main.ReportOnce("Controller selector focus",e); }
        }

        static void RevealFocus(PartySelectorConsoleView view,ScrollState state)
        {
            var item=navigation(view)?.CurrentEntity as PartySelectorItemConsoleView;
            if(item==null || !item.IsBinded || !(item.transform is RectTransform slot) ||
               !(grid(view).transform is RectTransform content) || content.parent==null) return;
            var canvas=content.GetComponentInParent<Canvas>()?.rootCanvas;
            if(canvas==null || !(canvas.transform is RectTransform screen)) return;
            var corners=new Vector3[4];
            slot.GetWorldCorners(corners);
            float left=screen.InverseTransformPoint(corners[0]).x;
            float right=screen.InverseTransformPoint(corners[2]).x;
            float margin=Math.Max(12f,(right-left)*0.15f);
            float distance=Reveal(left,right,screen.rect.xMin+margin,screen.rect.xMax-margin);
            float shift=content.parent.InverseTransformVector(screen.TransformVector(Vector3.right*distance)).x;
            if(Math.Abs(shift)>0.1f)
            {
                content.anchoredPosition+=Vector2.right*shift;
                state.offset+=shift;
            }
            if(Main.S.DebugLog) Main.Trace($"Pad selector focus={Label(item.UnitEntityData)} slot={left:F1}..{right:F1} screen={screen.rect.xMin:F1}..{screen.rect.xMax:F1} shift={shift:F1} offset={state.offset:F1}");
        }

        static void SelectorClose(PartySelectorConsoleView __instance)
        {
            try
            {
                if(!scrollStates.TryGetValue(__instance,out var state)) return;
                scrollStates.Remove(__instance);
                if(state.offset!=0 && grid(__instance).transform is RectTransform content)
                    content.anchoredPosition-=Vector2.right*state.offset;
            }
            catch(Exception e) { Main.ReportOnce("Controller selector reset",e); }
        }
    }
}
