using System;
using UnityEngine;

namespace DynamicFormationGrid
{
    internal static partial class Geometry
    {
        internal const int Step=23;
        // Walk successive square rings, starting behind the leader. Each new
        // location clears existing custom offsets as well as previous additions.
        internal static Vector2[] Reserve(Vector2[] original, int count, float scale)
        {
            if (count<=original.Length) return original;
            var result=new Vector2[count];
            Array.Copy(original,result,original.Length);
            int next=original.Length;
            float pitch=3f*Step/40f/scale;
            for(int radius=0; next<count; radius++)
            {
                for(int row=-radius; row<=0 && next<count; row++)
                for(int col=-radius; col<=radius && next<count; col++)
                {
                    if(row!=-radius && Math.Abs(col)!=radius) continue;
                    var point=new Vector2(col*pitch,row*pitch);
                    bool free=true;
                    for(int i=0;i<next;i++)
                    {
                        if(Math.Abs(point.x-result[i].x)<pitch*.96f &&
                           Math.Abs(point.y-result[i].y)<pitch*.96f) { free=false; break; }
                    }
                    if(free) result[next++]=point;
                }
            }
            return result;
        }

        // Coordinates in this editor are relative to the party leader's origin.
        internal static Rect Frame(Vector2[] points)
        {
            int halfWidth=9+(int)Math.Ceiling(Math.Sqrt(points.Length)*2.5);
            int halfHeight=7+(int)Math.Ceiling(Math.Sqrt(points.Length)*2);
            float left=0, right=0, top=0, bottom=0;
            foreach(var v in points)
            {
                left=Math.Min(left,(float)Math.Floor(v.x/Step)-4);
                right=Math.Max(right,(float)Math.Ceiling(v.x/Step)+4);
                top=Math.Max(top,(float)Math.Ceiling(v.y/Step)+4);
                bottom=Math.Min(bottom,(float)Math.Floor(v.y/Step)-4);
            }
            float padX=Math.Max(0,halfWidth-(float)Math.Floor((right-left)/2));
            float padY=Math.Max(0,halfHeight-(float)Math.Floor((top-bottom)/2));
            right=Math.Max(right,left+2*halfWidth-padX);
            top=Math.Max(top,bottom+2*halfHeight-padY);
            left-=padX; bottom-=padY;
            return Rect.MinMaxRect(left*Step,bottom*Step,right*Step,top*Step);
        }

        internal static bool Inside(Rect r,Vector2 p)
            => p.x>=r.xMin+35 && p.x<=r.xMax-35 && p.y>=r.yMin+35 && p.y<=r.yMax-35;
    }
}
