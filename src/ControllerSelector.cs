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
                if(!FieldSelector() || Combat.InPortraitCombat || !Combat.CanEditOrder(false)) return true;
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
            internal RectOffset original;
            internal RectMask2D mask;
            internal int first,offset,generation;
            internal bool pending;
        }
        static readonly ConditionalWeakTable<PartySelectorConsoleView,ScrollState> scrollStates=
            new ConditionalWeakTable<PartySelectorConsoleView,ScrollState>();

        // A whole pitch includes the name and focus surround. Leave another
        // 76 canvas units per side for the frame corners and shoulder hints.
        internal static int SelectorCapacity(float frameWidth,float pitch)
            => Math.Max(1,(int)Math.Floor((frameWidth-152f)/pitch));

        internal static int SelectorFirst(int columns,int capacity,int focus,int previous)
        {
            int first=Math.Min(previous,Math.Max(0,columns-capacity));
            return Math.Max(0,Math.Max(focus-capacity+1,Math.Min(first,focus)));
        }

        internal static int SelectorOffset(int columns,int count,int first,float pitch)
            => (int)Math.Round(((columns-count)*.5f-first)*pitch);

        static void SelectorFocus(PartySelectorConsoleView __instance)
        {
            try
            {
                var state=scrollStates.GetValue(__instance,_=>new ScrollState());
                // Set padding before the first draw. Recheck after the opening
                // layout pass in case Unity had not sized the frame yet.
                RevealFocus(__instance,state,false);
                if(state.pending) return;
                state.pending=true;
                int ticket=state.generation;
                DelayedInvoker.InvokeInFrames(()=>
                {
                    if(ticket!=state.generation) return;
                    state.pending=false;
                    try
                    {
                        if(__instance!=null && __instance.IsBinded) RevealFocus(__instance,state,true);
                    }
                    catch(Exception e) { Main.ReportOnce("Controller selector scroll",e); }
                },2);
            }
            catch(Exception e) { Main.ReportOnce("Controller selector focus",e); }
        }

        static void RevealFocus(PartySelectorConsoleView view,ScrollState state,bool settled)
        {
            var item=navigation(view)?.CurrentEntity as PartySelectorItemConsoleView;
            var layout=grid(view);
            if(item==null || !item.IsBinded || layout==null ||
               !(layout.transform is RectTransform content) || !(content.parent is RectTransform panel)) return;
            var row=items(view);
            int index=row.IndexOf(item);
            if(index<0 || layout.constraint!=GridLayoutGroup.Constraint.FixedRowCount) return;
            int rows=Math.Max(1,layout.constraintCount);
            int columns=(row.Count+rows-1)/rows;
            float pitch=layout.cellSize.x+layout.spacing.x;
            var frame=panel.Find("Background/AdditionallGraphic/FlexibleWidth") as RectTransform;
            float width=panel.rect.width-40f;
            if(frame!=null && frame.rect.width>0) width=Math.Min(width,frame.rect.width);
            if(width<=0 || pitch<=0) return;
            int visible=Math.Min(columns,SelectorCapacity(width,pitch));
            int first=SelectorFirst(columns,visible,index%columns,state.first);
            int offset=SelectorOffset(columns,visible,first,pitch);
            if(visible<columns)
            {
                if(state.mask==null)
                {
                    // Do not take over a viewport provided by another mod.
                    if(content.GetComponent<RectMask2D>()!=null) return;
                    state.mask=content.gameObject.AddComponent<RectMask2D>();
                }
                if(state.original==null) state.original=layout.padding;
                var home=state.original;
                // The parent VerticalLayoutGroup owns content.anchoredPosition.
                // Keep the preferred width constant and slide the cells inside it.
                if(state.offset!=offset)
                    layout.padding=new RectOffset(home.left+offset,home.right-offset,home.top,home.bottom);
                float inset=(home.horizontal-layout.spacing.x+(columns-visible)*pitch)*.5f;
                state.mask.padding=new Vector4(inset,0,inset,0);
                state.mask.enabled=true;
                state.offset=offset;
                state.first=first;
            }
            else ResetWindow(layout,state);
            if(settled && Main.S.DebugLog)
            {
                var slot=(RectTransform)item.transform;
                float x=panel.InverseTransformPoint(slot.TransformPoint(slot.rect.center)).x;
                Main.Trace($"Pad selector focus={Label(item.UnitEntityData)} column={index%columns} first={first} visible={visible}/{columns} frame={width:F1} offset={offset} x={x:F1}");
            }
        }

        static void ResetWindow(GridLayoutGroup layout,ScrollState state)
        {
            if(state.mask!=null) state.mask.enabled=false;
            if(state.original!=null && layout!=null) layout.padding=state.original;
            state.original=null;
            state.offset=state.first=0;
        }

        static void SelectorClose(PartySelectorConsoleView __instance)
        {
            try
            {
                if(!scrollStates.TryGetValue(__instance,out var state)) return;
                state.generation++;
                state.pending=false;
                ResetWindow(grid(__instance),state);
            }
            catch(Exception e) { Main.ReportOnce("Controller selector reset",e); }
        }
    }
}
