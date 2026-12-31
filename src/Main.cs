using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Code.UI.MVVM.VM.GroupChanger;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic;
using UnityEngine;
using UnityModManagerNet;
using Character = Kingmaker.Code.UI.MVVM.VM.GroupChanger.GroupChangerCharacterVM;
using Entry = UnityModManagerNet.UnityModManager.ModEntry;
[assembly: AssemblyVersion("0.4.10.0")]

namespace ExpandedRetinue
{
    public sealed class Settings : UnityModManager.ModSettings
    {
        public int Maximum = 12, Width = 5;
        public int AscentLimitSteps = 20;
        public float Spacing = 1.5f;
        public bool Expand = true, Remember = true, Persist = true, Position = true;
        // Keep 0.3.28's opt-out across upgrades.
        [System.Xml.Serialization.XmlElement("CabinAmbushFix")]
        public bool SpecialCutscenes = true;
        public bool NormalizeBirdAscent = true;
        public bool LocationBanters;
        // The new XML name deliberately ignores the old default-on logging preferences.
        public bool ExtendedDiagnostics;
        internal bool DebugLog { get; private set; }
        internal bool RestartPending => DebugLog!=ExtendedDiagnostics;
        internal void CaptureDiagnostics() => DebugLog=ExtendedDiagnostics;
        public override void Save(Entry e) => Save(this,e);
    }

    public static class Main
    {
        internal static Settings S;
        internal static Entry Mod;
        static bool scenes,formations,birdTiming;
        const string Key = "ExpandedRetinue.Roster.v1";
        static readonly ConditionalWeakTable<Player,string[]> Memory = new ConditionalWeakTable<Player,string[]>();
        internal const int PartyCapacity=24;
        static string PartyLabel(int value) => "Maximum characters including Rogue Trader  " + value +
            (value>16 ? " (experimental)" : "");
        internal static int Limit() => S.Expand ? Math.Max(6, Math.Min(S.Maximum,PartyCapacity)) : 6;
        static int InitialLimit() => S.Remember ? Limit() : 6;
        internal static void Trace(string message) { if (S.DebugLog) Mod.Logger.Log(message); }
        static readonly HashSet<string> reported=new HashSet<string>(StringComparer.Ordinal);
        internal static void ReportOnce(string operation,Exception error)
        {
            if(reported.Add(operation)) Mod.Logger.Error(operation+" failed. "+error);
        }
        internal static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(Main),name);
        internal static void PatchGroup(string id,Action<Harmony> install) =>
            TryGroup("expandedretinue."+id,install,Mod.Logger.Log,Mod.Logger.Error);

        internal static bool TryGroup(string id,Action<Harmony> install,Action<string> log,Action<string> error)
        {
            var h=new Harmony(id);
            try { install(h); }
            catch(Exception e)
            {
                try { h.UnpatchAll(id); }
                catch(Exception rollback) { error(id+" rollback failed: "+rollback); }
                error(id+" unavailable: "+e);
                return false;
            }
            log?.Invoke(id+" patches loaded.");
            return true;
        }

        internal static void InstallDiagnostics(Action<string,Action<Harmony>> install)
        {
            if(!S.DebugLog) return;
            install("portraitLog",Portraits.InstallDiagnostics);
            install("keyboardLog",Portraits.InstallKeyboardDiagnostics);
            install("controllerLog",Portraits.InstallPadDiagnostics);
            install("recruitmentLog",Recruitment.InstallDiagnostics);
            install("recoveryLog",Recruitment.InstallRecoveryDiagnostics);
        }

