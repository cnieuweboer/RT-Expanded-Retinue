using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Code.UI.MVVM.View.Party.PC;
using Kingmaker.Code.UI.MVVM.VM.Party;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UI.Models;
using UnityEngine;

namespace ExpandedRetinue
{
    internal static partial class Portraits
    {
        static readonly ConditionalWeakTable<PartyVM,PartyPCView> Bars = new ConditionalWeakTable<PartyVM,PartyPCView>();
        const string OrderKey="ExpandedRetinue.Portraits.v1";
        static readonly ConditionalWeakTable<PartyPCView,object> Pending = new ConditionalWeakTable<PartyPCView,object>();
        static Action<PartyPCView> updateLayout;
        static AccessTools.FieldRef<PartyPCView,List<PartyCharacterPCView>> children;
        static AccessTools.FieldRef<PartyVM,int> start;
        static AccessTools.FieldRef<PartyVM,Dictionary<BaseUnitEntity,int>> labels;
        static Action<List<PartyCharacterVM>> linkPets;
        static WeakReference<PartyPCView> currentBar;
        static bool refresh,restoring;
        static int? explorationStart;
        // Use the exploration order until the first accepted combat edit.
        // Store IDs only, so rebuilding the bar never retains stale unit views.
        static string combatOrder;
        internal static bool HasCombatOrder => combatOrder!=null;
        internal static bool ClearCombatOrder()
        {
            bool changed=combatOrder!=null;
            combatOrder=null;
            return changed;
        }
        static string ReadOrder(Dictionary<string,object> settings,bool combat)
        {
            if(combat && combatOrder!=null) return combatOrder;
            return settings!=null && settings.TryGetValue(OrderKey,out var value) ? value as string : null;
        }
        static void WriteOrder(Dictionary<string,object> settings,bool combat,string next)
        {
            if(combat) combatOrder=next;
            else settings[OrderKey]=next;
        }

        static HarmonyMethod Patch(string name) => new HarmonyMethod(typeof(Portraits),name);
        internal static void InstallDiagnostics(Harmony h) =>
            h.Patch(AccessTools.DeclaredMethod(typeof(PartyCharacterPCView),"SetSelected"),postfix:Patch(nameof(Highlighted)));

        internal static void Install()
        {
            var h=new Harmony("expandedretinue.portraits");
            try
            {
                children=AccessTools.FieldRefAccess<PartyPCView,List<PartyCharacterPCView>>("m_Characters");
                updateLayout=(Action<PartyPCView>)AccessTools.DeclaredMethod(typeof(PartyPCView),"UpdateLayout")
                    .CreateDelegate(typeof(Action<PartyPCView>));
                start=AccessTools.FieldRefAccess<PartyVM,int>("m_StartIndex");
                labels=AccessTools.FieldRefAccess<PartyVM,Dictionary<BaseUnitEntity,int>>("m_PetAndMasterIndexMap");
                linkPets=(Action<List<PartyCharacterVM>>)AccessTools.DeclaredMethod(typeof(PartyVM),"LinkPetsAndMasters")
                    .CreateDelegate(typeof(Action<List<PartyCharacterVM>>));
                h.Patch(AccessTools.DeclaredMethod(typeof(PartyPCView),"BindViewImplementation"),postfix:Patch(nameof(Attach)));
                h.Patch(AccessTools.DeclaredMethod(typeof(PartyPCView),"HandleSwitchPartyCharacters"),postfix:Patch(nameof(Swapped)));
                h.Patch(AccessTools.DeclaredMethod(typeof(PartyCharacterPCView),"OnBeginDrag"),prefix:Patch(nameof(Dragging)));
                h.Patch(AccessTools.DeclaredMethod(typeof(PartyCharacterVM),"HandleUnitClick"),prefix:Patch(nameof(Clicked)));
                h.Patch(AccessTools.DeclaredMethod(typeof(PartyCharacterPCView),"OnEndDrag"),postfix:Patch(nameof(Dropped)));
                h.Patch(AccessTools.PropertySetter(typeof(PartyVM),"StartIndex"),prefix:Patch(nameof(BeforePage)),
                    postfix:Patch(nameof(Paged)),transpiler:Patch(nameof(FilterReads)));
                h.Patch(AccessTools.DeclaredMethod(typeof(PartyVM),"SelectShiftedCharacter"),transpiler:Patch(nameof(FilterReads)));
                Main.Mod.Logger.Log("PC portrait synchronization loaded.");
                Main.PatchGroup("controllerPortraits",InstallPad);
                Main.PatchGroup("controllerSelector",InstallSelector);
            }
            catch(Exception e)
            {
                h.UnpatchAll(h.Id);
                Main.Mod.Logger.Error("Portrait synchronization unavailable. "+e);
            }
        }

