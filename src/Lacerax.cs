using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Kingmaker;
using Kingmaker.AreaLogic.Cutscenes;
using Kingmaker.Blueprints;
using Kingmaker.Controllers.TurnBased;
using Kingmaker.Designers.EventConditionActionSystem.Actions;
using Kingmaker.Designers.EventConditionActionSystem.ContextData;
using Kingmaker.DialogSystem.Blueprints;
using Kingmaker.ElementsSystem;
using Kingmaker.PubSubSystem;
using Kingmaker.PubSubSystem.Core;
using Kingmaker.UnitLogic;
using UnityEngine;

namespace ExpandedRetinue
{
    // The party move and the seating loop run in different commands of the same show.
    // Only the wrappers live on the cached blueprint. Each playback owns its own moves.
    internal sealed class Lacerax
    {
        const string CommandId="56c23fb8dd324b7f9932ad2dd5dd29b7";
        const string LoopId="$PartyUnits$1e4c4868f85b4acd81eb1fde7dd514bd";
        const string BranchId="$Conditional$3d778ce699a746389259a9d549eeb3fb";
        const string Chair="$PlayCutscene$54579b2d-bd82-4ae3-9bd0-d5fb8db12c3b";
        const string Eogunn="$PlayCutscene$4e654ff2-944f-41ef-a8bb-0fe0ab0d403d";
        static ConditionalWeakTable<CutscenePlayerData,Lacerax> Shows =
            new ConditionalWeakTable<CutscenePlayerData,Lacerax>();
        internal readonly Dictionary<string,float> Standing = new Dictionary<string,float>();
        internal Transform Anchor;

        // The opening cutscene releases Cutscene_Hidden_Feature as it hands off
        // to the dialogue. Hold the same flag independently, even on already
        // hidden pets, so the next cutscene and combat can manage their own holds.
        internal sealed class PetVisibility : IDialogStartHandler, IDialogFinishHandler,
            IAreaHandler, ITurnBasedModeHandler
        {
            const string Dialogue="7a1334b6b26743519fcf57af36e6ff88";
            readonly Dictionary<object,Action> held=new Dictionary<object,Action>();

            bool Hold(object key,Func<int> count,Action retain,Action release)
            {
                if(held.ContainsKey(key)) return false;
                int before=count();
                held.Add(key,release);
                try { retain(); }
                catch
                {
                    if(count()==before) held.Remove(key);
                    throw;
                }
                return true;
            }

            public void HandleDialogStarted(BlueprintDialog dialog)
            {
                if(dialog?.AssetGuid!=Dialogue || !Main.S.SpecialCutscenes)
                {
                    Release("dialogue changed");
                    return;
                }
                try
                {
                    var game=Game.Instance;
                    if(game?.Player==null || game.TurnController?.TurnBasedModeActive==true) return;
                    foreach(var pet in game.Player.PartyAndPets.ToArray())
                    {
                        if(pet==null || !pet.IsPet || !pet.IsInGame || pet.IsInCombat) continue;
                        var flag=pet.Features.Hidden;
                        if(Hold(flag,()=>flag.Count,()=>flag.Retain(null),()=>{
                            if(flag.Count>0) flag.Release(null);
                        }) && Main.S.DebugLog) Main.Trace("Lacerax dialogue hiding pet "+pet.CharacterName);
                    }
                }
                catch(Exception e)
                {
                    Release("setup failed");
                    Main.Mod.Logger.Error("Lacerax pet visibility: "+e.Message);
                }
            }

            public void HandleDialogFinished(BlueprintDialog dialog,bool finished)
            {
                if(dialog==null || dialog.AssetGuid==Dialogue) Release("dialogue ended");
            }
            public void OnAreaBeginUnloading() => Release("area unloading");
            public void OnAreaDidLoad()
            {
                var dialog=Game.Instance?.DialogController?.Dialog;
                if(dialog?.AssetGuid==Dialogue) HandleDialogStarted(dialog);
                else Release("area loaded");
            }
            public void HandleTurnBasedModeSwitched(bool active)
            {
                if(active) Release("combat started");
            }
            internal void Release(string reason)
            {
                if(held.Count==0) return;
                var releases=held.Values.ToArray();
                held.Clear();
                foreach(var release in releases)
                {
                    try { release(); }
                    catch(Exception e) { Main.Mod.Logger.Error("Lacerax pet release: "+e.Message); }
                }
                if(Main.S.DebugLog) Main.Trace($"Lacerax released {releases.Length} pet visibility holds ({reason}).");
            }
        }

        static readonly PetVisibility visibility=new PetVisibility();
        static IDisposable subscription;
        internal static void Disable()
        {
            Shows=new ConditionalWeakTable<CutscenePlayerData,Lacerax>();
            visibility.Release("special handling disabled");
        }
        internal static void Listen()
        {
            if(subscription==null) subscription=EventBus.Subscribe(visibility);
        }