        public static bool Load(Entry entry)
        {
            Mod = entry;
            S = UnityModManager.ModSettings.Load<Settings>(entry) ?? new Settings();
            S.CaptureDiagnostics();
            var h = new Harmony("expandedretinue.party");
            try
            {
                var vm = typeof(GroupChangerVM);
                var ctor = AccessTools.GetDeclaredConstructors(typeof(GroupChangerCommonVM)).Single(c => !c.IsStatic && c.GetParameters().Length == 8);
                var accept = AccessTools.GetDeclaredMethods(vm).Single(m => m.Name.EndsWith(".HandleAcceptChangeGroup"));
                h.Patch(ctor,transpiler:Hook(nameof(Picker)));
                h.Patch(AccessTools.Method(vm,"CanMoveCharacterFromRemoteToParty"),transpiler:Hook(nameof(Manual)));
                h.Patch(accept,prefix:Hook(nameof(Remember)));
                entry.Logger.Log("Party patches loaded. Maximum " + Limit());
            }
            catch(Exception e)
            {
                entry.Logger.Error("Party patches failed. Check game version and other party mods. " + e);
                h.UnpatchAll(h.Id);
                return false;
            }
            var sh = new Harmony("expandedretinue.scenes");
            try { Scenes.Install(sh); scenes = true; entry.Logger.Log("Movement and teleport patches loaded."); }
            catch(Exception e) { entry.Logger.Error("Cutscene support unavailable. " + e); sh.UnpatchAll(sh.Id); }
            if(scenes)
            {
                try { Lacerax.Listen(); }
                catch(Exception e) { entry.Logger.Error("Lacerax pet visibility unavailable. "+e); }
            }
            try
            {
                formations=DynamicFormationGrid.Main.Install(entry.Info.Id,entry.Logger.Log,entry.Logger.Error);
            }
            catch(Exception e) { entry.Logger.Error("Formation support unavailable. " + e); }
            var birds = new Harmony("expandedretinue.birdtraversal");
            try { BirdTraversal.Install(birds); birdTiming=true; entry.Logger.Log($"Bird traversal timing loaded. Normalize ascent={S.NormalizeBirdAscent}."); }
            catch(Exception e) { birds.UnpatchAll(birds.Id); entry.Logger.Error("Bird traversal timing unavailable. " + e); }
            var ascent = new Harmony("expandedretinue.ascent");
            try { Ascent.Install(ascent); entry.Logger.Log($"Maximum ascent wait loaded ({Ascent.LimitText})."); }
            catch(Exception e) { ascent.UnpatchAll(ascent.Id); entry.Logger.Error("Maximum ascent wait unavailable. " + e); }
            PatchGroup("petTeleport",PetTeleport.Install);
            Portraits.Install();
            Recruitment.Install();
            Combat.Install();
            Banters.Enable();
            InstallDiagnostics(PatchGroup);
            Mastiffs.Reset();
            entry.OnUpdate = Mastiffs.Update;
            entry.OnHideGUI = e => Mastiffs.HideRestore();
            entry.OnGUI = Draw;
            entry.OnSaveGUI = e => S.Save(e);
            return true;
        }

