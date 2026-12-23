using System;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        void NeedSupply(Government cabinet,int g,int buyer,int days)
        {
            if((uint)g>=Count)return;
            if(days==1 && cabinet.relief>tick+Day)return;
            cabinet.seek=g+1;
            cabinet.needAt=buyer>=0 && sites[buyer].owner==cabinet.id?buyer+1:0;
            cabinet.relief=Math.Max(cabinet.relief,tick+days*Day);
            cabinet.untilReview=tick;
        }

        bool Urgent(Station s,int g)
        {
            if(s.owner==Player)return false;
            var state=nations[s.owner];
            return state!=null && state.relief>tick && state.seek==g+1 &&
                (state.needAt==0 || state.needAt==s.id+1 || s.shortage==g);
        }

        void ReviewSupply()
        {
            foreach(var cabinet in nations)
            {
                if(cabinet.untilReview>tick)continue;
                int actor=cabinet.id;
                Station waiting=null;
                int key=-1,pressure=0;
                foreach(var s in sites)
                {
                    if(s.owner!=actor || s.paused || s.shortage<0 || s.Ruin && !s.rebuilding)continue;
                    int g=s.shortage;
                    if(Demand(s,g)<=0)continue;
                    int age=tick-s.shortageSince;
                    if(!s.rebuilding && age<Day/4)continue;
                    int rank=s.rebuilding?110:s.kind==Site.Yard?90:s.kind==Site.City?83:s.Building?40:32;
                    rank+=Math.Min(40,age/45);
                    if(rank<=pressure)continue;
                    pressure=rank;waiting=s;key=g;
                }
                if(cabinet.shipwright>tick)ContractHull(cabinet);
                if(waiting==null && cabinet.relief>tick)
                {
                    key=cabinet.seek-1;
                    foreach(var s in sites)
                    {
                        if(s.owner!=actor || s.Project || s.paused || Demand(s,key)<=0 ||
                            s.kind==Site.Port || Produces(s,key))continue;
                        if(waiting==null || s.shortage==key)waiting=s;
                        if(waiting.shortage==key)break;
                    }
                }
                if(waiting==null)continue;
                int former=cabinet.seek,old=cabinet.fallback;
                NeedSupply(cabinet,key,waiting.id,pressure>80?2:1);
                if(cabinet.seek!=key+1)continue;
                cabinet.untilReview=tick+Day/2;
                Station supplier=null;Deposit field=null;
                int best=int.MaxValue;
                // Compare actual remaining stock, delivered cost, access, danger and
                // distance. Another captain can still get there first.
                foreach(var s in sites)
                {
                    if(s==waiting || s.Project || s.paused || s.owner==Player && (s.access&2)==0 || s.target[key]<=0 || !Allowed(actor,s.owner,key))continue;
                    int available=Supply(s,key);if(available<=0)continue;
                    int q=s.owner==actor?0:Ask(s,key,actor);
                    if(q>Available(actor)+waiting.procurement)continue;
                    int score=q*35/Price[key]+Atlas.Distance(s.sector,waiting.sector)*12+danger[s.sector]/2+
                        (AtRisk(actor,s.sector)?80:0)-Math.Min(20,available);
                    if(score>=best)continue;
                    best=score;supplier=s;
                }
                if(Raw(key))
                {
                    foreach(var d in fields)
                    {
                        if(d.good!=key || d.Free<3 || !d.Known(actor) || !CanMine(actor,d.sector,key))continue;
                        int score=Atlas.Distance(d.sector,waiting.sector)*13+danger[d.sector]/2+
                            (AtRisk(actor,d.sector)?80:0)-d.grade*5;
                        if(score>=best)continue;
                        best=score;field=d;
                    }
                }
                cabinet.fallback=field!=null?-field.id-1:supplier==null?0:supplier.id+1;
                string idea=field!=null?"добыча в секторе «"+Atlas.Names[field.sector]+"»":
                    supplier==null?Raw(key)?"разведка новых залежей":"поиск нового производства":
                    (supplier.owner==actor?"свои запасы · ":"закупка у "+Atlas.States[supplier.owner]+" · ")+supplier.name;
                cabinet.response=waiting.name+" · "+Name[key]+". Приоритет совета · "+idea+".";
                if(tick>cabinet.lastAid+Day*3 && (old!=cabinet.fallback || former!=key+1) &&
                    (cabinet.campaign!=0 || pressure>=90 || cabinet.ruins>cabinet.restored))
                {
                    cabinet.lastAid=tick;cabinet.reliefPlans++;
                    Note(LandmarkEvent.Recovery,actor,field!=null || supplier==null?-1:supplier.owner,waiting.sector,
                        Atlas.States[actor]+" · "+cabinet.response,CurrentWar(actor)?.id??0,key,false);
                }
            }
        }

        void ContractHull(Government state)
        {
            int actor=state.id;
            if(Available(actor)<85000 || tick<state.externalOrderAt)return;
            foreach(var s in sites)if(s.kind==Site.Yard && !s.Project && !s.paused &&
                (s.orderOwner==actor && s.orderLeft>0 || s.owner==actor && !s.Ordered))return;
            Station yard=null;Hull desired=Hull.Courier;
            int best=int.MaxValue,payment=0;
            foreach(var s in sites)
            {
                if(s.kind!=Site.Yard || s.owner==Player || s.owner==actor || s.Project || s.paused || s.Ordered || tick<s.orderTime ||
                    !Allowed(s.owner,actor,Gun) || Affinity(actor,s.owner)<0 || Candidate(s.sector,Profession.Captain)<0)continue;
                if(!FleetRequest(s,out var design,actor))continue;
                int charge=(EquipmentCost(s,design)+Plans.For(design).price*2/7)*(100+Tariff(actor,s.owner))/100;
                if(Available(actor)<charge+60000)continue;
                int rank=charge+300*Atlas.Distance(Atlas.Capitals[actor],s.sector)+(Missing(s,Plans.For(design).parts)<0?0:3500);
                if(rank>=best)continue;
                yard=s;best=rank;desired=design;payment=charge;
            }
            if(yard==null)return;
            Transfer(actor,yard.owner,payment);yard.turnover+=payment;yard.balance+=payment;
            Commission(yard,desired,actor);
            state.externalOrderAt=tick+Day/2+Plans.For(desired).seconds;
            ledger.borrowedYards++;state.reliefContracts++;
            Note(LandmarkEvent.Import,actor,yard.owner,yard.sector,Atlas.States[actor]+" · заказ на чужой верфи «"+
                yard.name+"» · "+Plans.For(desired).name+" за "+payment+" кр.",CurrentWar(actor)?.id??0,yard.id);
        }

        void RecordRelief(Vessel v,Station s,int g)
        {
            if(!Urgent(s,g))return;
            var state=nations[s.owner];
            state.relieved+=v.load;ledger.reliefLoads++;
            if(v.field>=0)ledger.reliefMines++;
            int source=v.pickup>=0?sites[v.pickup].owner:v.owner;
            bool foreign=source!=s.owner;
            if(foreign)state.importsArrived++;else state.domesticSupplies++;
            if(state.lastAid>=tick-Day && state.lastAid>0 && state.lastAid>state.untilReview-Day*3 &&
                state.needAt==s.id+1 && state.reliefPlans>0 && state.lastAid>state.lastReliefNote)
            {
                state.lastReliefNote=tick;
                string origin=v.field>=0?"добыча · "+Atlas.Names[fields[v.field].sector]:
                    v.pickup>=0?sites[v.pickup].name:Atlas.States[v.owner];
                Note(LandmarkEvent.Import,s.owner,source,s.sector,s.name+" · доставлено "+Name[g]+" × "+v.load+
                    ". Источник · "+origin+". Перевозчик · "+v.CallSign+".",CurrentWar(s.owner)?.id??0,g,false);
            }
        }
    }
}
