using System;
using UnityEngine;

namespace DynamicFormationGrid
{
    internal static partial class Geometry
    {
        // Auto has already chosen the roles. Its first two depths are reserved
        // for the main and optional off tank. Retain the gap if no off tank.
        public static bool Compact(Vector2[] points,float dx,float dy)
        {
            if(points.Length<=6 || !(dx>0 && dy>0)) return false;
            int width=Math.Max(4,(int)Math.Ceiling(Math.Sqrt(points.Length*
                Math.Max(.6,Math.Min(1.6,(double)dy/dx)))));
            int first=0;
            while(first<points.Length && points[first].y > -1.5f*dy) first++;
            int depth=2;
            bool changed=false;
            while(first<points.Length)
            {
                float y=points[first].y;
                int end=first+1;
                while(end<points.Length && points[end].y==y) end++;
                int count=end-first;
                int rows=(count+width-1)/width;
                int offset=first;
                for(int row=0; row<rows; row++,depth++)
                {
                    int size=count/rows+(row<count%rows?1:0);
                    if(rows>1 || changed)
                    {
                        for(int col=0;col<size;col++)
                            points[offset+col]=new Vector2((col-(size-1)*.5f)*dx,-depth*dy);
                        changed=true;
                    }
                    offset+=size;
                }
                first=end;
            }
            return changed;
        }

        // Match the native front score and squared-distance contract, using
        // active coordinates in world units. Ignore reserve capacity and absent slots.
        internal static float Measure(Vector2[] slots,int count,float scale,out int tank)
        {
            tank=0;
            if(count<=0) return 0;
            for(int i=1;i<count;i++)
                if(Math.Abs(slots[i].x)-slots[i].y < Math.Abs(slots[tank].x)-slots[tank].y) tank=i;
            float radius2=0;
            for(int i=0;i<count;i++)
            {
                float x=(slots[i].x-slots[tank].x)*scale;
                float y=(slots[i].y-slots[tank].y)*scale;
                radius2=Math.Max(radius2,x*x+y*y);
            }
            return radius2;
        }

        internal static float FitBoard(Rect board,Vector2 available,out Vector2 shift)
        {
            float zoom=Math.Min(available.x/board.width,available.y/board.height)*.98f;
            if(!(zoom>0)) zoom=1f;
            shift=new Vector2(-board.center.x*zoom,-board.center.y*zoom);
            return zoom;
        }

        // Fit the outer portrait edges with about 8% clearance on each side.
        internal static float FitPortraits(Vector2 min,Vector2 max,Vector2 available,float minimum)
        {
            var span=max-min;
            if(span.x<=0 || span.y<=0) return minimum;
            float zoom=.84f*Math.Min(available.x/span.x,available.y/span.y);
            return Math.Max(minimum,Math.Min(zoom,Math.Max(2f,minimum*2)));
        }

        internal static bool Edited(Vector2 start,Vector2 end,bool custom,int before,int current)
            => custom && before==current && (start.x!=end.x || start.y!=end.y);
    }
}
