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
            if(Pump(s))needs[Fuel]=s.kind==Site.Depot ? 510 : s.kind==Site.FuelWorks ? 380 : 290;
            foreach(var r in s.Plan.lines)
            {
                needs[r.product]=Math.Max(Reserve[r.product],r.batch*3);
                foreach(var p in r.inputs) needs[p.good]=Math.Max(Reserve[p.good],p.count*3);
            }
        }

        public int Supply(Station s,int g)
        {
            if(s.Building || s.paused) return 0;
            int free=s.Free(g);
            if(s.kind==Site.Port || s.kind==Site.Depot) return Math.Max(0,free-s.target[g]/8);
            if(!Produces(s,g)) return 0;
            return Math.Max(0,free-(Uses(s,g) ? 2 : 0));
        }

        public int Demand(Station s,int g)
        {
            if(s.paused || (!s.Building && Produces(s,g))) return 0;
            return s.Need(g);
        }

        public int Tariff(int buyer,int seller)
        {
            if (seller==buyer) return 0;
            int affinity=Affinity(buyer,seller);
            return Clamp(4-affinity/9,0,14);
        }
        // Port quotes cross only between different inventories. A reservation immediately moves the price.
        int Quote(Station s,int g,bool buy,int agent,int delta=0)
        {
            if (agent==s.owner) return Price[g];
            int stock=Clamp((s.Projected(g)+delta)*100/Math.Max(1,s.target[g]),0,140);
            int spread=s.kind==Site.Port ? 8 : 4;
            int risk=danger[s.sector]/8;
            int value=145-stock*68/100+risk;
            if (s.Building) value+=25;
            else if (s.kind==Site.City) value+=(100-s.condition)/4;
            else if (s.kind==Site.Yard && s.Ordered) value+=12;
            int margin=spread+Tariff(s.owner,agent);
            return Math.Max(1,(Price[g]*Clamp(value+(buy ? margin : -margin),55,215)+50)/100);
        }
        public int Ask(Station s,int g,int buyer=Player) => Quote(s,g,true,buyer);
        public int Bid(Station s,int g,int seller=Player) => Quote(s,g,false,seller);
        public int Total(Station s,int g,int quantity,bool buying)
        {
            if (s.owner==Player) return 0;
            int sum=0;
            for (int i=0;i<quantity;i++) sum+=Quote(s,g,buying,Player,buying ? -i : i);
            return sum;
        }
        public int Limit(Station s,int g,bool buying)
        {
            if (g<0 || g>=Count || !Allowed(Player,s.owner,g)) return 0;
            int max=buying ? Math.Min(Room/Size[g],s.owner==Player && !s.Building ? s.Free(g) : Supply(s,g))
                : Math.Min(cargo[g],Demand(s,g));
            if (s.owner==Player) return max;
            long budget=Available(buying ? Player : s.owner);
            for (int i=0;i<max;i++)
                if ((budget-=Quote(s,g,buying,Player,buying ? -i : i))<0) return i;
            return max;
        }

        public bool Trade(int station,int g,int amount,bool buying)
        {
            if(station!=dock || station<0 || station>=sites.Count) return Say("Нужна стыковка с этой станцией");
            var s=sites[station];
            if(amount<=0 || amount>Limit(s,g,buying)) return Say("Объём или доступный бюджет изменились");
            int total=Total(s,g,amount,buying);
            long before=bank[Player];
            int delta=buying ? amount : -amount;
            s.Store[g]-=delta; cargo[g]+=delta;
            if(buying) Transfer(Player,s.owner,total);
            else Transfer(s.owner,Player,total);
            s.balance+=buying ? total : -total;
            s.turnover+=total;
            if (!buying)
            {
                ledger.delivered[g]+=amount;
                if(s.owner!=Player)
                {
                    if(s.manager>=0)
                    {
                        var buyer=people[s.manager];
                        buyer.relation=Clamp(buyer.relation+1,-100,100);
                        buyer.Remember("Получен груз пилота · "+Name[g]+" × "+amount);
                    }
                    CompleteFreight(s,g,amount);
                }
            }
            long bonus=buying?0:bank[Player]-before-total;
            string detail=s.owner==Player?"":(buying?"   −":"   +")+total.ToString("N0")+" кр.";
            if(bonus>0) detail+="   /   Премия  +"+bonus.ToString("N0")+" кр.";
            return Say((buying ? "В трюме · " : "Поставка · ")+Name[g]+" × "+amount+detail,true);
        }

        public bool LoadModule(int g,bool install)
        {
            if(dock<0 || !Hardware(g)) return Say("Оснащение меняют в доке");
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

        void Advertise(Station s,int g,int amount)
        {
            if(s.owner==Player || amount<=0 || jobs.Count>=9) return;
            foreach(var active in jobs) if(active.site==s.id && active.good==g) return;
            int reward=250+Price[g]*amount/2;
            if(Available(s.owner)<reward) return;
            reserved[s.owner]+=reward;
            jobs.Add(new Contract { site=s.id,good=g,quantity=amount,remaining=amount,until=tick+Day,bonus=reward });
        }
        public bool Accept(Contract c)
        {
            if(c==null || !jobs.Contains(c) || c.taken || tick>=c.until) return Say("Заявка уже закрыта");
            var s=sites[c.site];
            if (!Allowed(Player,s.owner,c.good)) return Say("Торговля приостановлена");
            if(Demand(s,c.good)<c.remaining) return Say("Запасы уже пополнены");
            c.taken=true;
            return Say("Заявка принята · "+s.name,true);
        }

        // Grant a short offer window. Signed contracts keep the promised capacity until their deadline.
        public int OpenDemand(Station s,int g)
        {
            int need=Demand(s,g);
            if(need<=0) return 0;
            foreach(var c in jobs)
                if(c.site==s.id && c.good==g && (c.taken || tick<c.until-Day+65))
                    return Math.Max(0,need-c.remaining);
            return need;
        }

        void CompleteFreight(Station s,int g,int amount)
        {
            for(int i=jobs.Count-1;i>=0;i--)
            {
                var job=jobs[i];
                if(job.site!=s.id || job.good!=g || !job.taken) continue;
                job.remaining=Math.Max(0,job.remaining-amount);
                if(job.remaining>0) return;
                reserved[s.owner]-=job.bonus;
                Transfer(s.owner,Player,job.bonus);
                standing[s.owner]=Clamp(standing[s.owner]+5,-100,100);
                if(s.manager>=0) people[s.manager].relation=Clamp(people[s.manager].relation+10,-100,100);
                jobs.RemoveAt(i);
                ledger.fulfilled++;
                News("Заявка выполнена · "+Name[g]+"   +"+job.bonus+" кр.",s.sector,s.id,s.manager,1);
            }
        }

        void Requests()
        {
            for(int i=jobs.Count-1;i>=0;i--)
            {
                var c=jobs[i];var s=sites[c.site];
                if(tick<c.until && (c.taken || Demand(s,c.good)>=c.remaining)) continue;
                reserved[s.owner]-=c.bonus;
                if(c.taken)
                {
                    standing[s.owner]=Math.Max(-100,standing[s.owner]-2);
                    News("Закончился срок поставки · "+Name[c.good],s.sector,s.id,s.manager,1);
                }
                jobs.RemoveAt(i);
            }
            if(tick%30!=0 || jobs.Count>=8) return;
            int start=Roll(sites.Count);
            for(int i=0;i<sites.Count;i++)
            {
                var s=sites[(start+i)%sites.Count];
                if(s.owner==Player) continue;
                int g=s.shortage;
                if(g>=0 && Demand(s,g)>0)
                {
                    Advertise(s,g,Math.Min(Demand(s,g),Math.Max(1,24/Size[g])));
                    return;
                }
            }
        }

        void RecordPrices()
        {
            for(int g=0;g<Count;g++)
            {
                int sum=0,n=0;
                foreach(var s in sites)
                {
                    if(s.target[g]<1 || s.Building) continue;
                    sum+=Quote(s,g,Produces(s,g),s.owner==0 ? 1 : 0);
                    n++;
                }
                ticker[g]=n==0 ? Price[g] : sum/n;
                prices[g*Samples+sampleIndex]=ticker[g];
            }
            sampleIndex=(sampleIndex+1)%Samples;
            sampleCount=Math.Min(Samples,sampleCount+1);
        }
    }
}