        internal static Lacerax Prepare(CutscenePlayerData player)
        {
            Shows.Remove(player);
            if(!Main.S.SpecialCutscenes) return null;
            try
            {
                var anchor=new EntityReference {
                    UniqueId="6cb803b7-8fcc-4f10-85fd-55e260137dea"
                }.FindView()?.ViewTransform;
                if(anchor==null) throw new InvalidOperationException("Player_Point missing");
                var command=ResourcesLibrary.TryGetBlueprint<CommandAction>(CommandId);
                if(!Wrap(command)) throw new InvalidOperationException("unexpected seating actions");
                var show=new Lacerax { Anchor=anchor };
                Shows.Add(player,show);
                Main.Trace("Lacerax seating ready for this playback.");
                return show;
            }
            catch(Exception e)
            {
                Main.Mod.Logger.Error("Lacerax seating unavailable, keeping scripted positions: "+e.Message);
                return null;
            }
        }

        static int Index(ActionList list,string id)
        {
            if(list?.Actions==null) return -1;
            int index=-1;
            for(int i=0;i<list.Actions.Length;i++)
            {
                var action=list.Actions[i];
                if(action is SpectatorAction wrapper) action=wrapper.Original;
                if(action?.name!=id) continue;
                if(index>=0) return -1; // Another mod duplicated the action.
                index=i;
            }
            return index;
        }

        internal static bool Wrap(CommandAction command)
        {
            if(command==null || command.AssetGuid!=CommandId) return false;
            var loop=command.Action?.Actions?.OfType<PartyUnits>().SingleOrDefault(a=>a.name==LoopId);
            var branch=loop?.Actions?.Actions?.OfType<Conditional>().SingleOrDefault(a=>a.name==BranchId);
            var yes=branch?.IfTrue;
            var no=branch?.IfFalse;
            int i=Index(yes,Chair),j=Index(no,Eogunn);
            if(i<0 || j<0) return false;
            if(yes.Actions[i] is SpectatorAction left && no.Actions[j] is SpectatorAction right)
                return left.Owner==command && right.Owner==command && left.Parent==yes && right.Parent==no;
            if(!(yes.Actions[i] is PlayCutscene chair) || !(no.Actions[j] is PlayCutscene special)) return false;

            // Validate both slots first. Keep original IDs and ownership for PlayActionId.
            var a=new SpectatorAction(yes,chair,false);
            var b=new SpectatorAction(no,special,true);
            try
            {
                command.AddToElementsList(a,-1);
                command.AddToElementsList(b,-1);
                yes.Actions[i]=a;
                no.Actions[j]=b;
                return true;
            }
            catch
            {
                yes.Actions[i]=chair;
                no.Actions[j]=special;
                command.ElementsArray.Remove(a);
                command.ElementsArray.Remove(b);
                throw;
            }
        }

        sealed class SpectatorAction : GameAction
        {
            [NonSerialized] internal readonly ActionList Parent;
            internal readonly PlayCutscene Original;
            readonly bool special;
            internal SpectatorAction(ActionList parent,PlayCutscene original,bool eogunn)
            {
                Parent=parent;
                Original=original;
                special=eogunn;
                name="$RetinueSpectator$"+(special?"231cf5c4c6e745af8131d933fdaea887":"ee9dc91a24724d78989d43182ff416c1");
            }
            public override string GetCaption() => Original.GetCaption();
            protected override void RunAction()
            {
                // The cached blueprint may already have been wrapped on a previous play.
                if(!Main.S.SpecialCutscenes) { Original.Run(Parent); return; }
                bool moved=false,pet=false;
                try
                {
                    var player=CommandAction.PlayerData.Current?.Player;
                    var unit=PartyUnitData.Current?.Unit;
                    if(player!=null && unit!=null && Shows.TryGetValue(player,out var show))
                    {
                        // ActiveUnits includes pets, even though the placement command excludes them.
                        pet=unit.IsPet;
                        if(pet)
                        {
                            if(Main.S.DebugLog) Main.Trace("Lacerax skipped pet seating "+unit.UniqueId);
                        }
                        else if(show.Standing.TryGetValue(unit.UniqueId,out float yaw))
                        {
                            moved=true;
                            unit.SetOrientation(yaw);
                            unit.UpdateViewTransformImmediately();
                            if(Main.S.DebugLog) Main.Trace("Lacerax standing spectator "+unit.UniqueId);
                        }
                    }
                }
                catch(Exception e) { Main.Trace("Lacerax facing: "+e.Message); }
                PlayOriginal(moved,pet);
            }
            internal void PlayOriginal(bool moved,bool pet)
            {
                if(!pet && (!moved || special)) Original.Run(Parent);
            }
        }
    }
}