        static int Slider(string label,int value,int min,int max)
        {
            GUILayout.Label(label);
            return Mathf.RoundToInt(GUILayout.HorizontalSlider(value,min,max,GUILayout.Width(320)));
        }
        static void Draw(Entry e)
        {
            S.Expand = GUILayout.Toggle(S.Expand,"Expand party size");
            if (S.Expand) S.Maximum = Slider(PartyLabel(S.Maximum),S.Maximum,6,PartyCapacity);
            if(!formations) GUILayout.Label("Expanded formation slots unavailable. Stay at 12 units including pets.");
            if(DynamicFormationGrid.Main.Warning!=null) GUILayout.Label(DynamicFormationGrid.Main.Warning);
            S.Remember = GUILayout.Toggle(S.Remember,"Remember the last confirmed party");
            if (S.Remember) S.Persist = GUILayout.Toggle(S.Persist,"Keep roster in each game save");
            Combat.Draw();
            GUILayout.Space(10);
            Banters.Draw();
            GUILayout.Space(10);
            GUILayout.Label("Movement");
            if(birdTiming)
                S.NormalizeBirdAscent = GUILayout.Toggle(S.NormalizeBirdAscent,"Normalize bird animation speed for ascending stairs");
            else GUILayout.Label("Bird traversal timing unavailable. See GameLogFull.txt.");
            Ascent.Draw();
            GUILayout.Space(10);
            GUILayout.Label("Cutscenes");
            if (!scenes) GUILayout.Label("Cutscene patches unavailable. See the game log.");
            else
            {
                S.Position = GUILayout.Toggle(S.Position,"Separate overlapping extras in cutscenes");
                if (S.Position)
                {
                    S.Width = Slider("Characters per extra row  " + S.Width,S.Width,1,6);
                    GUILayout.Label($"Spacing in meters  {S.Spacing:F1}");
                    S.Spacing = Mathf.RoundToInt(GUILayout.HorizontalSlider(S.Spacing,1.2f,2.5f,GUILayout.Width(320))*10f)/10f;
                }
            }
            if(!Recruitment.Ready) GUILayout.Label("Recruitment limit patches unavailable. See GameLogFull.txt.");
            GUILayout.Label("Roster and cutscene settings apply at the next picker or scene.");
            bool special=GUILayout.Toggle(S.SpecialCutscenes,"Special case handling and bugfixes for cutscenes");
            if(special!=S.SpecialCutscenes)
            {
                S.SpecialCutscenes=special;
                if(!special)
                {
                    Mastiffs.Disarm();
                    Lacerax.Disable();
                }
                S.Save(e);
            }
            GUILayout.Space(12);
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("Troubleshooting");
            Mastiffs.DrawRecovery(e);
            GUILayout.Space(10);
            S.ExtendedDiagnostics = GUILayout.Toggle(S.ExtendedDiagnostics,"Enable extended diagnostics (requires game restart)");
            if(S.RestartPending)
                GUILayout.Label("Restart Rogue Trader to apply the diagnostics change.");
            GUILayout.Space(10);
            GUILayout.Label("If the wrong companions are preselected, clear the remembered roster for this game.");
            GUILayout.Label("Your active party stays the same.");
            if (GUILayout.Button("Forget roster in current game",GUILayout.Width(300)))
            {
                var p = Game.Instance?.Player;
                if(p != null) { Memory.Remove(p); p.Settings?.List?.Remove(Key); }
            }
            GUILayout.EndVertical();
        }

