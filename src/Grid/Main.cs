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
        static bool installed;

        // Host entry point. Register once at game startup before loading a save.
        public static bool Install(string hostId,Action<string> log,Action<string> error)
        {
            if(installed) return true;
            if(string.IsNullOrWhiteSpace(hostId)) throw new ArgumentException(nameof(hostId));
            report=error ?? log ?? (_=>{});
            var h=new Harmony(hostId+".DynamicFormationGrid");
            try
            {
                getCharacter=AccessTools.PropertyGetter(typeof(FormationCharacterBaseView),"ViewModel") ?? throw new MissingMemberException("ViewModel");
                positions=AccessTools.Field(typeof(PartyFormationCustom),"m_Positions");
                if(positions?.FieldType!=typeof(Vector2[])) throw new MissingFieldException("Custom formation storage");
                Hook<PartyFormationManager>("SureCustomFormation",null,nameof(Register));
                Hook<PartyFormationManager>("ResetCustomFormation",nameof(ResetIdentities));
                Hook<Player>("OnPreSave",nameof(SaveIdentities));
                Hook<PartyFormationCustom>("GetOffset",nameof(ReadCustom));
                Hook<PartyFormationCustom>("SetOffset",nameof(WriteCustom));
                Hook<BlueprintPartyFormation>("GetOffset",nameof(ReadPreset));
                Hook<FormationPCView>("BindViewImplementation",null,nameof(Open));
                Hook<FormationPCView>("DestroyViewImplementation",nameof(Close));
                Hook<FormationCharacterBaseView>("SetupPosition",nameof(Display));
                Hook<FormationCharacterBaseView>("DestroyViewImplementation",nameof(Unbind));
                Hook<FormationVM>("CurrentFormationChanged",null,nameof(Sync));
                CheckAutoStorage();
                h.Patch(AccessTools.DeclaredMethod(typeof(PartyAutoFormationHelper),"Setup"),postfix:new HarmonyMethod(typeof(Main),nameof(Arrange)));
                Hook<BlueprintPartyFormation>("get_Length",nameof(FixedLength));
                Hook<PartyFormationCustom>("get_Length",nameof(CustomLength));
                Hook<BlueprintPartyFormation>("get_Tank",nameof(FixedTank));
                Hook<PartyFormationCustom>("get_Tank",nameof(CustomTank));
                Hook<FormationConsoleView>("BindViewImplementation",null,nameof(PadOpen));
                Hook<FormationConsoleView>("DestroyViewImplementation",nameof(PadClose));
                Hook<FormationCharacterConsoleView>("GetPosition",nameof(NavPosition));
                Hook<FormationVM>("OnFormationSelectedEntityChange",nameof(BeforeSwitch));
                Hook<FormationCharacterConsoleView>("MoveCharacter",null,nameof(PadMoved));
                Hook<FormationCharacterDragComponent>("OnDrag",null,nameof(MouseMoved));
                log?.Invoke("Dynamic Formation Grid initialized for native PC and gamepad views.");
                installed=true;
                return true;
            }
            catch(Exception e)
            {
                h.UnpatchAll(h.Id);
                Error(e);
                return false;
            }

            void Hook<T>(string method,string before,string after=null)
            {
                var target=AccessTools.DeclaredMethod(typeof(T),method) ?? throw new MissingMethodException(typeof(T).Name,method);
                h.Patch(target,before==null?null:new HarmonyMethod(typeof(Main),before),
                               after==null?null:new HarmonyMethod(typeof(Main),after));
            }
        }

        internal static void Error(Exception e) => report(e.ToString());
    }
}
