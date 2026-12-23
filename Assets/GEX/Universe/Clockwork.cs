using System;
using System.Collections.Generic;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        public void Advance(int seconds)
        {
            for(int i=0;i<seconds;i++) Step();
        }

        public void Step()
        {
            tick++;
            if(tick%Day==0)foreach(var s in sites)s.booked=0;
            Prospecting();
            Climate();
            if(tick%Day==0)Strategy();
            Sessions();
            if(tick%10==0)CheckPerimeter();
            if(tick%120==0)ReviewSupply();
            if(tick%30==0)ResolveFronts();
            Society();
            DistrictsWork();
            if(forces.Count>0 && tick%30==0)foreach(var f in forces)if(!f.dissolved)ChooseLeader(f);
            foreach(var s in sites) Industry(s);
            WatchPlants();
            Requests();
            if(charter>0 && tick>=pickupDeadline && Flagship.passenger<0) CancelCharter(true);
            // Vary first mover fairly. A vessel created above gets the same saved ID on every run.
            BeginTraffic();
            var fleet=ActiveShips;
            int first=tick%fleet.Count;
            // Civilian movements may enlist a nearby patrol before it sets off on its own turn.
            for(int pass=0;pass<2;pass++)
                for(int i=0;i<fleet.Count;i++)
                {
                    var ship=fleet[(first+i)%fleet.Count];
                    if((ship.Plan.duty==Duty.Escort)==(pass==1))Fleet(ship);
                }
            if(tick%30==0) RecordPrices();
            if(tick%Window==0) ReviewSignals();
            if(tick%Day==0) {Investment();ChronicleDay();}
        }

        public long TotalMoney()
        {
            long sum=fareHeld;
            foreach(long cash in bank) sum+=cash;
            foreach(var p in people) sum+=p.wealth;
            return sum;
        }

        public long Inventory(int g)
        {
            long total=cargo[g]+(g==Survey?surveyRack+beacons.Count:0);
            foreach(var s in sites) total+=s.stock[g]+s.buildStock[g];
            foreach(var v in ships) total+=v.fittings[g]+(v.goods==g ? v.load : 0)+(g==v.Plan.energy?v.fuel:0);
            return total;
        }
        public long Expected(int g) => ledger.opening[g]+ledger.extracted[g]+ledger.made[g]-ledger.processed[g]-
            ledger.used[g]-ledger.installed[g]-ledger.construction[g]-ledger.losses[g];

        // Reconstruct obligations from the underlying jobs rather than trusting cached totals in a save.
        void Require(bool ok,string detail)
        {
            if(!ok) throw new InvalidOperationException("GEX t="+tick+" · "+detail);
        }
        public void Validate()
        {
            VerifyPolitics();
            VerifyAlmanac();
            VerifyStaff();
            CheckForces();
            VerifyDamage();
            VerifySignals();VerifyPerimeter();VerifyAdvisers();
            Require(version==Format && tick>=0 && random!=0,"save header");
            Require(sites.Count>=Atlas.Count && sites.Count<=Atlas.Count*42 && ships.Count>0,"world size");
            Require(bank.Length==Player+1 && people.Count>0 && treaties.Count==Atlas.Nations*(Atlas.Nations-1)/2,"polities");
            Require(personalShip>=0 && personalShip<ships.Count && Flagship.owner==Player && Flagship.captain<0,"flagship");
            Require(ships.Count-ledger.retirements==ActiveShips.Count && ledger.dismantled+ledger.wrecks<=ledger.retirements,"active fleet index");
            Require(danger.Length==Atlas.Count && protection.Length==Atlas.Count,"sector data");
            ValidateBelts();
            for(int s=0;s<Atlas.Count;s++)Require(sites[s].sector==s,"missing main port");
            if(pilot!=null)
            {
                Require(pilot.Valid && pilot.graduationCity==HomeCity(Atlas.Capitals[pilot.academy]),"pilot license");
                Require((uint)pilot.father<people.Count && people[pilot.father].race==pilot.race,"pilot family");
                Require((uint)pilot.giftShip<ships.Count && ships[pilot.giftShip].owner==Player,"gift ship");
            }
            Require(Room>=0 && dock>=-1 && dock<sites.Count && Flagship.dock==dock,"cargo or docking");
            Require(TotalMoney()==ledger.money,"money conservation");
            Require(clearing.Length==Atlas.Nations,"transit accounts");
            long net=0;
            foreach(long transfer in clearing)net+=transfer;
            Require(net==0 && ledger.transitPaid>=0,"gate clearing balance");
            long[] due=new long[bank.Length];
            foreach(var s in sites)
            {
                Require(s.procurement>=0 && s.procurement<=(s.Project ? BuildReserve(s.kind) : 0),"construction budget");
                due[s.owner]+=s.procurement;
            }
            foreach(var e in payroll) due[Player]+=e.fare;
            due[Player]+=CheckOffices();
            int[] claims=new int[fields.Count];
            int[,] inbound=new int[sites.Count,Count], outbound=new int[sites.Count,Count];
            var names=new HashSet<string>();
            foreach(var p in people)
            {
                Require(p.id>=0 && people[p.id]==p && names.Add(p.name) && (uint)p.portrait<25 && (uint)p.race<4,"citizen identity");
                Require(p.wealth>=0 && sites[p.home].kind==Site.City && p.faction>=0 && p.faction<Atlas.Nations,"citizen home");
                Require(p.ship<0 ? p.station>=0 && p.station<sites.Count :
                    p.station<0 && (ships[p.ship].captain==p.id || ships[p.ship].passenger==p.id),"resident location");
                Require(people[p.kin].family==p.family && p.kin!=p.id,"household");
                if(p.reservation>0)
                {
                    int carrier=p.reservation-1;
                    Require(p.ship<0 && p.preferred>=0 && (carrier==personalShip?charter==p.id+1:
                        ships[carrier].task==Activity.Embark && ships[carrier].passenger==p.id),"boarding pass");
                }
                if(p.job==Profession.Director) Require(sites[p.post].manager==p.id,"manager");
                if(p.job==Profession.Captain) Require(p.ship>=0 && ships[p.ship].captain==p.id,"captain");
            }
            foreach(var t in treaties)
                Require(t.value>=-100 && t.value<=100 && Pair(t.a,t.b)==t && Pair(t.b,t.a)==t,"treaty");
            Require(charter>=0 && charter<=people.Count && fareHeld>=0 && grantHeld>=0,"charter account");
            if(charter>0)
            {
                var client=people[charter-1];
                Require(client.job==Profession.Local && client.preferred>=0 && sites[client.preferred].kind==Site.City,"passenger destination");
                Require(client.ship<0 ? client.reservation==personalShip+1 && Flagship.passenger<0 :
                    client.ship==personalShip && Flagship.passenger==client.id && Flagship.hull==Hull.Liner,"passenger status");
                due[sites[client.preferred].owner]+=grantHeld;
            }
            else Require(fareHeld==0 && grantHeld==0 && Flagship.passenger<0,"orphan charter");
            Require(tradedValue.Length==Count && tradedUnits.Length==Count,"price records");
            foreach(var c in jobs)
            {
                Require((uint)c.site<sites.Count && sites[c.site].owner!=Player && (uint)c.good<Count &&
                    c.remaining>0 && c.remaining<=c.quantity && c.prices?.Length==c.quantity && c.until>tick &&
                    c.funded>=0 && c.funded<=c.Outstanding && DeliveryFor(sites[c.site],c.good)==c,"contract");
                foreach(var price in c.prices)Require(price>0,"order price");
                inbound[c.site,c.good]+=c.remaining;
                due[sites[c.site].owner]+=c.Outstanding;
            }
            foreach(var v in ships)
            {
                Require(ships[v.id]==v && (uint)v.sector<Atlas.Count && v.load>=0 && v.load<=v.quantity &&
                    (uint)v.home<sites.Count && (uint)v.hull<Plans.Ships.Length && v.owner>=0 && v.owner<=Player,"vessel");
                Require(v.rendezvous>=0 && v.rendezvous<=sites.Count && (v.rendezvous==0 || (v.owner==Player && v.hold && v.captain>=0)),"return order");
                Require(v.lastService>=0 && v.lastService<=v.Wear && v.damageTaken>=0 && v.services>=0 && v.priorWear>=0,"maintenance history");
                if(v.task==Activity.Service || v.task==Activity.Decommission)
                    Require(v.captain>=0 && v.load==0 && v.passenger<0 && (uint)v.goal<sites.Count && v.goods<0 &&
                        (v.task!=Activity.Decommission || v.owner!=Player),"service trip");
                Require(v.task!=Activity.Scout || ((uint)v.prospect<bands.Count && v.goods<0 && v.load==0),"scout");
                Require(v.route!=null && v.route.path!=null && v.route.path.Length<=Atlas.Count &&
                    (v.route.path.Length==0 || (uint)v.route.cursor<v.route.path.Length) && (v.rail==0 ||
                    (v.route.Direction==v.rail && v.laneT>=0 && v.laneT<=1 && v.route.path[v.route.cursor]==v.sector)) &&
                    (!v.riding || v.rail!=0),"itinerary");
                for(int i=0;i<v.route.path.Length;i++)
                {
                    var path=v.route.path;
                    Require((uint)path[i]<Atlas.Count && (i==0 || Atlas.Distance(path[i-1],path[i])==1),"route gate");
                    if((v.route.lanes&(1<<i))!=0)Require(i+1<path.Length && Atlas.RingEdge(path[i],path[i+1]) && v.Radius<=16,"express lane");
                }
                if(v.captain>=0) Require(people[v.captain].ship==v.id,"duplicate captain");
                Require(v.wing>=0 && v.wing<=ships.Count && v.escorted>=0 && v.escorted<=ships.Count &&
                    (v.task==Activity.Escort)==(v.escorted>0) && (!v.formed || v.wing>0),"escort assignment");
                if(v.escorted>0)Require(v.Plan.duty==Duty.Escort && ships[v.escorted-1].wing==v.id+1 &&
                    v.captain>=0 && v.campaign==0 && v.wing==0 && v.dock<0,"escort");
                if(v.wing>0)Require(ships[v.wing-1].escorted==v.id+1 && v.sector==ships[v.wing-1].sector &&
                    (v.task==Activity.Ferry || v.task==Activity.Deliver) && v.captain>=0 && (Math.Abs(v.formationY)==96 || Math.Abs(v.formationY)==160),"convoy");
                bool deployed=v.task==Activity.Mobilize || v.task==Activity.Deploy || v.task==Activity.Defend;
                Require(deployed==(v.campaign>0) && (!deployed || v.campaign<=wars.Count &&
                    v.Plan.duty==Duty.Escort && v.captain>=0 && v.goods<0 &&
                    (wars[v.campaign-1].attacker==v.owner || wars[v.campaign-1].defender==v.owner)),"military order");
                if(v.passenger>=0)
                {
                    var traveller=people[v.passenger];
                    Require(v.hull==Hull.Liner && (v.task==Activity.Embark?
                        traveller.reservation==v.id+1 && traveller.station==v.pickup && traveller.ship<0:
                        traveller.ship==v.id && (v.task==Activity.Ferry || (v.id==personalShip && charter==traveller.id+1))),"passenger");
                }
                Require(v.fuel>=0 && v.fuel<=v.Plan.tank && v.spentRange>=0 && v.spentRange<v.Plan.rangePerUnit &&
                    (v.fuel>0 || v.spentRange==0) && v.fittings[Fuel]==0,"fuel gauge");
                Require(v.fittings[Battery]==(v.Active?v.Plan.packs:0) && v.fittings[Cell]==0,"installed power supply");
                foreach(int module in v.fittings) Require(module>=0,"negative fittings");
                if(v.goods<0) { Require(v.load==0 && v.quantity==0,"orphan cargo"); continue; }
                Require(v.quantity*Size[v.goods]<=v.Plan.space && v.quantity>0,"overload");
                inbound[v.goal,v.goods]+=v.quantity;
                due[sites[v.goal].owner]+=v.pay;
                if(v.task==Activity.ToPickup)
                {
                    due[v.owner]+=v.cost;
                    outbound[v.pickup,v.goods]+=v.quantity;
                }
                if(v.task==Activity.ToField || v.task==Activity.Extract) claims[v.field]+=v.quantity-v.load;
            }
            foreach(var f in fields)
                Require(f.reserve>=f.claimed && f.claimed==claims[f.id] && f.reserve<=f.capacity && Raw(f.good),"seam claim");
            for(int i=0;i<bank.Length;i++) Require(Available(i)>=0 && due[i]==reserved[i],"cash reserves for "+i);
            foreach(var s in sites)
            {
                Require(sites[s.id]==s && (uint)s.sector<Atlas.Count && (uint)s.kind<Plans.Sites.Length &&
                    (uint)s.owner<=Player,"site");
                if(s.manager>=0) Require(people[s.manager].post==s.id && people[s.manager].job==Profession.Director,"director");
                if(s.builder>=0) Require(s.Project && ships[s.builder].goal==s.id,"builder");
                if(s.orderLeft>0)
                {
                    Require(s.Ordered && s.kind==Site.Yard,"yard order");
                    foreach(var part in Plans.For(s.order).parts) outbound[s.id,part.good]+=part.count;
                }
                for(int g=0;g<Count;g++)
                {
                    Require(s.stock[g]>=0 && s.buildStock[g]>=0 && s.Free(g)>=0,"negative warehouse");
                    Require(s.Building ? s.stock[g]==0 : s.buildStock[g]==0,"mixed construction and operating stock");
                    Require(s.incoming[g]==inbound[s.id,g] && s.outgoing[g]==outbound[s.id,g],"cargo reservation");
                    if(s.incoming[g]>0 || s.Building) Require(s.Store[g]+s.incoming[g]<=s.target[g],"overcommitted demand");
                }
            }
            for(int g=0;g<Count;g++)
                if(cargo[g]<0 || Inventory(g)!=Expected(g))
                    throw new InvalidOperationException("GEX t="+tick+" · "+Name[g]+" "+Inventory(g)+" / "+Expected(g));
        }
    }
}