        static void Attach(PartyPCView __instance)
        {
            if(!(__instance.GetViewModel() is PartyVM vm)) return;
            Bars.Remove(vm);
            Bars.Add(vm,__instance);
            currentBar=new WeakReference<PartyPCView>(__instance);
            if(Combat.HasReserves)
            {
                ReservesChanged();
                return;
            }
            // StartIndex may have been populated before the PC bar existed.
            Sync(__instance,"attach");
        }

        static bool Standard(PartyVM vm) => !Game.Instance.IsControllerGamepad &&
            vm.ModalWindowUIType!=ModalWindowUIType.PartySelector &&
            Game.Instance.RootUiContext?.FullScreenUIType!=FullScreenUIType.Augmentations;

        internal static void CancelRefresh()
        {
            ClearCombatOrder();
            refresh=false;
            explorationStart=null;
        }
        internal static void ReservesChanged()
        {
            refresh=true;
            RefreshIfNeeded();
        }
        internal static void RefreshIfNeeded()
        {
            if(!refresh) return;
            try
            {
                if(Game.Instance.IsControllerGamepad)
                {
                    if(TryRefreshPad()) refresh=false;
                    return;
                }
                if(currentBar==null || !currentBar.TryGetTarget(out var bar) || bar==null ||
                   !(bar.GetViewModel() is PartyVM vm) || !Standard(vm)) return;
                bool combat=Combat.HasReserves;
                if(combat && !explorationStart.HasValue) explorationStart=start(vm);
                int offset=combat?0:(explorationStart??start(vm));
                refresh=false;
                if(!combat) explorationStart=null;
                if(Main.S.DebugLog) Main.Trace("Portraits "+(combat?"combat":"exploration")+" refresh, requested start="+offset);
                restoring=!combat;
                try { vm.SetStartIndex(offset); }
                finally { restoring=false; }
            }
            catch(Exception e) { refresh=false; Main.ReportOnce("Portraits refresh",e); }
        }

        // Scope the reduced group to paging and keyboard cycling. Both methods
        // must see the same count and units. Never edit SelectionCharacter.ActualGroup.
        internal static IEnumerable<CodeInstruction> FilterReads(IEnumerable<CodeInstruction> instructions,
            ILGenerator generator,System.Reflection.MethodBase original)
        {
            // Each consumer sees one stable list for all reads in this invocation.
            var helper=AccessTools.Method(typeof(Portraits),original.Name=="SelectShiftedCharacter"
                ? nameof(CycleGroup) : original.Name=="UpdateConsoleGroup" ? nameof(SelectorRoster) : nameof(VisibleGroup));
            var cached=generator.DeclareLocal(typeof(List<BaseUnitEntity>));
            int reads=0;
            foreach(var instruction in instructions)
            {
                yield return instruction;
                if(!(instruction.operand is System.Reflection.MethodInfo method) ||
                   method.Name!="get_ActualGroup" || method.ReturnType!=typeof(List<BaseUnitEntity>)) continue;
                reads++;
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Ldloca,cached);
                yield return new CodeInstruction(OpCodes.Call,helper);
            }
            if(reads==0) throw new MissingMethodException("No portrait group reads found");
        }

