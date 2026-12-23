using System;
using System.Collections.Generic;
using System.Linq;
using Gex.Universe;

static class Starts
{
    static void Check(bool ok,string step,int seed)
    {
        if(!ok)throw new InvalidOperationException(step+" "+seed);
    }
    public static void Check(int count)
    {
        var variants=new HashSet<string>();
        var economies=new HashSet<string>();
        var planets=new HashSet<string>();
        var climates=new int[World.Climates.Length];
        var affiliations=Enumerable.Range(0,Atlas.Nations).Select(f=>Atlas.Rulers.Count(k=>k==f)).ToArray();
        for(int i=0;i<count;i++)
        {
            int seed=2019103+i*8171,academy=i%Atlas.Nations,race=(i/Atlas.Nations)%Atlas.Species.Length;
            var w=World.Graduate("Ада Рид","Север",race,academy,Pilot.PortraitStart(race),seed);
            w.Validate();
            Check(w.opening.Variable && w.rulers.SequenceEqual(Atlas.Rulers) && w.opening.district.SequenceEqual(Atlas.Rulers) &&
                w.opening.changed==0 && w.sites.Take(Atlas.Count).Select(s=>s.owner).SequenceEqual(Atlas.Rulers),"political atlas",seed);
            Check(w.nations.Select(n=>n.sectors).SequenceEqual(affiliations) && w.dock==w.HomeCity(Atlas.Capitals[academy]) &&
                w.Cash==Pilot.StartingCash,"graduation",seed);
            Check(w.opening.endowment.Sum()==21000000 && w.opening.endowment.Min()>=1450000 &&
                w.opening.endowment.Max()<=6000000,"treasury",seed);
            Check(w.nations.All(n=>w.sites.Any(s=>s.owner==n.id && s.kind==Site.Yard)),"shipyard",seed);
            climates[w.opening.climate]++;
            variants.Add(string.Join(",",w.opening.endowment)+":"+string.Join(",",w.opening.theme));
            economies.Add(string.Join(",",w.sites.Select(s=>s.kind)));
            planets.Add(string.Join(",",w.sunlight));
            if(i%32!=0)continue;
            var twin=World.Graduate("Ада Рид","Север",race,academy,Pilot.PortraitStart(race),seed);
            Check(w.opening.theme.SequenceEqual(twin.opening.theme) && w.opening.endowment.SequenceEqual(twin.opening.endowment) &&
                w.sites.Select(s=>s.kind).SequenceEqual(twin.sites.Select(s=>s.kind)) &&
                w.sunlight.SequenceEqual(twin.sunlight) && w.treaties.Select(t=>t.value).SequenceEqual(twin.treaties.Select(t=>t.value)),
                "seed replay",seed);
        }
        Check(variants.Count==count && economies.Count>=count*99/100 && planets.Count>=count*99/100,"variability",count);
        Console.WriteLine($"STARTS {count} atlas 1, sectors {string.Join("/",affiliations)}, politics & budgets {variants.Count}, industrial layouts {economies.Count}, sunlight {planets.Count}, climates {string.Join("/",climates)}");
    }
}
