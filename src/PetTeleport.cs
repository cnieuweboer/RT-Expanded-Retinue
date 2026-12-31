using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Controllers.Units;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.GameModes;
using Kingmaker.Mechanics.Entities;
using Kingmaker.UnitLogic.Enums;
using Kingmaker.UnitLogic.Parts;
using UnityEngine;

namespace ExpandedRetinue
{
    internal static class PetTeleport
    {
        static readonly ConditionalWeakTable<BaseUnitEntity,Landing> landings =
            new ConditionalWeakTable<BaseUnitEntity,Landing>();

        internal static void Install(Harmony h) =>
            h.Patch(AccessTools.DeclaredMethod(typeof(FollowersFormationController),"TickOnUnit",
                new[]{typeof(AbstractUnitEntity)}),prefix:new HarmonyMethod(typeof(PetTeleport),nameof(BeforeTick)));

        // A terrain correction can leave the native pending-teleport test true indefinitely.
        // Observe an unchanged target and landing over multiple game ticks before retiring it.
        internal sealed class Landing
        {
            Vector3 target,actual;
            double since,last;
            bool waiting;

            internal bool Ready(Vector3 goal,Vector3 position,double now)
            {
                if(!waiting || goal!=target || position!=actual || now<last || now-last>0.5)
                {
                    waiting=true;
                    target=goal;
                    actual=position;
                    since=now;
                }
                last=now;
                return now-since>=0.30;
            }
        }

        internal static bool HeightOnly(FollowerActionType type,Vector3 goal,Vector3 position) =>
            type==FollowerActionType.Teleport && goal!=position &&
            goal.x==position.x && goal.z==position.z && Math.Abs(goal.y-position.y)<0.10f;

        static bool Available(BaseUnitEntity unit) =>
            !unit.IsDisposed && unit.IsInGame && !unit.IsInCombat && !Combat.IsHeld(unit) &&
            unit.LifeState.State==UnitLifeState.Conscious &&
            unit.CutsceneControlledUnit?.GetCurrentlyActive()==null;

        static void BeforeTick(AbstractUnitEntity __0)
        {
            try
            {
                if(!(__0 is BaseUnitEntity owner) || owner.IsDisposed) return;
                var part=owner.GetOptional<UnitPartPetOwner>();
                var pet=part?.PetUnit;
                if(pet==null) return;
                var followers=owner.GetOptional<UnitPartFollowedByUnits>();
                var action=followers?.GetFollowerAction(pet);
                if(!action.HasValue || pet.IsDisposed || !HeightOnly(action.Value.Type,action.Value.Position,pet.Position))
                {
                    landings.Remove(pet);
                    return;
                }
                var game=Game.Instance;
                if(game?.Player==null || game.CurrentMode!=GameModeType.Default || game.Player.IsInCombat ||
                   !pet.IsPet || !Available(owner) || !Available(pet) || !part.IsPetFollowing || part.PetIsDeactivated ||
                   pet.Master!=owner || pet.GetOptional<UnitPartFollowUnit>()?.Leader!=owner ||
                   (!followers.Followers.Contains(pet) && !followers.IndependentFollowers.Contains(pet)) ||
                   !game.Player.Party.Contains(owner) || pet.Commands?.IsTraversingLink==true ||
                   owner.Commands?.CurrentMoveTo?.Params.LeaveFollowers==true)
                {
                    landings.Remove(pet);
                    return;
                }
                var goal=action.Value.Position;
                var actual=pet.Position;
                if(!landings.GetValue(pet,NewLanding).Ready(goal,actual,game.TimeController.GameTime.TotalSeconds)) return;
                landings.Remove(pet);
                // ClearCache would also discard every other follower's orders.
                if(!followers.FollowerDesiredActions.Remove(pet)) return;
                followers.ForceRefresh=true;
                if(Main.S.DebugLog)
                    Main.Trace($"[PetTeleport] Cleared stale teleport for {pet.Blueprint?.name} owner={owner.Blueprint?.name} target={goal:F5} actual={actual:F5} heightDelta={actual.y-goal.y:F5}m");
            }
            catch(Exception e) { Main.ReportOnce("Pet teleport recovery",e); }
        }

        static Landing NewLanding(BaseUnitEntity pet) => new Landing();
    }
}
