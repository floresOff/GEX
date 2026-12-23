using System;
using System.Collections.Generic;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        [NonSerialized] List<Station>[] sellers, buyers;
        [NonSerialized] int boardTick=-1;

        void RefreshBoard()
        {
            if (sellers==null)
            {
                sellers=new List<Station>[Count]; buyers=new List<Station>[Count];
                for(int g=0;g<Count;g++) { sellers[g]=new List<Station>(); buyers[g]=new List<Station>(); }
            }
            else if(boardTick==tick) return;
            boardTick=tick;
            for(int g=0;g<Count;g++) { sellers[g].Clear(); buyers[g].Clear(); }
            foreach(var s in sites)
                for(int g=0;g<Count;g++)
                {
                    if(s.target[g]==0 || s.paused) continue;
                    if(Supply(s,g)>0) sellers[g].Add(s);
                    if(Demand(s,g)>0) buyers[g].Add(s);
                }
        }
        bool RouteAllowed(Vessel v,int sector)
        {
            return v.restrictSector<0 || v.restrictSector==sector;
        }
        int Risk(Vessel v,Person p,int sector)
        {
            int exposure=Threat(v,sector);
            return exposure*(110-p.courage)/110;
        }
        int Priority(Station s,int g,Person p)
        {
            int missing=Percent(s.Need(g),s.target[g]);
            int urgency=s.shortage==g ? 100+Math.Min(120,(tick-s.shortageSince)/3) : 0;
            if (s.Building) urgency+=180;
            if (s.Ordered) urgency+=70;
            if (s.kind==Site.City && Vital(g)) urgency+=p.empathy+100-s.condition;
            if (s.kind==Site.Port && !s.Building) urgency-=40;
            return missing+urgency;
        }

        bool Freight(Vessel v,Person captain)
        {
            RefreshBoard();
            int item=-1,qty=0,cost=0,revenue=0;
            float best=0;
            Station src=null,dst=null;
            for(int g=0;g<Count;g++)
            {
                if(v.restrictGood>=0 && v.restrictGood!=g) continue;
                foreach(var a in sellers[g])
                {
                    if(!Allowed(a.owner,v.owner,g)) continue;
                    int have=Math.Min(Supply(a,g),v.Plan.space/Size[g]);
                    if(have<=0) continue;
                    int approach=Atlas.Distance(v.sector,a.sector);
                    foreach(var b in buyers[g])
                    {
                        if(a==b || !RouteAllowed(v,b.sector) || !Allowed(v.owner,b.owner,g) || !Allowed(a.owner,b.owner,g)) continue;
                        if((a.kind==Site.Port || a.kind==Site.Depot) && (b.kind==Site.Port || b.kind==Site.Depot) && !b.Building) continue;
                        int amount=Math.Min(have,Demand(b,g));
                        if(amount==0 || (amount*Size[g]<10 && !b.Building && !b.Ordered && b.shortage!=g &&
                            b.Need(g)*3<b.target[g])) continue;
                        int ask=Quote(a,g,true,v.owner,-amount/2);
                        int offer=Quote(b,g,false,v.owner,amount/2);
                        bool internalRoute=v.owner==a.owner && v.owner==b.owner;
                        int gain=offer-ask;
                        int priority=Priority(b,g,captain);
                        bool carrier=v.owner!=a.owner && v.owner!=b.owner;
                        // A third-party hauler must cover both the quoted cargo cost and
                        // an operating allowance. A buyer can still provision its own stores.
                        if(v.owner!=a.owner && v.owner!=Player && b.owner==v.owner && !b.Building && !Vital(g) &&
                            nations[v.owner].thrift>38 && priority<140 && b.shortage!=g)continue;
                        if(gain<=0 && (carrier || !internalRoute && (v.owner==Player || priority<125)))continue;
                        if(v.owner!=a.owner) amount=(int)Math.Min(amount,Available(v.owner)/ask);
                        if(v.owner!=b.owner) amount=(int)Math.Min(amount,(Available(b.owner)+b.procurement)/offer);
                        if(amount<=0) continue;
                        int distance=Atlas.Distance(a.sector,b.sector);
                        int fuelCost=(3200*(approach+distance+1)+v.Plan.rangePerUnit-1)/v.Plan.rangePerUnit*Price[v.Plan.energy];
                        if(carrier && amount*gain<fuelCost+5)continue;
                        int risk=Risk(v,captain,b.sector)+Risk(v,captain,a.sector)/3;
                        float potential=Clamp(gain*100/Price[g],-30,90)*(1f+captain.ambition*.012f);
                        int trust=b.manager>=0 && captain.friend==b.manager ? captain.trust/5 : 0;
                        float score=(priority+potential-risk+trust+(b.owner==v.owner ? 14 : 0))*
                            (.65f+Math.Min(32,amount*Size[g])*.022f)/(1+.38f*approach+.32f*distance);
                        if(score<=best) continue;
                        // A midpoint is only a search heuristic. Commit the actual market ladder for each side.
                        amount=Affordable(a,g,amount,true,v.owner,Available(v.owner));
                        amount=Affordable(b,g,amount,false,v.owner,Available(b.owner)+b.procurement);
                        if(amount<=0)continue;
                        int invoice=Lot(a,g,amount,true,v.owner);
                        int payment=Lot(b,g,amount,false,v.owner);
                        if(carrier && payment-invoice<fuelCost+5)continue;
                        best=score; src=a; dst=b; item=g; qty=amount;
                        cost=invoice;revenue=payment;
                    }
                }
            }
            if(item<0) return false;
            v.pickup=src.id; v.goal=dst.id; v.goods=item; v.quantity=qty;
            v.cost=cost; v.pay=revenue;
            src.outgoing[item]+=qty; dst.incoming[item]+=qty;
            reserved[v.owner]+=cost;
            ReserveDelivery(dst,revenue);
            v.task=Activity.ToPickup;
            captain.plan=Vital(item) && captain.empathy>captain.ambition ? Intention.Aid : Intention.Profit;
            return true;
        }

        bool Extraction(Vessel v,Person captain)
        {
            RefreshBoard();
            Station dst=null; Deposit source=null;
            int units=0,price=0;
            float best=0;
            int tool=v.Plan.duty switch { Duty.Gas=>Intake,Duty.Oil=>Probe,_=>Drill };
            if(v.fittings[tool]<1)return false;
            var terrain=tool==Intake?BandType.Nebula:tool==Probe?BandType.Shale:BandType.Asteroids;
            if((v.trips+v.id)%6==0 && Scout(v,captain,terrain))return true;
            foreach(var seam in fields)
            {
                if(!seam.Known(v.owner) || !CanMine(v.owner,seam.sector,seam.good))continue;
                int g=seam.good;
                if(tool!=(g==Gas ? Intake : g==Oil ? Probe : Drill) || (v.restrictGood>=0 && v.restrictGood!=g)) continue;
                int available=Math.Min(v.Plan.space/Size[g],seam.Free);
                float yieldWeight=(.79f+.072f*seam.grade)*(v.owner==Player && Covered(seam)?1.8f:1f);
                if(available<=0) continue;
                foreach(var buyer in buyers[g])
                {
                    if(!RouteAllowed(v,buyer.sector) || !Allowed(v.owner,buyer.owner,g)) continue;
                    int n=Math.Min(available,Demand(buyer,g));
                    if(n<1 || (n<10 && buyer.shortage!=g && n<available)) continue;
                    int bid=Quote(buyer,g,false,v.owner,n/2);
                    if(v.owner!=buyer.owner) n=(int)Math.Min(n,Available(buyer.owner)/bid);
                    if(n<=0) continue;
                    int d=Atlas.Distance(v.sector,seam.sector)+Atlas.Distance(seam.sector,buyer.sector);
                    float score=(Priority(buyer,g,captain)+90+bid-Risk(v,captain,seam.sector))*(n+4)*yieldWeight/(1+d*.65f);
                    if(score<=best) continue;
                    n=Affordable(buyer,g,n,false,v.owner,Available(buyer.owner)+buyer.procurement);
                    if(n<=0)continue;
                    best=score; units=n; source=seam; dst=buyer;
                    price=Lot(buyer,g,n,false,v.owner);
                }
            }
            if(source==null)return Scout(v,captain,terrain);
            v.goods=source.good; v.quantity=units; v.field=source.id; v.goal=dst.id; v.pay=price;
            source.claimed+=units; dst.incoming[v.goods]+=units; ReserveDelivery(dst,price);
            v.task=Activity.ToField; captain.plan=Intention.Supply;
            return true;
        }

        void Collect(Vessel v)
        {
            var a=sites[v.pickup];
            a.stock[v.goods]-=v.quantity;
            a.outgoing[v.goods]-=v.quantity;
            reserved[v.owner]-=v.cost;
            Transfer(v.owner,a.owner,v.cost);
            Traded(v.goods,v.quantity,v.cost);
            TrackTrade(a.owner,v.owner,v.goods,v.quantity,v.cost);
            a.balance+=v.cost; a.turnover+=v.cost;
            v.load=v.quantity; v.task=Activity.Deliver; v.wait=2;
        }
        void Unload(Vessel v)
        {
            var b=sites[v.goal];
            int g=v.goods;
            b.incoming[g]-=v.quantity;
            b.Store[g]+=v.load;
            reserved[b.owner]-=v.pay;
            Transfer(b.owner,v.owner,v.pay);
            Traded(g,v.load,v.pay);
            b.balance-=v.pay; b.turnover+=v.pay;
            ledger.delivered[g]+=v.load; ledger.voyages++;
            var p=people[v.captain];
            v.profit+=v.pay-v.cost;
            TrackTrade(v.owner,b.owner,g,v.load,v.pay);
            if(b.manager>=0)
            {
                p.friend=b.manager; p.trust=Clamp(p.trust+1,0,100);
            }
            p.Remember("Доставлено · "+Name[g]+" × "+v.load+" · "+b.name);
            if(v.owner==Player && v.trips%3==0)
                News(v.CallSign+" · "+p.memory,b.sector,b.id,p.id,1);
            PayCaptain(v,Math.Max(3,Math.Min(115,(v.pay-v.cost)/14)));
            Finish(v);
        }

        void Dig(Vessel v)
        {
            var f=fields[v.field];
            int minedNow=Math.Min(v.quantity-v.load,1+(f.grade+1)/2+people[v.captain].skill/32);
            f.claimed-=minedNow;
            var treaty=Pair(v.owner,rulers[f.sector]);
            if(treaty!=null && treaty.settlement>0 && treaty.rightsUntil>tick && treaty.licensedSide==v.owner &&
                treaty.licenseSector==f.sector && treaty.licenseGood==v.goods)
            {
                ledger.licensedOre+=minedNow;
                wars[treaty.settlement-1].unitsMined+=minedNow;
            }
            Deplete(f,minedNow);
            v.load+=minedNow;
            if(v.load==v.quantity) v.task=Activity.Deliver;
        }

        public bool Mine(int field)
        {
            if(dock>=0 || field<0 || field>=fields.Count) return Say("Выйди в открытый космос");
            var f=fields[field];
            if(Flagship.sector!=f.sector || (Flagship.pos-f.pos).Length>360) return Say("Подлети к месторождению на 360 м");
            if(tick<mineTime) return false;
            if(!CanMine(Player,f.sector,f.good))return Say("Добыча закрыта местными властями");
            if(Room<1) return Say("Трюм заполнен");
            if(f.reserve<=f.claimed) return Say("Доступная жила исчерпана");
            if(f.good==Oil && (Flagship.hull!=Hull.Prospector || locker[Probe]==0))
                return Say("Нужен нефтяной шахтёр с термозондом");
            if(f.good==Gas && locker[Intake]==0) return Say("Нужен газосборник");
            // A gun can break a single fragment. A fitted industrial head is much more efficient.
            if(Solid(f.good) && locker[Drill]==0 && locker[Gun]==0) return Say("Нужен бур или курсовая пушка");
            int qty=Math.Min(Room,Math.Min(f.reserve-f.claimed, f.good==Oil ? 5 : f.good==Gas || locker[Drill]>0 ? 6 : 1));
            Reveal(f,Player);
            Deplete(f,qty);
            cargo[f.good]+=qty;
            mined+=qty; extractedField=field; mineTime=tick+1;
            return Say(Name[f.good]+"   +"+qty+"   ·   Свободно "+Room+" м³",true);
        }

        public bool Dock(int id)
        {
            if(id<0 || id>=sites.Count) return Say("Станция не выбрана");
            var s=sites[id];
            if(Flagship.sector!=s.sector || (Flagship.pos-s.pos).Length>330) return Say("Подлети к станции на 330 м");
            if(dock>=0 && dock!=id) return Say("Сначала покинь текущий док");
            dock=id; Flagship.dock=id;
            return Say("Стыковка · "+s.name+CharterDock(),true);
        }
        public void Undock()
        {
            if(pilot!=null && dock>=0)pilot.departed=true;
            dock=-1;
            Flagship.dock=-1;
        }
    }
}
