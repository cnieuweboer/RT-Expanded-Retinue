using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using Kingmaker.AreaLogic.Cutscenes;
using Kingmaker.ElementsSystem;
using ShowActions=Kingmaker.Designers.EventConditionActionSystem.Actions;
class Verify {
    static int Main(string[] args) {
        AppDomain.CurrentDomain.AssemblyResolve += (sender,e) => {
            var name=new AssemblyName(e.Name).Name+".dll";
            foreach(string path in args) {
                var file=Path.Combine(path,name);
                if(File.Exists(file)) return Assembly.LoadFrom(file);
            }
            return null;
        };
        try { Run(); return 0; } catch(Exception e) { Console.WriteLine(e); return 1; }
    }
    const BindingFlags Flags=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Run() {
        var asm=Assembly.Load("ExpandedRetinue");
        var main=asm.GetType("ExpandedRetinue.Main");
        var scenes=asm.GetType("ExpandedRetinue.Scenes");
        var code=Assembly.Load("Code");
        VerifyBirds(asm,code);
        // Resolve both call sites in the compiled DLL. Hook installation alone
        // does not load these bodies until the first reserve enters combat.
        var hold=asm.GetType("ExpandedRetinue.Combat+Hold",true);
        foreach(var name in new[]{"Apply","Undo"}) {
            var body=PatchProcessor.GetOriginalInstructions(AccessTools.DeclaredMethod(hold,name));
            var call=body.Select(i=>i.operand).OfType<MethodInfo>().Single(m=>m.Name=="UpdateBlocker");
            if(call.DeclaringType!=code.GetType("Kingmaker.View.UnitMovementAgentBase") ||
               !call.GetParameters().Select(p=>p.ParameterType).SequenceEqual(new[]{typeof(bool),typeof(bool)}))
                throw new Exception("Unexpected movement blocker API in Hold."+name);
        }
        Console.WriteLine("Combat reserve blocker calls resolved for both hiding and restoration.");
        VerifyPortraits(asm.GetType("ExpandedRetinue.Portraits"),code);
        var common=code.GetType("Kingmaker.Code.UI.MVVM.VM.GroupChanger.GroupChangerCommonVM");
        var vm=common.BaseType;
        var accept=AccessTools.GetDeclaredMethods(vm).Single(m=>m.Name.EndsWith(".HandleAcceptChangeGroup"));
        Console.WriteLine("Confirmation hook "+accept.Name);
        var settings=Activator.CreateInstance(asm.GetType("ExpandedRetinue.Settings"));
        main.GetField("S",Flags).SetValue(null,settings);
        if(!(bool)settings.GetType().GetField("NormalizeBirdAscent").GetValue(settings))
            throw new Exception("Bird ascent default");
        VerifyDiagnostics(main,settings);
        VerifyBanters(asm,settings);
        IsolationTests.Run(asm);
        VerifyAscent(asm,code,settings);
        var cap=main.GetMethod("Limit",Flags);
        foreach(int n in new[]{-1,6,8,12,15,16,17,24,25,100}) {
            settings.GetType().GetField("Maximum").SetValue(settings,n);
            if((int)cap.Invoke(null,null)!=Math.Max(6,Math.Min(24,n))) throw new Exception("Cap");
        }
        var label=main.GetMethod("PartyLabel",Flags);
        for(int n=6;n<=24;n++) {
            var text=(string)label.Invoke(null,new object[]{n});
            if(!text.Contains(n.ToString()) || text.Contains("(experimental)")!=(n>16))
                throw new Exception("Party size label "+n);
        }
        Console.WriteLine("Party size label checked at every setting from 6 to 24.");
        Check(main,"Picker",common.GetConstructors().Single(),3);
        Check(main,"Manual",AccessTools.Method(vm,"CanMoveCharacterFromRemoteToParty"),1);
        var rec=asm.GetType("ExpandedRetinue.Recruitment");
        var action=code.GetType("Kingmaker.Designers.EventConditionActionSystem.Actions.Recruit");
        foreach(bool picker in new[]{false,true}) {
            var target=AccessTools.DeclaredMethod(action,picker?"ShowPartyInterface":"RunAction");
            var il=PatchProcessor.GetOriginalInstructions(target);
            var saved=il.Select(i=>new CodeInstruction(i)).ToArray();
            var edit=rec.GetMethod(picker?"PickerLimit":"RecruitLimit",Flags);
            var result=((IEnumerable<CodeInstruction>)edit.Invoke(null,new object[]{il})).ToArray();
            if(result.Length!=saved.Length) throw new Exception("Recruitment IL length changed");
            var k=Enumerable.Range(0,result.Length).Single(j=>saved[j].opcode!=result[j].opcode ||
                !Equals(saved[j].operand,result[j].operand));
            if(!saved[k].LoadsConstant(6) || !result[k].Calls(cap)) throw new Exception("Unexpected recruitment edit");
            // Execute the actual patched threshold and branch for a range of simulated party counts.
            var test=new DynamicMethod("OverCapacity",typeof(bool),new[]{typeof(int),typeof(int)},main,true);
            var gen=test.GetILGenerator();
            var jump=gen.DefineLabel();
            gen.Emit(OpCodes.Ldarg_0);
            gen.Emit(result[k].opcode,(MethodInfo)result[k].operand);
            if(picker) { gen.Emit(OpCodes.Ldarg_1); gen.Emit(result[k+4].opcode); }
            gen.Emit(result[k+(picker?5:1)].opcode,jump);
            gen.Emit(picker?OpCodes.Ldc_I4_0:OpCodes.Ldc_I4_1);
            gen.Emit(OpCodes.Ret);
            gen.MarkLabel(jump);
            gen.Emit(picker?OpCodes.Ldc_I4_1:OpCodes.Ldc_I4_0);
            gen.Emit(OpCodes.Ret);
            var check=(Func<int,int,bool>)test.CreateDelegate(typeof(Func<int,int,bool>));
            foreach(bool enabled in new[]{false,true}) foreach(int limit in Enumerable.Range(6,11)) {
                settings.GetType().GetField("Maximum").SetValue(settings,limit);
                settings.GetType().GetField("Expand").SetValue(settings,enabled);
                for(int count=0;count<=21;count++) for(int required=0;required<=5;required++)
                    if(check(count,required)!=(count+(picker?required:0)>(enabled?limit:6))) throw new Exception(target.Name);
            }
            Console.WriteLine(target.Name+" passed all limits, mandatory slots and vanilla fallback. One instruction changed.");
        }
        bool Track(string n) => (bool)rec.GetMethod("Tracked",Flags).Invoke(null,new object[]{n});
        foreach(string name in "Abelard Argenta Cassia Eogan Heinrix Idira Jae Kibellah Pascal Solomorne Stella Yrliet".Split(new[]{' '}))
            if(!Track("Find"+name)) throw new Exception("Missing state "+name);
        if(!Track("CanFindStella") || !Track("Reunion") || Track("FindMyBody") || Track("Chapter04")) throw new Exception("Recovery filter");
        foreach(var observer in new[]{"Kingmaker.Player:AddCompanion,RemoveCompanionInternal",
            "Kingmaker.Controllers.TurnBased.TurnController:OnAreaDidLoad",
            "Kingmaker.AreaLogic.Etudes.EtudesSystem:StartEtudeInternal,InternalMarkCompleted,UnstartEtude,HandleQuestObjectiveStarted,HandleQuestObjectiveBecameVisible,HandleQuestObjectiveCompleted,HandleQuestObjectiveFailed"}){
            var fields=observer.Split(new[]{':'});
            foreach(string method in fields[1].Split(new[]{','}))
                if(AccessTools.DeclaredMethod(code.GetType(fields[0]),method)==null) throw new Exception(method);
        }
        Console.WriteLine("Recovery filters and logging targets passed.");
        var match=main.GetMethod("Match",Flags).MakeGenericMethod(typeof(string));
        var pool=new List<string>{"a","b","c","n1","n2","pet","extra"};
        foreach(var test in new[]{new {nav=false,room=8,want="b,n2,a"},new {nav=true,room=8,want="b,a"},
            new {nav=false,room=2,want="b,n2"},new {nav=false,room=0,want=""}}) {
            var result=(List<string>)match.Invoke(null,new object[]{new[]{"missing","pet","b","b","n2","n1","a"},pool,
                (Func<string,string>)(x=>x),(Func<string,bool>)(x=>x!="pet"),(Func<string,bool>)(x=>x.StartsWith("n")),test.nav,test.room,true});
            if(string.Join(",",result)!=test.want) throw new Exception("Roster mismatch");
        }
        foreach(bool mandatoryNav in new[]{true,false}) {
            var restored=(List<string>)match.Invoke(null,new object[]{new[]{"missing","pet","n2","n2","b","n1","a"},pool,
                (Func<string,string>)(x=>x),(Func<string,bool>)(x=>x!="pet"),(Func<string,bool>)(x=>x.StartsWith("n")),mandatoryNav,3,false});
            if(string.Join(",",restored)!="n2,b,n1") throw new Exception("Restored Navigator roster");
        }
        Console.WriteLine("Multiple restored Navigators, restricted defaults, roster filtering and capacity passed.");
        var all=Enumerable.Range(1,23).Select(n=>"u"+n).ToList();
        var selected=(List<string>)match.Invoke(null,new object[]{all.ToArray(),all,(Func<string,string>)(x=>x),
            (Func<string,bool>)(x=>true),(Func<string,bool>)(x=>false),false,23,false});
        if(!selected.SequenceEqual(all)) throw new Exception("24-character roster");
        var combat=asm.GetType("ExpandedRetinue.Combat");
        var grid=code.GetType("Kingmaker.Controllers.CustomGridNodeController",true);
        var getNodes=AccessTools.DeclaredMethod(grid,"GetUnitNodes");
        var prefix=combat.GetMethod("ReserveNodes",Flags);
        var empty=AccessTools.Field(getNodes.ReturnType,"Empty").GetValue(null);
        if(!getNodes.IsStatic || prefix.GetParameters()[0].ParameterType!=getNodes.GetParameters().Single().ParameterType ||
           prefix.GetParameters()[1].ParameterType!=getNodes.ReturnType.MakeByRefType() ||
           !(bool)prefix.Invoke(null,new object[]{null,empty}) ||
           !(bool)getNodes.ReturnType.GetProperty("IsEmpty").GetValue(empty,null) ||
           ((IEnumerable)empty).Cast<object>().Any()) throw new Exception("Reserve grid footprint");
        var tick=AccessTools.GetDeclaredMethods(grid).Single(m=>m.Name.EndsWith(".Tick"));
        if(!PatchProcessor.GetOriginalInstructions(tick).Any(i=>i.Calls(getNodes)) ||
           !PatchProcessor.GetOriginalInstructions(AccessTools.DeclaredMethod(hold,"CheckBlocker")).Any(i=>(i.operand as MethodInfo)?.Name=="Unblock") ||
           !PatchProcessor.GetOriginalInstructions(AccessTools.DeclaredMethod(hold,"CheckReturnTile")).Any(i=>(i.operand as MethodInfo)?.Name=="SnapToGrid"))
            throw new Exception("Grid, blocker or return tile hook");
        Console.WriteLine("Reserve grid cache target, empty footprint, inactive bypass and return tile calls passed.");
        VerifyReserveRefresh(asm,hold,combat);
        VerifyRandomParty(code,combat);
        var sheathe=(Func<bool,bool,bool,bool,int,bool>)combat.GetMethod("ShouldSheathe",Flags)
            .CreateDelegate(typeof(Func<bool,bool,bool,bool,int,bool>));
        for(int mask=0;mask<16;mask++) for(int requests=0;requests<=3;requests++)
            if(sheathe((mask&1)!=0,(mask&2)!=0,(mask&4)!=0,(mask&8)!=0,requests)
               !=(mask==3 && requests==1)) throw new Exception("Reserve weapon pose");
        var hands=code.GetType("Kingmaker.View.Equipment.UnitViewHandsEquipment",true);
        var visual=AccessTools.Field(hands,"m_ShouldBeInCombatVisual");
        var stance=PatchProcessor.GetOriginalInstructions(AccessTools.DeclaredMethod(hold,"RestoreStance"));
        if(visual==null || visual.FieldType.GetProperty("GuardCount")==null ||
            stance.Count(i=>i.Calls(AccessTools.DeclaredMethod(hands,"SetCombatVisualState")))!=1 ||
            stance.Any(i=>i.Calls(AccessTools.DeclaredMethod(hands,"SetCombatState"))))
            throw new Exception("Reserve weapon API");
        Console.WriteLine("Reserve weapon stance, active combat, scripted poses and stacked requests passed.");
        var ids=new HashSet<string>{"reserve","active-pet","guest","RT"};
        bool Ex(string u,string master,bool pet,bool normal=true,bool member=true,bool respect=true,bool required=false) =>
            (bool)combat.GetMethod("Excluded",Flags).Invoke(null,new object[]{ids,u,master,pet,normal,member,respect,required});
        foreach(bool pet in new[]{true,false}) {
            string who=pet?"pet":"reserve";
            if(!Ex(who,"reserve",pet) || Ex(who,"reserve",pet,required:true) ||
                !Ex(who,"reserve",pet,respect:false,required:true) || !Ex(who,"reserve",pet) ||
                Ex(who,"reserve",pet,normal:false,respect:false,required:true)) throw new Exception("Quest override");
        }
        var scripted=combat.GetMethod("ScriptedReinforcements",Flags);
        bool Reinforcement(string area) => (bool)scripted.Invoke(null,new object[]{area});
        const string soloStart="a202470659314ddaa19acbab848e675a";
        var fixes=settings.GetType().GetField("SpecialCutscenes");
        var position=settings.GetType().GetField("Position");
        if(!(bool)fixes.GetValue(settings)) throw new Exception("Special cutscene default");
        bool SceneCheck(string check,params object[] args) => (bool)scenes.GetMethod(check,Flags).Invoke(null,args);
        foreach(bool special in new[]{false,true})
        foreach(bool general in new[]{false,true}) {
            fixes.SetValue(settings,special);
            position.SetValue(settings,general);
            bool door=SceneCheck("IsFirstDoor","ee459c96db5f43018da96730b6f3775d","30df61a5209e476485e7eda4d805294f");
            bool show=SceneCheck("IsShow","b0dce4ccd81b49f49807875fc3ac7fa0","b3e17d13cabb47c08d68402ca71c0a28");
            if(door!=special || show!=special || Reinforcement(soloStart)!=special ||
               SceneCheck("UsePlacement",false,false)!=general ||
               SceneCheck("UsePlacement",door,false)!=(general || special) ||
               SceneCheck("UsePlacement",show,false)!=(general || special))
                throw new Exception("Disabled scene fixes must follow ordinary placement");
        }
        Console.WriteLine("All four generic/special cutscene combinations and cabin scope passed.");
        if(Reinforcement(null) || Reinforcement("") || Reinforcement("RE_Unique_SoloStart") ||
           Reinforcement("d9eb98fec8164022bdf97168fd4fc891") || !Reinforcement(soloStart) ||
           !Reinforcement(soloStart.ToUpperInvariant())) throw new Exception("Solo encounter scope");
        if(!PatchProcessor.GetOriginalInstructions(combat.GetMethod("Required",Flags)).Any(i=>i.Calls(scripted)))
            throw new Exception("Encounter override missing from quest check");
        foreach(bool pet in new[]{false,true}) {
            string who=pet?"pet":"reserve";
            foreach(bool respect in new[]{false,true})
                foreach(string area in new[]{null,soloStart,soloStart,"another-area"}) {
                    bool required=Reinforcement(area);
                    if(Ex(who,"reserve",pet,respect:respect,required:required)!=(area!=soloStart || !respect) ||
                       Ex(who,"reserve",pet,member:false,respect:respect,required:required) ||
                       Ex(who,"reserve",pet,normal:false,respect:respect,required:required))
                        throw new Exception("Scripted arrival, opt-out or area exit");
                }
        }
        Console.WriteLine("SoloStart area scope, reinforcement owner and pet, override opt-out and area exit passed.");
        bool Listed(string s,string id) => (bool)combat.GetMethod("InRequiredList",Flags).Invoke(null,new object[]{s,id});
        if(!Listed("\na\nbb\n","bb") || Listed("\na\nbb\n","b") || Listed(null,"a") || Listed("\na\n","bb"))
            throw new Exception("Picker requirement boundary");
        var requiredField=AccessTools.Field(vm,"RequiredUnits");
        if(requiredField==null || requiredField.FieldType!=combat.GetMethod("CaptureRequired",Flags).GetParameters()[1].ParameterType ||
            AccessTools.Method(code.GetType("Kingmaker.UnitLogic.Parts.PartPartyLock"),"IsLocked")==null)
            throw new Exception("Quest hooks");
        Console.WriteLine("Quest hooks, owner and pet override, opt-out, unlock and picker ID matching passed.");
        if(!Ex("reserve",null,false) || !Ex("reserve-pet","reserve",true) || Ex("active",null,false) ||
            Ex("active-pet","active",true) || Ex("guest",null,false,true,false) || Ex("RT",null,false,true,false) ||
            Ex("reserve",null,false,false) || Ex("reserve-pet","reserve",true,false) || Ex("unknown",null,false))
            throw new Exception("Combat eligibility");
        foreach(bool on in new[]{true,false}) {
            var data=combat.GetMethod("Encode",Flags).Invoke(null,new object[]{on,ids,"leader"});
            var copy=new HashSet<string>{"old"};
            var input=new object[]{data,copy,null};
            if((bool)combat.GetMethod("Read",Flags).Invoke(null,input)!=on || !copy.SetEquals(ids) || (string)input[2]!="leader")
                throw new Exception("Reserve data round trip");
            input[0]=null;
            if((bool)combat.GetMethod("Read",Flags).Invoke(null,input) || copy.Count!=0 || input[2]!=null)
                throw new Exception("Unconfigured save");
        }
        foreach(string target in new[]{"Combat.UnitCombatJoinController:CanJoinCombat,ShouldStartCombat",
             "Combat.PartUnitCombatState:JoinCombat","TurnBased.TurnController:EnterTb,ExitTb,OnAreaBeginUnloading,OnAreaDidLoad,Tick"}) {
            var x=target.Split(new[]{':'});
            foreach(var method in x[1].Split(new[]{','})) {
                var hook=AccessTools.DeclaredMethod(code.GetType("Kingmaker.Controllers."+x[0]),method);
                if(hook==null || PatchProcessor.GetOriginalInstructions(hook).Count==0) throw new Exception(method);
            }
        }
        Console.WriteLine("24-character roster, reserve rules, pets, story bypass, save preferences and combat hook targets passed.");
        foreach(var name in new[]{"CommandTranslocateParty","CommandMoveParty"}) {
            var command=code.GetType("Kingmaker.AreaLogic.Cutscenes.Commands."+name);
            var run=AccessTools.DeclaredMethod(command,"OnRun");
            var enter=scenes.GetMethod("Enter",Flags).GetParameters();
            if(!enter[0].ParameterType.IsAssignableFrom(command) ||
               enter[1].ParameterType!=run.GetParameters()[0].ParameterType ||
               !PatchProcessor.GetOriginalInstructions(run).Any(i=>i.operand is MethodInfo m && m.Name=="Distribute"))
                throw new Exception("Boarding hook "+name);
            if(name=="CommandTranslocateParty") Check(scenes,"Distribution",AccessTools.Method(command,"Distribute"),1);
            Check(scenes,"Position",(MethodInfo)scenes.GetMethod("Callback",Flags).Invoke(null,new object[]{command}),1);
        }
        VerifyFirstDoor(scenes);
        var compact=scenes.GetMethod("Compact",Flags);
        foreach(bool line in new[]{false,true}) {
            var slots=Enumerable.Range(0,6).Select(i=>{
                float x=line?i*0.7f:i%3, z=line?0:i/3;
                return new Vector3(9+x-z,2,-27+x+z);
            }).ToList();
            for(int i=6;i<(line?8:24);i++) {
                var call=new object[]{slots,slots[0],null};
                if(!(bool)compact.Invoke(null,call)) throw new Exception("No lift position");
                var pos=(Vector3)call[2];
                float x=(pos.x-9+pos.z+27)/2, z=(pos.z+27-pos.x+9)/2;
                if(x<-.001f || x>(line?3.501f:2.001f) || z<-.001f || z>(line?.001f:1.001f) ||
                   pos.y!=2 || slots.Any(p=>(p-pos).sqrMagnitude<.09f)) throw new Exception("Lift bounds");
                slots.Add(pos);
            }
        }
        foreach(float height in new[]{0f,2f}) {
            var slots=Enumerable.Repeat(Vector3.zero,6).ToList();
            slots[5]=new Vector3(height,height,0);
            var call=new object[]{slots,slots[0],null};
            if((bool)compact.Invoke(null,call) || !slots[0].Equals(call[2])) throw new Exception("Lift fallback");
        }
        Console.WriteLine("Boarding hooks, rotated and linear platforms, 24 placements and fallback passed.");
        VerifyRaisedMarkers(scenes);
        VerifySpectators(scenes);

        VerifyPetVisibility(asm);
        foreach(int width in Enumerable.Range(1,6)) {
            var pts=((IEnumerable<Vector3>)scenes.GetMethod("Candidates",Flags).Invoke(null,new object[]{Vector3.zero,Vector3.forward,1.5f,width})).ToList();
            if(pts.Distinct().Count()!=width*4 || pts.Any(v=>v.z>=0) || Math.Abs(pts.Average(v=>v.x))>0.01) throw new Exception("Row geometry");
        }
        Console.WriteLine("Cap and cutscene geometry passed.");
    }
    static void VerifyBanters(Assembly asm,object settings)
    {
        if((bool)settings.GetType().GetField("LocationBanters").GetValue(settings))
            throw new Exception("Location banters should be opt-in");
        var type=asm.GetType("ExpandedRetinue.Banters",true);
        var ids=(HashSet<string>)type.GetField("LocalLists",Flags).GetValue(null);
        if(ids.Count!=105 || !ids.Contains("110f651041ea44de8e155896494b5591") ||
           ids.Contains("7a7de776863c45c4b906b1ce5be36004") || ids.Contains("eae4b350918f4dce895277f161fdf6e8"))
            throw new Exception("Banter list classification");
        var h=new Harmony("verify.locationbanters");
        try {
            type.GetMethod("Install",Flags).Invoke(null,new object[]{h});
            var methods=h.GetPatchedMethods().Select(m=>m.Name).ToArray();
            if(methods.Length!=4 || new[]{"RunAction","GetWeightedBarkBanters","HandleBarkBanter","Tick"}.Except(methods).Any())
                throw new Exception("Banter hook inventory");
            Console.WriteLine("Location banter default, list IDs and four native Harmony targets passed.");
        } finally { h.UnpatchAll(h.Id); }
    }

