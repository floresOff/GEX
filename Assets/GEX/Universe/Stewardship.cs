using System;
using System.Collections.Generic;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    // A revocable mandate covers only the named complexes and fleets. The
    // director never gains sovereignty, general hiring or the player's wallet.
    [Serializable]
    public sealed class Stewardship
    {
        public int id, director, seat, sector, funds, next, expanded, orders, since, lastBuild;
        public long authorized, spent, released;
        public string last;
        public bool develop, ended;
    }

    public sealed partial class World
    {
        public List<Stewardship> districts=new List<Stewardship>();

        public Stewardship Office(int id)=>id>0 && id<=districts.Count && !districts[id-1].ended?districts[id-1]:null;
        public int Domains(int id)
        {
            int n=0;
            foreach(var s in sites)if(s.governor==id)n++;
            return n;
        }
        public bool Grant(int site,int amount,bool develop)
        {
            if((uint)site>=sites.Count || amount<=0 || amount>10000000 || Cash<amount)
                return Say("Нужны действующий комплекс и свободный бюджет");
            var s=Root(sites[site]);
            if(s.owner!=Player || s.plot<0 || s.governor!=0 || s.paused || s.Project ||
                s.manager<0 || Staff(s.manager)?.leaving!=false)
                return Say("Назначь директора на работающую головную станцию");
            var o=new Stewardship {id=districts.Count+1,seat=s.id,sector=s.sector,since=tick,director=s.manager,
                funds=amount,authorized=amount,next=tick+1,develop=develop,last="Приняты полномочия"};
            districts.Add(o);reserved[Player]+=amount;
            SetEstate(s,o.id);
            News("Управляющий · "+people[o.director].name+" · "+s.name,s.sector,s.id,s.manager,3);
            return Say("Передано управление · "+people[o.director].name,true);
        }

        public bool AddBudget(int id,int amount)
        {
            var o=Office(id);
            if(o==null || amount<=0 || amount>10000000-o.funds || Cash<amount)
                return Say("Недостаточно денег или превышен лимит");
            o.authorized+=amount;o.funds+=amount;reserved[Player]+=amount;
            o.next=tick+1;
            return Say("Бюджет на операции увеличен на "+amount+" кр.",true);
        }

        void SetEstate(Station hub,int id)
        {
            foreach(var s in LocalStations(hub.sector))if(s==hub || s.hub==hub.id+1)
            {
                s.governor=id;
                s.access=id>0?3:0;s.dailyLimit=0;
            }
            boardTick=-1;
        }

        public bool GrantEstate(int id,int site,bool give)
        {
            var o=Office(id);
            if(o==null || (uint)site>=sites.Count)return Say("Проверь назначение");
            var s=Root(sites[site]);
            if(s.id==o.seat || s.owner!=Player || s.plot<0 || s.sector!=o.sector || s.governor!=(give?0:id))
                return Say("Можно передать свой комплекс в том же секторе");
            SetEstate(s,give?id:0);
            o.next=tick+1;
            if(!give)foreach(var f in forces)if(f.governor==id)HaltFleet(f);
            return Say(s.name+(give?" · передан":" · управление возвращено"),true);
        }

        void HaltFleet(TaskForce f)
        {
            f.paused=true;f.orders.Clear();f.sequence++;f.recalled=0;
            foreach(var v in ActiveShips)if(v.group==f.id)ApplyGroup(v,f);
            f.last="Завершить оплаченные рейсы и ожидать";
        }

        public bool GrantFleet(int id,int fleet,bool give)
        {
            var o=Office(id);var f=Group(fleet);
            if(o==null || f==null || f.governor!=(give?0:id))return Say("Нужен доступный флот");
            if(give && (f.lead==0 || !f.paused || f.orders.Count!=0 || InProgress(f)>0))
                return Say("Назначь капитана и освободи флот от приказов");
            HaltFleet(f);
            f.governor=give?id:0;o.next=tick+1;
            return Say(f.name+(give?" · передан":" · управление возвращено"),true);
        }

        void Draw(Stewardship o,int amount)
        {
            Require(o!=null && amount>=0 && amount<=o.funds,"governor exceeded budget");
            o.funds-=amount;o.spent+=amount;reserved[Player]-=amount;ledger.devolved+=amount;
        }

        public bool CancelOffice(int id)
        {
            var o=Office(id);
            if(o==null)return Say("Полномочия уже отозваны");
            foreach(var f in forces)if(f.governor==id){HaltFleet(f);f.governor=0;}
            foreach(var s in sites)if(s.governor==id)
            {
                s.governor=0;s.access=0;s.dailyLimit=0;
            }
            reserved[Player]-=o.funds;o.released+=o.funds;
            o.funds=0;o.ended=true;boardTick=-1;
            return Say("Управление возвращено · свободно "+o.released+" кр.",true);
        }

        void DistrictsWork()
        {
            if(ledger.expansions>0 && tick%10==0)
                foreach(var s in sites)if(s.owner==Player && s.hub==0 && s.plot>=0)Logistics(s);
            if(districts.Count==0)return;
            foreach(var o in districts)
            {
                if(o.ended || tick<o.next)continue;
                string transient=message;
                Convene(o);
                message=transient;
            }
        }

        void Convene(Stewardship o)
        {
            var p=people[o.director];
            var main=sites[o.seat];
            o.next=tick+155-Proficiency(p,Discipline.Command)/2;
            if(p.job!=Profession.Director || p.post!=o.seat || Staff(o.director)?.leaving!=false)
            {CancelOffice(o.id);return;}
            if(main.paused || o.funds<40 || main.Project)
            {
                foreach(var f in forces)if(f.governor==o.id && !f.paused)HaltFleet(f);
                foreach(var s in sites)if(s.governor==o.id)s.access=main.paused?0:2;
                o.last=main.paused?"Приостановлено владельцем":main.Project?"Восстановление штаба":"Лимит операций исчерпан";
                return;
            }
            int urgency=0,surplus=0,deficit=-1;
            Station destination=null,source=null,missing=null;
            foreach(var s in LocalStations(o.sector))
            {
                if(s.governor!=o.id || s.paused)continue;
                int risk=s.forecast.Active?s.forecast.predicted:0;
                s.access=s.Project || s.shortage>=0 || risk>480 || o.funds>2500?3:2;
                for(int g=0;g<Count;g++)
                {
                    if(s.target[g]<1)continue;
                    int demand=Demand(s,g);
                    if(demand>0)
                    {
                        int score=Percent(demand,s.target[g])+(s.shortage==g?140:0)+
                            (s.Project?180:0)+risk/12+(s.kind==Site.City && Vital(g)?80:0);
                        if(score>urgency){destination=s;urgency=score;}
                        if(s.shortage==g && !s.Project && tick-s.shortageSince>=175)
                        {missing=s;deficit=g;}
                    }
                    int value=Supply(s,g)*Price[g];
                    if(value>surplus){source=s;surplus=value;}
                }
            }
            if(o.develop && missing!=null && tick-o.since>Day && (o.lastBuild==0 || tick-o.lastBuild>=2*Day))
                ConsiderModule(o,missing,deficit);
            int exposure=danger[o.sector]-protection[o.sector];
            foreach(var f in forces)
            {
                if(f.governor!=o.id || f.lead==0 || InProgress(f)>0)continue;
                bool carrier=false,guard=false,passenger=false,builder=false;
                foreach(var v in ActiveShips)if(v.group==f.id && v.captain>=0)
                {
                    if(v.Plan.duty==Duty.Escort)guard=true;
                    else if(v.Plan.duty==Duty.Trade || v.Plan.duty==Duty.Build)
                    {carrier=true;if(v.Plan.duty==Duty.Build)builder=true;}
                    else if(v.Plan.duty==Duty.Transport)passenger=true;
                }
                var d=new Directive {sector=o.sector,radius=1,trips=3,
                    policy=exposure>27?guard?Conduct.Guarded:Conduct.Prudent:p.courage>=68?Conduct.Rapid:Conduct.Balanced};
                string why;
                if(carrier && destination!=null && (urgency>=65 || builder && destination.Project))
                {
                    d.mode=Mandate.Supply;d.target=destination.id;
                    why=destination.name+(destination.shortage<0?" · создание запаса":" · "+Name[destination.shortage]);
                }
                else if(carrier && source!=null && surplus>225)
                {d.mode=Mandate.Export;d.origin=source.id;d.radius=3;why=source.name+" · избыток";}
                else if(guard && !passenger && !carrier)
                {d.mode=Mandate.Patrol;d.radius=0;why="Охрана · "+Atlas.Names[o.sector];}
                else
                {d.mode=passenger && !carrier?Mandate.Transit:Mandate.Autonomous;d.radius=2;why="Рейсы у "+Atlas.Names[o.sector];}
                if(f.Current!=null && !f.paused && f.Current.mode==d.mode && f.Current.target==d.target &&
                    f.Current.origin==d.origin && f.Current.policy==d.policy)continue;
                if(!Dispatch(f.id,d,false,o.id))continue;
                f.last=Missions[(int)d.mode]+" · "+why;
                o.last=f.name+" · "+f.last;
                p.Remember(o.last);o.orders++;ledger.ministerOrders++;
            }
        }

        void ConsiderModule(Stewardship o,Station receiver,int g)
        {
            var hub=Root(receiver);
            if(g<0 || hub.isolated || hub.paused || hub.Project || ModuleCount(hub)>=4)return;
            foreach(var s in LocalStations(o.sector))
                if((s==hub || s.hub==hub.id+1) && (s.Project || Produces(s,g)))return;
            for(int i=0;i<Plans.Sites.Length;i++)
            {
                var kind=(Site)i;
                if(kind==Site.City || ModuleQuote(kind)>o.funds*2/3)continue;
                foreach(var r in Plans.For(kind).lines)
                {
                    if(r.product!=g)continue;
                    if(!Extend(hub.id,kind,o.id))return;
                    o.lastBuild=tick;o.expanded++;
                    o.last="Расширение · "+Name[g]+" для "+receiver.name;
                    return;
                }
            }
        }

        long CheckOffices()
        {
            long sum=0,charges=0;
            Require(districts!=null,"missing offices");
            for(int i=0;i<districts.Count;i++)
            {
                var o=districts[i];
                Require(o.id==i+1 && o.funds>=0 && o.funds<=10000000 && o.spent>=0 && o.released>=0 &&
                    o.spent+o.funds+o.released==o.authorized,"mandate balance");
                sum+=o.funds;charges+=o.spent;
                if(o.ended){Require(o.funds==0,"open mandate");continue;}
                var seat=sites[o.seat];
                Require(seat.owner==Player && seat.manager==o.director && seat.sector==o.sector && seat.hub==0 &&
                    seat.governor==o.id && Staff(o.director)!=null,"office director");
            }
            Require(charges==ledger.devolved,"mandate ledger");
            foreach(var f in forces)Require(f.governor==0 || !f.dissolved && Office(f.governor)!=null,"mandate fleet");
            var ports=new HashSet<int>();
            foreach(var s in sites)
            {
                Require(s.governor==0 || s.owner==Player && Office(s.governor)?.sector==s.sector,"mandate sector");
                Require(s.access>=0 && s.access<=3 && s.dailyLimit>=0 && s.booked>=0 && s.hub>=0 && s.hub<=s.id &&
                    (s.owner==Player || s.hub==0 && s.access==0),"trade permissions");
                if(s.hub==0)continue;
                var hub=Root(s);
                Require(s.owner==Player && hub.owner==Player && hub.hub==0 && hub.plot>=0 && s.plot<0 &&
                    hub.sector==s.sector && hub.governor==s.governor && s.arm>=1 && s.arm<=8 && ports.Add(8*s.hub+s.arm) &&
                    ModuleCount(hub)<=4,"complex graph");
            }
            return sum;
        }
    }
}