        internal static List<T> Participating<T>(List<T> roster,Func<T,bool> held)
            => roster.Where(unit=>!held(unit)).ToList();

        static List<BaseUnitEntity> VisibleGroup(List<BaseUnitEntity> roster,PartyVM vm,ref List<BaseUnitEntity> cached)
        {
            if(cached!=null) return cached;
            try
            {
                if(PadHud(vm,out _)) return cached=PadRoster(roster);
                if(!Combat.HasReserves) return roster;
                if(Standard(vm) && Bars.TryGetValue(vm,out var bar) && bar!=null &&
                   ReferenceEquals(bar.GetViewModel(),vm))
                    return cached=Participating(roster,Combat.IsHeld);
            }
            catch(Exception e) { Main.ReportOnce("Portraits filter",e); }
            return roster;
        }
        static List<BaseUnitEntity> CycleGroup(List<BaseUnitEntity> roster,PartyVM vm,ref List<BaseUnitEntity> cached)
        {
            var visible=VisibleGroup(roster,vm,ref cached);
            if(cycle!=null) TraceRoster(roster,visible);
            try
            {
                if(!Standard(vm) || !Bars.TryGetValue(vm,out var bar) || bar==null ||
                   !ReferenceEquals(bar.GetViewModel(),vm) || children(bar).Count!=12 || vm.CharactersVM.Count!=12)
                    return visible;
                var player=Game.Instance.Player;
                if(player==null || !visible.Contains(player.MainCharacterEntity) ||
                   visible.Any(u=>u==null || u.IsDisposed)) return visible;
                var saved=ReadOrder(player.Settings?.List,Combat.InPortraitCombat);
                var turns=Game.Instance.TurnController;
                bool deployment=turns?.TbActive==true && turns.IsPreparationTurn;
                return CycleCandidates(visible,saved,Id,u=>u.IsPet,deployment);
            }
            catch(Exception e) { Main.ReportOnce("Portraits keyboard order",e); }
            return visible;
        }

        // Outside deployment SelectUnit redirects a pet to its owner. A pet
        // separated from its owner can therefore send cycling back into a loop.
        // Filter only the keyboard input, including when no order is saved.
        internal static List<T> CycleCandidates<T>(List<T> visible,string saved,Func<T,string> idOf,
            Func<T,bool> isPet,bool deployment)
        {
            var candidates=deployment ? visible : visible.Where(u=>!isPet(u)).ToList();
            return string.IsNullOrEmpty(saved) ? candidates : Ordered(candidates,saved,idOf) ?? candidates;
        }

        static void Swapped(PartyPCView __instance) => Sync(__instance,"swap");
        static void Dragging(PartyCharacterPCView __instance)
        {
            var bar=__instance.GetComponentInParent<PartyPCView>();
            if(bar!=null) Pending.Remove(bar);
        }
        static void Dropped(PartyCharacterPCView __instance) => Sync(__instance.GetComponentInParent<PartyPCView>(),"drop");
        static void Highlighted(PartyCharacterPCView __instance,bool __0)
        {
            if(!__0 || !Main.S.DebugLog || __instance==null) return;
            try
            {
                var bar=__instance.GetComponentInParent<PartyPCView>();
                if(cycle==null && bar!=null && Pending.TryGetValue(bar,out _)) return;
                if(bar!=null && bar.GetViewModel() is PartyVM)
                    Main.Trace($"{cycle?.Tag} Portraits highlight {__instance.UnitEntityData?.CharacterName} X={__instance.RectTransform.localPosition.x:F1}");
            }
            catch(Exception e) { Main.Trace("Portraits highlight check failed: "+e.Message); }
        }
        static bool Clicked(PartyCharacterVM __instance)
        {
            // Number keys stay registered even on slots deactivated by paging.
            if(__instance.UnitEntityData==null || (Combat.HasReserves && Combat.IsHeld(__instance.UnitEntityData))) return false;
            if(!Main.S.DebugLog) return true;
            try { Main.Trace("Portraits click "+__instance.UnitEntityData?.CharacterName); }
            catch(Exception e) { Main.Trace("Portraits click check failed: "+e.Message); }
            return true;
        }
        static void BeforePage(PartyVM __instance)
        {
            if(Bars.TryGetValue(__instance,out var bar) && bar!=null && ReferenceEquals(bar.GetViewModel(),__instance))
                Sync(bar,"before");
        }
        static void Paged(PartyVM __instance)
        {
            // The console layout can already have rebound the page before PadPage.
            try
            {
                if(PadHud(__instance,out _))
                {
                    RefreshPetLinks(__instance);
                    if(Main.S.DebugLog) TracePadLinks(__instance);
                    return;
                }
            }
            catch(Exception e) { Main.ReportOnce("Controller pet links",e); }
            if(Bars.TryGetValue(__instance,out var bar) && bar!=null && ReferenceEquals(bar.GetViewModel(),__instance))
                Sync(bar,"page");
        }

