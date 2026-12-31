using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using HarmonyLib;

// Use the game's slot objects and actual reference setters. A headless test
// has neither UI sprites nor a live UnitPartPetOwner, so stand in for those.
static class PetLinkTests
{
    const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Static;
    static readonly Dictionary<object,int> numbers=new Dictionary<object,int>();
    static bool Number(object __instance,int __0)
    {
        numbers.Add(__instance,__0);
        return false;
    }

    internal static void Run(Type patch,Assembly code)
    {
        var model=code.GetType("Kingmaker.Code.UI.MVVM.VM.Party.PartyCharacterVM",true);
        var unit=code.GetType("Kingmaker.EntitySystem.Entities.BaseUnitEntity",true);
        var refresh=patch.GetMethod("RefreshPetLinks",Flags);
        foreach(var name in new[]{"Paged","Sync"})
            if(!PatchProcessor.GetOriginalInstructions(patch.GetMethod(name,Flags)).Any(i=>i.Calls(refresh)))
                throw new Exception("Missing portrait link refresh in "+name);
        var h=new Harmony("verify.petlinks");
        try
        {
            h.Patch(AccessTools.Method(model,"SetNumPetMasterLabelNumber"),prefix:new HarmonyMethod(typeof(PetLinkTests),nameof(Number)));
            typeof(PetLinkTests).GetMethod("Pages",Flags).MakeGenericMethod(model,unit).Invoke(null,new object[]{patch,refresh});
        }
        finally
        {
            h.UnpatchAll(h.Id);
            numbers.Clear();
            patch.GetField("labels",Flags).SetValue(null,null);
            patch.GetField("linkPets",Flags).SetValue(null,null);
        }
        Console.WriteLine("Recycled portrait slots, separated pairs, roster reorder, reserves, empty slots and labels passed.");
    }

    sealed class References<T>:IEqualityComparer<T> where T:class
    {
        public bool Equals(T a,T b)=>ReferenceEquals(a,b);
        public int GetHashCode(T value)=>RuntimeHelpers.GetHashCode(value);
    }
    static void Pages<M,U>(Type patch,MethodInfo refresh) where M:class where U:class
    {
        var party=refresh.GetParameters()[0].ParameterType;
        var vm=FormatterServices.GetUninitializedObject(party);
        var models=Enumerable.Range(0,12).Select(i=>(M)FormatterServices.GetUninitializedObject(typeof(M))).ToList();
        AccessTools.Field(party,"CharactersVM").SetValue(vm,models);
        var units=Enumerable.Range(0,17).Select(i=>(U)FormatterServices.GetUninitializedObject(typeof(U).Assembly.GetType("Kingmaker.EntitySystem.Entities.UnitEntity",true))).ToList();
        var map=new Dictionary<U,int>(new References<U>()){{units[2],1},{units[3],1},{units[11],2},{units[12],2}};
        var field=AccessTools.Field(party,"m_PetAndMasterIndexMap");
        field.SetValue(vm,map);
        var refs=patch.GetField("labels",Flags);
        var make=typeof(AccessTools).GetMethods().Single(m=>m.Name=="FieldRefAccess" && m.IsGenericMethodDefinition &&
            m.GetGenericArguments().Length==2 && m.GetParameters().Length==1 && m.GetParameters()[0].ParameterType==typeof(string));
        refs.SetValue(null,make.MakeGenericMethod(party,field.FieldType).Invoke(null,new object[]{field.Name}));
        var unit=AccessTools.Field(typeof(M),"m_Unit");
        var master=AccessTools.Field(typeof(M),"m_Master");
        var pet=AccessTools.Field(typeof(M),"m_Pet");
        var setMaster=AccessTools.Method(typeof(M),"SetMasterVMReference");
        var setPet=AccessTools.Method(typeof(M),"SetPetVMReference");
        var pairs=new[]{2,11};
        List<int> page=null;
        Action<List<M>> link=active=>{
            if(!active.SequenceEqual(models.Take(page.Count)) ||
               models.Any(m=>master.GetValue(m)!=null || pet.GetValue(m)!=null))
                throw new Exception("Stale links before relinking");
            foreach(int id in pairs)
            {
                int a=page.IndexOf(id),b=page.IndexOf(id+1);
                if(a<0 || b<0) continue;
                setMaster.Invoke(models[b],new object[]{models[a]});
                setPet.Invoke(models[a],new object[]{models[b]});
            }
        };
        patch.GetField("linkPets",Flags).SetValue(null,link);
        void Check(IEnumerable<int> ids)
        {
            page=ids.ToList();
            numbers.Clear();
            for(int i=0;i<models.Count;i++)
                unit.SetValue(models[i],Activator.CreateInstance(unit.FieldType,new object[]{i<page.Count?units[page[i]]:null}));
            refresh.Invoke(null,new[]{vm});
            for(int i=0;i<models.Count;i++)
            {
                int id=i<page.Count?page[i]:-1;
                int owner=pairs.Contains(id-1)?page.IndexOf(id-1):-1;
                int animal=pairs.Contains(id)?page.IndexOf(id+1):-1;
                int label=id==2 || id==3 ? 1 : id==11 || id==12 ? 2 : 0;
                if(numbers[models[i]]!=label ||
                   !ReferenceEquals(master.GetValue(models[i]),owner<0?null:models[owner]) ||
                   !ReferenceEquals(pet.GetValue(models[i]),animal<0?null:models[animal]))
                    throw new Exception("Incorrect relationship on slot "+i);
            }
        }
        Check(Enumerable.Range(0,12));
        Check(Enumerable.Range(5,12));
        Check(new[]{12,0,1,3,7,5,4,8,2,6,9,10});
        Check(new[]{0,1,4,5,6,7,8});
        Check(Enumerable.Range(0,12));
        Check(Array.Empty<int>());
    }
}
