using System.Collections.Generic;
using System.Reflection;
using Kingmaker;
using Kingmaker.Code.UI.MVVM.View.Formation;
using Kingmaker.Code.UI.MVVM.View.Formation.Base;
using Kingmaker.Code.UI.MVVM.View.Formation.Console;
using Kingmaker.Code.UI.MVVM.VM.Formation;
using UnityEngine;

namespace DynamicFormationGrid
{
    public static partial class Main
    {
        static MethodInfo getCharacter;
        sealed class Record
        {
            public FormationCharacterVM model;
            public Vector2 start,end;
            public bool touched;
            public int preset;
            public void Commit()
            {
                if(!touched) return;
                touched=false;
                var manager=Game.Instance.Player.FormationManager;
                if(!Geometry.Edited(start,end,manager.IsCustomFormation,preset,manager.CurrentFormationIndex)) return;
                start=end;
                model.MoveCharacter((end-model.OffsetPosition)/40f);
            }
        }
        static readonly Dictionary<FormationCharacterBaseView,Record> records=new Dictionary<FormationCharacterBaseView,Record>();
        static void Remember(FormationCharacterBaseView view,FormationCharacterVM model)
        {
            if(!records.TryGetValue(view,out var item)) records.Add(view,item=new Record());
            item.model=model;
            item.touched=false;
            item.preset=Game.Instance.Player.FormationManager.CurrentFormationIndex;
            view.transform.localPosition=model.GetLocalPosition();
            item.start=view.transform.localPosition;
        }

        static void Mark(FormationCharacterBaseView view)
        {
            if(view!=null && records.TryGetValue(view,out var item))
            {
                item.end=view.transform.localPosition;
                item.touched=true;
            }
        }

        static bool Release(FormationCharacterBaseView view)
        {
            if(!records.TryGetValue(view,out var item)) return true;
            records.Remove(view);
            item.Commit();
            return false;
        }
        static void BeforeSwitch()
        {
            foreach(var pair in records)
                if(pair.Key!=null)
                    pair.Value.Commit();
        }

        // Preserve unsnapped values until an actual drag or stick edit.
        static bool Display(FormationCharacterBaseView __instance)
        {
            // Only suppress native writes when that input mode can track edits.
            if(!(pcReady && __instance is FormationCharacterPCView) &&
               !(padReady && __instance is FormationCharacterConsoleView)) return true;
            var model=(FormationCharacterVM)getCharacter.Invoke(__instance,null);
            Remember(__instance,model);
            return false;
        }
        static bool Unbind(FormationCharacterBaseView __instance)
        {
            return Release(__instance);
        }
        static void Sync(FormationVM __instance)
        {
            panel?.Refresh(__instance);
            pad?.Refresh(__instance);
        }
    }
}
