using System;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        public const float RailRate=.1f, BoostRate=2.7f;

        public static bool Pump(Station s)=>!s.Project && (s.kind==Site.Port || s.kind==Site.City ||
            s.kind==Site.Yard || s.kind==Site.FuelWorks || s.kind==Site.Depot);

        public static bool Serves(Station s,int good)
        {
            if(good==Fuel)return Pump(s);
            return good==Cell && !s.Project && (s.kind==Site.Solar || s.kind==Site.City ||
                s.kind==Site.Yard || s.kind==Site.Port || s.kind==Site.Depot);
        }

        // A unit is removed after its last metre of range is used. Fractional consumption follows the hull.
        public void Burn(Vessel ship,float distance)
        {
            if(ship.fuel<=0 || distance<=0)return;
            ship.spentRange+=distance;
            int units=Math.Min(ship.fuel,(int)(ship.spentRange/ship.Plan.rangePerUnit));
            if(units<=0)return;
            ship.spentRange-=ship.Plan.rangePerUnit*units;
            ship.fuel-=units;
            ledger.used[ship.Plan.energy]+=units;
            if(ship.Plan.Electric)ledger.powered+=units;
            if(ship.fuel==0)
            {
                ship.spentRange=0;
                ledger.dryTanks++;
            }
        }

        public int PumpStock(Station station,int owner=Player,int good=Fuel)
        {
            if(station==null || station.owner==Player && owner!=Player && (station.access&2)==0 || !Serves(station,good) || station.paused || !Allowed(owner,station.owner,good))return 0;
            int reserve=good==Cell ? station.kind==Site.City?40:station.kind==Site.Yard?55:0 :
                station.kind==Site.Yard?50:0;
            return Math.Max(0,station.Free(good)-reserve);
        }
        public int PowerStock(Station station,Vessel ship)=>station==null || !CanPurchase(station,ship)?0:PumpStock(station,ship.owner,ship.Plan.energy);
        public Station FuelStop(Vessel ship)
        {
            Station best=null;
            int score=int.MaxValue;
            foreach(var s in sites)
            {
                int stock=PowerStock(s,ship);
                if(stock<=0)continue;
                int hops=Atlas.Distance(ship.sector,s.sector);
                if(hops*110>score)continue;
                int price=ship.owner==s.owner ? 0 : Ask(s,ship.Plan.energy,ship.owner);
                if(price>FlightCredit(ship))continue;
                int distance=hops==0?(int)(ship.pos-s.pos).Length:hops*4400+2200;
                int rank=distance/36+price*2+(stock<Math.Min(15,ship.Plan.tank-ship.fuel)?36:0);
                if(rank>=score)continue;
                score=rank;
                best=s;
            }
            return best;
        }

        public int FuelQuote(Station station,Vessel ship,int requested,out int bill)
        {
            bill=0;
            int amount=Math.Min(requested,Math.Min(ship.Plan.tank-ship.fuel,PowerStock(station,ship)));
            if(amount<=0)return 0;
            if(station.owner==ship.owner)return amount;
            long cash=FlightCredit(ship);
            for(int i=0;i<amount;i++)
            {
                int cost=Quote(station,ship.Plan.energy,true,ship.owner,-i);
                if(bill+cost>cash)return i;
                bill+=cost;
            }
            return amount;
        }
        int FillAt(Station station,Vessel ship,int requested,out int bill)
        {
            int amount=FuelQuote(station,ship,requested,out bill);
            if(amount<=0)return 0;
            PayFromOffice(ship,bill);
            Transfer(ship.owner,station.owner,bill);
            int good=ship.Plan.energy;
            station.stock[good]-=amount;
            station.balance+=bill;
            station.turnover+=bill;
            ship.fuel+=amount;
            ship.profit-=bill;
            if(ship.Plan.Electric)
            {
                ledger.charges++;
                ledger.charged+=amount;
                ledger.chargeIncome+=bill;
            }
            else
            {
                ledger.fills++;
                ledger.dispensed+=amount;
                ledger.pumpIncome+=bill;
            }
            Traded(good,amount,bill);
            TrackTrade(station.owner,ship.owner,good,amount,bill);
            return amount;
        }
        string FullTank()=>Flagship.spentRange>0?"Свободно меньше одной единицы":Flagship.Plan.Electric?"Батарея заряжена":"Бак полон";
        public bool Refuel(int requested=int.MaxValue)
        {
            if(dock<0 || Flagship.dock!=dock)return Say("Нужна стыковка с подходящей станцией");
            if(Flagship.fuel==Flagship.Plan.tank)return Say(FullTank());
            var station=sites[dock];
            bool electric=Flagship.Plan.Electric;
            if(PowerStock(station,Flagship)==0)return Say(electric?"Нет доступных ячеек или зарядного поста":"Нет доступного топлива в этом доке");
            int amount=FillAt(station,Flagship,requested,out int bill);
            if(amount==0)return Say(electric?"Не хватает кредитов на зарядку":"Не хватает кредитов на заправку");
            return Say((electric?"Получено энергоячеек · ":"Заправлено · ")+amount+" ед.   /   "+bill+" кр.",true);
        }

        public bool UseCanisters()
        {
            var v=Flagship;
            int good=v.Plan.energy;
            int qty=Math.Min(cargo[good],v.Plan.tank-v.fuel);
            if(qty<=0)return Say(v.fuel==v.Plan.tank?FullTank():v.Plan.Electric?"В трюме нет энергоячеек":"В трюме нет топлива");
            cargo[good]-=qty;
            v.fuel+=qty;
            return Say((v.Plan.Electric?"Из трюма в батарею · ":"Из трюма в бак · ")+qty+" ед.",true);
        }

        bool SeekFuel(Vessel ship,Person pilot)
        {
            if(ship.Fill>65)return false;
            if(ship.dock>=0)
            {
                var station=sites[ship.dock];
                if(FillAt(station,ship,int.MaxValue,out int bill)>0)
                {
                    pilot.Remember((ship.Plan.Electric?"Зарядка · ":"Заправка · ")+station.name+" · "+bill+" кр.");
                    ship.wait=2;return true;
                }
            }
            if(ship.Fill>42)return false;
            var pump=FuelStop(ship);
            if(pump==null || pump.id==ship.dock)
            {
                if(ship.fuel>0)return false;
                pilot.Remember(ship.Plan.Electric?"Батарея пуста. Жду поставку ячеек.":"Нужна заправка. Жду доступное топливо.");
                ship.wait=12;
                return true;
            }
            ship.goal=pump.id;
            ship.task=Activity.Refuel;
            pilot.plan=Intention.Supply;
            pilot.Remember((ship.Plan.Electric?"На зарядку · ":"На заправку · ")+pump.name+" · остаток "+ship.Fill+"%");
            return true;
        }
        void DrainAtRetirement(Vessel v,Station port)
        {
            int good=v.Plan.energy;
            // The partly spent unit is burned during shutdown. Only whole units return.
            if(v.spentRange>0 && v.fuel>0){v.fuel--;ledger.used[good]++;}
            int recovered=Math.Min(v.fuel,Demand(port,good));
            port.stock[good]+=recovered;
            ledger.losses[good]+=v.fuel-recovered;
            v.fuel=0;v.spentRange=0;
        }
    }
}