        // The game tests equality. Use >= so lowering the cap cannot accidentally unlock unlimited additions.
        internal static IEnumerable<CodeInstruction> Manual(IEnumerable<CodeInstruction> instructions)
        {
            var il = instructions.ToList();
            int i = Enumerable.Range(1,il.Count-2).Single(n => il[n].LoadsConstant(6) &&
                (il[n-1].operand as MethodInfo)?.Name == "get_Count" &&
                (il[n+1].opcode == OpCodes.Bne_Un_S || il[n+1].opcode == OpCodes.Bne_Un));
            il[i].opcode = OpCodes.Ldarg_0;
            il[i].operand = null;
            il[i+1].opcode = OpCodes.Blt;
            il.Insert(i+1,new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Main),nameof(ManualLimit))));
            return il;
        }
        static int ManualLimit(GroupChangerVM vm) => vm is GroupChangerCommonVM ? Limit() : 6;

        internal static IEnumerable<CodeInstruction> Picker(IEnumerable<CodeInstruction> instructions)
        {
            var il = instructions.ToList();
            var caps = Enumerable.Range(0,il.Count-2).Where(i => il[i].LoadsConstant(6) &&
                il[i+1].opcode == OpCodes.Clt && (il[i+2].operand as MethodInfo)?.Name == "SetIsInParty").ToArray();
            if(caps.Length != 2) throw new InvalidOperationException("Unexpected picker selection logic");
            for(int j=0;j<2;j++)
            {
                var op = il[caps[j]];
                op.opcode = OpCodes.Call;
                op.operand = AccessTools.Method(typeof(Main),j==0 ? nameof(Limit) : nameof(InitialLimit));
            }
            // Only filter the optional selection loop. The original full list populates both UI columns.
            int k = Enumerable.Range(0,il.Count-2).Single(i => (il[i].operand as MethodInfo)?.Name=="Except"
                && (il[i+1].operand as MethodInfo)?.Name=="ToList" && il[i+2].opcode==OpCodes.Stloc_2
                && i>0 && il[i-1].opcode==OpCodes.Ldloc_1);
            il.InsertRange(k+2,new[]{new CodeInstruction(OpCodes.Ldloc_1),new CodeInstruction(OpCodes.Ldarg_3),
                new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Main),nameof(SelectOptional)))});
            return il;
        }

        static void Remember(GroupChangerVM __instance)
        {
            if (!(__instance is GroupChangerCommonVM) || !S.Remember || !S.Expand) return;
            try
            {
                var p = Game.Instance.Player;
                var ids = __instance.PartyCharacterRef.Select(r=>r.Id).Where(id=>!string.IsNullOrEmpty(id)).Distinct().ToArray();
                if (ids.Length==0) return;
                Memory.Remove(p);
                Memory.Add(p,ids);
                if (S.Persist) p.Settings.List[Key] = string.Join("\n",ids);
                else p.Settings.List.Remove(Key);
                if(S.DebugLog) Trace("Confirmed " + ids.Length + " characters.");
            }
            catch(Exception e) { Mod.Logger.Error("Cannot remember party: " + e); }
        }

        enum RosterSource { Confirmed, Previous, Default }
        static bool Navigator(Character c) => c.UnitRef.Entity is BaseUnitEntity u && UnitHelper.IsNavigatorCompanion(u);
        static List<Character> SelectOptional(List<Character> available,List<Character> mandatory,List<UnitReference> last)
        {
            if (!S.Expand || !S.Remember) return available;
            try
            {
                var p = Game.Instance.Player;
                string[] ids;
                if (S.Persist && p.Settings.List.TryGetValue(Key,out var value) && value is string roster)
                    ids = roster.Split(new[]{'\n'});
                else Memory.TryGetValue(p,out ids);
                int room = Math.Max(0,Limit()-mandatory.Count);
                var source = RosterSource.Confirmed;
                if (ids==null || ids.Length==0)
                {
                    var previous = last != null && last.Count>0 ? last : p.PartyCharacters;
                    if (previous.Count<=1)
                    {
                        source = RosterSource.Default;
                        ids = available.Select(c=>c.UnitRef.Id).ToArray();
                        room = Math.Max(0,6-mandatory.Count);
                    }
                    else
                    {
                        source = RosterSource.Previous;
                        ids = previous.Select(r=>r.Id).ToArray();
                    }
                }
                // Only a newly generated party needs the vanilla Navigator restriction.
                bool defaults = source==RosterSource.Default;
                var picked = Match(ids,available,c=>c.UnitRef.Id,
                    c=>c.UnitRef.Entity is BaseUnitEntity u && !u.IsPet && !u.IsDead,Navigator,defaults && mandatory.Any(Navigator),room,defaults);
                if(S.DebugLog) Trace($"Picker: {mandatory.Count} mandatory, {picked.Count} optional, cap {Limit()}, source={source}.");
                return picked;
            }
            catch(Exception e) { Mod.Logger.Error("Using default party order: " + e); return available; }
        }
        internal static List<T> Match<T>(string[] ids,List<T> available,Func<T,string> key,
            Func<T,bool> eligible,Func<T,bool> navigator,bool nav,int room,bool defaults) where T:class
        {
            var picked=new List<T>();
            foreach(var id in ids.Distinct())
            {
                if(picked.Count>=room) break;
                var c=available.FirstOrDefault(x=>key(x)==id);
                if(c==null || !eligible(c)) continue;
                if(defaults && navigator(c)) { if(nav) continue; nav=true; }
                picked.Add(c);
            }
            return picked;
        }
    }
}
