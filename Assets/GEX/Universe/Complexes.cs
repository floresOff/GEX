using System;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        public Station Root(Station s)=>s.hub==0?s:sites[s.hub-1];
        public int ModuleCount(Station hub)
        {
            int n=0;
            foreach(var s in LocalStations(hub.sector))if(s.hub==hub.id+1)n++;
            return n;
        }
        public bool BerthFor(Station parent,out Place pos,out int arm)
        {
            var hub=Root(parent);
            var up=new Place(0,hub.pos.y>0?1:-1,0);
            var side=new Place(hub.pos.z,0,-hub.pos.x).Unit;
            var radial=new Place(hub.pos.x,0,hub.pos.z).Unit;
            for(int i=1;i<=8;i++)
            {
                var off=i switch
                {
                    1=>side*480,2=>side*(-480),3=>up*520,4=>radial*(-490),
                    5=>side*480+up*490,6=>side*(-480)+up*490,
                    7=>radial*(-480)+up*490,_=>radial*448
                };
                pos=hub.pos+off;arm=i;
                if(pos.Length>2890)continue;
                bool free=true;
                foreach(var s in LocalStations(hub.sector))
                    if(s.hub==hub.id+1 && s.arm==i || Length2(pos-s.pos)<418*418){free=false;break;}
                if(!free)continue;
                foreach(var d in Deposits(hub.sector))if(Length2(pos-d.pos)<380*380){free=false;break;}
                if(!free)continue;
                // The new berth may not materialise on top of a passing ship.
                foreach(var v in ActiveShips)if(v.sector==hub.sector && Length2(pos-v.pos)<185*185){free=false;break;}
                if(free)return true;
            }
            pos=default;arm=0;return false;
        }
        public static int ModuleFee(Site module)=>Plans.For(module).fee/3;
        public static int ModuleQuote(Site module)=>ModuleFee(module)+BuildReserve(module);

        public bool Extend(int id,Site module)=>Extend(id,module,0);
        bool Extend(int id,Site module,int governor)
        {
            if((uint)id>=sites.Count || (uint)module>=Plans.Sites.Length)return Say("Проверь проект");
            var hub=Root(sites[id]);
            if(hub.owner!=Player || hub.Project || hub.plot<0 || hub.isolated || hub.paused)
                return Say("Нужен работающий головной объект компании");
            if(module==Site.City)return Say("Для города нужен отдельный участок");
            if(ModuleCount(hub)>=4 || !BerthFor(hub,out Place position,out int arm))
                return Say("Нет свободного стыковочного узла");
            if(hub.governor!=governor)return Say("Постройка передана управляющему");
            int host=rulers[hub.sector];
            if(!Allowed(host,Player,Kit))return Say("Власти сектора закрыли территорию");
            int fee=ModuleFee(module);
            int total=ModuleQuote(module);
            if(governor==0 && Cash<total)return Say("Нужны плата за монтажный узел и резерв");
            if(governor!=0)
            {
                var admin=Office(governor);
                if(admin==null || !admin.develop || admin.funds<total)return false;
                Draw(admin,total);
            }
            Transfer(Player,host,fee);
            string label=Plans.For(module).name+" · "+(hub.id+1)+"/"+arm;
            var extension=OpenSite(hub.sector,module,Player,position,label);
            extension.hub=hub.id+1;extension.arm=arm;extension.buildLeft=extension.Plan.seconds;
            extension.balance=-fee;extension.procurement=BuildReserve(module);
            reserved[Player]+=extension.procurement;
            SetTargets(extension); Short(extension,Missing(extension,extension.Plan.build));
            extension.governor=hub.governor;
            ledger.expansions++;boardTick=-1;
            News("Расширение комплекса · "+label,hub.sector,extension.id,hub.manager,2);
            return Say("Подготовлена секция · "+label,true);
        }

        // Connected modules have separate warehouses. The transfer link moves up
        // to the physical throughput limit, honours external reservations and
        // can also feed an adjacent assembly depot. It never books a market sale.
        void Logistics(Station root)
        {
            if(root.paused || root.Project || root.isolated)return;
            int volume=14+(root.manager>=0?Proficiency(people[root.manager],Discipline.Command)/6:0);
            var local=LocalStations(root.sector);
            int start=tick/10%local.Count;
            for(int n=0;n<local.Count && volume>0;n++)
            {
                var b=local[(n+start)%local.Count];
                if(b.isolated || b.paused || b!=root && b.hub!=root.id+1)continue;
                foreach(var a in local)
                {
                    if(a==b || a.Project || a.paused || a.isolated || a!=root && a.hub!=root.id+1)continue;
                    for(int i=0;i<Count && volume>0;i++)
                    {
                        int g=(i+tick/10)%Count;
                        if(b.target[g]==0 || a.target[g]==0)continue;
                        // Do not shuttle inventory back and forth between stores.
                        if((a.kind==Site.Port || a.kind==Site.Depot) &&
                            (b.kind==Site.Port || b.kind==Site.Depot) && !b.Project)continue;
                        int amount=Math.Min(volume/Size[g],Math.Min(Supply(a,g),Demand(b,g)));
                        if(amount<=0)continue;
                        a.stock[g]-=amount;b.Store[g]+=amount;
                        volume-=amount*Size[g];
                        a.linkedUnits+=amount;b.linkedUnits+=amount;ledger.internalCargo+=amount;
                    }
                }
            }
        }

        public bool Permit(int site,int access,int ceiling)
        {
            if((uint)site>=sites.Count || sites[site].owner!=Player || access<0 || access>3 ||
                ceiling<0 || ceiling>10000000)return Say("Недействующие торговые условия");
            var s=sites[site];
            if(s.governor!=0)return Say("Сначала отзови полномочия по этой станции");
            s.access=access;s.dailyLimit=ceiling;boardTick=-1;
            return Say("Торговые условия обновлены · старые обязательства сохраняются",true);
        }

        bool CanPurchase(Station source,Vessel v)
        {
            if(source.owner!=Player)return true;
            if(v.owner!=Player)return (source.access&2)!=0;
            int office=Group(v)?.governor??0;
            return office==0 || office==source.governor;
        }
        bool CanDeliver(Station target,Vessel v)
        {
            if(target.owner!=Player)return true;
            if(v.owner!=Player)return target.Project || (target.access&1)!=0;
            int office=Group(v)?.governor??0;
            return office==0 || office==target.governor;
        }

        long PurchaseCredit(Station s)
        {
            if(s.owner!=Player)return Available(s.owner)+s.procurement;
            if(s.Project)return s.procurement;
            if(s.governor!=0)return Office(s.governor).funds;
            return Math.Min(Cash,Math.Max(0,s.dailyLimit-s.booked));
        }

        void AuthorizeInvoice(Station s,int amount)
        {
            if(s.governor>0)Draw(Office(s.governor),amount);
            else s.booked+=amount;
        }
        int FlightOffice(Vessel v)=>v.owner!=Player || v.group==0?0:Group(v).governor;
        long FlightCredit(Vessel v)
        {
            int id=FlightOffice(v);
            return id==0?Available(v.owner):Office(id).funds;
        }
        void PayFromOffice(Vessel v,int amount)
        {
            if(amount<=0)return;
            int id=FlightOffice(v);
            if(id!=0)Draw(Office(id),amount);
        }

        // A purchasing budget is permission to commit a price, not physical currency.
        // Releasing an office reserve and reserving the same invoice is one transaction.
        public static readonly string[] AccessModes={"Закрыто","Только закупки","Только продажи","Свободный рынок"};
    }
}
