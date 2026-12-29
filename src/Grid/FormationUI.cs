using System;
using System.Collections.Generic;
using Kingmaker.Code.UI.MVVM.View.Formation;
using Kingmaker.Code.UI.MVVM.VM.Formation;
using Kingmaker.UI.Sound;
using Owlcat.Runtime.UI.Controls.Button;
using Owlcat.Runtime.UI.Controls.Other;
using TMPro;
using UniRx;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DynamicFormationGrid
{
    // Owlcat's drag component already handles coordinate conversion, snapping,
    // free placement and bounds. Listen only for release on that same object.
    public sealed class FormationDrop : MonoBehaviour,IEndDragHandler
    {
        internal Action finish;
        public void OnEndDrag(PointerEventData e) => finish?.Invoke();
    }

    public static partial class Main
    {
        static MousePanel panel;

        static void Open(FormationPCView __instance,RectTransform ___m_CharacterContainer,
            List<FormationCharacterPCView> ___m_Characters,OwlcatButton ___m_ResetButton)
        {
            if(___m_Characters.Count<=6) return;
            try
            {
                panel=new MousePanel(___m_CharacterContainer,___m_Characters);
                panel.Install((RectTransform)__instance.transform,___m_ResetButton);
            }
            catch(Exception e) { Close(); Error(e); }
        }
        static void Close()
        {
            var p=panel;
            panel=null;
            p?.Dispose();
        }
        static void MouseMoved(FormationCharacterDragComponent __instance)
        {
            if(!__instance.IsInteractable) return;
            var view=__instance.GetComponent<FormationCharacterPCView>();
            if(view==null) return;
            Mark(view);
        }

        sealed class MousePanel : IDisposable
        {
            readonly FormationLayout<FormationCharacterPCView> layout;
            readonly List<FormationCharacterPCView> views;
            readonly List<FormationDrop> drops=new List<FormationDrop>();
            NativeTools tools;

            internal MousePanel(RectTransform area,List<FormationCharacterPCView> widgets)
            {
                views=widgets;
                layout=new FormationLayout<FormationCharacterPCView>(area,views);
            }

            internal void Install(RectTransform root,OwlcatButton template)
            {
                layout.Install(true);
                for(int i=0;i<views.Count;i++)
                {
                    var view=views[i];
                    var rec=records[view];
                    var drop=view.GetComponent<FormationDrop>() ?? view.gameObject.AddComponent<FormationDrop>();
                    drops.Add(drop);
                    drop.finish=rec.Commit;
                }
                tools=new NativeTools();
                tools.Install(root,template,layout);
                Refresh(FormationVM.Instance);
            }

            internal void Refresh(FormationVM vm) => layout.Refresh(vm);

            public void Dispose()
            {
                try
                {
                    foreach(var d in drops) if(d!=null) d.finish=null;
                    tools?.Dispose();
                }
                finally { layout.Dispose(); }
            }
        }
    }

    // Only the extra commands are cloned. The actual Reset, Close, header,
    // hints, preset strip and portrait widgets stay owned by FormationPCView.
    internal sealed class NativeTools : IDisposable
    {
        readonly CompositeDisposable bindings=new CompositeDisposable();
        RectTransform row;
        OwlcatButton template;
        internal void Install(RectTransform root,OwlcatButton reset,FormationLayout<FormationCharacterPCView> layout)
        {
            template=reset;
            row=FormationLayout<FormationCharacterPCView>.Child(root,"DFG actions");
            row.anchorMin=Vector2.zero; row.anchorMax=Vector2.right;
            row.pivot=new Vector2(.5f,0);
            // Leave clearance between the lower frame trim and the native Reset button.
            row.sizeDelta=new Vector2(-12,30);
            row.anchoredPosition=new Vector2(0,16);
            Span(Clone("-",()=>layout.Zoom(1/1.2f)),.33f,.432f);
            Span(Clone("Fit",layout.Fit),.432f,.568f);
            Span(Clone("+",()=>layout.Zoom(1.2f)),.568f,.67f);
        }

        OwlcatButton Clone(string caption,Action action)
        {
            var button=UnityEngine.Object.Instantiate(template,row,false);
            button.gameObject.name="DFG "+caption;
            button.gameObject.SetActive(true);
            // Do not share commands with the source button, even if a future
            // prefab adds serialized callbacks to its click event.
            var click=button.OnLeftClick;
            for(int i=0;i<click.GetPersistentEventCount();i++)
                click.SetPersistentListenerState(i,UnityEngine.Events.UnityEventCallState.Off);
            click.RemoveAllListeners();
            button.Interactable=true;
            var label=button.GetComponentInChildren<TextMeshProUGUI>(true);
            label.enableAutoSizing=true; label.fontSizeMin=11; label.fontSizeMax=16;
            label.text=caption;
            UISounds.Instance.SetClickAndHoverSound(button,UISounds.ButtonSoundsEnum.PlastickSound);
            bindings.Add(button.OnLeftClickAsObservable().Subscribe(_=>action()));
            return button;
        }
        static void Span(OwlcatButton button,float start,float end)
        {
            var rect=(RectTransform)button.transform;
            rect.anchorMin=new Vector2(start,0); rect.anchorMax=new Vector2(end,1);
            rect.offsetMin=new Vector2(3,0); rect.offsetMax=new Vector2(-3,0);
        }
        public void Dispose()
        {
            bindings.Dispose();
            if(row!=null) { row.gameObject.SetActive(false); UnityEngine.Object.Destroy(row.gameObject); }
        }
    }
}