    static void VerifyDiagnostics(Type main,object settings)
    {
        var type=settings.GetType();
        var extended=type.GetField("ExtendedDiagnostics");
        if((bool)extended.GetValue(settings)) throw new Exception("Diagnostics default");
        const BindingFlags instance=BindingFlags.Instance|BindingFlags.NonPublic;
        var capture=type.GetMethod("CaptureDiagnostics",instance);
        var pending=type.GetProperty("RestartPending",instance);
        var groups=new List<string>();
        Action<string,Action<Harmony>> record=(id,hook)=>groups.Add(id);
        var xml=new System.Xml.Serialization.XmlSerializer(type);
        var legacy=xml.Deserialize(new StringReader("<Settings><Maximum>16</Maximum><DebugLog>true</DebugLog><CabinAmbushFix>false</CabinAmbushFix><RecoveryLog>true</RecoveryLog><NormalizeBirdAscent>false</NormalizeBirdAscent></Settings>"));
        if((bool)extended.GetValue(legacy) ||
           (int)type.GetField("Maximum").GetValue(legacy)!=16 || (bool)type.GetField("SpecialCutscenes").GetValue(legacy) ||
           (bool)type.GetField("NormalizeBirdAscent").GetValue(legacy)) throw new Exception("Legacy diagnostics migration");
        foreach(bool enabled in new[]{false,true,true,false})
        {
            var oldXml=$"<Settings><ExtendedDiagnostics>{enabled.ToString().ToLowerInvariant()}</ExtendedDiagnostics><Act3Diagnostics>{(!enabled).ToString().ToLowerInvariant()}</Act3Diagnostics></Settings>";
            var migrated=xml.Deserialize(new StringReader(oldXml));
            if((bool)extended.GetValue(migrated)!=enabled) throw new Exception("Retired toggle changed diagnostics");
            extended.SetValue(settings,enabled);
            var expected=enabled ? new[]{"portraitLog","recruitmentLog","recoveryLog"} : new string[0];
            if((bool)pending.GetValue(settings)==groups.SequenceEqual(expected)) throw new Exception("Restart reminder");
            var buffer=new StringWriter();
            xml.Serialize(buffer,settings);
            var saved=xml.Deserialize(new StringReader(buffer.ToString()));
            if(!extended.GetValue(saved).Equals(extended.GetValue(settings)) || buffer.ToString().Contains("Act3Diagnostics"))
                throw new Exception("Saving diagnostic settings");
            var previous=groups.ToArray();
            groups.Clear();
            main.GetMethod("InstallDiagnostics",Flags).Invoke(null,new object[]{record});
            if(!groups.SequenceEqual(previous)) throw new Exception("Live diagnostic mode changed");
            capture.Invoke(settings,null);
            groups.Clear();
            main.GetMethod("InstallDiagnostics",Flags).Invoke(null,new object[]{record});
            if(!groups.SequenceEqual(expected) || (bool)pending.GetValue(settings)) throw new Exception("Diagnostic groups "+enabled);
        }
        Console.WriteLine("Diagnostic defaults, legacy XML, settings round trip, restart-only changes and optional patch groups passed.");
    }
    static void VerifyRandomParty(Assembly code,Type combat) {
        var action=code.GetType("Kingmaker.UnitLogic.Mechanics.Actions.ContextActionOnAllUnitsInCombat",true);
        var filter=AccessTools.DeclaredMethod(action,"FilterTargetsByStat");
        var hook=combat.GetMethod("FilterRandomParty",Flags);
        var listType=filter.GetParameters().Single().ParameterType;
        var list=(IList)Activator.CreateInstance(listType);
        var instructions=PatchProcessor.GetOriginalInstructions(AccessTools.DeclaredMethod(action,"RunAction"));
        int call=instructions.FindIndex(i=>i.Calls(filter));
        int draw=instructions.FindIndex(i=>(i.operand as MethodInfo)?.Name=="Random");
        if(call<0 || draw<=call || filter.IsStatic || hook.GetParameters()[1].ParameterType!=listType)
            throw new Exception("Random party filter must precede the native draw");
        var instance=System.Runtime.Serialization.FormatterServices.GetUninitializedObject(action);
        var held=(IDictionary)combat.GetField("held",Flags).GetValue(null);
        var unitType=code.GetType("Kingmaker.EntitySystem.Entities.UnitEntity",true);
        object Unit()=>System.Runtime.Serialization.FormatterServices.GetUninitializedObject(unitType);
        var first=Unit(); var reserve=Unit(); var pet=Unit(); var last=Unit();
        void Check(bool party,bool random,object[] input,params object[] expected) {
            action.GetField("OnlyParty").SetValue(instance,party);
            action.GetField("ActionsOnRandomTarget").SetValue(instance,random);
            list.Clear();
            foreach(var item in input) list.Add(item);
            hook.Invoke(null,new object[]{instance,list});
            if(!list.Cast<object>().SequenceEqual(expected)) throw new Exception("Unexpected party candidates");
        }
        var all=new[]{first,reserve,pet,last};
        Check(true,true,all,all);
        try {
            held.Add(reserve,null); held.Add(pet,null);
            Check(false,false,all,all);
            Check(false,true,all,all);
            Check(true,false,all,all);
            Check(true,true,all,first,last);
            Check(true,true,new[]{reserve,pet});
            held.Remove(reserve);
            Check(true,true,all,first,reserve,last);
        } finally { held.Clear(); }
        Console.WriteLine("Random party filter, order, held pets, empty pool and native draw order passed.");
    }
    static void VerifyReserveRefresh(Assembly asm,Type hold,Type combat) {
        var type=asm.GetType("ExpandedRetinue.Combat+ReserveRefresh",true);
        var state=Activator.CreateInstance(type);
        bool Test(string method,object arg) =>
            (bool)AccessTools.DeclaredMethod(type,method).Invoke(state,new object[]{arg});
        void Schedule(float fade) => AccessTools.DeclaredMethod(type,"Schedule").Invoke(state,new object[]{10f,fade});
        var view=new object();
        if(Test("Track",null) || !Test("Track",view)) throw new Exception("Missing or late reserve view");
        Schedule(0.6f);
        if(Test("Track",view) || Test("Request",10.7f) || !Test("Request",10.81f) ||
           Test("Request",11f) || Test("Check",11f) || !Test("Check",11.2f) ||
           Test("Check",13f) || Test("Request",15f)) throw new Exception("Reserve refresh timing");
        if(!Test("Track",new object())) throw new Exception("Replacement reserve view");
        Schedule(0f);
        Test("Track",null);
        if(Test("Request",11f) || Test("Check",12f)) throw new Exception("Released view refreshed");
        Test("Track",view);
        Schedule(0f);
        if(Test("Request",10.1f) || !Test("Request",10.3f)) throw new Exception("No-fade delay");
        var check=AccessTools.DeclaredMethod(hold,"CheckEquipment");
        if(!PatchProcessor.GetOriginalInstructions(AccessTools.DeclaredMethod(combat,"Sync")).Any(i=>i.Calls(check)) ||
           !PatchProcessor.GetOriginalInstructions(check).Any(i=>(i.operand as MethodInfo)?.Name=="MarkRenderersAndCollidersAreUpdated"))
            throw new Exception("Missing native reserve renderer refresh");
        Console.WriteLine("Reserve renderer refresh delay, one-shot, replacement, cancellation and native hook passed.");
    }

