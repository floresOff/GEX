using System;
using System.Linq;
using static Gex.Universe.Goods;
using System.Text.Json;

namespace Gex.Universe
{
    public sealed partial class World
    {
        internal static void LossTests()
        {
            void Check(bool test,string label){if(!test)throw new Exception("Recovery: "+label);}
            var w=Found(902);
            w.Advance(116);
            Vessel Flight(Activity task)=>w.ActiveShips.First(v=>v.task==task);
            var paid=Flight(Activity.Deliver);
            var s=w.sites[paid.goal];
            int g=paid.goods,load=paid.load,held=s.incoming[g],amount=paid.pay;
            long total=w.TotalMoney(),before=w.ledger.cargoLost,after=w.reserved[s.owner];
            w.HitHull(paid,150,null,LossCause.Ambush);
            Check(w.ledger.cargoLost==before+w.ticker[g]*load && w.reserved[s.owner]<=after-amount &&
                s.incoming[g]==held-load && !paid.Active && paid.captain<0,"liberate buyer only");
            w.Validate();
            var fetching=Flight(Activity.ToPickup);
            var source=w.sites[fetching.pickup];g=fetching.goods;
            int units=source.stock[g],promise=source.outgoing[g],requested=fetching.quantity;
            w.LoseHull(fetching,null,LossCause.Strike);
            Check(source.stock[g]==units && source.outgoing[g]==promise-requested,"goods left at origin");
            w.Validate();
            var miner=Flight(Activity.ToField);
            var d=w.fields[miner.field];int reserved=d.claimed;
            miner.task=Activity.Extract;w.Dig(miner);
            int ore=miner.load,expected=reserved-miner.quantity;
            w.LoseHull(miner,null,LossCause.Test);
            Check(d.claimed==expected && miner.lostUnits==ore,"partial extraction and loss");w.Validate();
            var passenger=w.ActiveShips.FirstOrDefault(v=>v.task==Activity.Ferry);
            for(int t=0;t<620 && passenger==null;t++)
            {
                w.Step();
                passenger=w.ActiveShips.FirstOrDefault(v=>v.task==Activity.Ferry);
            }
            Check(passenger!=null,"real passenger flight");
            var citizen=w.people[passenger.passenger];w.LoseHull(passenger,null,LossCause.Test);
            Check(citizen.ship<0 && citizen.station>=0 && citizen.reservation==0,"rescue passenger");
            w.Validate();
            Check(w.Build(0,0,Site.Solar),"construction order");
            var building=w.sites.Last();
            for(int i=0;i<480 && building.builder<0;i++)w.Step();
            Check(building.builder>=0,"construction allocated");
            w.LoseHull(w.ships[building.builder],null,LossCause.Test);
            Check(building.builder<0 && building.Building,"release builder");w.Validate();
            for(int i=0;i<960 && !w.sites.Any(t=>t.kind==Site.Yard && t.orderLeft>0);i++)w.Step();
            var yard=w.sites.First(t=>t.kind==Site.Yard && t.orderLeft>0);
            int awaitOrder=yard.orderOwner;
            w.StrikeSite(yard,100,null);
            Check(yard.Ruin && yard.orderLeft==0 && yard.orderOwner==awaitOrder &&
                w.Supply(yard,Fuel)==0 && w.Demand(yard,Metal)==0 && !Pump(yard),"destroy reserved hull in yard");
            long material=w.ledger.construction[Frame];
            w.Validate();
            var goods=w.sites.First(t=>t.kind==Site.Engines);
            w.StrikeSite(goods,43,null);
            Check(goods.integrity==57,"damage at manufacturer");
            w.StrikeSite(goods,100,null);
            w.Validate();
            string json=JsonSerializer.Serialize(w,HistoryStudy.Fields);
            w=JsonSerializer.Deserialize<World>(json,HistoryStudy.Fields);w.Validate();
            yard=w.sites[yard.id];goods=w.sites[goods.id];
            int elapsed=0;
            while((yard.Ruin || goods.Ruin || w.sites[building.id].Building) && elapsed++<Day*14)
            {
                w.Step();if(elapsed%83==0)w.Validate();
            }
            w.Validate();
            Check(!yard.Ruin && !goods.Ruin && !w.sites[building.id].Building && w.ledger.rebuilt>=2 &&
                w.ledger.construction[Frame]>material && w.TotalMoney()==total,"physical reconstruction");
            Console.WriteLine($"CASUALTIES orders released, goods lost {w.ledger.goodsLost}, two plants rebuilt in {elapsed}s, {w.ledger.borrowedYards} foreign hulls");
            w=Found(36);
            var crew=w.AddShip(1,Hull.Courier,Player,-1);crew.task=Activity.Standby;
            var id=w.Candidate(1,Profession.Captain);
            Check(w.Hire(id,crew.id),"captain");
            Check(w.Join(crew.id,w.CreateFleet("Звено")),"personal fleet");
            Check(w.Command(1,new Directive()),"authorised to trade");
            for(int i=0;i<300 && crew.task!=Activity.Deliver;i++)w.Step();
            Check(crew.task==Activity.Deliver,"personal cargo");
            w.LoseHull(crew,null,LossCause.Strike);w.Validate();
            Check(w.people[id].job==Profession.Recruit && w.Staff(id)!=null && w.Members(1)==0,"personal crew and command");
            var a=w.sites.First(t=>t.kind==Site.Solar);
            w.version=5;w.ledger.combatLosses=0;
            w.UpgradeInstitutions();
            Check(a.integrity==100 && w.version==Format,"station migration");
        }
    }
}
