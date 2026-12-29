// Offline harness only. Compile with Mastiffs.cs, never with the game assembly.
using System;
using Kingmaker;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic.Parts;
using UnityEngine;
using Entry=UnityModManagerNet.UnityModManager.ModEntry;

namespace Kingmaker.Enums { enum PetType { Mastiff, Eagle, Raven, ServoskullSwarm, Servitor } }
namespace Kingmaker.GameModes { enum GameModeType { Default, Other } }
namespace Kingmaker
{
    public class Game
    {
        public static Game Instance=new Game();
        public Game Player=>this;
        public Game CurrentlyLoadedArea=>this;
        public string AssetGuid="other";
        public object LoadedAreaState=new object();
        internal GameModes.GameModeType CurrentMode;
        public Game TurnController=>this;
        public Game SelectionCharacter=>this;
        public bool IsInCombat,InCombat,TurnBasedModeActive;
        public int Updates;
        public void HandleCompanionActivated() { Updates++; }
        internal BaseUnitEntity MainCharacterEntity=>Party[0];
        internal BaseUnitEntity[] Party;
        internal System.Collections.Generic.List<BaseUnitEntity> ActualGroup=>null;
    }
}
namespace Kingmaker.EntitySystem.Entities
{
    class BaseUnitEntity
    {
        public bool IsDisposed=false,IsDead,IsDetached,IsInCombat=false,IsInGame,IsVisible=true,activeInHierarchy=true;
        public string UniqueId=Guid.NewGuid().ToString(),name="unit";
        public BaseUnitEntity Master,CutsceneControlledUnit,View=null;
        public BaseUnitEntity Blueprint=>this;
        public BaseUnitEntity Features=>this;
        public BaseUnitEntity Hidden=>this;
        public int Count;
        public BaseUnitEntity Position=>this;
        public BaseUnitEntity gameObject=>this;
        public float magnitude=>0;
        public static BaseUnitEntity operator -(BaseUnitEntity a,BaseUnitEntity b)=>a;
        public object CurrentUnwalkableNode=new object(),MaybeMovementAgent=new object();
        public object GetCurrentlyActive()=>this;
        public void UnFade() {}
        public void UpdateViewActive() {}
        public UnitPartPetOwner Part;
        public T GetOptional<T>() where T:class => Part as T;
    }
}
namespace Kingmaker.UnitLogic.Parts
{
    class UnitPartNotMoveTrigger { public bool Triggered=false; }
    class UnitPartPetOwner
    {
        public object PetBlueprint=new object();
        public bool HasPet=>PetUnit!=null;
        public bool ShouldUnhidePet=false;
        public Enums.PetType PetType;
        public BaseUnitEntity PetUnit=new BaseUnitEntity();
        public bool IsPetFollowing=true,Fail;
        public bool? PetIsInGame=false;
        public int Places;
        public void PlacePet() { Places++; }
        public void SyncPetInGameToOwner() { if(!Fail) PetUnit.IsInGame=PetIsInGame==true; }
    }
}
namespace ExpandedRetinue
{
    static class Combat
    {
        internal static bool HasReserves;
        internal static bool ScriptedReinforcements(string id) => id=="cabin";
    }
    class Settings
    {
        internal bool SpecialCutscenes=true;
        internal bool DebugLog => false;
        internal void Save(Entry e) {}
    }
    static class Main
    {
        internal static Entry Mod=new Entry();
        internal static Settings S=new Settings();
        internal static void Trace(string message) {}
    }
    class ButtonTests
    {
        static Entry entry;
        static readonly Game game=Game.Instance;
        static void Tick() { Time.realtimeSinceStartup++; if(game.InCombat) Mastiffs.ObserveCombat(game); Mastiffs.Update(entry,1); }
        static void Show() { GUILayout.Click="Show pet recovery button"; Mastiffs.DrawRecovery(entry); }
        static void Press() { GUILayout.Click="Restore missing pets"; Mastiffs.DrawRecovery(entry); }
        static void Click() { Show(); Press(); Mastiffs.HideRestore(); Tick(); }
        static BaseUnitEntity Owner()
        {
            var owner=new BaseUnitEntity {IsInGame=true,Part=new UnitPartPetOwner()};
            owner.Part.PetUnit.Master=owner;
            return owner;
        }
        static void Expect(bool value,string label) { if(!value) throw new Exception(label); }
        public static void Main()
        {
            entry=ExpandedRetinue.Main.Mod;
            ExpandedRetinue.Main.S.SpecialCutscenes=false;
            Mastiffs.Reset();
            GUILayout.Click="Restore missing pets";
            var rt=Owner(); var merc=Owner(); var healthy=Owner(); var eagle=Owner();
            var dead=Owner(); var detached=Owner(); var busy=Owner(); var failed=Owner();
            var wrong=Owner(); wrong.Part.PetUnit.Master=rt;
            var staying=Owner(); staying.Part.IsPetFollowing=false;
            var raven=Owner(); raven.Part.PetType=Kingmaker.Enums.PetType.Raven;
            var swarm=Owner(); swarm.Part.PetType=Kingmaker.Enums.PetType.ServoskullSwarm;
            var servitor=Owner(); servitor.Part.PetType=Kingmaker.Enums.PetType.Servitor;
            var hidden=Owner(); hidden.Part.PetUnit.Count=1;
            var gone=Owner(); gone.Part.PetUnit=null;
            var visual=Owner(); visual.Part.PetUnit.IsInGame=true;
            game.Party=new[]{rt,merc,healthy,eagle,dead,detached,busy,failed,wrong,staying,raven,swarm,servitor,hidden,gone,visual};
            healthy.Part.PetUnit.IsInGame=true; healthy.Part.PetIsInGame=true;
            eagle.Part.PetType=Kingmaker.Enums.PetType.Eagle;
            dead.Part.PetUnit.IsDead=true; detached.IsDetached=true; busy.CutsceneControlledUnit=busy;
            failed.Part.Fail=true; failed.Part.PetIsInGame=null;
            merc.Part.PetIsInGame=true;
            Press(); Tick();
            Expect(!rt.Part.PetUnit.IsInGame,"button starts hidden");
            Show(); Tick();
            Expect(!rt.Part.PetUnit.IsInGame,"toggle alone cannot recover");
            Mastiffs.HideRestore(); Press(); Tick();
            Expect(!rt.Part.PetUnit.IsInGame,"hidden after closing menu");
            Show(); Mastiffs.Reset(); Press(); Tick();
            Expect(!rt.Part.PetUnit.IsInGame,"not persisted");
            game.InCombat=true; Click(); game.InCombat=false; Tick();
            Expect(!rt.Part.PetUnit.IsInGame,"combat");
            game.CurrentMode=Kingmaker.GameModes.GameModeType.Other; Click();
            game.CurrentMode=Kingmaker.GameModes.GameModeType.Default; Tick();
            Expect(!rt.Part.PetUnit.IsInGame,"mode");
            Show(); Press(); game.LoadedAreaState=new object(); Tick();
            Expect(!rt.Part.PetUnit.IsInGame,"reload");
            entry.Messages.Clear();
            Click(); busy.CutsceneControlledUnit=null; Tick(); Tick();
            Expect(rt.Part.Places==1 && merc.Part.Places==1 && game.Updates==1,"manual batch");
            foreach(var owner in new[]{eagle,raven,swarm,servitor})
                Expect(owner.Part.Places==1 && owner.Part.PetUnit.IsInGame,"manual pet type "+owner.Part.PetType);
            Expect(!hidden.Part.PetUnit.IsInGame && gone.Part.PetUnit==null && visual.Part.Places==0,"hidden, missing and visual only");
            var log=entry.Messages;
            Expect(log.FindLastIndex(x=>x.Contains("[PetRecovery] before"))<log.FindIndex(x=>x.Contains("activated.")) &&
                log.Exists(x=>x.Contains("before") && x.Contains("type=Eagle") && x.Contains("inGame=False")) &&
                log.Exists(x=>x.Contains("after") && x.Contains("type=Eagle") && x.Contains("inGame=True")) &&
                log.Exists(x=>x.Contains("already in game")) && log.Exists(x=>x.Contains("owner mismatch")) &&
                log.Exists(x=>x.Contains("no existing pet entity")) && log.Exists(x=>x.Contains("hidden by an active effect")) &&
                log.Exists(x=>x.Contains("Reactivated 6.")),"before/after diagnostics and decisions");
            Expect(healthy.Part.Places==0 && !dead.Part.PetUnit.IsInGame &&
                !detached.Part.PetUnit.IsInGame && !busy.Part.PetUnit.IsInGame,"skips");
            Expect(failed.Part.PetIsInGame==null,"rollback");
            Expect(!wrong.Part.PetUnit.IsInGame && !staying.Part.PetUnit.IsInGame,"pairing and following");
            game.Party=new[]{rt,merc}; Click(); Tick();
            Expect(game.Updates==1,"repeat");
            game.Party=new[]{rt,merc,eagle};
            eagle.Part.PetUnit.IsInGame=false; eagle.Part.PetIsInGame=false;
            game.AssetGuid="cabin";
            rt.Part.PetUnit.IsInGame=merc.Part.PetUnit.IsInGame=false;
            rt.Part.PetIsInGame=merc.Part.PetIsInGame=false;
            game.InCombat=true; Tick(); game.InCombat=false; Tick(); Tick(); Tick();
            Expect(!rt.Part.PetUnit.IsInGame && !merc.Part.PetUnit.IsInGame,"disabled automatic");
            ExpandedRetinue.Main.S.SpecialCutscenes=true; Tick();
            Expect(!merc.Part.PetUnit.IsInGame,"requires combat");
            game.InCombat=true; Tick(); game.InCombat=false; Tick(); Tick(); Tick();
            Expect(!rt.Part.PetUnit.IsInGame && merc.Part.Places==2 && !eagle.Part.PetUnit.IsInGame,"automatic scope");
            GUILayout.Click="Restore missing pets";
            Show();Press();entry.Active=false;Tick();entry.Active=true;Tick();
            Expect(!rt.Part.PetUnit.IsInGame,"cancel on mod disable");
            game.InCombat=true;Show();Press();game.InCombat=false;
            Press();Tick();
            Expect(!rt.Part.PetUnit.IsInGame,"button hidden after unsuccessful attempt");
            Mastiffs.Reset();
            var late=Owner();
            game.Party=new[]{rt,late};
            game.AssetGuid="other"; game.InCombat=true; Tick(); game.InCombat=false; Tick();
            Expect(!late.Part.PetUnit.IsInGame,"wrong area");
            game.AssetGuid="cabin"; game.InCombat=true; Tick(); game.InCombat=false;
            game.LoadedAreaState=new object(); Tick();
            Expect(!late.Part.PetUnit.IsInGame,"stale session");
            game.InCombat=true; Tick(); game.InCombat=false;
            Combat.HasReserves=true; Tick();
            Expect(!late.Part.PetUnit.IsInGame,"wait for reserves");
            Combat.HasReserves=false; late.IsInGame=false; Tick();
            late.IsInGame=true; late.Part.PetUnit.MaybeMovementAgent=null; Tick(); Tick();
            Expect(late.Part.PetUnit.IsInGame && late.Part.Places==0,"wait for dog agent");
            late.Part.PetUnit.MaybeMovementAgent=new object(); Tick(); Tick();
            Expect(late.Part.Places==1,"delayed arrival");
            var tooLate=Owner();
            game.Party=new[]{rt,tooLate}; Time.realtimeSinceStartup+=21; Tick();
            Expect(!tooLate.Part.PetUnit.IsInGame,"automatic window closed");
            game.InCombat=true; Tick(); game.InCombat=false; game.Party=new[]{rt}; Tick();
            Time.realtimeSinceStartup+=18;
            game.Party=new[]{rt,tooLate}; Tick();
            var absent=Owner(); game.Party=new[]{rt,tooLate,absent}; Tick(); Tick();
            Expect(tooLate.Part.Places==1 && !absent.Part.PetUnit.IsInGame,"grace for pending dogs only");
            Console.WriteLine("Temporary controls, five pet types, before/after diagnostics and mastiff-only cabin recovery passed.");
        }
    }
}
namespace UnityEngine
{
    static class Time { public static float realtimeSinceStartup; }
    static class GUILayout
    {
        public static string Click;
        public static void Label(string s) {}
        public static int Width(int w)=>w;
        public static bool Button(string s,int w)=>Click==s;
        public static bool Toggle(bool value,string s)=>Click==s ? !value : value;
    }
}
namespace UnityModManagerNet
{
    class UnityModManager
    {
        public class ModEntry
        {
            public bool Active=true;
            public ModEntry Logger=>this;
            public readonly System.Collections.Generic.List<string> Messages=new System.Collections.Generic.List<string>();
            public void Log(string text) => Messages.Add(text);
            public void Error(string text) => Messages.Add(text);
        }
    }
}
