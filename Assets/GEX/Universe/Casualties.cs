using System;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    // Wrecks keep their identity for the log and historical map markers. Never
    // remove entries from ships, sites, people or fields when a vessel is lost.
    public enum LossCause { Battle, Ambush, Strike, Storm, Test, Mine }

    public sealed partial class World
    {
        void LostCargo(Vessel v)
        {
            if(v.goods<0)return;
            int g=v.goods;
            var receiver=sites[v.goal];
            receiver.incoming[g]-=v.quantity;
            reserved[receiver.owner]-=v.pay;
            if(v.task==Activity.ToPickup)
            {
                sites[v.pickup].outgoing[g]-=v.quantity;
                reserved[v.owner]-=v.cost;
            }
            // Only undrawn purchase funds are returned. Anything already paid
            // to a supplier stays with the supplier, even if the load was lost.
            if(receiver.Project && v.funded>0)
            {
                receiver.procurement+=v.funded;
                reserved[receiver.owner]+=v.funded;
            }
            if(v.task==Activity.ToField || v.task==Activity.Extract)fields[v.field].claimed-=v.quantity-v.load;
            if(v.load>0)
            {
                v.lostGoods=g;v.lostUnits=v.load;
                ledger.cargoDestroyed[g]+=v.load;
                ledger.losses[g]+=v.load;ledger.goodsLost+=v.load;
                ledger.cargoLost+=(long)ticker[g]*v.load;
            }
            v.goods=-1;v.quantity=v.pay=v.cost=v.load=v.funded=0;
        }

        void RescuePassenger(Vessel v)
        {
            if(v.passenger<0)return;
            var client=people[v.passenger];
            v.passenger=-1;
            client.reservation=0;
            if(client.ship==v.id)
            {
                client.ship=-1;
                client.station=HomeCity(v.sector);
                if(client.station==client.preferred)
                {
                    if(client.employee>0)
                    {
                        var e=Staff(client.id);reserved[Player]-=e.fare;e.fare=0;
                    }
                    else {client.home=client.station;client.lastMove=tick;ledger.migrations++;}
                    client.preferred=-1;
                }
            }
            client.plan=Intention.Rest;client.openBoarding=tick+80;
            client.fatigue=Math.Min(100,client.fatigue+18);
            client.Remember("Рейс прерван · "+v.CallSign+". Жду безопасного отправления.");
        }

        void LoseHull(Vessel v,War war,LossCause reason)
        {
            if(!v.Active || v.id==personalShip)return;
            CloseTrip(v,false);
            if(v.wing!=0)ReleaseWing(v,false);
            if(v.escorted!=0)ReleaseWing(ships[v.escorted-1],false);
            if(v.goal>=0 && sites[v.goal].builder==v.id)sites[v.goal].builder=-1;
            RescuePassenger(v);
            long previous=ledger.cargoLost;
            LostCargo(v);
            long cargoValue=ledger.cargoLost-previous;
            bool civilian=v.Plan.duty!=Duty.Escort;
            string description=reason switch
            {
                LossCause.Battle=>"бой",LossCause.Ambush=>"засада",LossCause.Strike=>"налёт",
                LossCause.Storm=>"буря",LossCause.Mine=>"мина у перехода",_=>"испытание"
            };
            if(war!=null && (war.attacker==v.owner || war.defender==v.owner))
            {
                if(civilian)
                {
                    war.cargoDamage+=cargoValue;
                    if(war.attacker==v.owner)war.civA++;else war.civB++;
                }
                else if(war.attacker==v.owner)war.lossesA++;else war.lossesB++;
            }
            if(civilian)ledger.civilians++;
            else if(reason==LossCause.Battle || v.campaign>0)ledger.combatLosses++;
            else ledger.patrolLosses++;
            ledger.casualties[(int)v.Plan.duty]++;
            if(v.owner!=Player)
            {
                var state=nations[v.owner];
                state.fatigue=Math.Min(110,state.fatigue+(civilian?1:5));
                state.unitsLost++;
                if(civilian)state.civilianLosses++;
                state.attacks[v.sector]=Math.Min(1200,state.attacks[v.sector]+22);
                if(v.lostUnits>0)NeedSupply(state,v.lostGoods,v.goal,1);
            }
            long hull=0;
            foreach(var item in v.Plan.parts)hull+=(long)ticker[item.good]*item.count;
            ledger.lostAssets+=hull;
            ledger.losses[v.Plan.energy]+=v.fuel;
            v.fuel=0;v.spentRange=0;
            for(int g=0;g<Count;g++){ledger.losses[g]+=v.fittings[g];v.fittings[g]=0;}
            int officer=v.captain,city=HomeCity(v.sector);
            if(officer>=0)
            {
                var pilot=people[officer];
                pilot.job=pilot.employee==0?Profession.Local:Profession.Recruit;
                pilot.ship=pilot.post=-1;
                pilot.station=city;pilot.plan=Intention.Rest;
                pilot.carefulUntil=tick+Day*7;pilot.hitSector=v.sector;pilot.fatigue=87;
                pilot.Remember("Эвакуация с "+v.CallSign+" · "+Atlas.Names[v.sector]);
                if(pilot.employee!=0)Staff(officer).morale=Math.Max(0,Staff(officer).morale-17);
            }
            ClearWatch(v);
            v.destroyedAt=tick;v.lostTo=(int)reason+1;
            v.health=0;v.captain=-1;v.task=Activity.Wreck;v.campaign=v.raid=0;
            v.goal=v.dock=v.pickup=v.field=-1;v.rendezvous=v.rail=v.sweep=v.runFor=v.stage=0;v.riding=false;
            v.route=new Itinerary();v.berth=0;
            ledger.retirements++;ledger.wrecks++;
            Detach(v);
            string lost=v.lostUnits>0?" Потеряно · "+Name[v.lostGoods]+" × "+v.lostUnits+" ("+cargoValue+" кр.).":"";
            string headline=v.CallSign+" · "+v.Plan.name+" · "+description+" в секторе «"+Atlas.Names[v.sector]+"»."+lost;
            News(headline,v.sector,city,officer,4);
            if(civilian || v.owner==Player || reason==LossCause.Strike)
                Note(LandmarkEvent.Sinking,v.owner==Player?-1:v.owner,war!=null?war.Other(v.owner):-1,v.sector,headline,
                    war?.id??0,v.id,false);
        }

        void HitHull(Vessel v,int hit,War war,LossCause cause)
        {
            if(!v.Active || v.id==personalShip || hit<=0)return;
            v.damageTaken+=Math.Min(v.health,hit);
            v.health=Math.Max(0,v.health-hit);
            if(v.health==0)LoseHull(v,war,cause);
        }

        void VerifyDamage()
        {
            Require(ledger.casualties.Length==7 && ledger.cargoDestroyed.Length==Count &&
                ledger.storesDestroyed.Length==Count && ledger.wrecks==ledger.civilians+ledger.combatLosses+ledger.patrolLosses,
                "loss accounting");
            int dead=0,freight=0;
            foreach(int n in ledger.casualties){Require(n>=0,"ship losses");dead+=n;}
            foreach(int n in ledger.cargoDestroyed){Require(n>=0,"cargo losses");freight+=n;}
            Require(dead==ledger.wrecks && freight==ledger.goodsLost && ledger.ruins>=ledger.rebuilt,"wrecks by role");
            for(int g=0;g<Count;g++)Require(ledger.cargoDestroyed[g]+ledger.storesDestroyed[g]<=ledger.losses[g],
                "lost freight is not salvage");
            int burnt=0;
            foreach(var s in sites)
            {
                Require(s.integrity>=0 && s.integrity<=100 && s.Ruin==(s.integrity==0) &&
                    (!s.Ruin || !s.Building && s.kind!=Site.City) && (s.Ruin || !s.rebuilding),"station damage");
                if(s.Ruin)burnt++;
            }
            Require(burnt==ledger.ruins-ledger.rebuilt,"restored sites");
            foreach(var v in ships)
            {
                Require(v.funded>=0 && v.funded<=v.pay+(v.task==Activity.ToPickup?v.cost:0) &&
                    (!v.Active || v.health>0 && v.health<=100),"hull and freight financing");
                if(v.raid>0)Require(v.campaign>0 && v.raid<=raiders.Count && raiders[v.raid-1].war==v.campaign,"strike wing");
                if(v.destroyedAt>0)Require(!v.Active && v.health==0 && v.goods<0 && v.passenger<0 && v.fuel==0 &&
                    v.wing==0 && v.escorted==0 && v.runFor==0 && v.raid==0 && v.group==0 && v.captain<0,"orphan wreck");
            }
        }
    }
}
