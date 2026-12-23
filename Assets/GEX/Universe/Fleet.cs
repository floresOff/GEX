using System;
using System.Collections.Generic;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        // Retired hulls retain their original IDs for history. A new ordered snapshot
        // is built only when the roster changes, never during an existing enumeration.
        [NonSerialized] List<Vessel> activeRoster;
        [NonSerialized] int rosterSize,rosterRetired;
        public List<Vessel> ActiveShips
        {
            get
            {
                if(activeRoster!=null && rosterSize==ships.Count && ledger.retirements==rosterRetired)return activeRoster;
                var list=new List<Vessel>(Math.Max(1,ships.Count-ledger.retirements));
                foreach(var v in ships)if(v.Active)list.Add(v);
                rosterRetired=ledger.retirements;rosterSize=ships.Count;
                return activeRoster=list;
            }
        }
        [NonSerialized] List<Station>[] bySector;
        [NonSerialized] int cachedCount;

        public List<Station> LocalStations(int sector)
        {
            if(bySector==null || cachedCount!=sites.Count)
            {
                bySector=new List<Station>[Atlas.Count];
                for(int s=0;s<Atlas.Count;s++)bySector[s]=new List<Station>();
                foreach(var station in sites)bySector[station.sector].Add(station);
                cachedCount=sites.Count;
            }
            return bySector[sector];
        }

        public Place Aim(Vessel v,out int sector)
        {
            if(Seeding(v))
            {
                sector=v.watchTo;
                return v.task==Activity.Geoscan?bands[v.prospect].center:Marker(v.watchTo,v.watchFrom);
            }
            if(v.task==Activity.Escort)
            {
                var leader=ships[v.escorted-1];sector=leader.sector;return FormationPoint(leader);
            }
            if(v.task==Activity.Scout)
            {
                var band=bands[v.prospect];sector=band.sector;return band.center;
            }
            if(v.task==Activity.ToField || v.task==Activity.Extract)
            {
                var field=fields[v.field]; sector=field.sector;
                return v.berth==-v.field-1?v.anchor:field.pos;
            }
            int destination=v.task==Activity.ToPickup || v.task==Activity.Embark ? v.pickup : v.goal;
            if(destination<0) { sector=v.sector; return v.pos; }
            var site=sites[destination]; sector=site.sector;
            return v.berth==destination+1?v.anchor:site.pos;
        }

        bool Move(Vessel v,Person p)
        {
            var destination=Aim(v,out int sector);
            int target=v.task==Activity.Scout || v.task==Activity.Geoscan?-fields.Count-v.prospect-1:
                Seeding(v)?-fields.Count-bands.Count-v.watchTo*Atlas.Count-v.watchFrom-1:TargetBerth(v);
            if(target==0)return true;
            NavigateLeg(v,target,sector,destination);
            if(v.wing!=0 && !FormUp(v,sector,destination,target))return false;
            v.dock=-1;
            int speed=Cruise(v,p);
            if(v.wing!=0)
            {
                var guard=ships[v.wing-1];
                speed=Math.Min(speed,Math.Min(225,Cruise(guard,people[guard.captain])));
            }
            if(sector!=v.sector)
            {
                v.berth=0;
                int next=v.route.Next;
                if(v.route.Express)FollowStream(v,p,speed);
                else if(Approach(v,GatePoint(v,v.sector,next,false),speed,true))
                    EnterNext(v,p,GatePoint(v,next,v.sector,true),false);
                if(v.wing!=0)FollowLeader(v);
                return false;
            }
            if(Seeding(v))
            {
                v.berth=0;
                if(Length2(v.pos-destination)<=115*115){v.pace=0;return true;}
                return Approach(v,destination,speed);
            }
            if(v.task==Activity.Scout)
            {
                v.berth=0;
                if(Length2(v.pos-destination)<=390*390){v.pace=0;return true;}
                return Approach(v,destination,speed);
            }
            var center=target<0?fields[-target-1].pos:sites[target-1].pos;
            bool docked=Approach(v,Rendezvous(v,target,center),speed);
            if(v.wing!=0)FollowLeader(v);
            return docked;
        }

        bool MatchDuty(Vessel v,Person p)
        {
            if(v.fittings[Engine]==0) return false;
            switch(v.Plan.duty)
            {
                case Duty.Trade: return Freight(v,p);
                case Duty.Ore: case Duty.Gas: case Duty.Oil: return Extraction(v,p);
                case Duty.Transport: return Board(v,p);
                case Duty.Build:
                    Station choice=null;
                    int best=int.MinValue;
                    foreach(var s in sites)
                    {
                        if(!(s.Building || s.rebuilding) || s.builder>=0 || s.paused || !Allowed(s.owner,v.owner,Kit)) continue;
                        if(v.owner==Player && (s.owner!=Player || !CanDeliver(s,v) || !ServesOrder(v,s))) continue;
                        int score=(s.owner==v.owner ? 5 : 0)+(s.rebuilding?9:0)-Atlas.Distance(v.sector,s.sector);
                        score=score*10+(VoyageChance(v,v.sector,s.sector,Activity.ToBuild)-700)/42;
                        if(score>best) { best=score; choice=s; }
                    }
                    if(choice==null)
                    {
                        // Builders also keep construction yards supplied between commissions.
                        return Freight(v,p);
                    }
                    v.goal=choice.id; choice.builder=v.id;
                    v.task=Activity.ToBuild; p.plan=Intention.Career;
                    return true;
                case Duty.Escort:
                    if(v.owner!=Player && ReconOrder(v,p))return true;
                    if(MilitaryOrder(v,p))return true;
                    int target=PatrolArea(v);
                    if(target<0)
                    {
                        int high=int.MinValue;
                        for(int i=0;i<Atlas.Count;i++)
                        {
                            if(!Allowed(rulers[i],v.owner,Gun)) continue;
                            int score=danger[i]-protection[i]-5*Atlas.Distance(v.sector,i)+Roll(25);
                            if(rulers[i]==v.owner)score+=14;
                            if(networks[v.owner].avoid[i]>tick)score+=32;
                            score+=(VoyageChance(v,v.sector,i,Activity.Patrol)-700)/47;
                            if(score>high) { high=score; target=i; }
                        }
                    }
                    if(target<0) return false;
                    v.goal=v.sector==target && v.dock==target ? HomeCity(target) : target;
                    v.task=Activity.Patrol; p.plan=Intention.Security;
                    return true;
                default: return false;
            }
        }

        void Fleet(Vessel v)
        {
            if(v.id==personalShip || !v.Active || v.task==Activity.Escort || v.movedAt==tick) return;
            v.movedAt=tick;
            if(v.captain<0)
            {
                if(v.owner!=Player && tick%60==v.id%60)
                {
                    int available=Candidate(v.sector,Profession.Captain);
                    if(available>=0) SignOn(v,people[available]);
                }
                return;
            }
            var p=people[v.captain];
            if(v.campaign>0 && (!wars[v.campaign-1].Active || v.raid!=0 && raiders[v.raid-1].end!=0 ||
                v.task==Activity.Defend && (v.health<42 || v.Fill<16 || tick>=v.tourEnd)))
                Withdraw(v);
            if(v.wait>0) { v.wait--; return; }
            switch(v.task)
            {
                case Activity.Idle:
                case Activity.Standby:
                    if(v.rendezvous>0)
                    {
                        if(v.dock!=v.rendezvous-1)
                        {
                            v.goal=v.rendezvous-1;
                            v.task=Activity.Returning; p.plan=Intention.Travel;
                            return;
                        }
                        v.rendezvous=0;
                        News(v.CallSign+" · у причала "+sites[v.dock].name,v.sector,v.dock,p.id,2);
                    }
                    if(v.hold) { v.task=Activity.Standby; return; }
                    if(v.Fill<=20 && SeekFuel(v,p))return;
                    if(ScheduleService(v,p))return;
                    if(v.Fill>20 && SeekFuel(v,p))return;
                    if(p.fatigue>74 && p.fatigue+Roll(30)>94)
                    {
                        v.wait=16+p.fatigue/3; p.fatigue=8; p.plan=Intention.Rest;
                        return;
                    }
                    v.task=Activity.Idle;
                    if(!FindWork(v,p))
                    {
                        bool passengerLine=v.Plan.duty==Duty.Transport;
                        p.plan=passengerLine?Intention.Travel:Intention.Study;
                        v.wait=passengerLine?14+Roll(14):8+Roll(13);
                        if(v.dock<0) { v.goal=v.sector; v.task=Activity.Returning; }
                    }
                    else ObserveTrip(v);
                    return;
                case Activity.Refitting:
                    // Resuming an older save that was waiting for a repair crew.
                    v.task=Activity.Idle;
                    ScheduleService(v,p);
                    return;
                case Activity.Defend: return;
                case Activity.Extract: Dig(v); return;
                case Activity.Assemble: return;
            }
            if(!Move(v,p))return;
            v.dock=v.task==Activity.ToPickup || v.task==Activity.Embark ? v.pickup : v.goal;
            switch(v.task)
            {
                case Activity.Service:
                case Activity.Decommission:
                    CompleteService(v,p);break;
                case Activity.KitOut: FetchGear(v,p);break;
                case Activity.Relay: case Activity.Minefield: case Activity.Geoscan: DeployGear(v,p);break;
                case Activity.Mobilize: SupplySortie(v,p);break;
                case Activity.Deploy:
                    v.dock=-1;v.task=Activity.Defend;v.tourEnd=tick+115+Roll(125);
                    p.Remember(v.raid==0?"Позиция у переходов · "+Atlas.Names[v.sector]:OperationName(v));
                    break;
                case Activity.Scout: SurveyArrival(v,p);break;
                case Activity.ToPickup: Collect(v); break;
                case Activity.ToField: v.dock=-1; v.task=Activity.Extract; break;
                case Activity.Deliver: Unload(v); break;
                case Activity.ToBuild: v.task=Activity.Assemble; break;
                case Activity.Embark: Embark(v); break;
                case Activity.Ferry: Arrive(v); break;
                case Activity.Patrol:
                    Sweep(v,p);
                    int strength=3+v.fittings[Gun]+v.fittings[Turret]+Proficiency(p,Discipline.Command)/20;
                    protection[v.sector]=Math.Min(54,protection[v.sector]+strength);
                    if(danger[v.sector]>12) danger[v.sector]--;
                    p.Remember("Патруль · "+Atlas.Names[v.sector]);
                    PayCaptain(v,12);
                    Finish(v); v.wait+=9;
                    break;
                case Activity.Refuel:
                    FillAt(sites[v.dock],v,int.MaxValue,out _);
                    v.task=Activity.Idle;v.goal=-1;v.wait=3;
                    break;
                case Activity.Returning: Finish(v); break;
            }
        }

        void Finish(Vessel v)
        {
            CloseTrip(v,true);
            if(v.runFor!=0)EndRun(v);
            if(v.wing!=0)ReleaseWing(v,true);
            v.task=v.hold ? Activity.Standby : Activity.Idle; v.goal=v.pickup=v.field=-1;
            v.goods=-1; v.quantity=v.pay=v.cost=v.load=0;
            v.wait=2+Roll(4);
            var p=people[v.captain];
            v.trips++; p.jobs++; p.fatigue=Math.Min(100,p.fatigue+4+Roll(8));
            if(v.owner==Player)LogDuty(v,p);
            if(p.jobs%(7-p.ambition/25)==0 && p.skill<100) p.skill++;
        }

        public bool Assign(int shipId,bool hold,int sector=-1,int good=-1)
        {
            if(shipId<0 || shipId>=ships.Count || shipId==personalShip || sector>=Atlas.Count || sector< -1 ||
                good>=Count || good< -1) return Say("Неверное назначение");
            var v=ships[shipId];
            if(v.owner!=Player || !v.Active) return Say("Недоступный корабль");
            if(FlightOffice(v)>0)return Say("Сначала верни управление флотом");
            if(!hold && v.captain<0) return Say("Назначь капитана");
            if(!hold && Group(v)?.paused==true)return Say("Возобнови работу флота в разделе «Компания»");
            if(!hold && Staff(v.captain)?.leaving==true)return Say("Капитан завершает контракт");
            v.hold=hold; v.restrictSector=sector; v.restrictGood=good;
            if(!hold) v.rendezvous=0;
            if(v.task==Activity.Standby && !hold) { v.task=Activity.Idle; v.wait=0; }
            return Say(hold ? "Пауза после текущего рейса" : "Приказ получен · "+v.CallSign,true);
        }

        public bool Recall(int shipId,int destination)
        {
            if((uint)shipId>=ships.Count || shipId==personalShip || (uint)destination>=sites.Count)
                return Say("Выбери другой корабль и док");
            var v=ships[shipId];
            if(!v.Active || v.owner!=Player || v.captain<0 || v.fittings[Engine]==0)
                return Say("Для возврата нужны капитан и двигатель");
            v.hold=true;
            v.rendezvous=destination+1;
            // Do not steal goods from the consignee. Finish any paid trip and then come home.
            if(v.task==Activity.Returning && v.passenger<0) v.goal=destination;
            if(v.task==Activity.Standby || v.task==Activity.Idle)v.wait=0;
            return Say(v.CallSign+" · возврат к доку "+sites[destination].name,true);
        }

        public bool TakeHelm(int id)
        {
            if(dock<0 || id<0 || id>=ships.Count || id==personalShip) return Say("Нужен общий док");
            if(Flagship.passenger>=0)return Say("Сначала доставь пассажира в город назначения");
            var next=ships[id];
            if(FlightOffice(next)>0)return Say("Сначала верни управление флотом");
            if(ReservedPost(Profession.Captain,id)>0)return Say("К этому кораблю уже направляется капитан");
            if(next.owner!=Player || next.dock!=dock || !next.Active ||
                (next.task!=Activity.Standby && next.task!=Activity.Idle)) return Say("Оба корабля должны стоять у одного причала");
            if(next.Plan.space<Space(cargo)) return Say("Трюм второго корабля слишком мал");
            Detach(next);
            var old=Flagship;
            if(next.captain>=0)
            {
                var officer=people[next.captain];
                next.captain=-1;
                SignOn(old,officer);
            }
            old.hold=true; old.task=Activity.Standby; old.rendezvous=next.rendezvous=0;
            var berth=ChooseBerth(old,dock+1,sites[dock].pos,ships);
            if((berth-old.pos).Length<80)old.anchor=berth=sites[dock].pos*2-berth;
            next.berth=0;next.route=new Itinerary();
            var playerPosition=old.pos;
            old.last=old.pos=berth;
            next.task=Activity.Idle; next.hold=true;
            next.pos=next.last=playerPosition;
            personalShip=id;
            if(charter>0)people[charter-1].reservation=id+1;
            return Say("Управление принято · "+next.Plan.name+CharterDock(),true);
        }
    }
}
