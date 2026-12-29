// Stand-ins for simulation only. Verify.cs separately installs the real Harmony patches.
using System;
using System.Collections.Generic;
using System.Linq;
using Kingmaker;
using Kingmaker.BarkBanters;
using Kingmaker.Blueprints.Area;
using Kingmaker.Controllers;
using Kingmaker.Designers.EventConditionActionSystem.Actions;
using Kingmaker.Designers.EventConditionActionSystem.Evaluators.BarkBanters;
using Kingmaker.PubSubSystem;
using Kingmaker.PubSubSystem.Core;
using UnityEngine;
using Bark=Kingmaker.BarkBanters.BlueprintBarkBanter;

namespace UnityEngine
{
    struct Vector3
    {
        public float x;
        public float sqrMagnitude => x*x;
        public static Vector3 operator -(Vector3 a,Vector3 b) => new Vector3{x=a.x-b.x};
    }
    static class GUILayout
    {
        public static void Label(string s) {}
        public static bool Toggle(bool value,string label) => value;
    }
}
namespace Kingmaker.GameModes { enum GameModeType { Default, Dialog } }
namespace Kingmaker
{
    class Player
    {
        public HashSet<Bark> PlayedBanters=new HashSet<Bark>();
        public Player MainCharacterEntity => this;
        public Vector3 Position;
        public bool IsInCombat=false;
    }
    class Game
    {
        public static Game Instance;
        public object LoadedAreaState=new object();
        public Player Player=new Player();
        public Game TurnController => this;
        public bool TurnBasedModeActive => Player.IsInCombat;
        public GameModes.GameModeType CurrentMode=GameModes.GameModeType.Default;
    }
}
namespace Kingmaker.Blueprints.Area { class BlueprintScriptZone {} }
namespace Kingmaker.Designers.EventConditionActionSystem.Actions
{
    class ShowBanter { public object Owner=new BlueprintScriptZone(),m_BarkBanterEvaluator=new ListBarkBanterEvaluator(); }
}
namespace Kingmaker.Designers.EventConditionActionSystem.Evaluators.BarkBanters { class ListBarkBanterEvaluator {} }
namespace Kingmaker.BarkBanters
{
    class BlueprintBarkBanter
    {
        public string name;
        public bool eligible=true;
        public int checks;
        public bool CanBePlayed() { checks++; return eligible; }
    }
    class BlueprintBarkBanterList
    {
        public string AssetGuid;
        public float Weight;
        public Bark[] Entries;
        public IEnumerable<Bark> GetBarkBanters() => Entries;
    }
    class BarkBanterPlayer
    {
        public bool Finished,interrupted;
        public void InterruptBark() => interrupted=true;
    }
}
namespace Kingmaker.PubSubSystem { interface IBarkBanterPlayedHandler { void HandleBarkBanter(Bark b); } }
namespace Kingmaker.PubSubSystem.Core
{
    static class EventBus
    {
        internal static BarkBanterController controller;
        public static void RaiseEvent<T>(Action<T> send) => send((T)(object)controller);
    }
}
namespace Kingmaker.Controllers
{
    class BarkBanterController : IBarkBanterPlayedHandler
    {
        public BarkBanterPlayer slot;
        public List<Bark> starts=new List<Bark>();
        public void HandleBarkBanter(Bark b) => ExpandedRetinue.Banters.Receive(this,b);
    }
}
namespace ExpandedRetinue
{
    class Main
    {
        public static Main S=new Main(), Mod=S;
        public bool DebugLog => true;
        public static void Trace(string text) {}
        public Main Logger => this;
        public void Save(Main m) {}
        public bool Active=true,LocationBanters;
        public void Log(string text) {}
        public void Error(string text) => throw new Exception(text);
        public static bool TryGroup(string id,Action<HarmonyLib.Harmony> install,Action<string> log,Action<string> error) => true;
    }

    internal static partial class Banters
    {
        internal static void Receive(BarkBanterController c,Bark b)
        {
            Incoming(c,b,ref c.slot,out var idle);
            if(c.slot==null)
            {
                c.starts.Add(b);
                c.slot=new BarkBanterPlayer();
                Game.Instance.Player.PlayedBanters.Add(b);
            }
            Accepted(c,b,c.slot,idle);
        }

