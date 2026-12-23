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

    static void CheckPassages()
    {
        var world=World.Found();
        var client=world.people.First(p=>world.LookingForPassage(p) && world.Location(p)==0);
        int start=client.station, goal=client.preferred, purse=client.wealth;
        long baseline=world.TotalMoney();
        Visit(world,world.sites[start]);
        Check(world.AcceptCharter(client.id) && !world.AcceptCharter(client.id) && client.ship<0,"fighter cannot carry a passenger");
        Check(!world.LookingForPassage(client) && world.TotalMoney()==baseline,"exclusive booking with fare in escrow");
        world.Validate();
        Check(world.CancelCharter() && client.wealth==purse && world.LookingForPassage(client),"return travel funds");
        Check(world.AcceptCharter(client.id),"rebook after cancellation");
        var port=world.sites[5];
        Check(world.OrderShip(port.id,Hull.Liner),world.message);
        for(int i=0;i<600 && port.Ordered;i++)world.Step();
        var liner=world.ships.Find(v=>v.owner==World.Player && v.hull==Hull.Liner);
        Check(liner!=null && client.ship<0 && client.station==start && client.preferred==goal,"passenger actually waits for new liner");
        Visit(world,port);
        Check(world.TakeHelm(liner.id),"board liner");
        world.Validate();
        Visit(world,world.sites[start]);
        Check(client.ship==liner.id && client.station<0 && liner.passenger==client.id && !world.CancelCharter(),"board in person");
        int fee=world.fareHeld+world.grantHeld, id=client.id;
        world=JsonSerializer.Deserialize<World>(JsonSerializer.Serialize(world,Fields),Fields);
        world.Validate();
        world.Advance(2*World.Day);
        Check(world.charter==id+1 && world.Flagship.passenger==id,"passage has no deadline after pickup");
        long cash=world.Cash;
        Visit(world,world.sites[goal]);
        Visit(world,world.sites[goal]);
        Check(world.ledger.charters==1 && world.charter==0 && world.Cash==cash+fee &&
            world.people[id].home==goal && world.people[id].followed && world.Flagship.passenger<0,"pay once on arrival");
        Check(world.TotalMoney()==baseline,"travel conserves money");
        world.Validate();
        var late=World.Found(90);
        var guest=late.people.First(late.LookingForPassage);
        Check(late.AcceptCharter(guest.id),"book late voyage");
        late.Advance(2*World.Day);
        Check(late.charter==0 && guest.relation<0 && late.ledger.migrations>0 && late.LookingForPassage(guest),"expiry or regular scheduled liners");
        late.Validate();
    }

    static void CheckGraduation()
    {
        for(int academy=0;academy<Atlas.Nations;academy++)
        for(int race=0;race<Atlas.Species.Length;race++)
        {
            var w=World.Graduate("Алекс Вега","Перигей",race,academy,Pilot.PortraitStart(race),7001+academy*4+race);
            w.Validate();
            var pilot=w.pilot;
            var ship=w.Flagship;
            int sector=Atlas.Capitals[academy];
            Check(w.dock==w.HomeCity(sector) && w.sites[w.dock].kind==Site.City &&
                w.sites[w.dock].owner==academy && ship.sector==sector && ship.dock==w.dock,"graduation in capital");
            Check(w.standing.All(n=>n==0) && ship.owner==World.Player && w.Cash==750 &&
                w.people[pilot.father].race==race && w.people[pilot.father].followed,"independent graduate");
            Check(ship.fittings[Engine]==1 && ship.fittings[Gun]==1 && ship.fittings.Sum()==2,"father's basic ship");
            Check(w.jobs.Count==0 && w.surveyRack==1 && !w.fields.Any(d=>d.Known(World.Player)) &&
                w.sites.All(s=>s.incoming.Sum()==0),"no staged job, guaranteed coordinates or reservations");
            Check(w.rulers.SequenceEqual(Atlas.Rulers) && w.opening.district.SequenceEqual(Atlas.Rulers) &&
                w.opening.changed==0,"all academies use the canonical political atlas");
            var snapshot=World.Found(w.seed,true);
            Check(w.sites.All(s=>s.stock.SequenceEqual(snapshot.sites[s.id].stock)),"graduation does not manipulate stocks");
            w.Undock();
            Check(pilot.departed,"leave academy without obligations");
            w.Validate();
        }
        Console.WriteLine("OK 24 graduation paths, independent identity, unaltered markets, father and fittings");
    }

    static void CheckElectric()
    {
        foreach(var hull in new[]{Hull.Courier,Hull.Liner})
        {
            var w=World.Found(888+(int)hull);
            var yard=w.sites[1];
            var plan=Plans.For(hull);
            Check(plan.Electric && plan.parts.All(p=>p.good!=Fuel) && plan.parts.Count(p=>p.good==Cell)==1,"electric BOM");
            Check(w.OrderShip(yard.id,hull),w.message);
            for(int i=0;i<1200 && yard.Ordered;i++)w.Step();
            Visit(w,yard);
            var v=w.ships.First(s=>s.owner==World.Player && s.hull==hull);
            Check(w.TakeHelm(v.id) && v.fuel==plan.tank/2 && v.fittings[Battery]==plan.packs && !w.LoadModule(Battery,false),"electrical fittings");
            long oil=w.Inventory(Fuel),power=w.Inventory(Cell);
            w.Burn(v,plan.rangePerUnit*2+.25f);
            Check(w.Inventory(Fuel)==oil && w.Inventory(Cell)==power-2,"no liquid consumption");
            Visit(w,w.sites.First(s=>s.kind==Site.FuelWorks));
            Check(!w.Refuel(2),"a synthesis plant cannot charge");
            var solar=w.sites.First(s=>s.kind==Site.Solar && w.PowerStock(s,v)>=5);
            Visit(w,solar);
            int stock=solar.stock[Cell];
            long cash=w.Cash;
            Check(w.FuelQuote(solar,v,3,out var payment)==3 && w.Refuel(3) && w.Cash==cash-payment &&
                solar.stock[Cell]==stock-3 && w.Inventory(Cell)==power-2,"metered charging at a solar farm");
            Check(w.Trade(solar.id,Cell,2,true) && w.UseCanisters() && w.cargo[Cell]==0,"cell cartridge");
            w.Advance(300);
            Check(w.ledger.powered>2 && w.ledger.charges>1 && w.ledger.made[Battery]>0,"NPC battery and module chain");
            w.Validate();
        }
        Console.WriteLine("OK electric courier and liner, physical batteries and energy metering");
    }

    static void CheckFuel()
    {
        var world=World.Graduate("Ада Рид","Полярная",0,0,5);
        var p=world.Flagship;
        var city=world.sites[world.dock];
        int full=p.Plan.tank, range=p.Plan.rangePerUnit;
        long baseline=world.TotalMoney(), inventory=world.Inventory(Fuel), cash=world.Cash;
        Check(full==p.fuel && !world.Refuel(),"no paid overfill");
        world.Burn(p,range/2);
        Check(p.fuel==full && p.spentRange>0 && p.Fill<100,"fractional burn");
        world.Burn(p,range*3-range/2);
        Check(p.fuel==full-3 && world.Inventory(Fuel)==inventory-3,"tank conservation");
        int stock=city.stock[Fuel];
        int amount=world.FuelQuote(city,p,12,out int quote);
        Check(amount==3 && quote>0 && world.Refuel(12) && world.Cash==cash-quote &&
            world.TotalMoney()==baseline && city.stock[Fuel]==stock-amount && world.Inventory(Fuel)==inventory-3,"physical pump and quote");
        world.Validate();
        world.Burn(p,range*1000);
        Check(p.fuel==0 && p.spentRange==0 && p.Range==0,"empty tank");
        city.paused=true;
        Check(!world.Refuel() && world.FuelStop(p)!=city,"offline pump");
        city.paused=false;
        Check(world.Refuel(6) && p.fuel==6,"partial refill");
        var port=world.sites.Find(s=>s.kind==Site.Port && world.Supply(s,Fuel)>2);
        Visit(world,port);
        Check(world.Trade(port.id,Fuel,2,true),world.message);
        world.Undock();
        Check(!world.Refuel() && world.UseCanisters() && p.fuel==8 && world.cargo[Fuel]==0,"reserve from cargo");
        var seam=world.fields.First(f=>f.good==Oil);
        p.sector=seam.sector; p.pos=seam.pos;
        Check(!world.Mine(seam.id),"ordinary gun cannot mine hydrocarbons");
        world.Validate();

        var mine=World.Found(7025);
        var yard=mine.sites[5];
        Check(mine.OrderShip(yard.id,Hull.Prospector),"commission oil miner");
        for(int i=0;i<650 && yard.Ordered;i++)mine.Step();
        Visit(mine,yard);
        var vessel=mine.ships.First(v=>v.owner==World.Player && v.hull==Hull.Prospector);
        Check(mine.TakeHelm(vessel.id) && vessel.fittings[Probe]==1 && vessel.fuel==vessel.Plan.tank/2,"commissioning and first fill");
        Check(mine.LoadModule(Probe,false),"detach thermal probe");
        mine.Undock();
        seam=mine.fields.First(f=>f.good==Oil && f.reserve>f.claimed);
        vessel.sector=seam.sector;vessel.pos=seam.pos;
        Check(!mine.Mine(seam.id),"probe is required");
        Visit(mine,yard);Check(mine.LoadModule(Probe,true),"fit thermal probe");
        mine.Undock();vessel.sector=seam.sector;vessel.pos=seam.pos;
        Check(mine.Mine(seam.id) && mine.cargo[Oil]==5,"probe harvest");
        mine.Advance(240);mine.Validate();
        Check(mine.ledger.made[Distillate]>0 && mine.ledger.made[Fuel]>0 && mine.ledger.made[Probe]>0 &&
            mine.ledger.used[Fuel]>0 && mine.ledger.fills>0,"produced fuel and mining equipment");
        Check(mine.ledger.made[Distillate]*6==mine.ledger.processed[Oil]*5 &&
            mine.ledger.made[Fuel]==mine.ledger.processed[Distillate]*10,"refining ratios");
        Console.WriteLine("OK oil mining, refinery, fuel synthesis, yards, pumps, cargo and tank ledger");
    }

    static void CheckNavigation()
    {
        var w=World.Found(217);
        var ship=w.ships.First(v=>v.hull==Hull.Courier);
        var captain=w.people[ship.captain];
        foreach(var treaty in w.treaties)treaty.value=50;
        Array.Clear(w.danger,0,w.danger.Length);
        w.danger[4]=90;w.storm=4;
        captain.fatigue=0;captain.courage=100;captain.ambition=95;
        ship.sector=0;ship.pos=default;
        var risky=w.Plot(ship,5,default);
        captain.courage=0;captain.ambition=5;
        var safe=w.Plot(ship,5,default);
        Console.WriteLine($"route {string.Join("-",risky.path)} {risky.seconds}s {risky.style} vs {string.Join("-",safe.path)} {safe.seconds}s {safe.style}");
        Check(risky.Express && risky.Next==4 && safe.Next==1 && safe.exposure<risky.exposure &&
            safe.seconds>risky.seconds && safe.fastest==risky.seconds,"exposure changes path");
        foreach(var v in new[]{ship,w.ships.First(v=>v.hull==Hull.Heavy)})
        for(int start=0;start<Atlas.Count;start++)
        for(int goal=0;goal<Atlas.Count;goal++)
        {
            v.sector=start;v.pos=Atlas.Port[start];
            var r=w.Plot(v,goal,Atlas.Port[goal]);
            Check(r.path[0]==start && r.End==goal && r.path.Distinct().Count()==r.path.Length &&
                r.fastest<=r.seconds && (v.Radius<=16 || r.lanes==0),"loop-free itinerary");
            for(int j=1;j<r.path.Length;j++)
                Check(Atlas.Links[r.path[j-1]].Contains(r.path[j]),"navigation pair");
        }
        Console.WriteLine("OK 1352 complete itineraries with ship size, threat and geometry");
    }

    static void CheckSurveys()
    {
        int totals=0,under=0,over=0;
        for(int i=1;i<=16;i++)
        {
            var a=World.Graduate("Ада Рид","Полярная",0,i%Atlas.Nations,5,12997*i);
            var b=World.Found(12997*i);
            a.Validate();b.Validate();
            Check(a.sunlight.SequenceEqual(b.sunlight) && a.fields.Count==b.fields.Count,"seeded star radiation");
            Check(a.sunlight.Min()<60 && a.sunlight.Max()>180,"light extremes");
            Check(a.fields.Any(q=>q.good==Oil) && a.fields.Any(q=>q.good==Gas),"shale and nebulae");
            foreach(var d in a.fields)
            {
                var other=b.fields[d.id];
                Check(d.good==other.good && d.capacity==other.capacity && (d.pos-other.pos).Length<.01f,"seeded pocket");
                foreach(var site in a.LocalStations(d.sector))
                    Check((site.pos-d.pos).Length>215,"accessible formation "+i+" / "+d.id);
                if(d.grade==1)under++;
                if(d.grade==5)over++;
                totals++;
            }
        }
        Check(under>0 && over>0,"variable yield");
        var w=World.Graduate("Ада Рид","Полярная",0,0,5,71);
        var ship=w.Flagship;
        var field=w.fields.First(d=>Solid(d.good) && !d.Known(World.Player));
        w.Undock();
        ship.sector=field.sector;ship.pos=field.pos;
        Check(w.Pulse() && field.Known(World.Player) && !w.Pulse(),"active sensor sweep and cooldown");
        long devices=w.Inventory(Survey);
        Check(w.ToggleBeacon() && w.beacons.Count==1 && w.Covered(field) && w.Inventory(Survey)==devices,"deploy");
        Check(w.ToggleBeacon() && w.beacons.Count==0 && w.surveyRack==1 && w.Inventory(Survey)==devices,"recover");
        var point=field.pos;
        field.reserve=1;
        Check(w.Mine(field.id) && !w.Mine(field.id) && field.respawnAt>w.tick && field.reserve==0 && !field.Known(World.Player),"dry pocket");
        int delay=field.respawnAt-w.tick;
        w.Validate();
        w.Advance(delay-1);
        Check(field.reserve==0 && field.cycle==0,"no continuous refill");
        var preview=JsonSerializer.Deserialize<World>(JsonSerializer.Serialize(w,Fields),Fields);
        preview.Step();
        ship.pos=preview.fields[field.id].pos;
        Check(w.ToggleBeacon(),"place survey probe in the new region");
        ship.pos=new Place(0,2000,0);
        w.Step();
        Check(field.cycle==1 && field.reserve==field.capacity && (point-field.pos).Length>60 &&
            (preview.fields[field.id].pos-field.pos).Length<.01f,"new coordinates in the same band");
        Check(w.Covered(field) && field.Known(World.Player),"persistent probe reports respawn");
        Check(w.Inventory(Survey)==w.Expected(Survey) && w.ledger.made[Survey]>0,"probe stock includes factory output");
        w.Validate();preview.Validate();
        Console.WriteLine($"OK 16 surveyed galaxies, {totals} pockets, probe recovery, deterministic depletion, relocation and rediscovery");
    }

    public static void CheckAll()
    {
        World.LossTests();
        World.OrdersTests();
        World.CompanyTests();
        World.DistrictTests();
        World.NeuralTests();
        World.MaintenanceTests();
        World.PolicyTests();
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
        CheckGraduation();
        CheckFuel();
        CheckElectric();
        CheckNavigation();
        CheckSurveys();
        CheckPassages();
        var w=World.Found();
        w.Validate();
        Check(w.Flagship.fittings[Gun]==2 && w.Flagship.fittings[Engine]==2 && w.Flagship.fittings[Shield]==1,"Sokol");
        Check(!w.Trade(0,Metal,1,true) && !w.Dock(0),"no remote inventory");
        var mill=w.sites.Find(s=>s.sector==0 && s.kind==Site.Metals);
        var ore=w.fields.Find(s=>s.sector==0 && s.good==Ore);
        int bill=w.Total(mill,Ore,12,false), price=w.Bid(mill,Ore);
        Check(w.Sign(mill.id,Ore,12,bill),w.message);
        Check(w.Bid(mill,Ore)<price,"signed delivery impacts open quote");
        w.Flagship.pos=ore.pos;
        long before=w.Cash;
        for(int i=0;i<12;i++)
        {
            Check(w.Mine(ore.id),w.message);
            Check(!w.Mine(ore.id),"mining rate");
            w.Step();
        }
        Visit(w,mill);
        Check(w.Trade(mill.id,Ore,12,false),w.message);
        Check(w.Cash==before+bill && w.cargo[Ore]==0 && w.ledger.fulfilled==1,"paid delivery with price impact");
        Check(!w.Trade(mill.id,Ore,1,false) && !w.Trade(mill.id,Ore,-1,true),"negative or empty cargo");
        Check(w.LoadModule(Gun,false) && w.locker[Gun]==1 && w.cargo[Gun]==1,"remove physical fitting");
        Check(w.LoadModule(Gun,true) && !w.LoadModule(Gun,true),"remount without cloning");
        Check(w.LoadModule(Engine,false) && !w.LoadModule(Engine,false) && w.LoadModule(Engine,true),"keep last engine");
        w.Validate();

        var poor=World.Found(7441);
        long social=poor.TotalMoney();
        poor.bank[2]+=poor.bank[0]-5000; poor.bank[0]=5000;
        poor.Advance(World.Day);
        Check(poor.TotalMoney()==social && poor.ledger.transitPaid>0 && poor.clearing.Sum()==0 && poor.ledger.tolls>0 && poor.Cash==85000,"gate invoices without minting credits");
        poor.Validate();

        var colony=World.Found(7);
        Check(colony.Build(0,0,Site.Solar),colony.message);
        var plot=colony.sites.Last();
        Check(plot.procurement==World.BuildReserve(Site.Solar) && colony.reserved[World.Player]==plot.procurement &&
            colony.Cash==85000-plot.Plan.fee-plot.procurement,"material budget protected");
        Check(plot.Building && !colony.Build(0,0,Site.Yard),"unique plot");
        Check(plot.stock.Sum()==0 && plot.buildStock.Sum()==0,"no endowment");
        for(int t=0;t<1300 && plot.Building;t++) colony.Step();
        Check(!plot.Building && plot.buildStock.Sum()==0 && colony.ledger.construction[Kit]>=4,"real construction");
        Check(plot.procurement==0,"unspent building funds released");
        int worker=colony.Candidate(0,Profession.Director);
        Check(colony.Hire(worker,manager:plot.id) && !colony.Hire(worker,manager:plot.id),"manager exclusivity");
        colony.Advance(40);
        Check(plot.cycles[0]>0 && plot.manager==worker,"working solar plant");
        colony.Validate();

        var yard=World.Found();
        var dock=yard.sites[1];
        // Construct a shortage solely in this fixture and move every unit to the supplier.
        var engines=yard.sites.Find(s=>s.sector==0 && s.kind==Site.Engines);
        engines.stock[Engine]+=dock.stock[Engine];dock.stock[Engine]=0;
        Check(yard.Sign(dock.id,Engine,2,yard.Total(dock,Engine,2,false)),yard.message);
        Check(yard.OrderShip(dock.id,Hull.Courier) && !yard.OrderShip(dock.id,Hull.Courier),"exclusive slipway");
        yard.Step();
        Check(dock.Ordered && dock.orderLeft==0 && dock.shortage>=0,"missing engine blocks launch");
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
        int pausedAt=0;
        while(ship.goods<0 && pausedAt++<200)yard.Step();
        Check(ship.goods>=0,"started a new delivery");
        int load=ship.quantity, ordered=ship.goods, previousTrips=ship.trips;
        long delivered=yard.ledger.delivered[ordered];
        Check(yard.Recall(ship.id,1) && ship.quantity==load && ship.goods==ordered,"recall honours freight obligations");
        for(int i=0;i<320 && ship.rendezvous>0;i++)yard.Step();
        Check(ship.dock==1 && ship.hold && ship.rendezvous==0 && ship.trips>previousTrips &&
            yard.ledger.delivered[ordered]>=delivered+load,"arrive after contracted cargo");
        Check(yard.TakeHelm(ship.id) && yard.ships[0].captain==captain && yard.people[captain].ship==0,"officer stays with old hull");
        Check(yard.TakeHelm(0) && yard.Assign(ship.id,false),"resume automatic orders");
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
        Console.WriteLine("OK chart, sourcing, contracts, trade, mining, module capacity, colony, crew, diplomacy, passenger escrow, save/resume");
    }
}
