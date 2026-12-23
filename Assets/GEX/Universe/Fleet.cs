using System;
using System.Collections.Generic;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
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
            if(v.task==Activity.ToField || v.task==Activity.Extract)
            {
                var field=fields[v.field]; sector=field.sector; return field.pos;
            }
            int destination=v.task==Activity.ToPickup || v.task==Activity.Embark ? v.pickup : v.goal;
            if(destination<0) { sector=v.sector; return v.pos; }
            var site=sites[destination]; sector=site.sector;
            return Berth(v,site);
        }

        static Place Berth(Vessel v,Station site)
        {
            double a=v.id*2.39996323;
            float radius=site.id<Atlas.Count ? 215 : 151;
            return site.pos+new Place((float)Math.Sin(a)*radius,23*(v.id%5-2),(float)Math.Cos(a)*radius);
        }

        // Move along a tangent for one leg when a straight segment would cut through
        // a station. The simulation owns the detour, so the map and cockpit stay in sync.
        bool Detour(Vessel v,Place forward,float meters,int speed)
        {
            float nearest=Math.Min(meters,speed+185);
            Place away=default,radial=default;
            float clearance=0;
            foreach(var s in LocalStations(v.sector))
            {
                var offset=s.pos-v.pos;
                float ahead=Place.Dot(offset,forward);
                if(ahead<=0 || ahead>=nearest)continue;
                var side=forward*ahead-offset;
                float limit=(s.id<Atlas.Count ? 152 : 101)+(v.Plan.size=="XL"?35:v.Plan.size=="L"?21:10);
                if(Place.Dot(side,side)>=limit*limit)continue;
                nearest=ahead; clearance=limit; away=side; radial=offset;
            }
            if(clearance==0)return false;
            float r=radial.Length;
            var toward=radial.Unit;
            var lateral=away-toward*Place.Dot(away,toward);
            if(Place.Dot(lateral,lateral)<.0001f)
            {
                var basis=Math.Abs(toward.y)<.9f ? new Place(0,1,0) : new Place(1,0,0);
                lateral=basis-toward*Place.Dot(basis,toward);
            }
            float sin=Math.Min(1,clearance/Math.Max(1,r));
            float cos=(float)Math.Sqrt(Math.Max(0,1-sin*sin));
            var dir=toward*cos+lateral.Unit*sin;
            // Do not overshoot a nearby berth when a fast liner is rounding a dock.
            float step=Math.Min(speed,Math.Min(r*cos+clearance*.67f,Math.Max(20,meters*.84f)));
            v.facing=dir; v.pos+=dir*step;
            v.miles+=(int)step;
            return true;
        }

        bool Move(Vessel v,Person p)
        {
            var point=Aim(v,out int sector);
            bool jump=sector!=v.sector;
            int next=Atlas.Step(v.sector,sector);
            if(jump) point=Atlas.Gate(v.sector,next);
            var delta=point-v.pos;
            float meters=delta.Length;
            int speed=Math.Max(35,v.Plan.speed*(80+p.skill/3)/100);
            if(v.health<50) speed=speed*2/3;
            if(v.sector==storm) speed=speed*3/4;
            if(v.fuel==0)speed=Math.Min(speed,48);
            v.dock=-1;
            if(meters>1 && Detour(v,delta.Unit,meters,speed)) return false;
            v.miles+=(int)Math.Min(meters,speed);
            if(meters>.001f) v.facing=delta.Unit;
            if(meters>speed)
            {
                v.pos+=v.facing*speed;
                return false;
            }
            v.pos=point;
            if(!jump) return true;
            v.pos=v.last=Atlas.Gate(next,v.sector)*.975f;
            v.sector=next;
            v.launches++;
            p.fatigue=Math.Min(100,p.fatigue+2);
            Incident(v,p);
            return false;
        }

        bool FindWork(Vessel v,Person p)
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
                        if(!s.Building || s.builder>=0 || s.paused || !Allowed(s.owner,v.owner,Kit)) continue;
                        if(v.owner==Player && s.owner!=Player) continue;
                        int score=(s.owner==v.owner ? 5 : 0)-Atlas.Distance(v.sector,s.sector);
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
                    int target=v.restrictSector;
                    if(target<0)
                    {
                        int high=int.MinValue;
                        for(int i=0;i<Atlas.Count;i++)
                        {
                            if(!Allowed(Atlas.Rulers[i],v.owner,Gun)) continue;
                            int score=danger[i]-protection[i]-5*Atlas.Distance(v.sector,i)+Roll(25);
                            if(Atlas.Rulers[i]==v.owner) score+=14;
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

        bool Retire(Vessel v,Person p)
        {
            if(v.owner==Player || v.dock<0 || tick<v.retireAt) return false;
            int minimum=v.Plan.duty switch { Duty.Trade=>sites.Count-Atlas.Count*2,
                Duty.Oil=>16, Duty.Ore=>Atlas.Count*2, Duty.Gas=>Atlas.Count, Duty.Build=>Atlas.Count/2,
                Duty.Transport=>Atlas.Count, _=>Atlas.Count+Atlas.Nations };
            int fleet=0;
            foreach(var other in ships)
                if(other.Active && other.owner!=Player && other.Plan.duty==v.Plan.duty) fleet++;
            if(fleet<=minimum) { v.retireAt=tick+Day; return false; }
            var depot=sites[v.dock];
            if(depot.Building || depot.owner==Player) { v.retireAt=tick+30; return false; }
            // Recover usable modules in a port. Spent components stay on the loss account.
            DrainAtRetirement(v,depot);
            for(int g=Engine;g<=Probe;g++)
            {
                int recovered=depot.kind==Site.Port ? Math.Min(OpenDemand(depot,g),v.fittings[g]/2) : 0;
                depot.stock[g]+=recovered;
                ledger.losses[g]+=v.fittings[g]-recovered; v.fittings[g]=0;
            }
            p.job=Profession.Local; p.ship=-1; p.station=HomeCity(v.sector);
            p.plan=Intention.Rest; p.fatigue=18;
            p.Remember("Вывод из эксплуатации · "+v.CallSign);
            v.captain=-1; v.task=Activity.Wreck;
            ledger.retirements++;
            News(v.CallSign+" · завершена служба",v.sector,v.dock,p.id,2);
            return true;
        }

        void Fleet(Vessel v)
        {
            if(v.id==personalShip || !v.Active) return;
            v.last=v.pos;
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
                    if(Retire(v,p)) return;
                    if(SeekFuel(v,p))return;
                    if(v.health<50 && v.dock>=0) { v.task=Activity.Refitting; return; }
                    if(p.fatigue>74 && p.fatigue+Roll(30)>94)
                    {
                        v.wait=16+p.fatigue/3; p.fatigue=8; p.plan=Intention.Rest;
                        return;
                    }
                    v.task=Activity.Idle;
                    if(!FindWork(v,p))
                    {
                        p.plan=Intention.Study; v.wait=8+Roll(13);
                        if(v.dock<0) { v.goal=v.sector; v.task=Activity.Returning; }
                    }
                    return;
                case Activity.Refitting:
                    Repair(v);
                    return;
                case Activity.Extract: Dig(v); return;
                case Activity.Assemble: return;
            }
            int before=v.sector;
            bool reached=Move(v,p);
            if(before==v.sector)Burn(v,(v.pos-v.last).Length);
            if(!reached)return;
            v.dock=v.task==Activity.ToPickup || v.task==Activity.Embark ? v.pickup : v.goal;
            switch(v.task)
            {
                case Activity.ToPickup: Collect(v); break;
                case Activity.ToField: v.dock=-1; v.task=Activity.Extract; break;
                case Activity.Deliver: Unload(v); break;
                case Activity.ToBuild: v.task=Activity.Assemble; break;
                case Activity.Embark: Embark(v); break;
                case Activity.Ferry: Arrive(v); break;
                case Activity.Patrol:
                    int strength=3+v.fittings[Gun]+v.fittings[Turret]+p.skill/20;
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
            v.task=v.hold ? Activity.Standby : Activity.Idle; v.goal=v.pickup=v.field=-1;
            v.goods=-1; v.quantity=v.pay=v.cost=v.load=0;
            v.wait=2+Roll(4);
            var p=people[v.captain];
            v.trips++; p.jobs++; p.fatigue=Math.Min(100,p.fatigue+4+Roll(8));
            if(p.jobs%(7-p.ambition/25)==0 && p.skill<100) p.skill++;
        }

        public bool Assign(int shipId,bool hold,int sector=-1,int good=-1)
        {
            if(shipId<0 || shipId>=ships.Count || shipId==personalShip || sector>=Atlas.Count || sector< -1 ||
                good>=Count || good< -1) return Say("Неверное назначение");
            var v=ships[shipId];
            if(v.owner!=Player || !v.Active) return Say("Недоступный корабль");
            if(!hold && v.captain<0) return Say("Назначь капитана");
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
            if(next.owner!=Player || next.dock!=dock || !next.Active ||
                (next.task!=Activity.Standby && next.task!=Activity.Idle)) return Say("Оба корабля должны стоять у одного причала");
            if(next.Plan.space<Space(cargo)) return Say("Трюм второго корабля слишком мал");
            var old=Flagship;
            if(next.captain>=0)
            {
                var officer=people[next.captain];
                next.captain=-1;
                SignOn(old,officer);
            }
            old.hold=true; old.task=Activity.Standby; old.rendezvous=next.rendezvous=0;
            var berth=Berth(old,sites[dock]);
            if((berth-old.pos).Length<80) berth=sites[dock].pos*2-berth;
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