        internal static void Simulate()
        {
            var c=EventBus.controller=new BarkBanterController();
            var a=new Bark{name="DeadlyGardens_Entrance_1"};
            var b=new Bark{name="DeadlyGardens_Entrance_2"};
            var generic=new Bark{name="generic"};
            var other=new Bark{name="other"};
            var local=new BlueprintBarkBanterList{AssetGuid="110f651041ea44de8e155896494b5591",Weight=10,Entries=new[]{a,b,b}};
            var general=new BlueprintBarkBanterList{AssetGuid="eae4b350918f4dce895277f161fdf6e8",Weight=10,Entries=new[]{generic,other}};
            var action=new ShowBanter();
            void Start(Bark first,params Bark[] pool)
            {
                if(active!=null || scope!=null) throw new Exception("Leaked state");
                c.slot=null; c.starts.Clear(); Game.Instance=new Game();
                Begin(action,out var prior);
                try { Candidates(new[]{local,general},pool.ToList()); Receive(c,first); }
                finally { End(prior); }
            }
            void Finish(bool normal=true)
            {
                if(c.slot==null) throw new Exception("No playback");
                c.slot.Finished=normal;
                c.slot=null;
                Advance(c,c.slot);
            }
            void Expect(params Bark[] expected)
            {
                if(!c.starts.SequenceEqual(expected)) throw new Exception("Unexpected sequence: "+string.Join(",",c.starts.Select(x=>x.name)));
            }
            Enable();
            if(installed) throw new Exception("Default installed hooks");
            Main.S.LocationBanters=true;
            Enable();
            Start(a,a,b);
            Advance(c,c.slot);
            Expect(a);
            if(b.checks!=0 || Game.Instance.Player.PlayedBanters.Contains(b)) throw new Exception("Premature eligibility or save");
            Finish(); Finish(); Expect(a,b);
            Start(b,a,b); Finish(); Finish(); Expect(b,a);
            Start(generic,a,b,generic,other); Finish(); Finish(); Finish(); Expect(generic,a,b);
            Start(generic,generic,other); Finish(); Expect(generic);
            Start(a,a,generic); Finish(); Expect(a);
            general.Entries=new[]{a,generic}; general.Weight=20;
            Start(generic,a,generic); Finish(); Expect(generic);
            general.Weight=10; general.Entries=new[]{generic,other};
            action.Owner=new object(); Start(a,a,b); Finish(); Expect(a);
            action.Owner=new BlueprintScriptZone();
            Start(a,a,b); b.eligible=false; Finish(); Expect(a); b.eligible=true;
            Start(a,a,b); Game.Instance.Player.PlayedBanters.Add(b); Finish(); Expect(a);
            Start(a,a,b); Finish(false); Expect(a);
            Start(a,a,b); AreaUnloading(); Finish(); Expect(a);
            Start(a,a,b); Game.Instance.LoadedAreaState=new object(); Finish(); Expect(a);
            Start(a,a,b); Game.Instance.Player.Position=new Vector3{x=31}; Finish(); Expect(a);
            Start(a,a,b); Game.Instance.Player.IsInCombat=true; Finish(); Expect(a);
            Start(a,a,b); Main.S.LocationBanters=false; Finish(); Expect(a); Main.S.LocationBanters=true;
            Start(a,a,b); var original=c.slot; Receive(c,generic); Finish(); Expect(a);
            if(original.interrupted) throw new Exception("Preempted a native conversation");
            Start(a,a,b); Finish(); var extra=c.slot; Receive(c,generic); Finish(); Expect(a,b,generic);
            if(!extra.interrupted || active!=null || generic.checks!=0 || other.checks!=0) throw new Exception("Native priority");
            Console.WriteLine("Deadly Gardens both orders, mixed lists, story exclusion, eligibility, cancellation and native priority passed.");
        }
    }
    class BanterTestRunner
    {
        static void Main(string[] args)
        {
            AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>System.Reflection.Assembly.LoadFrom(
                System.IO.Path.Combine(args[0],new System.Reflection.AssemblyName(e.Name).Name+".dll"));
            Banters.Simulate();
        }
    }
}