    static void VerifyFirstDoor(Type scenes) {
        const string scene="ee459c96db5f43018da96730b6f3775d", walk="30df61a5209e476485e7eda4d805294f";
        var match=scenes.GetMethod("IsFirstDoor",Flags);
        bool Matches(string a,string b) => (bool)match.Invoke(null,new object[]{a,b});
        if(!Matches(scene,walk) || Matches(scene,"other") || Matches(null,walk))
            throw new Exception("Door scope");
        var inside=scenes.GetMethod("InsideDoor",Flags);
        bool Allowed(Vector3 v) => (bool)inside.Invoke(null,new object[]{v});
        foreach(float z in new[]{62.775f,64.125f,65.475f,66.825f})
            if(Allowed(new Vector3(65.475f,7.52f,z))) throw new Exception("Unsafe door tile");
        var slots=new List<Vector3>();
        foreach(float z in new[]{58.725f,60.075f,61.425f})
            foreach(float x in new[]{65.475f,64.125f}) slots.Add(new Vector3(x,7.425f,z));
        if(!slots.All(Allowed)) throw new Exception("Door marker rejected");
        var anchor=new Vector3(64.8f,7.52f,58.725f);
        var fits=scenes.GetMethod("FitsGround",Flags);
        foreach(var point in (IEnumerable<Vector3>)scenes.GetMethod("DoorPoints",Flags).Invoke(null,new object[]{anchor.y})) {
            if(!Allowed(point) || point.z>61.43f ||
               !(bool)fits.Invoke(null,new object[]{slots,anchor,anchor.y,point,point}))
                throw new Exception("Invalid or overlapping door candidate "+point);
            slots.Add(point);
        }
        if(slots.Count<24) throw new Exception("Too few door candidates");
        Console.WriteLine("TheLure_FirstDoorClose scope, threshold and "+(slots.Count-6)+" distinct candidate positions passed.");
    }

