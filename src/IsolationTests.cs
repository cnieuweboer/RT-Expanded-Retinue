using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

static class IsolationTests
{
    const BindingFlags Flags=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
    static readonly Dictionary<string,int> counts=new Dictionary<string,int> {
        {"Auto",1},{"Core",6},{"Editor",4},{"PC",3},{"Gamepad",4},{"turns",4},{"combat",6}
    };
    static string Owner(string group) => (group=="turns" || group=="combat" ? "expandedretinue." : "verify.DynamicFormationGrid.")+group;
    static string fail;
    static int remaining;
    // Offline only. Fail the last patch in a group so earlier registrations must roll back.
    static void Inject(Harmony __instance,ref MethodBase original,ref HarmonyMethod prefix,ref HarmonyMethod postfix)
    {
        string group=counts.Keys.FirstOrDefault(k=>Owner(k)==__instance.Id);
        if(group==null) return;
        if(original==null || (prefix??postfix)?.method==null) throw new Exception("Missing original or patch");
        if(__instance.Id==fail && --remaining==0) throw new MissingMethodException("Simulated failure "+fail);
        // Desktop CLR cannot emit some Unity methods with default interface implementations.
        // Keep real Harmony registration and rollback, but use one safe target per owner.
        original=typeof(IsolationTests).GetMethod(group,Flags);
        prefix=new HarmonyMethod(typeof(IsolationTests),nameof(Probe));
        postfix=null;
    }
    static void Probe() {}
    static void Auto() {}
    static void Core() {}
    static void Editor() {}
    static void PC() {}
    static void Gamepad() {}
    static void turns() {}
    static void combat() {}

    internal static void Run(Assembly mod)
    {
        var grid=mod.GetType("DynamicFormationGrid.Main",true);
        var combat=mod.GetType("ExpandedRetinue.Combat",true);
        var entry=mod.GetType("ExpandedRetinue.Main",true).GetField("Mod",Flags);
        var previous=entry.GetValue(null);
        entry.SetValue(null,Activator.CreateInstance(entry.FieldType));
        var test=new Harmony("verify.isolation");
        try
        {
            test.Patch(AccessTools.DeclaredMethod(typeof(Harmony),"Patch"),prefix:new HarmonyMethod(typeof(IsolationTests),nameof(Inject)));
            foreach(string broken in new[]{"none"}.Concat(counts.Keys))
            {
                fail=Owner(broken);
                counts.TryGetValue(broken,out remaining);
                var errors=new List<string>();
                bool installed=(bool)grid.GetMethod("Install",Flags).Invoke(null,new object[]{"verify",null,(Action<string>)errors.Add});
                if((bool)grid.GetMethod("Install",Flags).Invoke(null,new object[]{"verify",null,(Action<string>)errors.Add})!=installed)
                    throw new Exception("Repeated registration after "+broken);
                combat.GetMethod("Install",Flags).Invoke(null,null);
                var expected=new Dictionary<string,int>(counts);
                expected.Remove(broken);
                if(!expected.ContainsKey("Core")) expected.Remove("Editor");
                if(!expected.ContainsKey("Editor")) { expected.Remove("PC"); expected.Remove("Gamepad"); }
                if(!expected.ContainsKey("turns")) expected.Remove("combat");
                var owners=Harmony.GetAllPatchedMethods().SelectMany(m=>Harmony.GetPatchInfo(m).Prefixes.Select(p=>p.owner)).ToArray();
                foreach(string group in counts.Keys)
                {
                    expected.TryGetValue(group,out int wanted);
                    int actual=owners.Count(id=>id==Owner(group));
                    if(actual!=wanted) throw new Exception($"{broken}: {group} expected {wanted}, got {actual}. "+string.Join(" ",errors));
                }
                if(remaining!=0 || installed!=expected.ContainsKey("Core") ||
                   (bool)grid.GetField("pcReady",Flags).GetValue(null)!=expected.ContainsKey("PC") ||
                   (bool)grid.GetField("padReady",Flags).GetValue(null)!=expected.ContainsKey("Gamepad") ||
                   (bool)combat.GetField("ready",Flags).GetValue(null)!=expected.ContainsKey("combat"))
                    throw new Exception("Incorrect readiness after "+broken);
                foreach(var mode in new[]{"PC","Gamepad"})
                {
                    if(expected.ContainsKey(mode)) continue;
                    string view=mode=="PC" ? "FormationCharacterPCView" : "Console.FormationCharacterConsoleView";
                    var type=Assembly.Load("Code").GetType("Kingmaker.Code.UI.MVVM.View.Formation."+view,true);
                    var instance=System.Runtime.Serialization.FormatterServices.GetUninitializedObject(type);
                    foreach(var method in new[]{"Display","Unbind"})
                        if(!(bool)grid.GetMethod(method,Flags).Invoke(null,new[]{instance}))
                            throw new Exception("Suppressed native "+mode+" "+method);
                }
                foreach(var group in expected.Keys) new Harmony(Owner(group)).UnpatchAll(Owner(group));
                grid.GetField("installed",Flags).SetValue(null,null);
                foreach(var field in new[]{"pcReady","padReady"}) grid.GetField(field,Flags).SetValue(null,false);
                combat.GetField("ready",Flags).SetValue(null,false);
            }
        }
        finally
        {
            test.UnpatchAll(test.Id);
            entry.SetValue(null,previous);
        }
        Console.WriteLine("Formation and combat groups, 28 registrations and seven injected failures passed.");
    }
}
