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
            int prospect=Momentum(w,v.owner);
            int adjustment=prospect<265 && w.attacker==v.owner?-1:prospect>670 || w.defender==v.owner && prospect<240?1:0;
            int limit=Math.Min(7,Math.Max(1,available*2/3+adjustment));
            foreach(var other in ActiveShips)if(other.owner==v.owner && other.campaign==w.id)limit--;
            if(limit<=0 || p.fatigue>74 || Roll(115)>61+p.courage/2)return false;
            var baseSite=sites[w.Depot(v.owner)];
            if(baseSite.Free(Metal)<1 || baseSite.Free(Cell)<2 || baseSite.Free(Food)<1 || baseSite.paused)return false;
            v.campaign=w.id;v.goal=baseSite.id;v.task=Activity.Mobilize;
            v.raid=AllocateWing(w,v,available);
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
                v.campaign=v.raid=0;Finish(v);return;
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
            if(v.raid>0 && raiders[v.raid-1].end!=0)v.raid=0;
            v.task=Activity.Deploy;v.goal=v.raid==0?w.sector:raiders[v.raid-1].site;v.wait=2;
            p.Remember(v.raid==0?"Вылет · "+Atlas.Names[w.sector]+" · "+w.Name:OperationName(v));
            ledger.deploymentsToFront++;
        }

        void Withdraw(Vessel v)
        {
            var w=wars[v.campaign-1];
            v.campaign=v.raid=0;v.task=Activity.Returning;v.goal=w.Depot(v.owner);v.tourEnd=0;
            v.wait=0;v.riding=false;v.rail=0;v.route.waypoint=0;
            if(v.health<50)people[v.captain].Remember("Уход на ремонт · корпус "+v.health+"%");
            PayCaptain(v,26);
        }

        void CombatLoss(War w,Vessel v)=>LoseHull(v,w,LossCause.Battle);

        [NonSerialized] List<Vessel> attackers,defenders;
        static int GroupPower(List<Vessel> flight)
        {
            int power=0;
            foreach(var v in flight)if(v.Active)power+=CombatPower(v);
            return power;
        }

        void Volley(War w,List<Vessel> side,List<Vessel> opposing)
        {
            // Damage is applied to both flights before resolving losses.
            int focus=Roll(opposing.Count);
            foreach(var v in side)
            {
                var pilot=people[v.captain];
                int index=Roll(100)<pilot.skill/2?focus:Roll(opposing.Count);
                var target=FireControl(v,opposing,side.Count,focus,index);
                if(target==null)break;
                ObserveShot(v,target,side.Count,opposing.Count);
                int missile=v.fittings[Missile]>0 && v.fittings[Launcher]>0?1:0;
                if(missile==1)
                {
                    v.fittings[Missile]--;ledger.used[Missile]++;w.ammunition++;
                }
                int fire=3+v.fittings[Gun]+v.fittings[Turret]+missile*6;
                if(Roll(100)>55+pilot.skill/3){Record(shot,Forecast.Battle,false);continue;}
                int hit=Math.Max(2,fire+Roll(7)-target.fittings[Shield]*2);
                Record(shot,Forecast.Battle,target.health>0 && (hit>=7 || hit>=target.health));
                target.damageTaken+=Math.Min(target.health,hit);
                target.health=Math.Max(0,target.health-hit);
                v.lastShot=tick;v.shotAt=target.id+1;
                pilot.Remember("Стычка с "+target.CallSign+" · "+Atlas.Names[w.sector]);
            }
        }

        void Battle(War w)
        {
            if(!w.Active)return;
            WarOutlook(w,false);
            int a=w.attacker,b=w.defender,s=w.sector;
            var pair=Pair(a,b);
            attackers??=new List<Vessel>();defenders??=new List<Vessel>();
            attackers.Clear();defenders.Clear();
            foreach(var v in ActiveShips)
            {
                if(v.campaign!=w.id || v.raid!=0 || v.task!=Activity.Defend || v.sector!=s || v.fuel<=0)continue;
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
            ConsiderTruce(w);
            if(!w.Active)return;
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
                if(w!=null && w.attacker==state.id){AdvanceRaids(w);Battle(w);}
            }
        }
    }
}