    static void VerifyPortraits(Type patch,Assembly code) {
        var restore=(Func<string,List<string>,List<string>>)patch.GetMethod("Restore",Flags)
            .CreateDelegate(typeof(Func<string,List<string>,List<string>>));
        var merge=(Func<string,List<string>,string>)patch.GetMethod("Merge",Flags)
            .CreateDelegate(typeof(Func<string,List<string>,string>));
        var units="rt abelard idira pet:idira argenta cassia pet:cassia kibellah pasqal heinrix jae eogunn pet:pasqal pet:rt".Split(new[]{' '}).ToList();
        var chosen="rt abelard pasqal pet:rt eogunn pet:pasqal argenta cassia pet:cassia kibellah heinrix idira pet:idira jae".Split(new[]{' '}).ToList();
        string saveA=merge(null,chosen);
        string saveB=merge(saveA,units);
        var participating=(Func<List<string>,Func<string,bool>,List<string>>)patch.GetMethod("Participating",Flags)
            .MakeGenericMethod(typeof(string)).CreateDelegate(typeof(Func<List<string>,Func<string,bool>,List<string>>));
        // Simulate deployment, a fresh VM on reload, and combat exit. Only units
        // actually held are hidden. The saved exploration order never shrinks.
        var held=new HashSet<string>{"idira","pet:idira","jae"};
        var initial=units.ToList();
        foreach(var source in new[]{units,units.AsEnumerable().Reverse().ToList()}) {
            var display=restore(saveA,participating(source,held.Contains));
            if(display.Count!=11 || !display.SequenceEqual(chosen.Where(id=>!held.Contains(id))) ||
               !display.Contains("cassia") || !display.Contains("pet:cassia")) throw new Exception("Combat portraits");
        }
        held.Clear();
        if(!restore(saveA,participating(units,held.Contains)).SequenceEqual(chosen) || !units.SequenceEqual(initial))
            throw new Exception("Exploration order after combat");
        for(int size=1;size<=48;size++) {
            var full=Enumerable.Range(0,48).Select(x=>x.ToString()).ToList();
            var shown=participating(full,id=>int.Parse(id)>=size);
            int last=Math.Max(0,shown.Count-12);
            if(shown.Count!=size || (last>0)!=(size>12) ||
               !shown.Skip(last).Take(12).SequenceEqual(full.Skip(last).Take(Math.Min(size,12))))
                throw new Exception("Filtered page "+size);
        }
        if(!restore(null,units).SequenceEqual(units) || !restore(saveB,chosen).SequenceEqual(units) ||
           !restore(saveA,units.AsEnumerable().Reverse().ToList()).SequenceEqual(chosen))
            throw new Exception("Save-specific portrait order");
        var reduced=chosen.Where(id=>id!="cassia" && id!="pet:cassia").ToList();
        if(!restore(saveA,reduced).SequenceEqual(reduced)) throw new Exception("Partial roster");
        reduced.Reverse();
        var edited=merge(saveA,reduced);
        var returned=restore(edited,units);
        if(returned[7]!="cassia" || returned[8]!="pet:cassia" ||
            !restore(edited,units.Where(id=>reduced.Contains(id)).ToList()).SequenceEqual(reduced))
            throw new Exception("Returning portrait positions");
        var joined=units.Concat(new[]{"new","pet:new"}).ToList();
        if(!restore(saveA,joined).SequenceEqual(chosen.Concat(new[]{"new","pet:new"})) ||
           !restore("rt\nrt\nunknown\n",units).SequenceEqual(units))
            throw new Exception("New or stale portrait IDs");
        for(int n=1;n<=48;n++) {
            var all=Enumerable.Range(0,n).Select(i=>"unit"+i).ToList();
            var old=merge(null,all);
            var next=all.Where((id,i)=>i%3!=1).Reverse().Concat(new[]{"added"}).ToList();
            var updated=merge(old,next);
            if(!restore(updated,next.AsEnumerable().Reverse().ToList()).SequenceEqual(next) ||
                merge(updated,next)!=updated || !restore(old,all).SequenceEqual(all))
                throw new Exception("Portrait order round trip "+n);
        }
        Console.WriteLine("Per-save portrait order, off-screen slots, changing rosters, pets and stale IDs passed.");
        var bar=code.GetType("Kingmaker.Code.UI.MVVM.View.Party.PC.PartyPCView");
        var portrait=code.GetType("Kingmaker.Code.UI.MVVM.View.Party.PC.PartyCharacterPCView");
        var party=code.GetType("Kingmaker.Code.UI.MVVM.VM.Party.PartyVM");
        foreach(var target in new[]{AccessTools.PropertySetter(party,"StartIndex"),AccessTools.DeclaredMethod(party,"SelectShiftedCharacter")}) {
            ILGenerator generator;
            var original=PatchProcessor.GetOriginalInstructions(target,out generator);
            var modified=((IEnumerable<CodeInstruction>)patch.GetMethod("FilterReads",Flags)
                .Invoke(null,new object[]{original,generator})).ToList();
            int reads=target.Name=="set_StartIndex"?6:1;
            if(modified.Count!=original.Count+reads*3 || modified.Count(i=>i.Calls(patch.GetMethod("VisibleGroup",Flags)))!=reads)
                throw new Exception("Combat portrait filter "+target.Name);
        }
        Console.WriteLine("Combat portraits, simulated reload, 1-48 visible units, paging and keyboard hooks passed.");
        foreach(var hook in new[]{AccessTools.DeclaredMethod(bar,"BindViewImplementation"),
            AccessTools.DeclaredMethod(bar,"UpdateLayout"),AccessTools.DeclaredMethod(portrait,"OnBeginDrag"),
            AccessTools.DeclaredMethod(portrait,"SetSelected"),AccessTools.DeclaredMethod(code.GetType("Kingmaker.Code.UI.MVVM.VM.Party.PartyCharacterVM"),"HandleUnitClick"),
            AccessTools.DeclaredMethod(bar,"HandleSwitchPartyCharacters"),AccessTools.DeclaredMethod(portrait,"OnEndDrag"),
            AccessTools.PropertySetter(party,"StartIndex"),AccessTools.DeclaredMethod(party,"LinkPetsAndMasters")})
            if(hook==null || PatchProcessor.GetOriginalInstructions(hook).Count==0) throw new Exception("Portrait hook");
        if(AccessTools.Field(bar,"m_Characters")==null || AccessTools.Field(party,"m_StartIndex")==null ||
            AccessTools.Field(party,"m_PetAndMasterIndexMap")==null) throw new Exception("Portrait fields");
        var layout=patch.GetMethod("Layout",Flags).MakeGenericMethod(typeof(object));
        var ordered=(Func<float[],bool>)patch.GetMethod("InOrder",Flags).CreateDelegate(typeof(Func<float[],bool>));
        var positions=Enumerable.Range(0,12).Select(i=>110f*i-605f).ToArray();
        if(!ordered(positions)) throw new Exception("Valid portrait layout");
        positions[11]=positions[0];
        if(ordered(positions)) throw new Exception("Last portrait covering first");
        positions[11]=605f;
        positions[4]=positions[5]+5f;
        if(ordered(positions)) throw new Exception("Crossed portraits");
        Console.WriteLine("Portrait layout checks detected last-on-first overlap and crossed slots.");
        var diff=patch.GetMethod("Differences",Flags).MakeGenericMethod(typeof(object));
        var group=Enumerable.Range(0,48).Select(x=>new object()).ToArray();
        // Reproduce the 14-unit snap-back. The live roster returns to its
        // original order between swaps and again before mouse-up.
        var capture=patch.GetMethod("Capture",Flags).MakeGenericMethod(typeof(object));
        var roster=group.Take(14).ToList();
        var order=roster.ToList();
        foreach(var drag in new[]{new[]{0,1,10},new[]{2,11,3}}) {
            int first=drag[0], from=drag[1], to=drag[2];
            var page=order.GetRange(first,12);
            var actor=page[from];
            int step=Math.Sign(to-from);
            for(int i=from;i!=to;i+=step) {
                page[i]=page[i+step]; page[i+step]=actor;
                if(!(bool)capture.Invoke(null,new object[]{order,page.ToArray(),first})) throw new Exception("Capture swap");
            }
            if(!(bool)capture.Invoke(null,new object[]{order,page.ToArray(),first})) throw new Exception("Capture drop");
            foreach(int offset in new[]{0,1,2,1,0,first}) {
                var refill=roster.GetRange(offset,12);
                foreach(int i in (int[])diff.Invoke(null,new object[]{refill,order,offset})) refill[i]=order[offset+i];
                if(!refill.SequenceEqual(order.GetRange(offset,12)) ||
                   !(bool)capture.Invoke(null,new object[]{order,refill.ToArray(),offset})) throw new Exception("Scroll after drag");
            }
            if(order[first+to]!=actor || !roster.SequenceEqual(group.Take(14)) || order.Distinct().Count()!=14)
                throw new Exception("Portrait snapped back");
        }
        var snapshot=order.ToArray();
        if((bool)capture.Invoke(null,new object[]{order,Enumerable.Repeat(group[0],12).ToArray(),0}) ||
           (bool)capture.Invoke(null,new object[]{order,group.Skip(14).Take(12).ToArray(),0}) ||
           !snapshot.SequenceEqual(order)) throw new Exception("Invalid capture");
        Console.WriteLine("14-unit drag, release, scroll and return with independent roster passed.");
        var visible=group.Take(12).ToArray();
        var elements=Enumerable.Range(0,12).Select(x=>new object()).ToArray();
        var before=new object();
        var after=new object();
        foreach(int count in new[]{13,16,19,32,48}) {
            var actual=group.Take(count).ToArray();
            foreach(int offset in Enumerable.Range(0,count-11).Concat(Enumerable.Range(0,count-11).Reverse())) {
                var original=actual.ToArray();
                var changed=(int[])diff.Invoke(null,new object[]{visible,actual,offset});
                foreach(int i in changed) visible[i]=actual[offset+i];
                if(!visible.SequenceEqual(actual.Skip(offset).Take(12)) || !actual.SequenceEqual(original))
                    throw new Exception("Page order");
                int from=offset%12, to=11-from;
                var hierarchy=elements.Where(x=>x!=elements[from]).Concat(new[]{elements[from]}).ToList();
                hierarchy.Insert(0,before);
                hierarchy.Insert(5,after);
                var temp=elements[from]; elements[from]=elements[to]; elements[to]=temp;
                temp=actual[offset+from]; actual[offset+from]=actual[offset+to]; actual[offset+to]=temp;
                var sorted=(object[])layout.Invoke(null,new object[]{hierarchy.ToArray(),elements});
                if(sorted[0]!=before || sorted[5]!=after || !sorted.Where(x=>x!=before && x!=after).SequenceEqual(elements))
                    throw new Exception("Sibling order");
                changed=(int[])diff.Invoke(null,new object[]{visible,actual,offset});
                if(changed.Length!=2) throw new Exception("Swapped portraits");
                foreach(int i in changed) visible[i]=actual[offset+i];
                if(!visible.SequenceEqual(actual.Skip(offset).Take(12))) throw new Exception("Drag order");
            }
        }
        if(layout.Invoke(null,new object[]{elements,elements.Select(x=>elements[0]).ToArray()})!=null ||
            diff.Invoke(null,new object[]{visible,group,group.Length-11})!=null) throw new Exception("Invalid portrait layout");
        Console.WriteLine("PC portrait targets, repeated swaps, sibling order and two-way paging for 13-48 units passed.");
    }
    static void VerifyPetVisibility(Assembly asm) {
        var type=asm.GetType("ExpandedRetinue.Lacerax+PetVisibility",true);
        var handler=Activator.CreateInstance(type);
        var hold=AccessTools.DeclaredMethod(type,"Hold");
        int count=1; // One independent hide already in effect.
        var args=new object[]{new object(),(Func<int>)(()=>count),(Action)(()=>count++),(Action)(()=>count--)};
        var target=new Kingmaker.DialogSystem.Blueprints.BlueprintDialog{AssetGuid="7a1334b6b26743519fcf57af36e6ff88"};
        var other=new Kingmaker.DialogSystem.Blueprints.BlueprintDialog{AssetGuid="other"};
        void Call(string method,params object[] values) => AccessTools.DeclaredMethod(type,method).Invoke(handler,values);

        foreach(var path in new[]{"finish","interrupt","unload","combat","replace"}) {
            hold.Invoke(handler,args);
            hold.Invoke(handler,args);
            Call("HandleDialogFinished",other,true);
            if(count!=2) throw new Exception("Lacerax duplicate hold or unrelated release");
            if(path=="unload") Call("OnAreaBeginUnloading");
            else if(path=="combat") Call("HandleTurnBasedModeSwitched",true);
            else if(path=="replace") Call("HandleDialogStarted",other);
            else Call("HandleDialogFinished",target,path=="finish");
            if(count!=1) throw new Exception("Pet visibility cleanup: "+path);
            Call("OnAreaBeginUnloading");
            if(count!=1) throw new Exception("Double release");
        }

        Console.WriteLine("Lacerax pet visibility, overlapping holds, interruption, unload and combat cleanup passed.");
    }

