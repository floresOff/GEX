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
        }
        public string Status(Station s)
        {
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
            if(s.paused) return 0;
            int speed=75+Math.Min(3,s.workers)*6+(s.manager<0 ? 0 : people[s.manager].skill/4);
            if(s.kind==Site.Solar) speed=speed*sunlight[s.sector]/100;
            if(storm==s.sector) speed=speed*(s.kind==Site.Solar ? 23 : 67)/100;
            return speed;
        }

        void Industry(Station s)
        {
            if(s.paused) return;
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
                s.cycles[i]++;
                ledger.batches++;
            }
            Short(s,shortage);
        }

        void Consume(Station city)
        {
            int need=1+city.homeCount/43, missed=-1, penalty=0;
            if(city.sector==surge) need+=3;
            if(city.sector==storm) need++;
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
            int cover=(Percent(city.stock[Food],city.target[Food])+Percent(city.stock[Water],city.target[Water])
                +Percent(city.stock[Medicine],city.target[Medicine])+Percent(city.stock[Cell],city.target[Cell]))/4;
            int comfort=Clamp(42+cover*3/5-city.homeCount/14-(city.sector==storm ? 14 : 0),15,100);
            city.condition=Clamp(city.condition+(penalty==0 ? Clamp(comfort-city.condition,-2,3) : -penalty),0,100);
            Short(city,missed);
            if(city.condition<35 && missed>=0 && tick-city.shortageSince==40)
                News(city.name+" просит помощи · "+Name[missed],city.sector,city.id,city.manager,1);
        }

        public int PriceOf(Station s,Hull hull) => s.owner==Player ? 0 : Plans.For(hull).price*(100+Tariff(s.owner,Player))/100;
        public bool OrderShip(int site,Hull hull)
        {
            if(site<0 || site>=sites.Count || (uint)hull>=Plans.Ships.Length) return Say("Неизвестный заказ");
            var s=sites[site];
            if(s.kind!=Site.Yard || s.Building || s.paused) return Say("Нужна действующая верфь");
            if(s.Ordered) return Say("Стапель занят");
            if(!Allowed(s.owner,Player,Frame)) return Say("Нет разрешения на строительство");
            int price=PriceOf(s,hull);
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
                if(ships.Count-ledger.retirements>=sites.Count*2+Atlas.Count*2 || Candidate(s.sector,Profession.Captain)<0) return;
                int problem=0;
                foreach(var field in fields)
                    if(field.sector==s.sector && field.reserve>1000) problem++;
                Hull next=danger[s.sector]>55 ? Hull.Corvette :
                    problem>1 && s.orders%5==1 ? (s.orders%2==0 ? Hull.Gas : Hull.Rock) :
                    (Hull)((s.id+s.orders*3)%Plans.Ships.Length);
                Commission(s,next,s.owner);
            }
            var plan=Plans.For(s.order);
            if(s.orderLeft==0)
            {
                Short(s,Missing(s,plan.parts));
                if(s.shortage>=0) return;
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
            s.orderOwner=-1; s.orderTime=tick+150+Roll(125);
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
            int host=Atlas.Rulers[sector];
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

        void Investment()
        {
            int sector=(tick/Day-1)%Atlas.Count;
            int owner=Atlas.Rulers[sector],count=0;
            foreach(var site in sites)
                if(site.sector==sector && site.plot>=0 && site.owner!=Player) count++;
            if(count>=2) return;
            int choice=-1, best=0;
            foreach(var s in sites)
            {
                if(s.sector!=sector || s.Building) continue;
                for(int g=0;g<Count;g++)
                {
                    int need=Demand(s,g);
                    if(need<=0) continue;
                    int producer=Plans.Source(g);
                    if(producer<0) continue;
                    int score=need*100/s.target[g]+(g==s.shortage ? 70 : 0)+(Vital(g) ? 18 : 0);
                    foreach(var existing in sites)
                        if(existing.sector==sector && (int)existing.kind==producer) score-=70;
                    if(score>best) { best=score; choice=producer; }
                }
            }
            if(choice<0) return;
            for(int i=5;i>=0;i--)
                if(Vacant(sector,i))
                {
                    string keep=message;
                    Build(sector,i,(Site)choice,owner);
                    message=keep;
                    return;
                }
        }
    }
}
