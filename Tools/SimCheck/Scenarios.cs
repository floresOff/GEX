using System;
using System.Linq;
using System.Text.Json;
using Gex.Universe;
using static Gex.Universe.Goods;

static class Scenarios
{
    static readonly JsonSerializerOptions Fields = new JsonSerializerOptions { IncludeFields=true, IgnoreReadOnlyProperties=true };
    static void Check(bool value,string label)
    {
        if(!value) throw new InvalidOperationException("Failed · "+label);
    }
    static void Visit(World w,Station station)
    {
        w.Undock();
        w.Flagship.sector=station.sector;
        w.Flagship.pos=station.pos+new Place(0,0,230);
        Check(w.Dock(station.id),w.message);
    }

    public static void CheckAll()
    {
        for(int p=0;p<Atlas.Count;p++)
            for(int q=0;q<Atlas.Count;q++)
            {
                int s=p, remaining=Atlas.Distance(p,q);
                while(remaining-->0)
                {
                    int next=Atlas.Step(s,q);
                    Check(Atlas.Links[s].Contains(next) && Atlas.Links[next].Contains(s),"gate pair");
                    s=next;
                }
                Check(s==q,"reachable chart");
            }
        for(int g=0;g<Count;g++)
            Check(Raw(g) || Plans.Source(g)>=0,"source "+Name[g]);
        var w=World.Found();
        w.Validate();
        Check(w.Flagship.fittings[Gun]==2 && w.Flagship.fittings[Engine]==2 && w.Flagship.fittings[Shield]==1,"Sokol");
        Check(!w.Trade(0,Metal,1,true) && !w.Dock(0),"no remote inventory");
        var mill=w.sites.Find(s=>s.sector==0 && s.kind==Site.Metals);
        var ore=w.fields.Find(s=>s.sector==0 && s.good==Ore);
        Check(w.Accept(w.jobs.Find(c=>c.good==Ore)),w.message);
        w.Flagship.pos=ore.pos;
        long before=w.Cash;
        for(int i=0;i<12;i++)
        {
            Check(w.Mine(ore.id),w.message);
            Check(!w.Mine(ore.id),"mining rate");
            w.Step();
        }
        Visit(w,mill);
        int price=w.Bid(mill,Ore);
        Check(w.Trade(mill.id,Ore,12,false),w.message);
        Check(w.Cash>before && w.cargo[Ore]==0 && w.ledger.fulfilled==1 && w.Bid(mill,Ore)<price,"paid delivery with price impact");
        Check(!w.Trade(mill.id,Ore,1,false) && !w.Trade(mill.id,Ore,-1,true),"negative or empty cargo");
        Check(w.LoadModule(Gun,false) && w.locker[Gun]==1 && w.cargo[Gun]==1,"remove physical fitting");
        Check(w.LoadModule(Gun,true) && !w.LoadModule(Gun,true),"remount without cloning");
        w.Validate();

        var colony=World.Found(7);
        Check(colony.Build(0,0,Site.Solar),colony.message);
        var plot=colony.sites.Last();
        Check(plot.Building && !colony.Build(0,0,Site.Yard),"unique plot");
        Check(plot.stock.Sum()==0 && plot.buildStock.Sum()==0,"no endowment");
        for(int t=0;t<1300 && plot.Building;t++) colony.Step();
        Check(!plot.Building && plot.buildStock.Sum()==0 && colony.ledger.construction[Kit]>=4,"real construction");
        int worker=colony.Candidate(0,Profession.Director);
        Check(colony.Hire(worker,manager:plot.id) && !colony.Hire(worker,manager:plot.id),"manager exclusivity");
        colony.Advance(40);
        Check(plot.cycles[0]>0 && plot.manager==worker,"working solar plant");
        colony.Validate();

        var yard=World.Found();
        var dock=yard.sites[1];
        Check(yard.OrderShip(dock.id,Hull.Courier) && !yard.OrderShip(dock.id,Hull.Courier),"exclusive slipway");
        yard.Step();
        Check(dock.Ordered && dock.orderLeft==0 && dock.shortage>=0,"missing engine blocks launch");
        var contract=yard.jobs.Find(j=>j.site==1);
        Check(yard.Accept(contract),yard.message);
        var engines=yard.sites.Find(s=>s.sector==0 && s.kind==Site.Engines);
        Visit(yard,engines);
        Check(yard.Trade(engines.id,Engine,2,true),yard.message);
        Visit(yard,dock);
        Check(yard.Trade(dock.id,Engine,2,false),yard.message);
        for(int i=0;i<600 && dock.Ordered;i++) yard.Step();
        var ship=yard.ships.Find(v=>v.owner==World.Player && v.id!=yard.personalShip);
        Check(ship!=null && ship.hull==Hull.Courier && ship.fittings[Engine]==1,"equipped hull from parts");
        Check(yard.TakeHelm(ship.id) && yard.Capacity==42 && yard.TakeHelm(0),"change personal ship");
        int captain=yard.Candidate(1,Profession.Captain);
        Check(yard.Hire(captain,ship.id) && yard.Assign(ship.id,false),"crew auto-trader");
        yard.Advance(300);
        Check(ship.trips>0,"player captain route");
        Check(yard.Mediate(0) && !yard.Mediate(0),"diplomatic cooldown");
        yard.Validate();
        var save=JsonSerializer.Serialize(yard,Fields);
        var restored=JsonSerializer.Deserialize<World>(save,Fields);
        restored.Validate();
        yard.Advance(410); restored.Advance(410);
        Check(JsonSerializer.Serialize(yard,Fields)==JsonSerializer.Serialize(restored,Fields),"deterministic continuation");
        restored.cargo[Food]++;
        bool rejected=false;
        try { restored.Validate(); } catch(InvalidOperationException) { rejected=true; }
        Check(rejected,"reject invented cargo");
        Console.WriteLine("OK chart, sourcing, contracts, trade, mining, module capacity, colony, crew, diplomacy, save/resume");
    }
}
