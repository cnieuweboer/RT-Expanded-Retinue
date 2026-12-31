using System;
using System.Collections.Generic;
using Kingmaker;
using Kingmaker.Code.UI.MVVM.View.Formation;
using Kingmaker.Code.UI.MVVM.View.Formation.Base;
using Kingmaker.Code.UI.MVVM.VM.Formation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DynamicFormationGrid
{
    // Transparent event target on the empty portion of the original character area.
    public sealed class FormationViewport : MonoBehaviour, IScrollHandler, IDragHandler
    {
        internal Action resize;
        internal Action<float> zoom;
        internal Action<Vector2> pan;
        void OnRectTransformDimensionsChange() => resize?.Invoke();
        public void OnScroll(PointerEventData e)
        {
            if(e.scrollDelta.y!=0) zoom?.Invoke(e.scrollDelta.y>0 ? 1.18f : 1f/1.18f);
        }
        public void OnDrag(PointerEventData e)
        {
            if(pan==null) return;
            var rect=(RectTransform)transform;
            if(RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,e.position,e.pressEventCamera,out var a)
                && RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,e.position-e.delta,e.pressEventCamera,out var b))
                pan(a-b);
        }
    }

    // Only resize the named decorative parts in the shipped PC and gamepad
    // prefabs. Keep the preset strip and its layout group at their native sizes.
    internal sealed class WindowFrame : IDisposable
    {
        readonly RectTransform root,area,canvas;
        readonly int count;
        readonly Vector2 initial;
        readonly Dictionary<RectTransform,Vector2> sizes=new Dictionary<RectTransform,Vector2>();
        readonly List<RectTransform> horizontal=new List<RectTransform>();
        readonly List<RectTransform> both=new List<RectTransform>();
        readonly Vector3 priorScale;
        readonly bool expandable;
        internal WindowFrame(RectTransform root,RectTransform area,int count)
        {
            this.root=root; this.area=area; this.count=count;
            priorScale=area.localScale;
            initial=root.rect.size;
            canvas=(RectTransform)root.GetComponentInParent<Canvas>().rootCanvas.transform;
            var art=root.Find("BackgroundGroup/BackgroundImage (1)") as RectTransform;
            expandable=art!=null && area.parent==root && root.anchorMax==root.anchorMin &&
                area.anchorMin==area.anchorMax && initial.x>0 && initial.y>0;
            if(!expandable) return;
            Remember(root,both); Remember(art,both); Remember(area,both);
            foreach(string name in new[]{"AreaBackgroundImage","AreaBackgroundImage (1)"})
                Remember(area.Find(name) as RectTransform,both);
            foreach(string name in new[]{"HeaderGroup (2)","ToggleGroupBorderImage","BackgroundGroup/DigitalDust","BackgroundGroup/BotLine"})
                Remember(root.Find(name) as RectTransform,horizontal);
        }
        void Remember(RectTransform rect,List<RectTransform> list)
        {
            if(rect==null || rect.anchorMin.x!=rect.anchorMax.x) return;
            sizes.Add(rect,rect.sizeDelta);
            list.Add(rect);
        }
        internal void Resize()
        {
            area.localScale=Vector3.one;
            if(!expandable || canvas==null) return;
            // Keep the decorative overhang, reset and close inside the canvas.
            // Use the parent space so the opening animation cannot change the budget.
            Vector3 available=root.parent.InverseTransformVector(canvas.TransformVector(canvas.rect.size));
            var room=new Vector2(Mathf.Abs(available.x)-188,Mathf.Abs(available.y)-200);
            float extra=Mathf.Sqrt(Mathf.Max(0,count-6));
            var wanted=new Vector2(Mathf.Min(414,112+extra*49),Mathf.Min(205,extra*33));
            Vector2 growth=Vector2.Min(wanted,Vector2.Max(Vector2.zero,room-initial));
            foreach(var rect in both) rect.sizeDelta=sizes[rect]+growth;
            foreach(var rect in horizontal) rect.sizeDelta=sizes[rect]+new Vector2(growth.x,0);
        }
        public void Dispose()
        {
            foreach(var pair in sizes) if(pair.Key!=null) pair.Key.sizeDelta=pair.Value;
            if(area!=null) area.localScale=priorScale;
        }
    }

    internal sealed class FormationLayout<T> : IDisposable where T:FormationCharacterBaseView
    {
        readonly RectTransform area;
        readonly List<T> views;
        readonly Vector2[] points;
        readonly Vector3[] local;
        readonly FormationCharacterDragComponent[] drags;
        WindowFrame frame;
        RectTransform viewport,board;
        FormationViewport events;
        Image originalGrid;
        FormationGuides guides;
        Vector2 pan,focusOffset;
        float minScale,scale;
        bool resizing,disposed;
        internal int Preset {get; private set;}=-1;
        object displayedFormation;
        internal FormationLayout(RectTransform area,List<T> views)
        {
            this.area=area; this.views=views;
            local=new Vector3[views.Count];
            points=new Vector2[views.Count];
            drags=new FormationCharacterDragComponent[views.Count];
        }
        internal static RectTransform Child(Transform parent,string name)
        {
            var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            r.SetParent(parent,false);
            return r;
        }
        internal void Install(bool mouse)
        {
            var root=(RectTransform)area.GetComponentInParent<FormationBaseView>(true).transform;
            frame=new WindowFrame(root,area,views.Count);
            frame.Resize();
            viewport=Child(area,"DFG viewport");
            viewport.anchorMin=Vector2.zero; viewport.anchorMax=Vector2.one;
            viewport.offsetMin=viewport.offsetMax=Vector2.zero;
            if(mouse)
            {
                viewport.gameObject.AddComponent<Image>().color=Color.clear;
                viewport.gameObject.AddComponent<RectMask2D>();
            }
            var grid=area.Find("AreaBackgroundImage")?.GetComponent<Image>();
            var spriteName=grid!=null && grid.overrideSprite!=null ? grid.overrideSprite.name : null;
            if(grid!=null && grid.enabled && (spriteName=="ModalWindow_HoloGrid" || spriteName=="ModalWindow_HoloGrid(Clone)"))
            {
                var layer=Child(viewport,"DFG guides");
                layer.anchorMin=Vector2.zero; layer.anchorMax=Vector2.one;
                layer.offsetMin=layer.offsetMax=Vector2.zero;
                guides=layer.gameObject.AddComponent<FormationGuides>();
                guides.Initialize(grid);
                originalGrid=grid;
                originalGrid.enabled=false;
            }
            if(ExpandedRetinue.Main.S.DebugLog) ExpandedRetinue.Main.Trace($"Formation guides: linked={guides!=null}, sprite={spriteName ?? "missing"}.");
            board=Child(viewport,"DFG positions");
            for(int i=0;i<views.Count;i++)
            {
                var t=views[i].transform;
                drags[i]=views[i].GetComponent<FormationCharacterDragComponent>();
                if(drags[i]==null || t.parent!=area) throw new InvalidOperationException("Unexpected formation widget hierarchy");
                Vector3 p=t.localPosition;
                t.SetParent(board,false);
                t.localPosition=p;
            }
            events=viewport.gameObject.AddComponent<FormationViewport>();
            events.resize=Resize;
            if(mouse) { events.zoom=Zoom; events.pan=Pan; }
        }
        void Resize()
        {
            if(resizing || disposed) return;
            resizing=true;
            try { frame.Resize(); if(Preset>=0) Fit(); }
            finally { resizing=false; }
        }
        internal void Refresh(FormationVM vm)
        {
            if(disposed || vm==null || views.Count==0 || views.Count!=vm.Characters.Count) return;
            area.localScale=Vector3.one; // supersede native vertical-only shrink
            var manager=Game.Instance.Player.FormationManager;
            int preset=manager.CurrentFormationIndex;
            // Reset replaces the custom instance without changing the preset index.
            var formation=manager.IsCustomFormation ? manager.CurrentFormation : null;
            bool rebuild=preset!=Preset || !ReferenceEquals(formation,displayedFormation);
            Vector2 origin=vm.Characters[0].OffsetPosition;
            for(int i=0;i<views.Count;i++)
            {
                local[i]=views[i].transform.localPosition;
                points[i]=(Vector2)local[i]-origin;
                if(!Geometry.Inside(board.rect,local[i])) rebuild=true;
            }
            if(!rebuild) return;
            Preset=preset;
            displayedFormation=formation;
            var r=Geometry.Frame(points);
            r.position+=origin;
            board.sizeDelta=r.size;
            board.pivot=new Vector2(-r.xMin/r.width,-r.yMin/r.height);
            for(int i=0;i<views.Count;i++)
            {
                views[i].transform.localPosition=local[i];
                drags[i].Initialize(board);
            }
            Fit();
        }
        internal void Fit()
        {
            if(viewport.rect.width<=0 || viewport.rect.height<=0) return;
            minScale=scale=Geometry.FitBoard(board.rect,viewport.rect.size,out _);
            pan=Vector2.zero;
            focusOffset=Vector2.zero;
            // The gamepad has no zoom or pan. Keep its entire movement area visible.
            if(events.zoom!=null && views.Count>0)
            {
                var min=new Vector2(float.MaxValue,float.MaxValue);
                var max=new Vector2(float.MinValue,float.MinValue);
                foreach(var view in views)
                {
                    var t=(RectTransform)view.transform;
                    var pos=(Vector2)t.localPosition;
                    min=Vector2.Min(min,pos+Vector2.Scale(t.rect.min,t.localScale));
                    max=Vector2.Max(max,pos+Vector2.Scale(t.rect.max,t.localScale));
                }
                scale=Geometry.FitPortraits(min,max,viewport.rect.size,minScale);
                focusOffset=board.rect.center-(min+max)*.5f;
                pan=focusOffset*scale;
            }
            Pan(Vector2.zero);
        }
        internal void Zoom(float factor)
        {
            if(scale<=0) return;
            float next=Mathf.Clamp(scale*factor,minScale,Mathf.Max(2,minScale*2));
            pan*=next/scale;
            scale=next;
            Pan(Vector2.zero);
        }
        void Pan(Vector2 delta)
        {
            var limit=Vector2.Max(Vector2.zero,(board.rect.size*scale-viewport.rect.size)*.5f);
            // Allow centering a group near one edge, even on the shorter axis.
            var focus=scale>minScale ? focusOffset*scale : Vector2.zero;
            pan=Vector2.Min(Vector2.Max(limit,focus),Vector2.Max(Vector2.Min(-limit,focus),pan+delta));
            board.localScale=new Vector3(scale,scale,1);
            board.anchoredPosition=pan-board.rect.center*scale;
            if(guides!=null) guides.Align(board.anchoredPosition,scale);
        }
        public void Dispose()
        {
            if(disposed) return;
            disposed=true;
            if(originalGrid!=null) originalGrid.enabled=true;
            if(events!=null) { events.resize=null; events.pan=null; events.zoom=null; }
            frame?.Dispose();
            // The game returns these same widgets to WidgetFactory immediately
            // after this prefix. Never destroy or clone the portraits.
            if(board!=null && area!=null)
            {
                for(int i=0;i<views.Count;i++)
                {
                    if(views[i]==null || views[i].transform.parent!=board) continue;
                    var t=views[i].transform;
                    var p=t.localPosition;
                    t.SetParent(area,false);
                    t.localPosition=p;
                    if(drags[i]!=null) drags[i].Initialize(area);
                }
            }
            if(viewport!=null) { viewport.gameObject.SetActive(false); UnityEngine.Object.Destroy(viewport.gameObject); }
        }
    }
}