        static void RefreshPetLinks(PartyVM vm)
        {
            var map=labels(vm);
            var active=new List<PartyCharacterVM>(vm.CharactersVM.Count);
            foreach(var model in vm.CharactersVM)
            {
                // Clear unused slots too. SetUnitData(null) retains both references.
                model.SetMasterVMReference(null);
                model.SetPetVMReference(null);
                int number=0;
                if(model.UnitEntityData!=null)
                {
                    map.TryGetValue(model.UnitEntityData,out number);
                    active.Add(model);
                }
                model.SetNumPetMasterLabelNumber(number);
            }
            linkPets(active);
        }

        // A drag calls SetAsLastSibling. Paging briefly disables every portrait,
        // triggering layout rebuilds in hierarchy order. Keep non-portrait children in place.
        internal static T[] Layout<T>(T[] hierarchy,T[] ordered) where T:class
        {
            var portraits=new HashSet<T>(ordered);
            if(portraits.Count!=ordered.Length || portraits.Contains(null)) return null;
            var result=(T[])hierarchy.Clone();
            int n=0;
            for(int i=0;i<hierarchy.Length;i++)
                if(portraits.Remove(hierarchy[i])) result[i]=ordered[n++];
            return n==ordered.Length ? result : null;
        }

        static bool RestoreOrder(List<PartyCharacterPCView> views)
        {
            var items=views.Select(v=>v.transform).ToArray();
            var parent=items[0].parent;
            if(parent==null || items.Any(t=>t.parent!=parent)) return false;
            var order=Layout(Enumerable.Range(0,parent.childCount).Select(parent.GetChild).ToArray(),items);
            if(order==null) return false;
            for(int i=0;i<order.Length;i++)
                if(order[i].GetSiblingIndex()!=i) order[i].SetSiblingIndex(i);
            return true;
        }

        internal static int[] Differences<T>(IList<T> current,IList<T> expected,int offset) where T:class
        {
            if(offset<0 || offset+current.Count>expected.Count) return null;
            return Enumerable.Range(0,current.Count).Where(i=>!ReferenceEquals(current[i],expected[offset+i])).ToArray();
        }

        internal static bool InOrder(float[] positions)
        {
            for(int i=1;i<positions.Length;i++)
                if(!(positions[i]-positions[i-1]>1f)) return false;
            return true;
        }

        static float[] Positions(List<PartyCharacterPCView> views) =>
            views.Select(v=>v.RectTransform.localPosition.x).ToArray();

