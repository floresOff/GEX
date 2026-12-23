using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Gex.Universe;
using static Gex.Universe.Goods;

// Controlled twin experiment. The only intervention is one off/on transition at
// the refineries that already exist at day 14. New construction is never blocked.
static class SupplyStudy
{
    const int Split=14, Restart=Split+7, Horizon=Restart+21;

    public static void Run(int seed,string path)
    {
        Directory.CreateDirectory(path);
        string output=Path.Combine(path,seed+"-supply.jsonl");
        using var file=new StreamWriter(new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.Read),new UTF8Encoding(false));
        var settings=HistoryStudy.Fields;
        var a=World.Graduate("Алекс Вега","Орбита",0,0,0,seed);
        var money=a.TotalMoney();
        void Write(object value)
        {
            file.WriteLine(JsonSerializer.Serialize(value,settings));
            file.Flush();
        }
        byte[] Capture(World w)=>JsonSerializer.SerializeToUtf8Bytes(w,settings);
        void Observe(World w,string name)
        {
            w.Validate();
            if(w.Cash!=Pilot.StartingCash || w.TotalMoney()!=money || w.dock!=w.pilot.graduationCity)
                throw new Exception("Invalid unattended branch at "+w.tick);
            var active=w.ActiveShips;
            var l=w.ledger;
            var s=w.almanac[^1];
            int pumps=0,stock=0,stations=0;
            foreach(var site in w.sites)
            {
                if(!World.Pump(site))continue;
                int units=w.PumpStock(site);
                stations++;
                if(units>0){pumps++;stock+=units;}
            }
            int day=w.tick/World.Day;
            Write(new {type="day",branch=name,day,w.tick,date=World.Calendar(w.tick),pumps,stations,stock,
                fuelPrice=s.Hundredths(Fuel),fuelVolume=s.volume[Fuel],cellPrice=s.Hundredths(Cell),cellVolume=s.volume[Cell],
                oilPrice=s.Hundredths(Oil),oilVolume=s.volume[Oil],refineries=w.sites.Count(x=>x.kind==Site.Refinery && !x.Building && !x.paused),
                totalFuel=w.Inventory(Fuel),production=l.made[Fuel],burned=l.used[Fuel],processed=l.made[Distillate],distillate=w.Inventory(Distillate),
                electric=active.Count(v=>v.Plan.Electric),liquid=active.Count(v=>!v.Plan.Electric),
                electricM=w.ships.Where(v=>v.Plan.Electric).Sum(v=>(long)v.miles),liquidM=w.ships.Where(v=>!v.Plan.Electric).Sum(v=>(long)v.miles),
                noFuel=active.Count(v=>!v.Plan.Electric && v.fuel==0),noPower=active.Count(v=>v.Plan.Electric && v.fuel==0),
                service=w.sites.Where(site=>site.kind==Site.City).Average(site=>site.condition),
                l.dryTanks,l.charges,l.charged,l.fills,l.dispensed,l.voyages,l.commissions,l.offensives,l.wrecks});
            if(day%7==0)Console.WriteLine($"{name} · day {day}, stock {stock}, dry {active.Count(v=>v.fuel==0)}, supply {pumps}/{stations}, deliveries {l.voyages}");
        }
        Write(new {type="study",seed,money,split=Split,restart=Restart,horizon=Horizon});
        Observe(a,"common");
        for(int day=1;day<=Split;day++){a.Advance(World.Day);Observe(a,"common");}
        byte[] state=Capture(a);
        var b=JsonSerializer.Deserialize<World>(state,settings);
        b.Validate();
        if(!Capture(b).AsSpan().SequenceEqual(state))throw new Exception("Non-identical branch");
        var affected=b.sites.Where(x=>!x.Building && !x.paused && x.kind==Site.Refinery).ToList();
        if(affected.Count==0)throw new Exception("No refinery to stop");
        Write(new {type="split",a.tick,refineries=affected.Select(x=>new {x.id,x.sector,x.owner})});
        foreach(var site in affected)site.paused=true;
        for(int day=Split+1;day<=Horizon;day++)
        {
            a.Advance(World.Day);b.Advance(World.Day);
            Observe(a,"control");Observe(b,"shock");
            if(day==Restart)
            {
                foreach(var site in affected)site.paused=false;
                Write(new {type="restart",b.tick,date=World.Calendar(b.tick)});
            }
        }
        Write(new {type="end",a.tick,money,control=a.TotalMoney(),shock=b.TotalMoney()});
        Console.WriteLine("OK twin experiment · "+output);
    }
}
