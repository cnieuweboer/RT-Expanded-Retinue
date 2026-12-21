using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Kingmaker;
using Kingmaker.AreaLogic.Etudes;
using Kingmaker.Controllers.TurnBased;
using Kingmaker.Designers.EventConditionActionSystem.Actions;
using Kingmaker.EntitySystem.Entities;

namespace ExpandedRetinue
{
    internal static class Recruitment
    {
        internal static bool Ready, RecoveryReady;
        static bool warned;
        static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(Recruitment),name);
        static void Group(string id,Action<Harmony> install)
        {
            var h=new Harmony("expandedretinue."+id);
            try { install(h); Main.Mod.Logger.Log(id+" patches loaded."); }
            catch(Exception e)
            {
                h.UnpatchAll(h.Id);
                Main.Mod.Logger.Error(id+" unavailable: "+e);
            }
        }
        internal static void Install()
        {
            // Install the two limits together. Failure of an optional observer cannot disable them.
            Group("recruitment",h=>{
                h.Patch(AccessTools.DeclaredMethod(typeof(Recruit),"RunAction"),transpiler:Hook(nameof(RecruitLimit)));
                h.Patch(AccessTools.DeclaredMethod(typeof(Recruit),"ShowPartyInterface"),transpiler:Hook(nameof(PickerLimit)));
                Ready=true;
            });
            Group("recruitmentLog",h=>{
                foreach(string method in new[]{"AddCompanion","RemoveCompanionInternal"})
                    h.Patch(AccessTools.DeclaredMethod(typeof(Player),method),postfix:Hook(nameof(Change)));
                foreach(string method in new[]{"RunAction","ShowPartyInterface"})
                    h.Patch(AccessTools.DeclaredMethod(typeof(Recruit),method),prefix:Hook(nameof(Begin)));
            });
            Group("recoveryLog",h=>{
                foreach(string method in new[]{"StartEtudeInternal","InternalMarkCompleted","UnstartEtude"})
                    h.Patch(AccessTools.DeclaredMethod(typeof(EtudesSystem),method),postfix:Hook(nameof(Story)));
                foreach(string method in new[]{"HandleQuestObjectiveStarted","HandleQuestObjectiveBecameVisible",
                    "HandleQuestObjectiveCompleted","HandleQuestObjectiveFailed"})
                    h.Patch(AccessTools.DeclaredMethod(typeof(EtudesSystem),method),postfix:Hook(nameof(Objective)));
                h.Patch(AccessTools.DeclaredMethod(typeof(TurnController),"OnAreaDidLoad"),postfix:Hook(nameof(Snapshot)));
                RecoveryReady=true;
            });
        }

        static IEnumerable<CodeInstruction> RecruitLimit(IEnumerable<CodeInstruction> instructions) => Replace(instructions,false);
        static IEnumerable<CodeInstruction> PickerLimit(IEnumerable<CodeInstruction> instructions) => Replace(instructions,true);
        static IEnumerable<CodeInstruction> Replace(IEnumerable<CodeInstruction> instructions,bool picker)
        {
            var il=instructions.ToList();
            bool Call(int n,string name) => (il[n].operand as MethodInfo)?.Name==name;
            bool Branch(int n,OpCode shortOp,OpCode longOp) => il[n].opcode==shortOp || il[n].opcode==longOp;
            // Match only Party.Count > 6 or Party.Count > 6 - required.Count.
            int i=Enumerable.Range(2,il.Count-2).Single(n=>il[n].LoadsConstant(6) &&
                Call(n-2,"get_Party") && Call(n-1,"get_Count") &&
                (picker ? n+5<il.Count && (il[n+2].operand as FieldInfo)?.Name=="required" &&
                    Call(n+3,"get_Count") && il[n+4].opcode==OpCodes.Sub && Branch(n+5,OpCodes.Bgt_S,OpCodes.Bgt)
                    : n+1<il.Count && Branch(n+1,OpCodes.Ble_S,OpCodes.Ble)));
            il[i].opcode=OpCodes.Call;
            il[i].operand=AccessTools.Method(typeof(Main),nameof(Main.Limit));
            return il;
        }