        // The last IsEnable notification can rebuild the bar before the last
        // rebound portrait activates. Do one final pass with all slots present.
        static void FinishPage(PartyPCView bar,PartyVM vm,List<PartyCharacterPCView> views)
        {
            if(!bar.isActiveAndEnabled) return;
            var before=Main.S.DebugLog ? Positions(views) : null;
            updateLayout(bar);
            if(Main.S.DebugLog)
                Main.Trace("Portraits layout X before=["+string.Join(", ",before.Select(x=>x.ToString("F1")))+
                    "] after=["+string.Join(", ",Positions(views).Select(x=>x.ToString("F1")))+"]");
            var token=new object();
            Pending.Remove(bar);
            Pending.Add(bar,token);
            bar.StartCoroutine(CheckLayout(bar,vm,token,views.Count));
        }

        static IEnumerator CheckLayout(PartyPCView bar,PartyVM vm,object token,int count)
        {
            // Drag animations run for 0.2 s, even while the game is paused.
            yield return new WaitForSecondsRealtime(0.25f);
            try
            {
                if(bar==null || !Pending.TryGetValue(bar,out var current) || current!=token) yield break;
                Pending.Remove(bar);
                if(!bar.isActiveAndEnabled || !ReferenceEquals(bar.GetViewModel(),vm)) yield break;
                var views=children(bar).Take(count).ToList();
                if(views.Count!=count || views.Any(v=>v==null || !v.isActiveAndEnabled)) yield break;
                bool retry=!InOrder(Positions(views));
                if(retry) updateLayout(bar);
                if(Main.S.DebugLog)
                {
                    var x=Positions(views);
                    Main.Trace($"Portraits settled start={start(vm)} retry={retry} ordered={InOrder(x)} slots="+
                        string.Join(", ",views.Select((v,i)=>v.UnitEntityData?.CharacterName+"@"+x[i].ToString("F1"))));
                }
            }
            catch(Exception e) { Main.ReportOnce("Portraits layout check",e); }
        }

        // SelectionCharacter rebuilds ActualGroup from the roster between drag events.
        // Take the order from the bound views, accepting only permutations of this page.
        internal static bool Capture<T>(List<T> order,T[] visible,int first) where T:class
        {
            if(first<0 || first+visible.Length>order.Count) return false;
            var remaining=new HashSet<T>(order.GetRange(first,visible.Length));
            if(visible.Any(unit=>unit==null || !remaining.Remove(unit))) return false;
            for(int i=0;i<visible.Length;i++) order[first+i]=visible[i];
            return true;
        }

        // Keep only identifiers in the save. Pet entities can be recreated, so
        // use the owner's stable ID for the game's single pet slot.
        static string Id(BaseUnitEntity unit) => unit.IsPet && unit.Master!=null
            ? "pet:"+unit.Master.UniqueId : unit.UniqueId;

        // Reconstruct the full order across pages. Ambiguous identities must
        // never collapse two units into one or change the native roster.
        internal static List<T> Ordered<T>(List<T> roster,string saved,Func<T,string> idOf)
        {
            var ids=roster.Select(idOf).ToList();
            if(ids.Any(string.IsNullOrEmpty) || ids.Distinct().Count()!=ids.Count) return null;
            return Restore(saved,ids).Select(id=>roster[ids.IndexOf(id)]).ToList();
        }

        internal static List<string> Restore(string saved,List<string> roster)
        {
            var remaining=new HashSet<string>(roster);
            var result=new List<string>();
            foreach(var id in (saved??"").Split(new[]{'\n'}))
                if(remaining.Remove(id)) result.Add(id);
            foreach(var id in roster)
                if(remaining.Remove(id)) result.Add(id);
            return result;
        }

        // Reorder only occupied positions, keeping a place for absent companions.
        internal static string Merge(string saved,List<string> current)
        {
            var present=new HashSet<string>(current);
            var seen=new HashSet<string>();
            var all=new List<string>();
            int i=0;
            foreach(var id in (saved??"").Split(new[]{'\n'}))
            {
                if(string.IsNullOrEmpty(id) || !seen.Add(id)) continue;
                all.Add(present.Contains(id)?current[i++]:id);
            }
            all.AddRange(current.Skip(i));
            return string.Join("\n",all);
        }

