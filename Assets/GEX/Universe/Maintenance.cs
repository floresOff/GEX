using System;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        // Only installed modules can be replaced. Rotate through the actual loadout so
        // a mining rig, accumulator or turret creates demand at the appropriate workshop.
        public static int ServicePart(Vessel v)
        {
            if(v.owner==Player || v.Wear<v.ServiceDue)return -1;
            int modules=0;
            for(int g=Engine;g<Count;g++)
                if(Hardware(g) && g!=Missile)modules+=v.fittings[g];
            if(modules==0)return -1;
            int index=(v.services+v.id)%modules;
            for(int g=Engine;g<Count;g++)
                if(Hardware(g) && g!=Missile && (index-=v.fittings[g])<0)return g;
            return -1;
        }

        // A government may extend service when replacements are scarce. Preserve a local
        // reserve even when another nation happens to have plenty of hulls of this type.
        bool CanDismantle(Vessel v)
        {
            if(v.owner==Player || v.Wear<v.ServiceLife || v.passenger>=0 || v.load>0 ||
                v.wing!=0 || v.escorted!=0 || v.campaign>0)return false;
            if(v.Plan.duty==Duty.Escort && nations[v.owner].campaign>0)return false;
            int[] supply=new int[7],wanted=new int[7];
            FleetNeeds(v.owner,supply,wanted);
            int role=(int)v.Plan.duty,active=0;
            foreach(var other in ActiveShips)
                if(other.owner==v.owner && other.captain>=0 && other.Plan.duty==v.Plan.duty &&
                    (other.id==v.id || other.task!=Activity.Decommission))active++;
            if(active<=1 || active*4<wanted[role]*3)return false;
            if(supply[role]>wanted[role])return true;
            foreach(var site in sites)
                if(site.owner==v.owner && site.kind==Site.Yard && !site.paused && !site.Project &&
                    (site.Ordered && site.orderOwner==v.owner && Plans.For(site.order).duty==v.Plan.duty ||
                    !site.Ordered && Missing(site,v.Plan.parts)<0))return true;
            return false;
        }

        static bool Workshop(Station s)=>!s.paused && !s.Project && (s.kind==Site.Port || s.kind==Site.Yard);
        int Salvage(Vessel v,Station s,int g,int worn)=>
            Math.Min(Demand(s,g),Math.Max(0,v.fittings[g]-(g==worn?1:0)));

        // No fictitious stocks or remote repairs. The crew must dock and recheck all
        // three lines of the invoice before moving any goods or credits. Station.Free
        // already excludes outgoing shipments and parts reserved by an active ship order.
        int ServiceBill(Vessel v,Station s,int part,out int structure,out int quantity,out int cells)
        {
            structure=s.kind==Site.Yard?Frame:Metal;
            quantity=v.health<95?(structure==Frame?1:2):0;
            cells=part<0?1:2;
            if(s.paused || s.Project || !CanPurchase(s,v) || s.owner==Player && v.owner!=Player ||
                !Allowed(s.owner,v.owner,Metal) || s.Free(Cell)<cells || s.Free(structure)<quantity)return -1;
            if(part>=0 && (!Workshop(s) || s.Free(part)<=0 || v.fittings[part]<=0))return -1;
            if(part<0 && quantity==0)return -1;
            int bill=Lot(s,Cell,cells,true,v.owner)+Lot(s,structure,quantity,true,v.owner)
                +(part<0?0:Lot(s,part,1,true,v.owner));
            return FlightCredit(v)>=bill?bill:-1;
        }

        bool ScheduleService(Vessel v,Person p)
        {
            if(tick<v.inspectAt || v.passenger>=0 || v.goods>=0 || v.campaign!=0 ||
                v.escorted!=0 || v.wing!=0 || v.id==personalShip)return false;
            bool emergency=v.health<50;
            if(!emergency && (v.owner==Player || v.Wear<v.ServiceDue))return false;
            int part=ServicePart(v);
            bool retire=part>=0 && CanDismantle(v);
            Station target=null;
            int best=int.MaxValue;
            if(retire)
            {
                foreach(var s in sites)
                {
                    if(s.owner!=v.owner || !Workshop(s))continue;
                    int cost=Atlas.Distance(v.sector,s.sector)*8+(s.id==v.dock?0:3);
                    for(int g=Engine;g<Count;g++)
                        if(v.fittings[g]>0)cost-=Salvage(v,s,g,part)*(g==Missile?1:4);
                    if(cost<best){best=cost;target=s;}
                }
                retire=target!=null;
            }
            if(!retire)
            {
                // With no replacement module in reach, repair severe damage separately.
                for(int pass=0;pass<2;pass++)
                {
                    foreach(var s in sites)
                    {
                        if(part>=0 && !Workshop(s))continue;
                        int bill=ServiceBill(v,s,part,out _,out _,out _);
                        if(bill<0)continue;
                        int cost=Atlas.Distance(v.sector,s.sector)*110+(s.id==v.dock?0:40)+danger[s.sector]+bill/4;
                        if(cost<best){best=cost;target=s;}
                    }
                    if(target!=null || part<0 || !emergency)break;
                    part=-1;
                }
            }
            if(target==null)
            {
                v.inspectAt=tick+(emergency?25:Day/2);
                ledger.delayedService++;
                if(emergency){p.plan=Intention.Recover;v.wait=24;return true;}
                return false;
            }
            v.goal=target.id;
            v.task=retire?Activity.Decommission:Activity.Service;
            p.plan=Intention.Recover;
            p.Remember((retire?"Разборка":part<0?"Ремонт корпуса":"Замена модуля · "+Name[part])+" · "+target.name);
            if(v.goal==v.dock)CompleteService(v,p);
            return true;
        }

        void ServiceLine(Vessel v,Station depot,int good,int count,bool replace=false)
        {
            if(count<=0)return;
            int credits=Lot(depot,good,count,true,v.owner);
            depot.stock[good]-=count;
            // Swapping leaves the installed count unchanged. Only the worn unit is scrapped.
            if(replace)ledger.losses[good]+=count;
            else ledger.used[good]+=count;
            if(credits==0)return;
            Traded(good,count,credits);
            TrackTrade(depot.owner,v.owner,good,count,credits);
        }

        void CompleteService(Vessel v,Person p)
        {
            var s=sites[v.dock];
            bool decommission=v.task==Activity.Decommission;
            v.task=Activity.Idle;v.goal=-1;v.wait=4;
            int part=ServicePart(v);
            if(decommission && CanDismantle(v) && Workshop(s) && v.owner==s.owner)
            {
                DrainAtRetirement(v,s);
                for(int g=Engine;g<Count;g++)
                {
                    if(v.fittings[g]<=0)continue;
                    int recovered=Salvage(v,s,g,part);
                    s.stock[g]+=recovered;
                    if(g!=Missile)ledger.reclaimed+=recovered;
                    ledger.losses[g]+=v.fittings[g]-recovered;
                    v.fittings[g]=0;
                }
                p.job=Profession.Local;p.ship=p.post=-1;p.station=s.id;p.plan=Intention.Rest;p.fatigue=18;
                p.Remember("Вывод из эксплуатации · "+v.CallSign);
                v.captain=-1;v.task=Activity.Wreck;
                ledger.retirements++;ledger.dismantled++;
                News(v.CallSign+" · завершена служба в "+s.name,v.sector,v.dock,p.id,2);
                return;
            }
            int bill=ServiceBill(v,s,part,out int structure,out int quantity,out int cells);
            if(bill<0 && v.health<50 && part>=0)
            {
                part=-1;
                bill=ServiceBill(v,s,part,out structure,out quantity,out cells);
            }
            if(bill<0)
            {
                ledger.delayedService++;v.inspectAt=tick+16;
                p.Remember("Нет комплекта для ремонта · "+s.name);
                return;
            }
            PayFromOffice(v,bill);
            Transfer(v.owner,s.owner,bill);
            s.balance+=bill;s.turnover+=bill;v.profit-=bill;ledger.serviceRevenue+=bill;
            ServiceLine(v,s,Cell,cells);
            ServiceLine(v,s,structure,quantity);
            if(part>=0)
            {
                ServiceLine(v,s,part,1,true);
                v.lastService=v.Wear;v.services++;ledger.overhauls++;
            }
            if(quantity>0){v.health=100;ledger.repairs++;}
            v.wait=part>=0?16:12;
            p.Remember((part<0?"Ремонт корпуса":"Заменён модуль · "+Name[part])+" · "+s.name+" · "+bill+" кр.");
        }
    }
}
