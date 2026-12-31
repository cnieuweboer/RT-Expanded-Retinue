using System;
using UnityEngine;

namespace DynamicFormationGrid
{
    internal static partial class Geometry
    {
        // Only Owlcat's five editable templates. Slot order can change when
        // mods add presets, so match the blueprint rather than its UI index.
        internal static Vector2[] Preset(string guid,int count,float scale)
        {
            if(count<=6 || count>48 || !(scale>0)) return null;
            float pitch=3f*Step/40f/scale;
            var result=new Vector2[count];
            int used=0,depth=0;
            void Row(int width,float spacing=1f)
            {
                for(int i=0;i<width;i++)
                    result[used++]=new Vector2((i-(width-1)*.5f)*spacing*pitch,-depth*pitch);
                depth++;
            }

            switch(guid)
            {
                case "71bb427a43932424a803f68253d57197": // Two files
                    while(used<count) Row(Math.Min(2,count-used));
                    break;
                case "bb3d357f04e7e7b439ddd36c2b123877": // Wedge
                    // Balance the last ranks without leaving a single straggler.
                    int rows=0,capacity=0;
                    while(capacity<count) capacity+=Math.Min(++rows,5);
                    while(used<count)
                        Row(Math.Min(Math.Min(depth+1,5),(count-used)/(rows-depth)));
                    break;
                case "89afd2b7af61273478e0b8584ae2c60b": // Staggered
                    Row(1);
                    Row(3);
                    while(count-used>5)
                    {
                        int width=depth%2==0 ? 4 : 5;
                        Row(Math.Min(width,count-used-2));
                    }
                    if(count-used==5) Row(3);
                    Row(count-used);
                    break;
                case "cdb4a0c6f7c2faf4f9bfb142ca4caee5": // Linked diamonds
                    while(used<count)
                    {
                        int width=depth%2==0 ? 1 : Math.Min(2,count-used);
                        Row(width,2);
                    }
                    break;
                case "a38b14ca3fb0c05409c5c8e45fb5687c": // Hollow perimeter
                    int back=count<12 ? 2 : count<20 ? 3 : 4;
                    int front=back+count%2;
                    Row(front);
                    while(count-used>back) Row(2,Math.Min(4,front));
                    Row(back);
                    break;
                default: return null;
            }
            return result;
        }
    }
}
