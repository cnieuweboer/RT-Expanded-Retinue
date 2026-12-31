using System;
using HarmonyLib;
using Kingmaker.Code.UI.MVVM.View.Formation.Console;
using Kingmaker;
using Kingmaker.Formations;
using Kingmaker.Code.UI.MVVM.View.Formation;
using Kingmaker.Code.UI.MVVM.View.Formation.Base;
using Kingmaker.Code.UI.MVVM.VM.Formation;
using UnityEngine;

namespace DynamicFormationGrid
{
    public static partial class Main
    {
        static Action<string> report;
        static bool? installed;
        static bool pcReady,padReady;
        internal static string Warning { get; private set; }

        public static bool Install(string hostId,Action<string> log,Action<string> error)
        {
            if(installed.HasValue) return installed.Value;
            if(string.IsNullOrWhiteSpace(hostId)) throw new ArgumentException(nameof(hostId));
            report=error ?? log ?? (_=>{});
            bool Group(string name,Action<Harmony> apply) =>
                ExpandedRetinue.Main.TryGroup(hostId+".DynamicFormationGrid."+name,apply,log,report);

            // Auto compacts the game's existing slots and needs no custom storage.
            bool auto=Group("Auto",Auto);
            bool core=Group("Core",Core);
            bool shared=core && Group("Editor",Editor);
            pcReady=shared && Group("PC",PC);
            padReady=shared && Group("Gamepad",Gamepad);
            var missing=new System.Collections.Generic.List<string>();
            if(!auto) missing.Add("automatic spacing");
            if(core && !pcReady) missing.Add("PC editor");
            if(core && !padReady) missing.Add("gamepad editor");
            Warning=missing.Count==0 ? null : "Unavailable formation enhancements — "+string.Join(", ",missing)+". See GameLogFull.txt.";
            installed=core;
            return core;
        }

        static void Core(Harmony h)
        {
            positions=AccessTools.Field(typeof(PartyFormationCustom),"m_Positions");
            if(positions?.FieldType!=typeof(Vector2[])) throw new MissingFieldException("Custom formation storage");
            Hook<PartyFormationManager>(h,"SureCustomFormation",nameof(CheckNewPreset),nameof(Register));
            Hook<PartyFormationManager>(h,"ResetCustomFormation",nameof(ResetIdentities));
            Hook<Player>(h,"OnPreSave",nameof(SaveIdentities));
            Hook<PartyFormationCustom>(h,"GetOffset",nameof(ReadCustom));
            Hook<PartyFormationCustom>(h,"SetOffset",nameof(WriteCustom));
            Hook<BlueprintPartyFormation>(h,"GetOffset",nameof(ReadPreset));
        }

        static void Auto(Harmony h)
        {
            CheckAutoStorage();
            h.Patch(AccessTools.DeclaredMethod(typeof(PartyAutoFormationHelper),"Setup"),postfix:new HarmonyMethod(typeof(Main),nameof(Arrange)));
        }

        static void Editor(Harmony h)
        {
            getCharacter=AccessTools.PropertyGetter(typeof(FormationCharacterBaseView),"ViewModel") ?? throw new MissingMemberException("ViewModel");
            Hook<FormationCharacterBaseView>(h,"SetupPosition",nameof(Display));
            Hook<FormationCharacterBaseView>(h,"DestroyViewImplementation",nameof(Unbind));
            Hook<FormationVM>(h,"CurrentFormationChanged",null,nameof(Sync));
            Hook<FormationVM>(h,"OnFormationSelectedEntityChange",nameof(BeforeSwitch));
        }

        static void PC(Harmony h)
        {
            Hook<FormationPCView>(h,"BindViewImplementation",null,nameof(Open));
            Hook<FormationPCView>(h,"DestroyViewImplementation",nameof(Close));
            Hook<FormationCharacterDragComponent>(h,"OnDrag",null,nameof(MouseMoved));
        }

        static void Gamepad(Harmony h)
        {
            Hook<FormationConsoleView>(h,"BindViewImplementation",null,nameof(PadOpen));
            Hook<FormationConsoleView>(h,"DestroyViewImplementation",nameof(PadClose));
            Hook<FormationCharacterConsoleView>(h,"GetPosition",nameof(NavPosition));
            Hook<FormationCharacterConsoleView>(h,"MoveCharacter",null,nameof(PadMoved));
        }

        static void Hook<T>(Harmony h,string method,string before,string after=null)
        {
            var target=AccessTools.DeclaredMethod(typeof(T),method) ?? throw new MissingMethodException(typeof(T).Name,method);
            h.Patch(target,before==null?null:new HarmonyMethod(typeof(Main),before),
                           after==null?null:new HarmonyMethod(typeof(Main),after));
        }

        internal static void Error(Exception e) => report(e.ToString());
    }
}
