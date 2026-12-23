using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Gex.Universe;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    // Test harness only. A single physical intervention is replayed from the
    // exact same checkpoint. No production modifiers, bans or forced treaties.
    public sealed partial class World
    {
        public static void ImpactStudy(int seed,int warmup,int days,string path)
        {
            Directory.CreateDirectory(path);
            string file=Path.Combine(path,seed+"-impact.jsonl");
            using var output=new StreamWriter(new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.Read),new UTF8Encoding(false));
            void Write(object value)=>output.WriteLine(JsonSerializer.Serialize(value,HistoryStudy.Fields));
            var original=Graduate("Алекс Вега","Орбита",0,0,0,seed);
            long money=original.TotalMoney();
            int population=original.people.Count;
            original.Advance(warmup*Day);
            original.Validate();
            var binary=JsonSerializer.SerializeToUtf8Bytes(original,HistoryStudy.Fields);
            string digest=Convert.ToHexString(SHA256.HashData(binary));
            // The target nation is assigned before running the study. An economy
            // without a particular plant contributes no pair for that intervention.
            int actor=seed%Atlas.Nations;
            var haul=original.ActiveShips.Where(v=>v.owner==actor && v.Plan.duty==Duty.Trade).OrderByDescending(
                v=>v.load<1?0:v.load*original.ticker[v.goods]).ThenBy(v=>v.id).ToArray();
            var mine=original.ActiveShips.Where(v=>v.owner==actor && v.Plan.duty==Duty.Ore).OrderByDescending(
                v=>v.load).ThenBy(v=>v.id).ToArray();
            var oil=original.ActiveShips.Where(v=>v.owner==actor && v.Plan.duty==Duty.Oil).ToArray();
            int[] Sites(Site kind)=>original.sites.Where(s=>s.owner==actor && s.kind==kind && !s.Project && !s.paused)
                .OrderByDescending(s=>s.cycles.Sum()).ThenBy(s=>s.id).Select(s=>s.id).ToArray();
            int[] engine=Sites(Site.Engines),yards=Sites(Site.Yard),refiners=Sites(Site.Refinery),works=Sites(Site.FuelWorks);
            int[] carriers=haul.Take((int)Math.Ceiling(haul.Length*.30)).Select(v=>v.id).ToArray();
            int[] rocks=mine.Take((int)Math.Ceiling(mine.Length*.70)).Select(v=>v.id).ToArray();
            int[] empty=Array.Empty<int>();
            var treatments=new List<(string name,int[] ships,int[] facilities)>{
                ("control",empty,empty),
                ("one",haul.Where(v=>v.load>0).Take(1).Select(v=>v.id).ToArray(),empty),
                ("haulers",carriers,empty),("mining",rocks,empty),
                ("engine",empty,engine.Take(1).ToArray()),
                ("yards",empty,yards),
                ("upstream",oil.Select(v=>v.id).ToArray(),refiners),
                ("fuel",oil.Select(v=>v.id).ToArray(),refiners.Concat(works).ToArray()),
                ("combined",carriers.Concat(rocks).ToArray(),engine.Concat(yards).ToArray())
            };
            treatments.RemoveAll(x=>x.name!="control" && x.ships.Length+x.facilities.Length==0 ||
                x.name=="combined" && (engine.Length==0 || yards.Length==0 || carriers.Length==0 || rocks.Length==0) ||
                x.name=="fuel" && works.Length==0 || x.name=="upstream" && refiners.Length==0);
            Write(new {type="design",seed,actor,country=Atlas.States[actor],warmup,days,money,population,checkpoint=digest,
                original.tick,date=Calendar(original.tick),traders=haul.Length,miners=mine.Length,oil=oil.Length,
                engines=engine.Length,yards=yards.Length,refineries=refiners.Length,fuelWorks=works.Length,branches=treatments.Count});
            foreach(var treatment in treatments)
            {
                var w=JsonSerializer.Deserialize<World>(binary,HistoryStudy.Fields);
                w.Validate();
                if(!binary.AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(w,HistoryStudy.Fields)))
                    throw new Exception("Divergent start "+seed);
                var state=w.nations[actor];
                var l=w.ledger;
                int killed=l.wrecks,demolished=l.ruins;
                long cargo=l.cargoLost,hull=l.lostAssets,plant=l.plantLost;
                foreach(int i in treatment.ships)w.LoseHull(w.ships[i],null,LossCause.Test);
                foreach(int i in treatment.facilities)w.StrikeSite(w.sites[i],200,null);
                if(killed+treatment.ships.Length!=l.wrecks || demolished+treatment.facilities.Length!=l.ruins)
                    throw new Exception("Incomplete intervention");
                w.Validate();
                string branch=treatment.name;
                Write(new {type="shock",branch,hulls=treatment.ships.Length,sites=treatment.facilities.Length,
                    value=l.cargoLost-cargo+l.lostAssets-hull+l.plantLost-plant,
                    cargo=l.cargoLost-cargo,hull=l.lostAssets-hull,plant=l.plantLost-plant,
                    targets=treatment.ships.Select(i=>new {i,kind=w.ships[i].Plan.name,w.ships[i].lostGoods,w.ships[i].lostUnits}),
                    assets=treatment.facilities.Select(i=>new {i,w.sites[i].name})});
                w.recorded=e=>
                {
                    if(e.nation==actor && (e.kind==LandmarkEvent.Rebuilt || e.kind==LandmarkEvent.War ||
                        e.kind==LandmarkEvent.Ceasefire || e.kind==LandmarkEvent.Outage || e.kind==LandmarkEvent.Import ||
                        e.kind==LandmarkEvent.Recovery || e.kind==LandmarkEvent.Industry))
                        Write(new {type="reaction",branch,kind=e.kind.ToString(),e.title,e.tick,e.value,e.other,date=Calendar(e.tick)});
                };
                for(int d=0;d<=days;d++)
                {
                    if(d!=0)w.Advance(Day);
                    w.Validate();
                    if(w.TotalMoney()!=money || w.Cash!=Pilot.StartingCash || w.people.Count!=population ||
                        w.dock!=w.pilot.graduationCity)throw new Exception("Accounting drift");
                    var daily=w.almanac[^1];
                    var active=w.ActiveShips.Where(v=>v.owner==actor).ToArray();
                    var local=w.sites.Where(s=>s.owner==actor).ToArray();
                    Write(new {type="day",branch,day=d,w.tick,date=Calendar(w.tick),balance=w.bank[actor],free=w.Available(actor),
                        hulls=active.Length,traders=active.Count(v=>v.Plan.duty==Duty.Trade),miners=active.Count(v=>v.Plan.duty==Duty.Ore),
                        prospectors=active.Count(v=>v.Plan.duty==Duty.Oil),orders=local.Count(s=>s.Ordered),
                        yards=local.Count(s=>s.kind==Site.Yard && !s.Project),ruins=local.Count(s=>s.Ruin),
                        cut=treatment.facilities.Count(i=>w.sites[i].Ruin),state.service,state.concern,state.launches,
                        state.imports,state.exports,state.relieved,state.importsArrived,state.domesticSupplies,state.reliefContracts,
                        state.delivered,state.received,state.freightTrips,state.rawMined,state.rockMined,state.oilMined,
                        state.motors,state.propellant,state.distillate,state.stopped,state.factoryTicks,state.idleYards,
                        enginesStock=local.Sum(s=>s.Free(Engine)),oilStock=local.Sum(s=>s.Free(Oil)),fuelStock=local.Sum(s=>s.Free(Fuel)),
                        distillateStock=local.Sum(s=>s.Free(Distillate)),dry=active.Count(v=>v.fuel==0),
                        state.economicDamage,state.civilianLosses,state.unitsLost,state.readiness,state.campaign,
                        price=daily.cents,volume=daily.volume,
                        allShipments=l.voyages,allHulls=l.launches,allPlants=l.commissions,allLosses=l.wrecks,allWait=l.blockedYards,
                        produced=l.made[Engine],refined=l.made[Fuel],turnover=daily.volume.Sum(),money=w.TotalMoney()});
                }
                Write(new {type="close",branch,seed,w.tick,money=w.TotalMoney(),checks=days+1});
                output.Flush();
                Console.WriteLine($"{seed} {branch} {state.launches} hulls {state.delivered} carried {state.rawMined} raw, {l.voyages} shipments");
            }
            Write(new {type="end",seed,money,days,branches=treatments.Count});
        }
    }
}
