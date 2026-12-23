using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Gex.Universe;
using static Gex.Universe.Goods;

// An observer, not a second model. All production and navigation go through World.Step.
// Each jsonl line is independently readable, including the last completed day of a live run.
static class HistoryStudy
{
    internal static readonly JsonSerializerOptions Fields = new JsonSerializerOptions { IncludeFields=true,
        TypeInfoResolver=new DefaultJsonTypeInfoResolver().WithAddedModifier(info=>{
            if(info.Type.Namespace!="Gex.Universe")return;
            for(int i=info.Properties.Count-1;i>=0;i--)
                if(info.Properties[i].AttributeProvider is System.Reflection.PropertyInfo ||
                    info.Properties[i].AttributeProvider?.IsDefined(typeof(NonSerializedAttribute),false)==true)
                    info.Properties.RemoveAt(i);
        }),
        Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static void Run(int steps,int seed,string path)
    {
        if(steps<=0 || steps%World.Day!=0)throw new ArgumentException("Expected a whole number of 600-step days.");
        Directory.CreateDirectory(path);
        string destination=Path.Combine(path,seed+".jsonl");
        using var log=new StreamWriter(new FileStream(destination,FileMode.CreateNew,FileAccess.Write,FileShare.Read),new UTF8Encoding(false));
        void Write(object value)
        {
            string line=JsonSerializer.Serialize(value,Fields);
            if(!line.StartsWith("{\"type\":",StringComparison.Ordinal))throw new InvalidDataException("Missing observer record type");
            log.WriteLine(line);
        }
        var w=World.Graduate("Алекс Вега","Орбита",0,0,0,seed);
        var timer=Stopwatch.StartNew();
        var crew=w.pilot;
        long currency=w.TotalMoney();
        int expectedPopulation=w.people.Count,validations=0,days=steps/World.Day;
        Write(new {type="world",seed,steps,days,factions=Atlas.States,nations=Atlas.NationsLong,sectors=Atlas.Names,
            governments=w.rulers, w.opening, goods=Name,baseline=Price,stars=w.sunlight,areas=w.fields.Count,belts=w.bands.Count,
            capital=Atlas.Capitals,worldMoney=currency,siteCount=w.sites.Count,assets=w.ships.Count,
            region=w.bands.Select(b=>new {b.sector,kind=b.kind.ToString(),riches=w.Deposits(b.sector).Where(d=>d.band==b.id).Select(d=>new {d.good,d.grade,d.capacity})})});
        void Event(StrategicEvent item)
        {
            Write(new {type="event",item.tick,date=World.Calendar(item.tick),kind=item.kind.ToString(),item.nation,item.other,item.sector,
                item.title,item.war,item.value});
            if(item.kind==LandmarkEvent.War || item.kind==LandmarkEvent.Ceasefire || item.kind==LandmarkEvent.Border)
                Console.WriteLine(World.Calendar(item.tick)+" "+item.title);
        }
        foreach(var item in w.history)Event(item);
        w.recorded=Event;
        void Observe()
        {
            w.Validate();
            validations++;
            if(w.Cash!=Pilot.StartingCash || w.people.Count!=expectedPopulation || w.TotalMoney()!=currency || w.dock!=crew.graduationCity)
                throw new Exception("Unattended scenario invariant failed at "+w.tick);
            var fleet=w.ActiveShips;
            var l=w.ledger;
            int day=w.tick/World.Day;
            int[] cities=Enumerable.Range(0,Atlas.Count).Select(i=>w.sites[w.HomeCity(i)].condition).ToArray();
            int[] control=Enumerable.Range(0,Atlas.Nations).Select(f=>w.rulers.Count(i=>i==f)).ToArray();
            int busy=w.sites.Count(s=>s.Ordered);
            Write(new {type="day",day,tick=w.tick,date=World.Calendar(w.tick),balance=w.bank.Take(Atlas.Nations),available=w.nations.Select(n=>w.Available(n.id)),
                fleet=fleet.Count,cities,control,ships=w.nations.Select(n=>fleet.Count(v=>v.owner==n.id)),sites=w.sites.Count,busy,
                service=w.nations.Select(n=>n.service),readiness=w.nations.Select(n=>n.readiness),need=w.nations.Select(n=>n.concern),
                arms=w.nations.Select(n=>n.strengthByRole[(int)Duty.Escort]), critical=w.nations.Select(n=>n.critical),borders=w.rulers,
                prices=w.ticker,market=w.almanac[^1].prices,marketCents=w.almanac[^1].cents,volume=w.almanac[^1].volume,shipsLow=fleet.Count(v=>v.fuel==0),shortage=w.sites.Count(s=>s.shortage>=0),
                war=w.wars.Count(s=>s.Active),allies=w.treaties.Count(t=>t.alliance),embargo=w.treaties.Count(t=>!w.Allowed(t.a,t.b,Ore)),
                relations=w.treaties.Select(t=>t.value),strain=w.treaties.Max(t=>Math.Max(t.strainA,t.strainB)),
                net=w.nations.Select(n=>n.netDay),income=w.nations.Select(n=>n.netChange),thrift=w.nations.Select(n=>n.thrift),
                exports=w.nations.Select(n=>n.exports),imports=w.nations.Select(n=>n.imports),
                infrastructure=w.nations.Select(n=>w.sites.Count(s=>s.owner==n.id && !s.Project)),
                l.spectrometers,l.deactivated,l.newSamples,l.renewals,
                l.relaysPlaced,l.relaysExpired,l.relaysDiscovered,l.minefields,l.covert,l.detonations,l.swept,l.disarmed,l.mineLosses,
                l.civilians,l.combatLosses,l.patrolLosses,l.goodsLost,l.cargoLost,l.lostAssets,l.plantLost,l.raids,
                l.bombardments,l.ruins,l.rebuilt,l.casualties,l.shiftsLost,l.blockedYards,l.borrowedYards,
                l.reliefLoads,l.reliefMines,capacity=w.sites.Count(s=>!s.Project && s.kind==Site.Yard && !s.paused),
                roles=Enum.GetValues<Duty>().Select(d=>fleet.Count(v=>v.Plan.duty==d)),
                l.overhauls,l.repairs,l.dismantled,l.reclaimed,l.delayedService,l.serviceRevenue,l.retirements,
                overdue=fleet.Count(v=>v.owner!=World.Player && v.WearPercent>115),damaged=fleet.Count(v=>v.health<50),
                availablePilots=fleet.Count(v=>v.captain>=0),onDuty=w.nations.Select(n=>fleet.Count(v=>v.owner==n.id && v.captain>=0)),
                l.voyages,l.batches,l.launches,l.commissions,l.migrations,l.incidents,l.exhausted,l.relocated,l.prospects,
                l.railForward,l.railBack,l.convoys,l.defended,l.escortedHops,l.failedLinks,l.guardRequests,l.guardsReturned,l.alliedGuards,l.convoyRails,l.detours,l.risks,
                l.wrecks,l.offensives,l.battles,l.truces,l.annexations,l.dryTanks,l.charges,l.powered,l.charged,l.fills,l.dispensed,
                l.transitPaid,l.tolls,l.licensedOre,l.safeTransits,l.deploymentsToFront,l.rearm,fuel=l.used[Fuel],cells=l.made[Cell],oil=l.extracted[Oil],
                packs=l.made[Battery],electric=fleet.Count(v=>v.Plan.Electric),fuelProduced=l.made[Fuel],ammo=l.used[Missile]});
            if(day%10==0 || day==days)
                Console.WriteLine($"D{day} {timer.ElapsedMilliseconds}ms · {w.wars.Count} wars, lost {l.wrecks}, built {l.commissions}, deliveries {l.voyages}, fleet {fleet.Count}, service {cities.Min()}-{cities.Max()}, max tension {w.treaties.Max(t=>Math.Max(t.strainA,t.strainB))}");
            if(day%365==0 || day==days)
            {
                Write(new {type="annual",day,l,inventory=Enumerable.Range(0,Count).Select(w.Inventory),w.nations,w.networks,w.advisers,
                    lanes=w.channels.Count,installed=w.relays.Count,industrial=w.satellites.Count,dormant=w.hazards.Count(h=>!w.Armed(h)),
                    yards=w.sites.Where(s=>s.kind==Site.Yard).Select(s=>new {s.sector,s.owner,s.orders,s.shortage}),w.clearing});
            }
            log.Flush();
        }
        bool battle=false, preview=false,land=false,rights=false,workshop=false,damaged=false,restored=false,freighter=false,firstRaid=false;
        bool watch=false,warning=false,burst=false,guided=false,measured=false;
        var samples=new int[4];
        bool example=false;
        w.observed=(f,hit)=>
        {
            if(f.observer==f.actor || f.watches<24 || f.observer==World.Player)return;
            int k=(f.predicted>=500?2:0)+(hit?1:0);
            if(f.watches>35 && f.predicted>=700 && !hit)example=true;
            if(samples[k]>w.tick)return;
            Write(new {type="prediction",w.tick,date=World.Calendar(w.tick),from=w.tick-World.Window,f.observer,f.actor,
                origin=f.from,sector=f.to,f.watches,f.predicted,f.raw,f.baseRate,f.recentRate,f.worth,f.recorded,hit});
            samples[k]=w.tick+World.Day*15;
        };
        int resumes=0, compareAt=0;
        World fork=null;
        void Checkpoint(string label,bool checkReplay)
        {
            w.Validate();
            string filename=$"{seed}-{w.tick:00000000}-{label}.gex";
            byte[] data=JsonSerializer.SerializeToUtf8Bytes(w,Fields);
            File.WriteAllBytes(Path.Combine(path,filename),data);
            Write(new {type="checkpoint",filename,w.tick,date=World.Calendar(w.tick),size=data.Length});
            if(!checkReplay || fork!=null || w.tick>=steps)return;
            fork=JsonSerializer.Deserialize<World>(data,Fields);
            fork.Validate();
            compareAt=Math.Min(steps,w.tick+World.Day);
        }
        Observe();
        while(w.tick<steps)
        {
            w.Step();
            if(fork!=null)
            {
                fork.Step();
                if(w.tick==compareAt)
                {
                    fork.Validate();w.Validate();
                    if(!JsonSerializer.SerializeToUtf8Bytes(w,Fields).AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(fork,Fields)))
                        throw new Exception("Divergent continuation at "+w.tick);
                    resumes++;
                    Write(new {type="continuation",w.tick,date=World.Calendar(w.tick)});
                    fork=null;
                }
            }
            if(!preview && w.ledger.convoyRails>0 && w.ActiveShips.Any(v=>v.formed && v.route.Active))
            {
                preview=true;Checkpoint("convoy",true);
            }
            if(!battle && w.ledger.battles>0 && w.wars.Any(b=>b.Active && b.lastClash==w.tick))
            {
                battle=true;Checkpoint("battle",true);
            }
            if(!land && w.ledger.annexations>0){land=true;Checkpoint("border",false);}
            if(!rights && w.ledger.licensedOre>0){rights=true;Checkpoint("rights",false);}
            if(!workshop && w.ledger.dismantled>0){workshop=true;Checkpoint("workshop",false);}
            if(!damaged && w.ledger.ruins>0){damaged=true;Checkpoint("ruins",true);}
            if(!restored && w.ledger.rebuilt>0){restored=true;Checkpoint("rebuilt",false);}
            if(!firstRaid && w.ledger.bombardments>0){firstRaid=true;Checkpoint("raid",false);}
            if(!freighter && w.ledger.goodsLost>0){freighter=true;Checkpoint("cargo",false);}
            if(!watch && w.tick>=World.Day*3 && w.tick%World.Window==0 &&
                w.channels.Any(f=>f.observer!=f.actor && f.coverage>w.tick && f.predicted>=500 && f.watches>=24))
            {watch=true;Checkpoint("signals",true);}
            if(!measured && example){measured=true;Checkpoint("miss",false);}
            if(!warning && w.ledger.covert>0){warning=true;Checkpoint("warning",false);}
            if(!burst && w.ledger.detonations>0){burst=true;Checkpoint("intercept",true);}
            if(!guided && w.tick%30==0 && w.raiders.Any(r=>r.observed && r.firstShot>0))
            {guided=true;Checkpoint("ambush",true);}
            if(w.tick%World.Day==0)Observe();
            if(w.tick%World.Year==0 || w.tick==steps)Checkpoint("report",false);
        }
        foreach(var r in w.raiders)Write(new {type="raid",r,from=World.Calendar(r.begin),to=r.end==0?"":World.Calendar(r.end)});
        foreach(var war in w.wars)
            Write(new {type="war",war,claim=war.claim.ToString(),result=war.result.ToString(),title=war.Name,
                from=World.Calendar(war.start),to=war.Active?"":World.Calendar(war.end)});
        Write(new {type="end",seed,steps,validations,resumes,money=w.TotalMoney(),cash=w.Cash,pop=w.people.Count,w.historyCount});
        log.Flush();
        Console.WriteLine("OK "+validations+" audits · "+destination);
    }
}