    sealed class AnimationSpy : ShowActions.PlayCutscene {
        public int Calls;
        protected override void RunAction() { Calls++; }
    }
    static void VerifySpectators(Type scenes) {
        if(scenes.GetMethod("Seat",Flags)!=null) throw new Exception("Global seat hook remains");
        var show=scenes.Assembly.GetType("ExpandedRetinue.Lacerax",true);
        var command=new CommandAction{AssetGuid="56c23fb8dd324b7f9932ad2dd5dd29b7"};
        bool Wrap() => (bool)show.GetMethod("Wrap",Flags).Invoke(null,new object[]{command});
        ActionList ListOf(params GameAction[] a) => new ActionList{Actions=a};
        var chair=new AnimationSpy{name="$PlayCutscene$54579b2d-bd82-4ae3-9bd0-d5fb8db12c3b"};
        var special=new AnimationSpy{name="changed"};
        var other=new AnimationSpy{name="unrelated"};
        var branch=new ShowActions.Conditional{name="$Conditional$3d778ce699a746389259a9d549eeb3fb",
            IfTrue=ListOf(other,chair),IfFalse=ListOf(special)};
        var loop=new ShowActions.PartyUnits{name="$PartyUnits$1e4c4868f85b4acd81eb1fde7dd514bd",Actions=ListOf(branch)};
        command.Action=ListOf(loop);
        foreach(var a in new GameAction[]{loop,branch,other,chair,special}) command.AddToElementsList(a,-1);
        if(Wrap() || branch.IfTrue.Actions[1]!=chair || command.ElementsArray.Count!=5)
            throw new Exception("Changed seating branch must be left intact");
        special.name="$PlayCutscene$4e654ff2-944f-41ef-a8bb-0fe0ab0d403d";
        if(!Wrap() || !Wrap() || command.ElementsArray.Count!=7 || branch.IfTrue.Actions[0]!=other)
            throw new Exception("Lacerax repeat or sibling handling");
        foreach(var list in new[]{branch.IfTrue,branch.IfFalse}) {
            var wrapper=list.Actions.Last();
            if(wrapper.Owner!=command || chair.Owner!=command || special.Owner!=command)
                throw new Exception("Lacerax action owner");
            wrapper.Run(list); // No playback context: use the original.
            var play=wrapper.GetType().GetMethod("PlayOriginal",BindingFlags.Instance|BindingFlags.NonPublic);
            play.Invoke(wrapper,new object[]{true,false});
            play.Invoke(wrapper,new object[]{false,true});
            play.Invoke(wrapper,new object[]{true,true});
        }
        if(chair.Calls!=1 || special.Calls!=2 || other.Calls!=0) throw new Exception("Spectator routing");
        var settings=scenes.Assembly.GetType("ExpandedRetinue.Main").GetField("S",Flags).GetValue(null);
        var fixes=settings.GetType().GetField("SpecialCutscenes");
        fixes.SetValue(settings,false);
        show.GetMethod("Disable",Flags).Invoke(null,null);
        foreach(var list in new[]{branch.IfTrue,branch.IfFalse}) list.Actions.Last().Run(list);
        if(chair.Calls!=2 || special.Calls!=3) throw new Exception("Disabled cached wrappers must forward once");
        fixes.SetValue(settings,true);
        Console.WriteLine("Lacerax fallback, repeat injection, ownership, unrelated actions, pet suppression and Eogunn routing passed.");
        var anchor=new Vector3(-45.742f,81,23.604f);
        var center=new Vector3(-45.225f,81.023f,23.625f);
        var points=((IEnumerable<Vector3>)scenes.GetMethod("SpectatorPoints",Flags)
            .Invoke(null,new object[]{anchor,Vector3.right})).ToList();
        var fits=scenes.GetMethod("FitsGround",Flags);
        var slots=new List<Vector3>();
        if(points.Count<10 || points.Any(p=>p.x>=anchor.x)) throw new Exception("Spectators in pit");
        foreach(var p in points.Take(10)) {
            if(Math.Abs(p.z-center.z)>2.71f || Math.Abs(p.x-(slots.Count<5?-47.925f:-49.275f))>.01f ||
               !(bool)fits.Invoke(null,new object[]{slots,anchor,center.y,p,p}))
                throw new Exception("Invalid spectator tile "+p);
            slots.Add(p);
            if((bool)fits.Invoke(null,new object[]{slots,anchor,center.y,p,p}))
                throw new Exception("Reused spectator tile");
        }
        // Pre-show save: a servant and five nobles, plus the back wall at (-37,21).
        var occupied=new HashSet<(int,int)>{(-37,18),(-36,13),(-37,14),(-36,14),(-37,20),(-36,21)};
        slots.Clear();
        foreach(var p in points) {
            int x=(int)Math.Floor(p.x/1.35f), z=(int)Math.Floor(p.z/1.35f);
            if(x< -37 || x> -35 || z<13 || z>21 || (x==-37 && z==21) || occupied.Contains((x,z))) continue;
            var tile=new Vector3((x+.5f)*1.35f,center.y,(z+.5f)*1.35f);
            if((bool)fits.Invoke(null,new object[]{slots,anchor,center.y,p,tile})) slots.Add(tile);
        }
        if(slots.Count!=12) throw new Exception("Lacerax occupied layout: "+slots.Count);
        Console.WriteLine("Lacerax ten primary positions and 12 usable tiles with saved NPCs passed.");
    }

