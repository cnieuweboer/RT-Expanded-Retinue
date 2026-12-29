using System;
using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace DynamicFormationGrid
{
    internal static partial class Geometry
    {
        // The middle cell contains the strong origin line. Repeat four regular
        // cells to either side, excluding the decorative edge of the sprite.
        internal static float GuideStrip(int strip,float origin,float pitch,float low,float high,
            out float end,out float uvStart,out float uvEnd)
        {
            float first=strip==0 ? -.5f : strip>0 ? .5f+4f*(strip-1) : -.5f+4f*strip;
            float width=strip==0 ? 1f : 4f;
            float left=origin+first*pitch;
            float start=Math.Max(low,left);
            end=Math.Min(high,left+width*pitch);
            float sample=strip==0 ? -.5f : strip>0 ? .5f : -4.5f;
            // ModalWindow_HoloGrid has four intervals per 111 pixels, on a 512px sprite.
            const float interval=111f/(4f*512f);
            uvStart=.5f+(sample+(start-left)/pitch)*interval;
            uvEnd=.5f+(sample+(end-left)/pitch)*interval;
            return start;
        }
    }

    // Sample the game's own sprite within the viewport. Keep the frame,
    // pointer target and portrait clipping independent of the guide artwork.
    public sealed class FormationGuides : MaskableGraphic
    {
        Sprite sprite;
        Vector2 origin;
        float pitch;
        public override Texture mainTexture => sprite!=null ? sprite.texture : base.mainTexture;

        internal void Initialize(Image source)
        {
            raycastTarget=false;
            sprite=source.overrideSprite;
            color=source.color;
            SetAllDirty();
        }

        internal void Align(Vector2 position,float zoom)
        {
            origin=position;
            pitch=Geometry.Step*zoom;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if(sprite==null || !(pitch>0)) return;
            Rect r=rectTransform.rect;
            Vector4 uv=DataUtility.GetOuterUV(sprite);
            Color32 tint=color;
            float U(float f)=>uv.x+(uv.z-uv.x)*f;
            float V(float f)=>uv.y+(uv.w-uv.y)*f;
            int Strip(float d)=>Math.Sign(d)*Mathf.CeilToInt(Mathf.Max(0,Mathf.Abs(d)/pitch-.5f)/4f);
            int x0=Strip(r.xMin-origin.x),x1=Strip(r.xMax-origin.x);
            int y0=Strip(r.yMin-origin.y),y1=Strip(r.yMax-origin.y);
            // Skip sub-pixel guides on pathological layouts before reaching Unity's vertex cap.
            if(((long)x1-x0+1)*((long)y1-y0+1)>16000) return;
            for(int y=y0;y<=y1;y++)
            {
                float b=Geometry.GuideStrip(y,origin.y,pitch,r.yMin,r.yMax,out float t,out float v0,out float v1);
                for(int x=x0;x<=x1;x++)
                {
                    float l=Geometry.GuideStrip(x,origin.x,pitch,r.xMin,r.xMax,out float h,out float u0,out float u1);
                    if(h<=l || t<=b) continue;
                    int i=mesh.currentVertCount;
                    mesh.AddVert(new Vector3(l,b),tint,new Vector2(U(u0),V(v0)));
                    mesh.AddVert(new Vector3(l,t),tint,new Vector2(U(u0),V(v1)));
                    mesh.AddVert(new Vector3(h,t),tint,new Vector2(U(u1),V(v1)));
                    mesh.AddVert(new Vector3(h,b),tint,new Vector2(U(u1),V(v0)));
                    mesh.AddTriangle(i,i+1,i+2);
                    mesh.AddTriangle(i,i+2,i+3);
                }
            }
        }
    }
}
