using System;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        public int Missing(Station s,Amount[] parts)
        {
            foreach(var p in parts) if(s.Free(p.good)<p.count) return p.good;
            return -1;
        }
        void Spend(Station s,Amount[] parts,long[] account,bool ship=false)
        {
            foreach (var p in parts)
            {
                s.Store[p.good]-=p.count;
                if(ship && Hardware(p.good))continue;
                int fill=ship && p.good==Plans.For(s.order).energy?Plans.For(s.order).tank/2:0;
                account[p.good]+=p.count-fill;
            }
        }
        void Short(Station s,int g)
        {
            if(s.shortage!=g) s.shortageSince=tick;
            s.shortage=g;
            if(g>=0)s.lastBlocked=tick;
        }
        public string Status(Station s)
        {
            if(s.Ruin)
            {
                if(!s.rebuilding)return tick<s.rebuildAt?"Разбор завалов":"Ждёт восстановления";
                if(s.shortage>=0)return "Ремонт · "+Name[s.shortage];
                return s.builder<0?"Поиск строителя":"Восстановление · "+s.rebuildLeft+" с";
            }
            if(s.paused) return "Приостановлено";
            if(s.Building && s.builder<0) return "Ожидает строителя";
            if(s.shortage>=0) return "Нужно · "+Name[s.shortage];
            if(s.Building) return "Монтаж · "+Percent(s.Plan.seconds-s.buildLeft,s.Plan.seconds)+"%";
            if(s.Ordered) return s.orderLeft>0 ? "Сборка · "+s.orderLeft+" с" : "Комплектация";
            if(s.kind==Site.City) return "Снабжение · "+s.condition+"%";
            if(s.kind==Site.Yard) return "Свободный стапель";
            if(s.kind==Site.Port) return "Приём и отгрузка";
            if(s.kind==Site.Depot)return "Топливо · "+s.Free(Fuel)+" ед.";
            for(int i=0;i<s.Plan.lines.Length;i++)
                if(s.stock[s.Plan.lines[i].product]+s.Plan.lines[i].batch<=s.target[s.Plan.lines[i].product]) return "Производство";
            return "Склад заполнен";
        }

        public int WorkRate(Station s)
        {
            if(s.paused || s.Ruin) return 0;
            int speed=s.owner==Player?StationSkill(s):75+Math.Min(3,s.workers)*6+(s.manager<0 ? 0 : people[s.manager].skill/4);
            if(s.integrity<100)speed=speed*(36+s.integrity*64/100)/100;
            if(s.kind==Site.Solar) speed=speed*sunlight[s.sector]/100;
            if(Front(s.sector)!=null)speed=speed*68/100;
            if(storm==s.sector) speed=speed*(s.kind==Site.Solar ? 23 : 67)/100;
            return speed;
        }

        void Industry(Station s)
        {
            if(s.Ruin){Rebuild(s);return;}
            if(s.paused) return;
            if(s.integrity<100 && tick%60==s.id%60)Patch(s);
            if(s.Building) { Construction(s); return; }
            if(s.kind==Site.City)
            {
                if(tick%20==s.id%20) Consume(s);
                return;
            }
            if(s.kind==Site.Yard) { Yard(s); return; }
            int shortage=-1;
            var recipes=s.Plan.lines;
            for(int i=0;i<recipes.Length;i++)
            {
                var r=recipes[i];
                if(s.stock[r.product]+r.batch>s.target[r.product]) continue;
                int missing=Missing(s,r.inputs);
                if (missing>=0) { if(shortage<0) shortage=missing; continue; }
                s.lines[i]+=WorkRate(s);
                if(s.lines[i]<100*r.seconds) continue;
                s.lines[i]-=100*r.seconds;
                Spend(s,r.inputs,ledger.processed);
                s.stock[r.product]+=r.batch;
                ledger.made[r.product]+=r.batch;
                if(s.owner!=Player)
                {
                    if(r.product==Engine)nations[s.owner].motors+=r.batch;
                    else if(r.product==Fuel)nations[s.owner].propellant+=r.batch;
                    else if(r.product==Distillate)nations[s.owner].distillate+=r.batch;
                }
                s.cycles[i]++;
                ledger.batches++;
            }
            if(s.owner!=Player && recipes.Length>0)
            {
                nations[s.owner].factoryTicks++;
                if(shortage>=0)nations[s.owner].stopped++;
            }
            Short(s,shortage);
        }

        void Consume(Station city)
        {
            int need=1+city.homeCount/43, missed=-1, penalty=0;
            if(city.sector==surge) need+=3;
            if(city.sector==storm) need++;
            if(Front(city.sector)!=null)need+=2;
            void Use(int g,int n,int severity)
            {
                int got=Math.Min(city.Free(g),n);
                city.stock[g]-=got; ledger.used[g]+=got;
                if(got==n) return;
                if(missed<0) missed=g;
                penalty+=severity;
            }
            Use(Water,need,6); Use(Food,need,7); Use(Cell,need+1,3);
            int shift=tick/20;
            if(shift%2==0) Use(Medicine,1+city.homeCount/95,5);
            if(shift%4==0) { Use(Metal,2,2); Use(Logic,1,1); }
            if(shift%7==0) Use(Kit,1,2);
            if(!Mobilized(city))
            {
                // Honour cargo already promised while military reserves run down.
                city.target[Metal]=Math.Max(18,city.stock[Metal]+city.incoming[Metal]);
                city.target[Missile]=city.stock[Missile]+city.incoming[Missile];
            }
            int cover=(Percent(city.stock[Food],city.target[Food])+Percent(city.stock[Water],city.target[Water])
                +Percent(city.stock[Medicine],city.target[Medicine])+Percent(city.stock[Cell],city.target[Cell]))/4;
            int comfort=Clamp(42+cover*3/5-city.homeCount/14-(city.sector==storm ? 14 : 0),15,100);
            city.condition=Clamp(city.condition+(penalty==0 ? Clamp(comfort-city.condition,-2,3) : -penalty),0,100);
            Short(city,missed);
            if(city.condition<35 && missed>=0 && tick-city.shortageSince==40)
                News(city.name+" просит помощи · "+Name[missed],city.sector,city.id,city.manager,1);
        }

        // A quote combines the market tape with the yard's current replacement cost.
        // Building on your own slipway still consumes all the physical parts.
        public int EquipmentCost(Station s,Hull hull)
        {
            int basket=0;
            foreach(var p in Plans.For(hull).parts)
            {
                int g=p.good;
                int cover=Clamp(100*s.Projected(g)/Math.Max(1,s.target[g]),0,100);
                int local=Price[g]*(145-cover*60/100)/100;
                basket+=p.count*(2*ticker[g]+local+1)/3;
            }
            return basket;
        }

        public int PriceOf(Station s,Hull hull)
        {
            if(s.owner==Player)return 0;
            int labour=Plans.For(hull).price*2/7;
            return (EquipmentCost(s,hull)+labour)*(100+Tariff(s.owner,Player))/100;
        }
        public bool OrderShip(int site,Hull hull,int quoted=-1)
        {
            if(site<0 || site>=sites.Count || (uint)hull>=Plans.Ships.Length) return Say("Неизвестный заказ");
            var s=sites[site];
            if(s.kind!=Site.Yard || s.Project || s.paused) return Say("Нужна действующая верфь");
            if(s.Ordered) return Say("Стапель занят");
            if(!Allowed(s.owner,Player,Frame)) return Say("Нет разрешения на строительство");
            int price=PriceOf(s,hull);
            if(quoted>=0 && price!=quoted)return Say("Цена изменилась. Проверь смету верфи.");
            if(price>Cash) return Say("Недостаточно свободных средств");
            Transfer(Player,s.owner,price);
            s.balance+=price; s.turnover+=price;
            Commission(s,hull,Player);
            return Say("Принят заказ · "+Plans.For(hull).name,true);
        }

        void Commission(Station s,Hull hull,int owner)
        {
            s.order=hull; s.orderOwner=owner; s.orderTime=tick;
            s.orderLeft=0; Short(s,Missing(s,Plans.For(hull).parts));
        }

        void Yard(Station s)
        {
            if(!s.Ordered)
            {
                if(s.owner==Player || tick<s.orderTime || (tick+s.id)%30!=2) return;
                if(Candidate(s.sector,Profession.Captain)<0 || !FleetRequest(s,out var next))
                {
                    s.orderTime=tick+58;
                    return;
                }
                Commission(s,next,s.owner);
            }
            var plan=Plans.For(s.order);
            if(s.orderLeft==0)
            {
                Short(s,Missing(s,plan.parts));
                if(s.shortage>=0){ledger.blockedYards++;if(s.owner!=Player)nations[s.owner].idleYards++;return;}
                // Keep components in the yard, reserved for assembly. No goods vanish in a saved half-built order.
                foreach(var p in plan.parts) s.outgoing[p.good]+=p.count;
                s.orderLeft=plan.seconds;
                return;
            }
            if(--s.orderLeft>0) return;
            foreach(var p in plan.parts) s.outgoing[p.good]-=p.count;
            Spend(s,plan.parts,ledger.installed,true);
            int captain=s.orderOwner==Player ? -1 : Candidate(s.sector,Profession.Captain);
            var v=AddShip(s.id,s.order,s.orderOwner,captain);
            if(v.owner==Player) { v.hold=true; v.task=Activity.Standby; }
            ledger.launches++; s.orders++;
            if(v.owner!=Player)nations[v.owner].launches++;
            s.orderOwner=-1;
            // Scheduled industrial launches use one slipway. Refit the gantry
            // and service the docks before accepting another government order.
            s.orderTime=tick+Day/2+plan.seconds+Roll(120);
            Short(s,-1);
            News(s.name+" · спущен "+v.CallSign+" · "+v.Plan.name,s.sector,s.id,captain,2);
        }

        public bool Vacant(int sector,int plot)
        {
            if(sector<0 || sector>=Atlas.Count || plot<0 || plot>=6) return false;
            foreach(var s in sites) if(s.sector==sector && s.plot==plot) return false;
            return true;
        }

        public static int BuildReserve(Site kind)
        {
            int amount=0;
            foreach(var part in Plans.For(kind).build) amount+=part.Value*2;
            return amount;
        }

        public bool Build(int sector,int plot,Site kind,int owner=Player)
        {
            if(!Vacant(sector,plot) || (uint)kind>=Plans.Sites.Length || (uint)owner>Player) return Say("Орбита уже занята");
            int host=rulers[sector];
            if(!Allowed(host,owner,Kit)) return Say("Закрытая территория");
            var plan=Plans.For(kind);
            int estimate=plan.fee+BuildReserve(kind);
            if(Available(owner)<estimate) return Say("Нужен резерв на материалы · "+estimate+" кр.");
            Transfer(owner,host,plan.fee);
            string label=plan.name+" · "+Atlas.States[owner]+" "+(sites.Count+1);
            var s=OpenSite(sector,kind,owner,Atlas.Plot(sector,plot),label);
            s.plot=plot; s.buildLeft=plan.seconds; s.balance=host==owner?0:-plan.fee;
            s.procurement=estimate-plan.fee;
            reserved[owner]+=s.procurement;
            SetTargets(s);
            Short(s,Missing(s,s.Plan.build));
            News("Новая стройка · "+label,sector,s.id,-1,2);
            return Say("Участок выделен · материалы заказаны",true);
        }

        void Construction(Station s)
        {
            Short(s,Missing(s,s.Plan.build));
            if(s.shortage>=0 || s.builder<0) return;
            var builder=ships[s.builder];
            if(builder.task!=Activity.Assemble || builder.goal!=s.id || builder.dock!=s.id) return;
            if(s.buildLeft>1) { s.buildLeft--; return; }
            // Debit the construction store before opening a separate empty operating warehouse.
            Spend(s,s.Plan.build,ledger.construction);
            s.buildLeft=0; s.commissioned=tick;
            reserved[s.owner]-=s.procurement; s.procurement=0;
            PayCaptain(builder,120);
            Finish(builder);
            s.builder=-1;
            SetTargets(s); Short(s,-1);
            if(s.owner!=Player) Appoint(s);
            ledger.commissions++;
            News("Объект введён в строй · "+s.name,s.sector,s.id,s.manager,2);
        }

    }
}
