using System;
using System.Collections.Generic;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Code.UI.MVVM.View.Formation;
using Kingmaker.Code.UI.MVVM.View.Formation.Console;
using Kingmaker.Code.UI.MVVM.VM.Formation;
using Owlcat.Runtime.UI.ConsoleTools.NavigationTool;
using Owlcat.Runtime.UI.ConsoleTools.GamepadInput;
using UnityEngine;

namespace DynamicFormationGrid
{
    public static partial class Main
    {
        static Pad pad;
        static void PadMoved(FormationCharacterConsoleView __instance,Vector2 __0)
        {
            if(__0.x!=0 || __0.y!=0) Mark(__instance);
        }
        static void PadOpen(FormationConsoleView __instance,RectTransform ___m_CharacterContainer,
            List<FormationCharacterConsoleView> ___m_Characters,InputLayer ___m_InputLayer)
        {
            if(___m_Characters.Count<=6) return;
            try
            {
                var nav=(FloatConsoleNavigationBehaviour)AccessTools.PropertyGetter(typeof(FormationConsoleView),"NavigationBehaviour").Invoke(__instance,null);
                pad=new Pad(___m_CharacterContainer,___m_Characters);
                pad.Install(___m_InputLayer,nav);
            }
            catch(Exception e) { PadClose(); Error(e); }
        }
        static void PadClose() { pad?.Dispose(); pad=null; }
        static bool NavPosition(FormationCharacterConsoleView __instance,ref Vector2 __result)
        {
            if(pad==null || !pad.Current) return true;
            __result=__instance.transform.localPosition;
            return false;
        }

        sealed class Pad : IDisposable
        {
            readonly FormationLayout<FormationCharacterConsoleView> layout;
            readonly List<FormationCharacterConsoleView> views;
            IDisposable cycle;
            public bool Current => layout.Preset==Game.Instance.Player.FormationManager.CurrentFormationIndex;
            public Pad(RectTransform parent,List<FormationCharacterConsoleView> widgets)
            {
                views=widgets;
                layout=new FormationLayout<FormationCharacterConsoleView>(parent,views);
            }

            public void Install(InputLayer input,FloatConsoleNavigationBehaviour nav)
            {
                layout.Install(false);
                Refresh(FormationVM.Instance);
                // The native formation layer leaves the accept action unused.
                cycle=input.AddButton(_=>{
                    if(!Game.Instance.Player.FormationManager.IsCustomFormation || views.Count==0) return;
                    int i=views.IndexOf(nav.Focus.Value as FormationCharacterConsoleView);
                    var next=views[(i+1)%views.Count];
                    next.transform.SetAsLastSibling();
                    nav.SelectEntityManual(next);
                },8);
            }

            public void Refresh(FormationVM vm) => layout.Refresh(vm);

            public void Dispose()
            {
                cycle?.Dispose();
                layout.Dispose();
            }
        }
    }
}