        static void Warn(Exception e)
        {
            if(warned) return;
            warned=true;
            Main.Mod.Logger.Error("Could not read recruitment diagnostics: "+e.Message);
        }
        static string Context(Player p) =>
            $"area={Game.Instance.CurrentlyLoadedArea?.name} roster={p.PartyCharacters.Count}/{Main.Limit()}";
        static void Begin(Recruit __instance,MethodBase __originalMethod)
        {
            if(!Main.S.DebugLog) return;
            try
            {
                Main.Trace($"Recruit.{__originalMethod.Name} {Context(Game.Instance.Player)} batch={__instance.Recruited?.Length} " +
                    $"required={__instance.Recruited?.Count(x=>x.MustBeInParty)} skipPicker={__instance.DoNotOpenPartySelection}");
            }
            catch(Exception e) { Warn(e); }
        }
        static void Change(Player __instance,BaseUnitEntity __0,bool __1,MethodBase __originalMethod)
        {
            if(!Main.S.DebugLog) return;
            try
            {
                string option=__originalMethod.Name=="AddCompanion"?"remote":"stayInGame";
                Main.Trace($"Recruit {__originalMethod.Name} {__0.Blueprint.name} state={__0.GetCompanionState()} " +
                    $"{option}={__1} {Context(__instance)}");
            }
            catch(Exception e) { Warn(e); }
        }

        // Read-only observations. No blueprint writes, quest actions, or save data.
        static bool Logging => Main.S.DebugLog && Main.S.RecoveryLog;
        static readonly HashSet<string> states=BuildStates();
        static HashSet<string> BuildStates()
        {
            var names=new HashSet<string>(StringComparer.Ordinal){"Reunion","ReturnMercsInLab","ReturnMercsInPit",
                "SolomornePetFound","IdiraFreedByHem","RecruitUlfar","FindMerc1","FindMerc2",
                "FindMerc3_Opera","FindMerc4_Opera","FindMerc5_Opera","AbductedInCommora"};
            foreach(var who in new[]{"Abelard","Argenta","Cassia","Eogan","Heinrix","Idira","Jae","Kibellah",
                "Pascal","Solomorne","Stella","Yrliet"})
                foreach(var prefix in new[]{"Find","CanFind","Leave"}) names.Add(prefix+who);
            return names;
        }
        internal static bool Tracked(string name) => states.Contains(name);
        static void Story(EtudesSystem __instance,BlueprintEtude __0,MethodBase __originalMethod)
        {
            if(!Logging) return;
            try
            {
                if(__0!=null && Tracked(__0.name))
                    Main.Trace($"Act3 {__originalMethod.Name} {__0.name}={__instance.GetSavedState(__0)}");
            }
            catch(Exception e) { Warn(e); }
        }
        static void Objective(QuestBookEntityEntry __0,MethodBase __originalMethod)
        {
            if(!Logging) return;
            try
            {
                if(__0?.Quest?.Blueprint?.name=="Reunion_quest")
                    Main.Trace($"Act3 Reunion {__originalMethod.Name} {__0.Blueprint.name}={__0.State}");
            }
            catch(Exception e) { Warn(e); }
        }
        static void Snapshot()
        {
            if(!Logging) return;
            try
            {
                var p=Game.Instance?.Player;
                var system=p?.EtudesSystem;
                if(system==null) return;
                var active=system.GetStartedEtudes().Where(x=>x!=null && Tracked(x.name)).Select(x=>x.name).ToArray();
                if(active.Length==0) return;
                var done=system.GetCompletedEtudes().Where(x=>x!=null && Tracked(x.name)).Select(x=>x.name);
                Main.Trace($"Act3 {Context(p)} started=[{string.Join(", ",active)}] completed=[{string.Join(", ",done)}]");
            }
            catch(Exception e) { Warn(e); }
        }
    }
}
