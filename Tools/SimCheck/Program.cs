using System;
using System.Diagnostics;
using System.Linq;
using Gex.Universe;
using static Gex.Universe.Goods;

static class Program
{
    static int Main(string[] args)
    {
        if(args.Length==5 && args[0]=="impact"){World.ImpactStudy(int.Parse(args[1]),int.Parse(args[2]),int.Parse(args[3]),args[4]);return 0;}
        if(args.Length==1 && args[0]=="neural"){World.NeuralTests();return 0;}
        if(args.Length==1 && args[0]=="district"){World.DistrictTests();return 0;}
        if(args.Length==2 && args[0]=="starts"){Starts.Check(int.Parse(args[1]));return 0;}
        if((args.Length==5 || args.Length==6) && args[0]=="school")
        {
            School.Run(int.Parse(args[1]),int.Parse(args[2]),int.Parse(args[3]),args[4],args.Length==6?int.Parse(args[5]):int.MaxValue);
            return 0;
        }
        if(args.Length==4 && args[2]=="collect"){ Collect.Run(int.Parse(args[0]),int.Parse(args[1]),args[3]);return 0; }
        if(args.Length==1 && args[0]=="damage"){World.LossTests();return 0;}
        if(args.Length==1 && args[0]=="fleet"){World.OrdersTests();return 0;}
        if(args.Length==1 && args[0]=="company"){World.CompanyTests();return 0;}
        if(args.Length==3 && args[0]=="supply"){ SupplyStudy.Run(int.Parse(args[1]),args[2]);return 0; }
        if(args.Length==4 && args[2]=="history"){ HistoryStudy.Run(int.Parse(args[0]),int.Parse(args[1]),args[3]);return 0; }
        Scenarios.CheckAll();
        int n=args.Length==0 ? 3600 : int.Parse(args[0]);
        int seed=args.Length<2 ? 70419 : int.Parse(args[1]);
        if(args.Length>2 && args[2]=="audit"){ TrafficAudit.Run(n,seed);return 0; }
        var w=World.Found(seed);
        w.Validate();
        var timer=Stopwatch.StartNew();
        for(int i=1;i<=n;i++)
        {
            w.Step();
            if(i%50==0 || i==1) w.Validate();
            if(i==1 || i==300 || i==600 || i==n || i%6000==0) Report(w,timer);
        }
        w.Validate();
        for(int g=0;g<Count;g++)
            Console.WriteLine($"{Name[g],-22} src {w.ledger.made[g]+w.ledger.extracted[g],7} transported {w.ledger.delivered[g],7} left {w.Inventory(g),6} px {w.ticker[g],5}");
        Console.WriteLine($"BELTS regions {w.bands.Count} fields {w.fields.Count} sunlight {w.sunlight.Min()}-{w.sunlight.Max()}% surveys {w.ledger.prospects} exhausted {w.ledger.exhausted} newLocations {w.ledger.relocated}");
        Console.WriteLine($"ELECTRIC burned {w.ledger.powered} sessions {w.ledger.charges} supplied {w.ledger.charged} turnover {w.ledger.chargeIncome} packs {w.ledger.made[Battery]} active {w.ships.Count(s=>s.Active && s.Plan.Electric)} chargers {w.sites.Count(s=>w.PumpStock(s,World.Player,Cell)>0)}");
        Console.WriteLine($"FUEL burnt {w.ledger.used[Fuel]} fills {w.ledger.fills} dispensed {w.ledger.dispensed} turnover {w.ledger.pumpIncome} dry {w.ledger.dryTanks} dryNow {w.ships.Count(s=>s.Active && s.fuel==0)} workingPumps {w.sites.Count(s=>w.PumpStock(s)>0)}");
        foreach(var s in w.sites.Where(s=>s.kind==Site.Yard || s.Building)) Console.WriteLine($"{s.id} {s.name} {w.Status(s)} ships {s.orders} age {w.tick-s.created} stalled {w.tick-s.shortageSince}");
        Console.WriteLine("CASH "+string.Join(" ",w.bank)+" REL "+string.Join(" ",w.treaties.Select(t=>t.value)));
        return 0;
    }
    static void Report(World w,Stopwatch timer)
    {
        var l=w.ledger;
        Console.WriteLine($"t={w.tick} {timer.ElapsedMilliseconds}ms · pop {w.people.Count} sites {w.sites.Count} fleet {w.ActiveShips.Count} loads {l.voyages} lots {l.batches} built {l.commissions} launched {l.launches} migrations {l.migrations} incidents {l.incidents} shortage {w.sites.Count(s=>s.shortage>=0)} comfort {string.Join("/",w.sites.Where(s=>s.kind==Site.City).Select(s=>s.condition))}");
    }
}
