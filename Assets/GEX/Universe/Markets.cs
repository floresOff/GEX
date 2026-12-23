using System;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        static bool Produces(Station s,int g)
        {
            foreach (var r in s.Plan.lines) if (r.product==g) return true;
            return false;
        }
        static bool Uses(Station s,int g)
        {
            foreach (var r in s.Plan.lines)
                foreach (var p in r.inputs) if (p.good==g) return true;
            return false;
        }

        static void SetDemand(int[] target,Amount[] parts)
        {
            foreach (var p in parts) target[p.good]=Math.Max(target[p.good],p.count);
        }

        void SetTargets(Station s)
        {
            var needs=s.target;
            Array.Clear(needs,0,Count);
            if (s.Building) { SetDemand(needs,s.Plan.build); return; }
            if (s.kind==Site.Port)
                for(int g=0;g<Count;g++) needs[g]=Reserve[g];
            if (s.kind==Site.City)
            {
                needs[Food]=88; needs[Water]=96; needs[Cell]=130; needs[Medicine]=33;
                needs[Kit]=8; needs[Logic]=9; needs[Metal]=18;
            }
            if (s.kind==Site.Yard)
            {
                foreach (var ship in Plans.Ships) SetDemand(needs,ship.parts);
                for(int g=0;g<Count;g++) if(needs[g]>0) needs[g]=Math.Max(Reserve[g],needs[g]+needs[g]/2);
            }
            if(Serves(s,Cell))needs[Cell]=s.kind==Site.Solar?210:s.kind==Site.Yard?225:176;
            if(Pump(s))needs[Fuel]=s.kind==Site.Depot ? 510 : s.kind==Site.FuelWorks ? 380 : 290;
            foreach(var r in s.Plan.lines)
            {
                needs[r.product]=Math.Max(needs[r.product],Math.Max(Reserve[r.product],r.batch*3));
                foreach(var p in r.inputs) needs[p.good]=Math.Max(Reserve[p.good],p.count*3);
            }
        }

        public int Supply(Station s,int g)
        {
            if(s.Project || s.paused) return 0;
            int free=s.Free(g);
            if(s.kind==Site.Port || s.kind==Site.Depot) return Math.Max(0,free-s.target[g]/8);
            if(s.kind==Site.City && g==Missile && !Mobilized(s))return free;
            if(!Produces(s,g)) return 0;
            return Math.Max(0,free-(Uses(s,g) ? 2 : 0));
        }

        public int Demand(Station s,int g)
        {
            if(s.Ruin)
            {
                if(!s.rebuilding || s.paused)return 0;
                foreach(var p in s.Plan.build)if(p.good==g)return Math.Max(0,p.count-s.Free(g)-s.incoming[g]);
                return 0;
            }
            if(s.paused || (!s.Building && Produces(s,g))) return 0;
            if(!s.Building && s.kind==Site.City && g==Missile && !Mobilized(s))return 0;
            return s.Need(g);
        }

        public int Tariff(int buyer,int seller)
        {
            if (seller==buyer) return 0;
            var treaty=Pair(seller,buyer);
            if(treaty!=null && treaty.freeUntil>tick && treaty.war==0)return 0;
            int affinity=Affinity(buyer,seller);
            return Clamp(4-affinity/9,0,14);
        }
        // Port quotes cross only between different inventories. A reservation immediately moves the price.
        int Quote(Station s,int g,bool buy,int agent,int delta=0)
        {
            if (agent==s.owner) return Price[g];
            int projected=s.Projected(g)+delta;
            // A bidder cannot depress its own purchase price by promising delivery and cancelling it.
            if(buy && agent==Player && s.incoming[g]>0 && jobs.Count>0)projected-=DeliveryFor(s,g)?.remaining??0;
            int stock=Clamp(projected*100/Math.Max(1,s.target[g]),0,140);
            int spread=s.kind==Site.Port ? 8 : 4;
            int risk=danger[s.sector]/8;
            int value=145-stock*68/100+risk;
            if (s.Project) value+=25;
            else if (s.kind==Site.City) value+=(100-s.condition)/4;
            else if (s.kind==Site.Yard && s.Ordered) value+=12;
            if(s.owner!=Player && !s.Building && !Vital(g) && nations[s.owner]!=null)
            {
                int thrift=nations[s.owner].thrift;
                if(buy && stock>55)value-=thrift/4;
                if(!buy && s.shortage!=g && stock>22)value-=thrift/2;
            }
            int margin=spread+Tariff(s.owner,agent);
            return Math.Max(1,(Price[g]*Clamp(value+(buy ? margin : -margin),55,215)+50)/100);
        }
        public int Ask(Station s,int g,int buyer=Player) => Quote(s,g,true,buyer);
        public int Bid(Station s,int g,int seller=Player) => Quote(s,g,false,seller);
        // All parties use the same marginal stock curve. A cost estimate may rank a route,
        // but only the exact invoice can be booked against a bank account.
        int Lot(Station s,int g,int quantity,bool buying,int agent)
        {
            if(s.owner==agent)return 0;
            int sum=0;
            for(int i=0;i<quantity;i++)sum+=Quote(s,g,buying,agent,buying?-i:i);
            return sum;
        }
        int Affordable(Station s,int g,int quantity,bool buying,int agent,long cash)
        {
            if(s.owner==agent || quantity<=0)return quantity;
            if(cash>=quantity*(long)Quote(s,g,buying,agent,buying?1-quantity:0))return quantity;
            for(int i=0;i<quantity;i++)
                if((cash-=Quote(s,g,buying,agent,buying?-i:i))<0)return i;
            return quantity;
        }
        public int MarketDemand(Station s,int g)
        {
            if((uint)g>=Count || !Allowed(Player,s.owner,g))return 0;
            return Affordable(s,g,Demand(s,g),false,Player,Available(s.owner)+s.procurement);
        }
        public int Total(Station s,int g,int quantity,bool buying)
        {
            var c=buying?null:DeliveryFor(s,g);
            if(c==null)return Lot(s,g,quantity,buying,Player);
            return c.Payment(quantity)+Lot(s,g,Math.Max(0,quantity-c.remaining),false,Player);
        }
        public int Limit(Station s,int g,bool buying)
        {
            if((uint)g>=Count)return 0;
            if(!buying)
            {
                // A previously funded bill can be honoured even if trade subsequently closes.
                var c=DeliveryFor(s,g);
                return Math.Min(cargo[g],(c?.remaining??0)+MarketDemand(s,g));
            }
            if(!Allowed(Player,s.owner,g))return 0;
            int max=Math.Min(Room/Size[g],s.owner==Player && !s.Project ? s.Free(g) : Supply(s,g));
            return Affordable(s,g,max,true,Player,Available(Player));
        }

        void Traded(int g,int amount,int total)
        {
            if(total<=0 || amount<=0)return;
            dailySales[g]+=total;dailyVolume[g]+=amount;
            tradedValue[g]+=total;
            tradedUnits[g]+=amount;
        }
        public bool Trade(int station,int g,int amount,bool buying)
        {
            if(station!=dock || station<0 || station>=sites.Count) return Say("Нужна стыковка с этой станцией");
            var s=sites[station];
            if(amount<=0 || amount>Limit(s,g,buying)) return Say("Объём или доступный бюджет изменились");
            int total=Total(s,g,amount,buying);
            int delta=buying ? amount : -amount;
            s.Store[g]-=delta; cargo[g]+=delta;
            if(buying)Transfer(Player,s.owner,total);
            else
            {
                int fixedPrice=DeliverOrder(s,g,amount);
                int budget=Math.Min(s.procurement,total-fixedPrice);
                s.procurement-=budget;reserved[s.owner]-=budget;
                Transfer(s.owner,Player,total);
                ledger.delivered[g]+=amount;
                if(s.owner!=Player && s.manager>=0)
                {
                    var buyer=people[s.manager];
                    buyer.Remember("Получен груз пилота · "+Name[g]+" × "+amount);
                }
            }
            Traded(g,amount,total);
            s.balance+=buying ? total : -total;
            s.turnover+=total;
            string detail=s.owner==Player?"":(buying?"   −":"   +")+total.ToString("N0")+" кр.";
            return Say((buying ? "В трюме · " : "Поставка · ")+Name[g]+" × "+amount+detail,true);
        }

        public bool LoadModule(int g,bool install)
        {
            if(dock<0 || !Hardware(g)) return Say("Оснащение меняют в доке");
            if(g==Battery)return Say("Батареи встроены в электрический привод на верфи");
            if(install)
            {
                if(cargo[g]<1) return Say("Сначала приобрети модуль");
                int limit=g==Drill || g==Intake ? 1 : 0;
                foreach(var p in Flagship.Plan.parts) if(p.good==g) limit=p.count;
                if(locker[g]>=limit) return Say("Нет подходящего свободного крепления");
                cargo[g]--; locker[g]++;
            }
            else
            {
                if(g==Engine && locker[g]<=1) return Say("На корабле нужен хотя бы один двигатель");
                if(locker[g]<1 || Room<Size[g]) return Say("Нет съёмного модуля или места в трюме");
                locker[g]--;cargo[g]++;
            }
            return Say(install ? "Модуль установлен" : "Модуль в трюме",true);
        }

        void RecordPrices()
        {
            for(int g=0;g<Count;g++)
            {
                // The price tape uses paid invoices. Without trades, show the current weighted book.
                long value=tradedValue[g],units=tradedUnits[g];
                if(units==0)
                {
                    foreach(var s in sites)
                    {
                        if(s.target[g]<1 || s.owner==Player || !Allowed(Player,s.owner,g))continue;
                        int supply=Supply(s,g),demand=MarketDemand(s,g);
                        if(supply>0)value+=(long)Ask(s,g)*supply;
                        if(demand>0)value+=(long)Bid(s,g)*demand;
                        units+=supply+demand;
                    }
                }
                ticker[g]=units==0?(sampleCount==0?Price[g]:ticker[g]):(int)((value+units/2)/units);
                tradedValue[g]=tradedUnits[g]=0;
                prices[g*Samples+sampleIndex]=ticker[g];
            }
            sampleIndex=(sampleIndex+1)%Samples;
            sampleCount=Math.Min(Samples,sampleCount+1);
        }
    }
}
