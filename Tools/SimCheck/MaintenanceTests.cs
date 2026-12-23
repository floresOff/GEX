using System;
using System.Linq;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    // Private method coverage lives in the .NET runner assembly, never in the player.
    public sealed partial class World
    {
        internal static void MaintenanceTests()
        {
            void Check(bool ok,string context)
            {
                if(!ok)throw new Exception("Service scenario failed: "+context);
            }
            var w=Found(70419);
            long money=w.TotalMoney();
            var v=w.ActiveShips.First(ship=>ship.Plan.duty==Duty.Trade && ship.owner!=Player);
            int actor=v.owner;
            var officer=w.people[v.captain];
            var workshop=w.sites.First(s=>s.kind==Site.Port && s.owner!=actor && w.Allowed(actor,s.owner,Metal));
            // An operation already signed by the workshop must win a race against a walk-in client.
            v.miles=(int)(v.ServiceDue-v.Wear);
            v.dock=workshop.id;v.sector=workshop.sector;v.pos=v.last=workshop.pos;
            int part=ServicePart(v);Check(part>=0 && v.fittings[part]>0,"wear threshold");
            int stock=workshop.stock[part],energy=workshop.stock[Cell];
            long cash=w.bank[actor],cash2=w.bank[workshop.owner];
            workshop.outgoing[part]=stock;
            v.task=Activity.Service;
            w.CompleteService(v,officer);
            Check(v.services==0 && workshop.stock[Cell]==energy && w.bank[actor]==cash,"reserved part not available");
            workshop.outgoing[part]=0;
            int bill=w.ServiceBill(v,workshop,part,out _,out _,out int cells);
            Check(bill>0,"foreign invoice");
            int before=v.fittings[part];
            v.task=Activity.Service;
            w.CompleteService(v,officer);
            Check(workshop.stock[Cell]==energy-cells && workshop.stock[part]==stock-1 &&
                v.fittings[part]==before && w.ledger.losses[part]==1 && v.services==1 && v.WearPercent==0,
                "one fresh part replaces one worn part");
            Check(w.bank[actor]==cash-bill && w.bank[workshop.owner]==cash2+bill &&
                w.ledger.serviceRevenue==bill && w.dailyVolume[part]==1 && w.dailyVolume[Cell]==cells &&
                w.TotalMoney()==money,"balanced exact sale");
            w.Validate();
            w=Found(70419);
            var fleet=w.ActiveShips;
            v=null;
            foreach(var ship in fleet)
            {
                if(ship.owner==Player || ship.captain<0 || ship.Plan.duty!=Duty.Trade)continue;
                ship.miles=(int)ship.ServiceLife;
                if(!w.CanDismantle(ship)){ship.miles=0;continue;}
                if(!w.sites.Any(s=>s.owner==ship.owner && Workshop(s)))continue;
                v=ship;break;
            }
            Check(v!=null,"retirement candidate");
            int n=v.id;
            var dock=w.sites.First(s=>s.owner==v.owner && Workshop(s));
            v.dock=dock.id;v.sector=dock.sector;v.pos=v.last=dock.pos;
            officer=w.people[v.captain];
            int[] equipment=v.fittings.ToArray();
            int[] remaining=dock.stock.ToArray();
            v.task=Activity.Decommission;
            w.CompleteService(v,officer);
            Check(!v.Active && officer.ship<0 && officer.station==dock.id &&
                w.ledger.dismantled==1 && w.ledger.wrecks==0 && w.ships[n]==v &&
                w.ActiveShips.Count==fleet.Count-1 && w.ledger.reclaimed>0,"salvage and captain");
            for(int g=Engine;g<Count;g++)
                if(Hardware(g))Check(equipment[g]==dock.stock[g]-remaining[g]+w.ledger.losses[g],"part balance "+Name[g]);
            Check(w.TotalMoney()==money,"no buyout");
            w.Validate();
            Check(!w.CanDismantle(w.Flagship),"personal ship");
            Console.WriteLine("OK wear, workshop reservation, traded parts, repairs, recycling, crew and user ownership");
        }
    }
}
