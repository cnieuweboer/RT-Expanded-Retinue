using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Kingmaker;
using Kingmaker.AreaLogic.Cutscenes;
using Kingmaker.AreaLogic.Cutscenes.Commands;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Pathfinding;
using UnityEngine;

namespace ExpandedRetinue
{
    internal static class Scenes
    {
        sealed class Batch
        {
            public readonly List<Vector3> Slots = new List<Vector3>();
            public bool Generic;
            public readonly List<Vector3> Originals = new List<Vector3>();
        }
        [ThreadStatic] static Batch current;
        [ThreadStatic] static string lift;
        [ThreadStatic] static Lacerax arena;
        [ThreadStatic] static bool keepScripted;
        [ThreadStatic] static bool firstDoor;
        struct Context { public string Lift; public Lacerax Arena; public bool KeepScripted, FirstDoor; }
        static HarmonyMethod Patch(string name) => new HarmonyMethod(typeof(Scenes),name);
        internal static MethodInfo Callback(Type type)
        {
            return type.GetNestedTypes(BindingFlags.Public|BindingFlags.NonPublic)
                .SelectMany(t=>AccessTools.GetDeclaredMethods(t))
                .Single(m=>m.Name.StartsWith("<OnRun>") && !m.IsStatic && m.GetParameters().Length==3
                    && m.GetParameters()[0].ParameterType==typeof(BaseUnitEntity)
                    && m.GetParameters()[2].ParameterType==typeof(int)
                    && m.GetParameters()[1].ParameterType.Name=="EntityReference");
        }
        internal static void Install(Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(CommandTranslocateParty),"Distribute"),
                prefix:Patch(nameof(Begin)),transpiler:Patch(nameof(Distribution)),finalizer:Patch(nameof(End)));
            foreach(var t in new[]{typeof(CommandTranslocateParty),typeof(CommandMoveParty)})
            {
                h.Patch(AccessTools.DeclaredMethod(t,"OnRun"),prefix:Patch(nameof(Enter)),finalizer:Patch(nameof(Leave)));
                h.Patch(Callback(t),transpiler:Patch(nameof(Position)));
            }
        }

        static bool MarksPlatform(Gate gate) => gate?.Tracks?.Any(t=>t.Commands.Any(c=>
            c is CommandMarkPartyOnPlatform || c is CommandMarkPartyOnElevatorSpan)) == true;

        // Check the boarding step, not every move in a scene that includes a ride.
        static void Enter(CommandBase __instance,CutscenePlayerData __0,out Context __state)
        {
            __state=new Context { Lift=lift, Arena=arena, KeepScripted=keepScripted, FirstDoor=firstDoor };
            firstDoor=false;
            lift=null;
            arena=null;
            keepScripted=false;
            // Opting out must fall through to ordinary handling, including generic rows.
            if(__instance is CommandTranslocateParty && IsShow(__0?.Cutscene?.AssetGuid,__instance.AssetGuid))
            {
                arena=Lacerax.Prepare(__0);
                keepScripted=arena==null;
                return;
            }
            if(__instance is CommandMoveParty && IsFirstDoor(__0?.Cutscene?.AssetGuid,__instance.AssetGuid))
            {
                firstDoor=true;
                return;
            }
            if(!Main.S.Position || __0==null) return;
            try
            {
                var name=__0.Cutscene?.Name;
                // Known ForgeWorld rides also work when skipping before gates are active.
                if(name=="PartyLiftUp" || name=="PartyLiftDown" ||
                   __0.ActivatedGates.Any(g=>g.Gate.Tracks.Any(t=>t.Commands.Contains(__instance) &&
                       (MarksPlatform(g.Gate) || MarksPlatform(t.EndGate)))))
                    lift=name ?? "(platform)";
            }
            catch(Exception e) { Main.Trace("Platform detection failed: "+e.Message); }
        }
        static void Leave(Context __state) { lift=__state.Lift; arena=__state.Arena; keepScripted=__state.KeepScripted; firstDoor=__state.FirstDoor; }
        internal static bool UsePlacement(bool special,bool scripted) =>
            !scripted && (special || Main.S.Position);
        static void Begin(out Batch __state)
        {
            __state=current;
            current=UsePlacement(firstDoor || arena!=null,keepScripted) ? new Batch() : null;
        }
        static void End(Batch __state)
        {
            var finished=current;
            current=__state;
            if(finished!=null && Main.S.DebugLog && finished.Slots.Count>6)
                Main.Trace("Cutscene batch: "+finished.Slots.Count+" placements, "+
                    (finished.Slots.Count-finished.Originals.Count)+" adjusted."+
                    (firstDoor?" TheLure_FirstDoorClose targets: "+string.Join(", ",finished.Slots):
                     lift==null?"":" Platform "+lift+" targets: "+string.Join(", ",finished.Slots)));
        }
        static void Generic() { if(current!=null) current.Generic=true; }

        // First invocation places named actors. Only the second loop recycles markers.
        internal static IEnumerable<CodeInstruction> Distribution(IEnumerable<CodeInstruction> instructions)
        {
            var il=instructions.ToList();
            var calls=il.Where(i=>i.operand is MethodInfo m && m.Name=="Invoke" && m.DeclaringType.Name=="DoDistributeDelegate").ToList();
            if(calls.Count!=2) throw new InvalidOperationException("Unexpected target distribution");
            il.Insert(il.IndexOf(calls[1]),new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Scenes),nameof(Generic))));
            return il;
        }

        internal static IEnumerable<CodeInstruction> Position(IEnumerable<CodeInstruction> instructions)
        {
            var il=instructions.ToList();
            var read=il.Single(i=>i.Calls(AccessTools.PropertyGetter(typeof(Transform),"position")));
            int n=il.IndexOf(read);
            read.opcode=OpCodes.Ldarg_1;
            read.operand=null;
            il.Insert(n+1,new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Scenes),nameof(Resolve))));
            return il;
        }

        static Vector3 Resolve(Transform marker,BaseUnitEntity unit)
        {
            Vector3 original=marker.position;
            var b=current;
            if(b==null) return original;
            Vector3 result=original;
            try
            {
                bool duplicate=b.Slots.Any(p=>(p-original).sqrMagnitude<0.09f);
                if (b.Generic && b.Slots.Count>=6 && duplicate && unit!=null && !unit.IsPet)
                {
                    var p=Game.Instance.Player;
                    if(unit!=p.MainCharacterEntity && p.PartyCharacters.Count>6 &&
                        p.PartyCharacters.Any(r=>ReferenceEquals(r.Entity,unit)))
                    {
                        bool found=arena!=null ? PlaceSpectator(b,unit,original,out result) :
                            lift!=null ? Compact(b.Slots,original,out result) :
                            Find(b,marker.forward,original,out result);
                        if(Main.S.DebugLog)
                            Main.Trace($"Area {Game.Instance.CurrentlyLoadedArea?.name}, actor {unit.UniqueId}, assignment {b.Slots.Count+1}: {original} -> {result} ({(found?"moved":"kept marker")})");
                    }
                }
            }
            catch(Exception e)
            {
                result=original;
                Main.Trace("Cutscene fallback: "+e.Message);
            }
            if(result==original) b.Originals.Add(original);
            b.Slots.Add(result);
            return result;
        }

        // The back wall leaves two full rows. Try the outer edges last.
        internal static IEnumerable<Vector3> SpectatorPoints(Vector3 anchor,Vector3 forward)
        {
            // This arena's cell boundaries are multiples of 1.35 m. Query the
            // center of each target cell so one displaced lookup cannot shift both rows.
            const float tile=1.35f;
            var right=Vector3.Cross(Vector3.up,forward);
            Vector3 Target(int row,int col)
            {
                var p=anchor+(right*col-forward*row)*tile;
                p.x=((float)Math.Floor(p.x/tile)+0.5f)*tile;
                p.z=((float)Math.Floor(p.z/tile)+0.5f)*tile;
                return p;
            }
            foreach(int row in new[]{2,3})
                foreach(int col in new[]{0,-1,1,-2,2})
                    yield return Target(row,col);
            foreach(int row in new[]{2,3,1})
                foreach(int col in new[]{-3,3})
                    yield return Target(row,col);
        }

        static bool PlaceSpectator(Batch b,BaseUnitEntity unit,Vector3 original,out Vector3 result)
        {
            result=original;
            var anchor=arena.Anchor.position;
            var start=GridAreaHelper.GetNearestNodeXZ(anchor);
            if(start==null || !start.Walkable) return false;
            var forward=arena.Anchor.forward;
            forward.y=0;
            forward.Normalize();
            float floor=start.Vector3Position.y;
            int invalid=0,unsafePosition=0,occupied=0;
            foreach(var candidate in SpectatorPoints(anchor,forward))
            {
                var node=GridAreaHelper.GetNearestNodeXZ(candidate);
                if(node==null || !node.Walkable || node.GraphIndex!=start.GraphIndex || node.Area!=start.Area)
                { invalid++; continue; }
                var pos=node.Vector3Position;
                if(Vector3.Dot(pos-anchor,forward)>=0 || !FitsGround(b.Slots,anchor,floor,candidate,pos))
                { unsafePosition++; continue; }
                if(node.ContainsUnit()) { occupied++; continue; }
                arena.Standing[unit.UniqueId]=arena.Anchor.eulerAngles.y;
                result=pos;
                return true;
            }
            if(Main.S.DebugLog)
                Main.Trace($"Lacerax no space for {unit.UniqueId}, anchor={anchor}, grid={start.Vector3Position}, invalid={invalid}, spacing/ground={unsafePosition}, occupied={occupied}");
            return false;
        }

        // Sample triangles between the six anchors. Even on a rotated lift or a
        // single line, interpolation cannot extend the footprint like grid snapping can.
        internal static bool Compact(List<Vector3> slots,Vector3 original,out Vector3 result)
        {
            result=original;
            if(slots.Count<6) return false;
            var centre=Vector3.zero;
            for(int i=0;i<6;i++)
            {
                var delta=slots[i]-original;
                if(Math.Abs(delta.y)>0.6f || delta.sqrMagnitude>49f) return false;
                centre+=slots[i];
            }
            centre/=6;
            float best=0.3f*0.3f;
            bool found=false;
            for(int i=0;i<6;i++)
            for(int j=i+1;j<6;j++)
            for(int a=0;a<=8;a++)
            for(int b=0;b<=8-a;b++)
            {
                var point=centre+((slots[i]-centre)*a+(slots[j]-centre)*b)/9f;
                float nearest=float.MaxValue;
                foreach(var occupied in slots)
                {
                    var d=point-occupied;
                    nearest=Math.Min(nearest,d.x*d.x+d.z*d.z);
                    if(nearest<=best) break;
                }
                if(nearest>best)
                {
                    best=nearest;
                    result=point;
                    found=true;
                }
            }
            return found;
        }

        // Centre-out rows behind the original formation, followed by a narrower local search.
        internal static IEnumerable<Vector3> Candidates(Vector3 anchor,Vector3 forward,float spacing,int width)
        {
            forward.y=0;
            if(forward.sqrMagnitude<0.01f) forward=Vector3.forward;
            forward.Normalize();
            var right=Vector3.Cross(Vector3.up,forward);
            for(int row=1;row<=4;row++)
            for(int col=0;col<width;col++)
            {
                float offset=(col%2==0?1:-1)*((col+1)/2);
                if(width%2==0) offset+=0.5f;
                yield return anchor + (right*offset-forward*row)*spacing;
            }
        }

        // Scripted locators can float above the floor. Keep the marker's XZ
        // for formation geometry, but measure heights from its walkable node.
        internal static bool FitsGround(List<Vector3> slots,Vector3 original,float floor,Vector3 candidate,Vector3 pos)
        {
            original.y=candidate.y=floor;
            if(Mathf.Abs(pos.y-floor)>0.85f || (pos-candidate).sqrMagnitude>1.5f ||
               (pos-original).sqrMagnitude>49f) return false;
            // Reserve the footprint of each actor even if its marker is elevated.
            foreach(var slot in slots)
            {
                float x=slot.x-pos.x,z=slot.z-pos.z;
                if(x*x+z*z<1.42f) return false;
            }
            return true;
        }

        internal static bool IsShow(string scene,string command) =>
            Main.S.SpecialCutscenes && scene=="b0dce4ccd81b49f49807875fc3ac7fa0" && command=="b3e17d13cabb47c08d68402ca71c0a28";

        internal static bool IsFirstDoor(string scene,string command) =>
            Main.S.SpecialCutscenes && scene=="ee459c96db5f43018da96730b6f3775d" && command=="30df61a5209e476485e7eda4d805294f";

        // Lair4_Mechanics: FinalBlastDoor closes at Z 62.775 immediately after the walk.
        // Flank the two scripted columns, then extend into the room (negative Z).
        internal static IEnumerable<Vector3> DoorPoints(float floor)
        {
            for(int row=0;row<3;row++)
                foreach(float x in new[]{62.775f,66.825f})
                    yield return new Vector3(x,floor,58.725f+row*1.35f);
            for(int row=1;row<=4;row++)
                foreach(float x in new[]{64.125f,65.475f,62.775f,66.825f})
                    yield return new Vector3(x,floor,58.725f-row*1.35f);
        }

        // Check the snapped node too. Never search behind the last authored row.
        internal static bool InsideDoor(Vector3 pos) =>
            pos.z<=61.45f && pos.z>=53.30f && Mathf.Abs(pos.x-64.8f)<=2.05f;

        static bool Find(Batch b,Vector3 forward,Vector3 original,out Vector3 result)
        {
            result=original;
            var start=GridAreaHelper.GetNearestNodeXZ(original);
            if(start==null || !start.Walkable) return false;
            float floor=start.Vector3Position.y;
            float spacing=Mathf.Clamp(Main.S.Spacing,1.2f,2.5f);
            int width=Mathf.Clamp(Main.S.Width,1,6);
            var centre=Vector3.zero;
            int count=b.Originals.Count;
            for(int i=0;i<count;i++) centre+=b.Originals[i];
            centre/=count;
            if ((centre-original).sqrMagnitude>25f) centre=original;
            if(firstDoor && !InsideDoor(original)) return false;
            var points=firstDoor ? DoorPoints(floor) :
                Candidates(centre,forward,spacing,width).Concat(Candidates(original,forward,1.35f,3));
            var anchor=firstDoor ? new Vector3(64.8f,floor,58.725f) : original;
            foreach(var candidate in points)
            {
                var node=GridAreaHelper.GetNearestNodeXZ(candidate);
                if(node==null || !node.Walkable || node.GraphIndex!=start.GraphIndex || node.Area!=start.Area) continue;
                var pos=node.Vector3Position;
                if(firstDoor && !InsideDoor(pos)) continue;
                if(!FitsGround(b.Slots,anchor,floor,candidate,pos) || node.ContainsUnit()) continue;
                result=pos;
                return true;
            }
            return false;
        }
    }
}