        static void Sync(PartyPCView bar,string reason)
        {
            try
            {
                if(bar==null) return;
                Pending.Remove(bar);
                if(!(bar.GetViewModel() is PartyVM vm) || !Standard(vm)) return;
                var views=children(bar);
                var models=vm.CharactersVM;
                var player=Game.Instance.Player;
                var settings=player?.Settings?.List;
                if(settings==null) return;
                var roster=Game.Instance.SelectionCharacter.ActualGroup;
                bool combat=Combat.InPortraitCombat;
                if(Combat.HasReserves) roster=Participating(roster,Combat.IsHeld);
                if(views.Count!=12 || models.Count!=views.Count ||
                   views.Any(v=>v==null || !v.IsBinded) || roster.Count==0 ||
                   roster.Any(u=>u==null || u.IsDisposed) || !roster.Contains(player.MainCharacterEntity)) return;
                var saved=ReadOrder(settings,combat);
                if(reason=="attach" && string.IsNullOrEmpty(saved)) return;
                if(reason=="before")
                {
                    if((combat || restoring || saved!=null || roster.Count>views.Count) && !RestoreOrder(views))
                        Main.Trace("Portraits skipped layout: unexpected hierarchy.");
                    return;
                }
                int first=start(vm);
                int count=Math.Min(views.Count,roster.Count);
                if(first<0 || first+count>roster.Count) return;
                var group=Ordered(roster,saved,Id);
                if(group==null) return;
                if(reason=="swap" || reason=="drop")
                {
                    var visible=views.Take(count).Select(v=>v.UnitEntityData).ToArray();
                    bool accepted=Combat.CanEditOrder(combat) && Capture(group,visible,first);
                    if(accepted)
                    {
                        var next=Merge(saved,group.Select(Id).ToList());
                        if(next!=saved) WriteOrder(settings,combat,next);
                    }
                    if(Main.S.DebugLog)
                        Main.Trace($"Portraits {reason} start={first} captured={accepted} combat={combat} temporary={HasCombatOrder} slots="+
                            string.Join(", ",visible.Select((v,i)=>(first+i+1)+"="+v?.CharacterName)));
                    return;
                }
                // Smaller service-window lists and transient groups belong to the game.
                if(!Combat.HasReserves && !restoring && saved==null && roster.Count<=views.Count) return;
                var active=models.Take(count).ToList();
                if(active.Any(m=>m.UnitEntityData==null) || models.Skip(count).Any(m=>m.UnitEntityData!=null) ||
                   !new HashSet<BaseUnitEntity>(active.Select(m=>m.UnitEntityData)).IsSubsetOf(roster)) return;
                var changed=Differences(active.Select(m=>m.UnitEntityData).ToArray(),group,first);
                if(changed==null) return;
                var rebind=Differences(views.Select(v=>v.GetViewModel() as PartyCharacterVM).ToArray(),models,0);
                // Keep fixed slot models (including number-key bindings). Never reorder ActualGroup.
                foreach(int i in changed) models[i].SetUnitData(group[first+i]);
                foreach(int i in rebind) views[i].Unbind();
                foreach(int i in rebind) views[i].Bind(models[i]);
                RefreshPetLinks(vm);
                if(reason=="attach") RestoreOrder(views);
                FinishPage(bar,vm,count==views.Count?views:views.Take(count).ToList());
                if(!Main.S.DebugLog) return;
                var wrong=Differences(views.Take(count).Select(v=>v.UnitEntityData).ToArray(),group,first);
                Main.Trace($"Portraits {reason} combat={combat} saved={saved!=null} start={first} total={group.Count} updated={changed.Length} rebound={rebind.Length} mismatches={wrong.Length} slots="+
                    string.Join(", ",views.Take(count).Select((v,i)=>(first+i+1)+"="+v.UnitEntityData?.CharacterName+
                        (wrong.Contains(i)?" expected "+group[first+i].CharacterName:""))));
            }
            catch(Exception e) { Main.ReportOnce("Portraits "+reason,e); }
        }
    }
}
