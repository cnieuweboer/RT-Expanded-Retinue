using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Kingmaker;
using Kingmaker.Blueprints.Root;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Formations;
using Kingmaker.Mechanics.Entities;
using UnityEngine;

namespace DynamicFormationGrid
{
    public static partial class Main
    {
        const string Space="DynamicFormationGrid.v1.";
        static readonly ConditionalWeakTable<PartyFormationCustom,Session> sessions=new ConditionalWeakTable<PartyFormationCustom,Session>();
        // Reset removes just the selected entry before calling SureCustomFormation.
        // A deserialized formation can be new to our session but is never a new entry.
        static void CheckNewPreset(BlueprintPartyFormation __0,
            Dictionary<BlueprintPartyFormation,PartyFormationCustom> ___m_CustomFormations,out bool __state)
        {
            __state=___m_CustomFormations!=null && __0!=null && !___m_CustomFormations.ContainsKey(__0);
        }
        static void Register(PartyFormationManager __instance,BlueprintPartyFormation __0,PartyFormationCustom __result,bool __state)
        {
            if(__result==null || sessions.TryGetValue(__result,out _)) return;
            string guid=__0.AssetGuid.ToString();
            string key=Space+guid;
            sessions.Add(__result,new Session{key=key});
            if(!__state) return;
            try
            {
                var player=Game.Instance?.Player;
                if(player==null || !ReferenceEquals(player.FormationManager,__instance) ||
                   player.Settings?.List?.ContainsKey(key)!=false) return;
                int count=0;
                foreach(var unit in player.PartyAndPets)
                    if(unit.IsDirectlyControllable) count++;
                var slots=Geometry.Preset(guid,count,Scale);
                if(slots==null) return;
                positions.SetValue(__result,slots);
                if(ExpandedRetinue.Main.S.DebugLog)
                    ExpandedRetinue.Main.Trace($"Formation preset {guid} generated {count} positions.");
            }
            catch(Exception e) { ExpandedRetinue.Main.ReportOnce("Formation preset",e); }
        }

        sealed class Session
        {
            internal string key;
            Dictionary<string,object> settings;
            string encoded;
            internal Book book;
            internal Roster roster;
            internal BaseUnitEntity[] units;
            Vector2[] source;
            float scale;
            bool failed;
            int checkedFrame=-1;
            internal bool dirty;
            internal bool Load(Dictionary<string,object> list,bool activate)
            {
                if(list==null) return false;
                if(list.TryGetValue(key,out var stored) && !(stored is string)) return false;
                string value=stored as string;
                if(settings!=list || value!=encoded)
                {
                    settings=list;
                    encoded=value;
                    failed=false; book=null; roster=null;
                    if(value!=null)
                    {
                        try { book=Book.Decode(value); }
                        catch(Exception e) { failed=true; Error(e); }
                    }
                }
                if(failed) return false;
                if(book==null)
                {
                    if(!activate) return false;
                    book=new Book();
                }
                return true;
            }
            internal bool Prepare(PartyFormationCustom form,bool activate)
            {
                var player=Game.Instance?.Player;
                if(!(Scale>0) || !Load(player?.Settings?.List,activate)) return false;
                int frame=Time.frameCount;
                // Queued edits and saves must recheck the roster even within a frame.
                if(!activate && !dirty && roster!=null && checkedFrame==frame && scale==Scale) return true;
                var party=player.PartyAndPets;
                int count=0;
                bool changed=roster==null;
                foreach(var unit in party)
                {
                    if(!unit.IsDirectlyControllable) continue;
                    if(!changed && (count>=units.Length || units[count]!=unit)) changed=true;
                    count++;
                }
                if(count==0) return false;
                if(changed || count!=units.Length)
                {
                    var ids=new string[count];
                    var present=new HashSet<string>();
                    var next=new BaseUnitEntity[count];
                    int i=0;
                    foreach(var u in party)
                    {
                        if(!u.IsDirectlyControllable) continue;
                        if(string.IsNullOrEmpty(u.UniqueId) || !present.Add(u.UniqueId)) return false;
                        next[i]=u;
                        ids[i]=u.UniqueId;
                        i++;
                    }
                    units=next;
                    roster=new Roster(book,ids);
                    dirty=true;
                }
                checkedFrame=frame;
                if(dirty || scale!=Scale || source==null)
                {
                    source=(Vector2[])positions.GetValue(form);
                    scale=Scale;
                    var raw=source.Length>=book.Count ? source : Extended(source,book.Count-1);
                    roster.Resolve(raw,scale);
                    dirty=false;
                }
                return true;
            }
            internal void Save()
            {
                var data=book.Encode();
                if(data!=encoded) settings[key]=encoded=data;
            }
        }

        static Session Resolve(PartyFormationCustom form,bool activate=false)
        {
            if(form==null || !sessions.TryGetValue(form,out var s)) return null;
            return s.Prepare(form,activate)?s:null;
        }
        static PartyFormationCustom Current()
        {
            var manager=Game.Instance?.Player?.FormationManager;
            return manager!=null && manager.IsCustomFormation ? manager.CurrentFormation as PartyFormationCustom : null;
        }
        static void SaveIdentities(Player __instance)
        {
            try
            {
                if(__instance==Game.Instance?.Player) Resolve(Current(),true)?.Save();
            }
            catch(Exception e) { Error(e); }
        }
        static void ResetIdentities(int __0)
        {
            var presets=BlueprintRoot.Instance.Formations.PredefinedFormations;
            if(__0<0 || __0>=presets.Length || presets[__0].Type!=PartyFormationType.Custom) return;
            Game.Instance.Player.Settings?.List?.Remove(Space+presets[__0].AssetGuid.ToString());
        }
        enum EditResolution { Native, Mapped, Unavailable }

        static EditResolution MapEdit(bool managed,Roster roster,string id,ref int slot)
        {
            if(!managed) return EditResolution.Native;
            if(roster==null || string.IsNullOrEmpty(id) || !roster.active.TryGetValue(id,out var i))
                return EditResolution.Unavailable;
            slot=roster.slot[i];
            return EditResolution.Mapped;
        }
    }
}
