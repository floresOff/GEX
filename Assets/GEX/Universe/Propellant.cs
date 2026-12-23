using System;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        public const float RailRate=.1f, BoostRate=2.7f;

        public static bool Pump(Station s)=>!s.Building && (s.kind==Site.Port || s.kind==Site.City ||
            s.kind==Site.Yard || s.kind==Site.FuelWorks || s.kind==Site.Depot);

        // A unit is removed after its last metre of range is used. Fractional consumption follows the hull.
        public void Burn(Vessel ship,float distance)
        {
            if(ship.fuel<=0 || distance<=0)return;
            ship.spentRange+=distance;
            int units=Math.Min(ship.fuel,(int)(ship.spentRange/ship.Plan.rangePerUnit));
            if(units<=0)return;
            ship.spentRange-=ship.Plan.rangePerUnit*units;
            ship.fuel-=units;
            ledger.used[Fuel]+=units;
            if(ship.fuel==0)
            {
                ship.spentRange=0;
                ledger.dryTanks++;
            }
        }

        public int PumpStock(Station station,int owner=Player)
        {
            if(station==null || !Pump(station) || station.paused || !Allowed(owner,station.owner,Fuel))return 0;
            int reserve=station.kind==Site.Yard ? 50 : 0;
            return Math.Max(0,station.Free(Fuel)-reserve);
        }
        public Station FuelStop(Vessel ship)
        {
            Station best=null;
            int score=int.MaxValue;
            foreach(var s in sites)
            {
                int stock=PumpStock(s,ship.owner);
                if(stock<=0)continue;
                int hops=Atlas.Distance(ship.sector,s.sector);
                if(hops*110>score)continue;
                int price=ship.owner==s.owner ? 0 : Ask(s,Fuel,ship.owner);
                if(price>Available(ship.owner))continue;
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
            int amount=Math.Min(requested,Math.Min(ship.Plan.tank-ship.fuel,PumpStock(station,ship.owner)));
            if(amount<=0)return 0;
            if(station.owner==ship.owner)return amount;
            long cash=Available(ship.owner);
            for(int i=0;i<amount;i++)
            {
                int cost=Quote(station,Fuel,true,ship.owner,-i);
                if(bill+cost>cash)return i;
                bill+=cost;
            }
            return amount;
        }
        int FillAt(Station station,Vessel ship,int requested,out int bill)
        {
            int amount=FuelQuote(station,ship,requested,out bill);
            if(amount<=0)return 0;
            Transfer(ship.owner,station.owner,bill);
            station.stock[Fuel]-=amount;
            station.balance+=bill;
            station.turnover+=bill;
            ship.fuel+=amount;
            ship.profit-=bill;
            ledger.fills++;
            ledger.dispensed+=amount;
            ledger.pumpIncome+=bill;
            Traded(Fuel,amount,bill);
            TrackTrade(station.owner,ship.owner,Fuel,amount);
            return amount;
        }
        string FullTank()=>Flagship.spentRange>0?"В баке нет места для целой единицы":"Бак полон";
        public bool Refuel(int requested=int.MaxValue)
        {
            if(dock<0 || Flagship.dock!=dock)return Say("Нужна стыковка с заправкой");
            if(Flagship.fuel==Flagship.Plan.tank)return Say(FullTank());
            var station=sites[dock];
            if(PumpStock(station)==0)return Say("Нет доступного топлива в этом доке");
            int amount=FillAt(station,Flagship,requested,out int bill);
            if(amount==0)return Say("Не хватает кредитов на заправку");
            return Say("Заправлено "+amount+" ед.   /   "+bill+" кр.",true);
        }

        public bool UseCanisters()
        {
            int qty=Math.Min(cargo[Fuel],Flagship.Plan.tank-Flagship.fuel);
            if(qty<=0)return Say(Flagship.fuel==Flagship.Plan.tank?FullTank():"В трюме нет топлива");
            cargo[Fuel]-=qty;
            Flagship.fuel+=qty;
            return Say("Из трюма в бак · "+qty+" ед.",true);
        }

        bool SeekFuel(Vessel ship,Person pilot)
        {
            if(ship.Fill>65)return false;
            if(ship.dock>=0)
            {
                var station=sites[ship.dock];
                if(FillAt(station,ship,int.MaxValue,out int bill)>0)
                {
                    pilot.Remember("Заправка · "+station.name+" · "+bill+" кр.");
                    ship.wait=2;return true;
                }
            }
            if(ship.Fill>42)return false;
            var pump=FuelStop(ship);
            if(pump==null || pump.id==ship.dock)
            {
                if(ship.fuel>0)return false;
                pilot.Remember("Нужна заправка. Жду доступное топливо.");
                ship.wait=12;
                return true;
            }
            ship.goal=pump.id;
            ship.task=Activity.Refuel;
            pilot.plan=Intention.Supply;
            pilot.Remember("На заправку · "+pump.name+" · остаток "+ship.Fill+"%");
            return true;
        }
        void DrainAtRetirement(Vessel v,Station port)
        {
            int recovered=Math.Min(v.fuel,Demand(port,Fuel));
            port.stock[Fuel]+=recovered;
            ledger.losses[Fuel]+=v.fuel-recovered;
            v.fuel=0;v.spentRange=0;
        }
    }
}