    static void VerifyRaisedMarkers(Type scenes) {
        // DW_SC_CenterDialogue_Fight. Logged locators and flat, walkable tile
        // ranges for rows 11 through 20 of the camp grid, before occupancy.
        const float y=36.45f, floor=35.005f;
        var markers=new[]{new Vector3(.68f,y,19.58f), new Vector3(2.57f,y,21.10f),
            new Vector3(2.49f,y,19.51f),new Vector3(.67f,y,20.90f),
            new Vector3(-1.18f,y,20.98f),new Vector3(-.96f,y,19.53f)};
        var left=new[]{-2,-3,-4,-4,-4,-4,-4,-4,-3,-2};
        var right=new[]{3,4,5,5,5,5,5,4,4,3};
        var centre=markers.Aggregate(Vector3.zero,(a,v)=>a+v)/6f;
        var check=scenes.GetMethod("FitsGround",Flags);
        var rows=scenes.GetMethod("Candidates",Flags);
        bool Fits(List<Vector3> slots,Vector3 original,Vector3 candidate,Vector3 tile) =>
            (bool)check.Invoke(null,new object[]{slots,original,floor,candidate,tile});
        var test=new Vector3(.675f,y,16.875f);
        if(!Fits(markers.ToList(),markers[0],test,new Vector3(test.x,floor,test.z)) ||
           Fits(markers.ToList(),markers[0],test,new Vector3(test.x,floor+.86f,test.z)) ||
           Fits(markers.ToList(),markers[0],markers[0],new Vector3(.675f,floor,19.575f)))
            throw new Exception("Ground offset, height limit or marker footprint");
        for(int angle=0;angle<360;angle++) {
            double r=angle*Math.PI/180;
            var forward=new Vector3((float)Math.Sin(r),0,(float)Math.Cos(r));
            var slots=markers.ToList();
            IEnumerable<Vector3> Rows(Vector3 anchor,float spacing,int width) =>
                (IEnumerable<Vector3>)rows.Invoke(null,new object[]{anchor,forward,spacing,width});
            for(int i=0;i<7;i++) {
                var original=markers[i%6];
                foreach(var target in Rows(centre,1.5f,5).Concat(Rows(original,1.35f,3))) {
                    int x=(int)Math.Floor(target.x/1.35f),z=(int)Math.Floor(target.z/1.35f);
                    if(z<11 || z>20 || x<left[z-11] || x>right[z-11]) continue;
                    var tile=new Vector3((x+.5f)*1.35f,floor,(z+.5f)*1.35f);
                    if(!Fits(slots,original,target,tile)) continue;
                    slots.Add(tile);
                    break;
                }
                if(slots.Count!=7+i) throw new Exception("Camp placement at "+angle+" degrees");
            }
        }
        Console.WriteLine("Survivor Camp raised markers, seven extras at 360 headings, floor and spacing guards passed.");
    }

