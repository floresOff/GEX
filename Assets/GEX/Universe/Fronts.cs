using System;
using System.Collections.Generic;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        bool Mobilized(Station site)
        {
            var war=CurrentWar(site.owner);
            return war!=null && war.Depot(site.owner)==site.id;
        }
        static int CombatPower(Vessel ship)
        {
            int[] parts=ship.fittings;
            int force=5+parts[Gun]*4+parts[Turret]*5+parts[Shield]*2+Math.Min(parts[Launcher],parts[Missile])*6;
            return force*(45+ship.health)/145;
        }

        bool MilitaryOrder(Vessel v,Person p)
        {
            var w=CurrentWar(v.owner);
            if(w==null || v.hold || v.health<52 || v.Fill<29 || v.restrictSector>=0)return false;
            int available=nations[v.owner].strengthByRole[(int)Duty.Escort];
            int limit=Math.Min(7,Math.Max(1,available*2/3));
            foreach(var other in ActiveShips)if(other.owner==v.owner && other.campaign==w.id)limit--;
            if(limit<=0 || p.fatigue>74 || Roll(115)>61+p.courage/2)return false;
            var baseSite=sites[w.Depot(v.owner)];
            if(baseSite.Free(Metal)<1 || baseSite.Free(Cell)<2 || baseSite.Free(Food)<1 || baseSite.paused)return false;
            v.campaign=w.id;v.goal=baseSite.id;v.task=Activity.Mobilize;
            p.plan=Intention.Security;
            p.Remember("Сбор · "+baseSite.name+". Задача · "+w.Name);
            return true;
        }

        void SupplySortie(Vessel v,Person p)
        {
            var w=wars[v.campaign-1];
            var depot=sites[v.dock];
            if(!w.Active || depot.paused || depot.Free(Cell)<2 || depot.Free(Metal)<1 || depot.Free(Food)<1)
            {
                v.campaign=0;Finish(v);return;
            }
            FillAt(depot,v,int.MaxValue,out int bill);
            int missile=0;
            foreach(var part in v.Plan.parts)
                if(part.good==Missile)missile=Math.Min(depot.Free(Missile),part.count-v.fittings[Missile]);
            v.fittings[Missile]+=missile;
            depot.stock[Missile]-=missile;
            if(missile>0)ledger.rearm+=missile;
            depot.stock[Cell]-=2;depot.stock[Metal]--;depot.stock[Food]--;
            ledger.used[Cell]+=2;ledger.used[Metal]++;ledger.used[Food]++;
            w.supplies+=4;
            int cost=2*ticker[Cell]+ticker[Metal]+ticker[Food]+missile*ticker[Missile]+bill;
            nations[v.owner].militarySpend+=cost;
            if(v.owner==w.attacker){w.sortiesA++;w.costA+=cost;}else {w.sortiesB++;w.costB+=cost;}
            v.task=Activity.Deploy;v.goal=w.sector;v.wait=2;
            p.Remember("Вылет · "+Atlas.Names[w.sector]+" · "+w.Name);
            ledger.deploymentsToFront++;
        }

        void Withdraw(Vessel v)
        {
            var w=wars[v.campaign-1];
            v.campaign=0;v.task=Activity.Returning;v.goal=w.Depot(v.owner);v.tourEnd=0;
            v.wait=0;v.riding=false;v.rail=0;v.route.waypoint=0;
            if(v.health<50)people[v.captain].Remember("Уход на ремонт · корпус "+v.health+"%");
            PayCaptain(v,26);
        }

        // Permanent hull losses remove every fitting and the remaining fuel from inventory.
        // The pilot returns to the local population via an escape pod.
        void CombatLoss(War w,Vessel v)
        {
            var pilot=people[v.captain];
            if(v.owner==w.attacker)w.lossesA++;else w.lossesB++;
            var state=nations[v.owner];
            state.fatigue=Math.Min(110,state.fatigue+5);
            state.unitsLost++;
            ledger.losses[v.Plan.energy]+=v.fuel;
            v.fuel=0;v.spentRange=0;
            for(int g=0;g<Count;g++)
            {
                ledger.losses[g]+=v.fittings[g];v.fittings[g]=0;
            }
            pilot.job=Profession.Local;pilot.ship=-1;pilot.post=-1;
            pilot.station=HomeCity(v.sector);pilot.plan=Intention.Rest;
            pilot.carefulUntil=tick+Day*7;pilot.hitSector=v.sector;pilot.fatigue=87;
            pilot.Remember("Эвакуация с "+v.CallSign+" · "+Atlas.Names[v.sector]);
            v.health=0;v.captain=-1;v.task=Activity.Wreck;v.campaign=0;v.goal=v.dock=-1;
            v.route=new Itinerary();v.berth=0;
            ledger.retirements++;ledger.wrecks++;
            News(v.CallSign+" · корабль потерян. "+pilot.name+" эвакуирован.",v.sector,pilot.station,pilot.id,4);
        }

        [NonSerialized] List<Vessel> attackers,defenders;
        static int GroupPower(List<Vessel> flight)
        {
            int power=0;
            foreach(var v in flight)power+=CombatPower(v);
            return power;
        }

        void Volley(War w,List<Vessel> side,List<Vessel> opposing)
        {
            // Damage is applied to both flights before resolving losses.
            int focus=Roll(opposing.Count);
            foreach(var v in side)
            {
                var pilot=people[v.captain];
                var target=opposing[Roll(100)<pilot.skill/2?focus:Roll(opposing.Count)];
                int missile=v.fittings[Missile]>0 && v.fittings[Launcher]>0?1:0;
                if(missile==1)
                {
                    v.fittings[Missile]--;ledger.used[Missile]++;w.ammunition++;
                }
                int fire=3+v.fittings[Gun]+v.fittings[Turret]+missile*6;
                if(Roll(100)>55+pilot.skill/3)continue;
                int hit=Math.Max(2,fire+Roll(7)-target.fittings[Shield]*2);
                target.damageTaken+=Math.Min(target.health,hit);
                target.health=Math.Max(0,target.health-hit);
                v.lastShot=tick;v.shotAt=target.id+1;
                pilot.Remember("Стычка с "+target.CallSign+" · "+Atlas.Names[w.sector]);
            }
        }

        void Battle(War w)
        {
            if(!w.Active)return;
            int a=w.attacker,b=w.defender,s=w.sector;
            var pair=Pair(a,b);
            attackers??=new List<Vessel>();defenders??=new List<Vessel>();
            attackers.Clear();defenders.Clear();
            foreach(var v in ActiveShips)
            {
                if(v.campaign!=w.id || v.task!=Activity.Defend || v.sector!=s || v.fuel<=0)continue;
                if(v.owner==a)attackers.Add(v);
                if(v.owner==b)defenders.Add(v);
                Burn(v,850);
                var p=people[v.captain];
                p.fatigue=Math.Min(100,p.fatigue+3);
            }
            w.strengthA=GroupPower(attackers);w.strengthB=GroupPower(defenders);
            w.peakA=Math.Max(w.strengthA,w.peakA);w.peakB=Math.Max(w.strengthB,w.peakB);
            if(attackers.Count>0 && defenders.Count>0)
            {
                ledger.battles++;
                if(w.firstShot==0)w.firstShot=tick;
                w.lastClash=tick;
                Volley(w,attackers,defenders);
                Volley(w,defenders,attackers);
                foreach(var v in attackers)if(v.health<=0)CombatLoss(w,v);
                foreach(var v in defenders)if(v.health<=0)CombatLoss(w,v);
                danger[s]=Math.Min(90,danger[s]+4);
            }
            int force=w.strengthA+w.strengthB;
            if(force>0)
            {
                w.stalled=0;
                int change=16*(w.strengthA-w.strengthB)/force;
                if(w.strengthA>w.strengthB)w.tollA++;else if(w.strengthA<w.strengthB)w.tollB++;
                w.balance=Clamp(w.balance+change,-1000,1000);
            }
            else w.stalled++;
            int duration=tick-w.start;
            if(duration<Day*3)return;
            if(w.balance>=1000){EndWar(w,Settlement.Success,"Флот закрепился у переходов.");return;}
            if(w.balance<=-1000){EndWar(w,Settlement.Repelled,"Нападающие потеряли подходы к узлу.");return;}
            if(pair.lastTalks>=w.start && Math.Abs(w.balance)<825)
            {
                EndWar(w,Settlement.Negotiated,"Стороны приняли посредничество пилота.");return;
            }
            bool exhaustedA=nations[a].fatigue>=72 || nations[a].readiness<8 || Available(a)<49000;
            bool exhaustedB=nations[b].fatigue>=72 || nations[b].readiness<8 || Available(b)<49000;
            if(duration>=Day*7 && exhaustedA!=exhaustedB)
            {
                if(exhaustedA && w.balance<=0)
                { EndWar(w,Settlement.Repelled,"Истощены резервы наступления.");return; }
                if(exhaustedB && w.balance>0)
                { EndWar(w,Settlement.Success,"У обороняющихся закончились резервы.");return; }
            }
            if(duration>=Day*38 || w.stalled>=Day*3/30 || exhaustedA && exhaustedB)
                EndWar(w,Settlement.Stalemate,w.stalled>=60?"Нет снабжения на фронте.":"Обе стороны согласились на прекращение огня.");
        }

        void ResolveFronts()
        {
            foreach(var state in nations)
            {
                var w=CurrentWar(state.id);
                if(w!=null && w.attacker==state.id)Battle(w);
            }
        }
    }
}