    static void VerifyAscent(Assembly asm,Assembly code,object settings) {
        var ascent=asm.GetType("ExpandedRetinue.Ascent",true);
        var limit=ascent.GetProperty("Limit",Flags);
        var ticks=settings.GetType().GetField("AscentLimitSteps");
        if((float)limit.GetValue(null)!=1f)throw new Exception("Default ascent limit");
        var reached=ascent.GetMethod("LimitReached",Flags);
        bool Ready(float entry,float timer,bool moving,float cap) =>
            (bool)reached.Invoke(null,new object[]{entry,timer,moving,cap});
        for(int setting=0;setting<=42;setting++)
        {
            ticks.SetValue(settings,setting);
            float cap=(float)limit.GetValue(null);
            if(cap!=(setting>=41?float.PositiveInfinity:Math.Max(setting,4)/20f))
                throw new Exception("Limit tick");
            foreach(float entry in new[]{.1f,.75f,1.3f})
            for(int tick=0;tick<=65;tick++)
            {
                float elapsed=tick*.05f;
                bool moving=elapsed>=entry;
                bool actual=Ready(entry,moving?elapsed-entry:elapsed,moving,cap);
                if(actual!=(setting<41 && tick>=Math.Max(4,setting)))
                    throw new Exception("Ascent timer across entry and travel");
            }
        }
        ticks.SetValue(settings,20);
        if(Ready(.75f,.199f,false,.20f) || !Ready(.75f,.20f,false,.20f) ||
           Ready(.75f,.65f,false,1f) || Ready(.75f,.24f,true,1f) ||
           !Ready(.75f,.25f,true,1f) || Ready(.75f,60f,true,float.PositiveInfinity))
            throw new Exception("Ascent cap or Off mode");

        var h=new Harmony("expandedretinue.verifyascent");
        try {
            ascent.GetMethod("Install",Flags).Invoke(null,new object[]{h});
            var node=code.GetType("Kingmaker.Pathfinding.WarhammerNodeLink",true);
            var link=code.GetType("Kingmaker.Pathfinding.WarhammerNodeLinkTraverser",true);
            var start=Harmony.GetPatchInfo(AccessTools.DeclaredMethod(node,"CanStartTraverse"));
            if(!start.Prefixes.Any(p=>p.owner==h.Id)||!start.Finalizers.Any(p=>p.owner==h.Id)||
               !Harmony.GetPatchInfo(AccessTools.PropertyGetter(link,"AllowOtherToUseLink")).Postfixes.Any(p=>p.owner==h.Id))
                throw new Exception("Missing stair hooks");
            var first=System.Runtime.Serialization.FormatterServices.GetUninitializedObject(link);
            var second=System.Runtime.Serialization.FormatterServices.GetUninitializedObject(link);
            var enter=ascent.GetMethod("Enter",Flags);
            var leave=ascent.GetMethod("Leave",Flags);
            var context=ascent.GetField("waiting",Flags);
            var outer=new object[]{first,null};
            var inner=new object[]{second,null};
            enter.Invoke(null,outer);
            enter.Invoke(null,inner);
            if(context.GetValue(null)!=second)throw new Exception("Nested entrant");
            leave.Invoke(null,new[]{inner[1]});
            if(context.GetValue(null)!=first)throw new Exception("Restore entrant");
            leave.Invoke(null,new[]{outer[1]});
            if(context.GetValue(null)!=null)throw new Exception("Leaked entrant");
        } finally { h.UnpatchAll(h.Id); }
        Console.WriteLine("Ascent cap, all slider ticks, Off mode, entry and vertical timing, admission scope and Harmony hooks passed.");
    }
    static void VerifyBirds(Assembly asm,Assembly code) {
        var birds=asm.GetType("ExpandedRetinue.BirdTraversal",true);
        var applies=birds.GetMethod("Applies",Flags);
        foreach(string name in new[]{"Master_CyberEagle_PetUnit","Master_PsykerPsyberRaven_PetUnit","Glaito_Cybermastiff_PetUnit","CassiaCompanion"})
            foreach(bool flat in new[]{true,false})
                if((bool)applies.Invoke(null,new object[]{name,flat})!=(!flat && name.StartsWith("Master_")))
                    throw new Exception("Bird filter "+name);
        var link=code.GetType("Kingmaker.Pathfinding.WarhammerNodeLinkTraverser",true);
        var stage=link.GetNestedType("State");
        var lengths=birds.GetNestedType("Durations",BindingFlags.NonPublic);
        var keys=new[]{"InUpVerticalClipDuration","OutUpHorizontalClipDuration","InDownHorizontalClipDuration","OutDownVerticalClipDuration","UpVerticalSpeed","DownVerticalSpeed","OnlyHorizontalTraverseTime","InDownVerticalClipDuration","OutUpVerticalClipDuration"};
        foreach(bool normalize in new[]{false,true})
        foreach(float seconds in new[]{0f,0.3f,0.75f,1.933f,2.667f}) {
            var obj=System.Runtime.Serialization.FormatterServices.GetUninitializedObject(link);
            foreach(string k in keys)link.GetProperty(k).SetValue(obj,seconds);
            var durations=AccessTools.Constructor(lengths,new[]{link,typeof(bool)}).Invoke(new object[]{obj,normalize});
            for(int i=0;i<keys.Length;i++)
                if((float)link.GetProperty(keys[i]).GetValue(obj)!=(i<4 && (normalize || i>=2)?Math.Min(seconds,.75f):seconds))
                    throw new Exception(keys[i]);
            foreach(object state in Enum.GetValues(stage)) foreach(bool up in new[]{true,false}) {
                string n=state.ToString();
                bool adjusted=up?(n=="TraverseIn"||n=="TraverseUpHorizontalOut"):(n=="TraverseDownHorizontalIn"||n=="TraverseOut");
                float original=(float)AccessTools.Method(lengths,"Length").Invoke(durations,new object[]{state,up});
                if(original!=(adjusted && (!up || normalize)?seconds:0f))throw new Exception("Playback phase "+n);
            }
        }
        var h=new Harmony("expandedretinue.verifybirds");
        try {
            birds.GetMethod("Install",Flags).Invoke(null,new object[]{h});
            var action=code.GetType("Kingmaker.Visual.Animation.Kingmaker.Actions.UnitAnimationActionTraverseNodeLink",true);
            foreach(var name in new[]{"OnStart","StartClip"})
                if(!Harmony.GetPatchInfo(AccessTools.DeclaredMethod(action,name)).Postfixes.Any(p=>p.owner==h.Id))
                    throw new Exception("Missing patch "+name);
        } finally { h.UnpatchAll(h.Id); }
        Console.WriteLine("Bird filter, four phase caps, playback mapping, untouched flight and both Harmony hooks passed.");
    }
    static void Check(Type t,string name,MethodBase target,int expected) {
        var il=PatchProcessor.GetOriginalInstructions(target);
        var modified=((IEnumerable<CodeInstruction>)t.GetMethod(name,Flags).Invoke(null,new object[]{il})).ToList();
        var hooks=modified.Where(i=>i.operand is MethodInfo && ((MethodInfo)i.operand).DeclaringType==t).ToList();
        if(hooks.Count!=expected) throw new Exception(name+" unexpected hook count");
        Console.WriteLine(target.DeclaringType.Name+"."+target.Name+" => "+string.Join(", ",hooks.Select(i=>((MethodInfo)i.operand).Name)));
    }
}
