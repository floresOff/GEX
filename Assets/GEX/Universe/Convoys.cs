using System;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        static Place FormationPoint(Vessel leader)=>leader.pos+Up*leader.formationY;

        // A captain can ask for a patrol in the departure sector. Ships already in flight
        // on a combat sortie or committed elsewhere cannot grant a second escort.
        void RequestWing(Vessel leader,Itinerary planned)
        {
            if(leader.wing!=0 || !planned.Active ||
                !(leader.task==Activity.Ferry || leader.task==Activity.Deliver && leader.load>0))return;
            int exposure=0;
            for(int i=1;i<planned.path.Length;i++)
            {
                int s=planned.path[i];
                exposure+=Threat(leader,s)-Threat(leader,s,true);
            }
            bool guarded=leader.group>0 && Orders(leader)?.policy==Conduct.Guarded;
            if(!guarded && exposure<12)return;
            var pilot=people[leader.captain];
            int value=leader.passenger>=0?34:Math.Min(40,leader.load*ticker[leader.goods]/230);
            int need=exposure*2+value+pilot.fatigue/3+(100-leader.health)/2+(pilot.carefulUntil>tick?18:0);
            if(guarded)need=Math.Max(120,need);
            if(!guarded && need<12+pilot.courage/3+Roll(38))return;
            ledger.guardRequests++;
            Vessel chosen=null;
            float best=float.MaxValue;
            foreach(var other in traffic[leader.sector])
            {
                if(other.sector!=leader.sector || other.Plan.duty!=Duty.Escort || other.captain<0 ||
                    other.campaign!=0 || other.hold || other.restrictSector>=0 || other.rendezvous>0 ||
                    other.movedAt==tick || other.health<60 || other.Fill<35 || other.Radius>16 ||
                    other.riding || other.sweep!=0 || other.wait>12 || other.task!=Activity.Idle && other.task!=Activity.Patrol ||
                    other.fittings[Engine]==0 || other.fittings[Gun]+other.fittings[Turret]==0)continue;
                if(other.owner==Player && other.group!=leader.group)continue;
                if(other.group>0 && (Group(other).paused || Orders(other)?.mode==Mandate.Patrol))continue;
                bool ally=other.owner!=leader.owner;
                if(ally && (other.owner==Player || leader.owner==Player || !Pair(other.owner,leader.owner).alliance))continue;
                var officer=people[other.captain];
                if(officer.fatigue>=72 || CurrentWar(other.owner)!=null && (ally || officer.courage>=45))continue;
                float distance=(other.pos-leader.pos).Length;
                float delay=distance/Math.Max(1,Cruise(other,officer));
                if(delay>(guarded?24:12) || delay*6>need || other.Range<distance+planned.fuel*leader.Plan.rangePerUnit+3400)continue;
                float score=delay+(ally?2:0)+officer.fatigue*.04f-officer.skill*.03f;
                if(score<best){best=score;chosen=other;}
            }
            if(chosen==null)return;
            chosen.forecast.until=0;
            chosen.runFor=chosen.stage=0; // A patrol yields its place in a finite queue to this convoy.
            chosen.task=Activity.Escort;chosen.escorted=leader.id+1;chosen.wait=0;chosen.berth=0;
            chosen.goal=chosen.dock=-1;
            chosen.route=new Itinerary();chosen.rail=chosen.blockedRail=0;
            leader.wing=chosen.id+1;leader.meeting=tick+(guarded?30:17);
            leader.formationY=leader.pos.y>=0?96:-96;
            leader.formed=false;
            people[chosen.captain].plan=Intention.Security;
        }

        // Change the relative slot when a station or parked ship occupies it. Crossing to
        // the other side still uses ordinary steering, acceleration and collision checks.
        void ClearFormation(Vessel leader,Vessel guard)
        {
            if(leader.riding || leader.sweep!=0)return;
            int sign=Math.Sign(leader.formationY);
            for(int i=0;i<6;i++)
            {
                int offset=i switch
                {
                    0=>leader.formationY,1=>sign*96,2=>-sign*96,3=>sign*160,4=>-sign*160,
                    _=>leader.pos.y>=0?160:-160
                };
                var pos=leader.pos+Up*offset;
                bool free=true;
                foreach(var s in LocalStations(leader.sector))
                {
                    float d=guard.Radius+(s.id<Atlas.Count?162:109);
                    if(Length2(pos-s.pos)<d*d){free=false;break;}
                }
                if(!free)continue;
                foreach(var v in traffic[leader.sector])
                {
                    if(v==leader || v==guard || v.sector!=leader.sector || !v.Active)continue;
                    float d=guard.Radius+v.Radius+9;
                    if(Length2(v.pos-pos)<d*d){free=false;break;}
                }
                if(!free)continue;
                leader.formationY=offset;
                return;
            }
        }

        bool FollowLeader(Vessel leader)
        {
            var guard=ships[leader.wing-1];
            if(guard.movedAt!=tick)ClearFormation(leader,guard);
            var slot=FormationPoint(leader);
            if(guard.movedAt==tick)return Length2(guard.pos-slot)<.0001f;
            guard.movedAt=tick;
            return Approach(guard,slot,Cruise(guard,people[guard.captain]),true);
        }

        bool FormUp(Vessel leader,int sector,Place destination,int target)
        {
            var guard=ships[leader.wing-1];
            bool disband=guard.Fill<9 || guard.health<40 ||
                guard.owner!=leader.owner && !Pair(guard.owner,leader.owner).alliance;
            bool waiting=Length2(guard.pos-FormationPoint(leader))>.0001f;
            if(disband || waiting && tick>=leader.meeting)
            {
                ReleaseWing(leader,false);
                if(sector!=leader.sector)
                    SetPath(leader,Plot(leader,sector,destination,false,leader.route.excluded),target);
                return true;
            }
            if(waiting)
            {
                leader.pace=0;
                FollowLeader(leader);
                return false;
            }
            leader.meeting=tick+15;
            if(!leader.formed)
            {
                leader.formed=true;leader.joinedAt=tick;
                SetPath(leader,Plot(leader,sector,destination,true,leader.route.excluded),target);
                ledger.convoys++;
                if(leader.group!=0)Group(leader).escorts++;
                if(leader.owner!=guard.owner)ledger.alliedGuards++;
                people[leader.captain].Remember("Под охраной "+guard.CallSign+" · "+Atlas.Names[sector]);
                people[guard.captain].Remember("Сопровождаю "+leader.CallSign+" · "+Atlas.Names[sector]);
            }
            return true;
        }

        void ReleaseWing(Vessel leader,bool delivered)
        {
            var guard=ships[leader.wing-1];
            leader.wing=guard.escorted=0;guard.movedAt=tick;
            if(delivered && leader.formed)
            {
                ledger.guardsReturned++;
                int fee=10+Math.Min(45,(tick-leader.joinedAt)/2);
                if(guard.owner!=leader.owner && FlightCredit(leader)>=fee)
                {
                    PayFromOffice(leader,fee);
                    Transfer(leader.owner,guard.owner,fee);
                    guard.profit+=fee;leader.profit-=fee;
                }
                PayCaptain(guard,fee/2);
                Finish(guard);
            }
            else
            {
                ledger.failedLinks++;
                guard.task=Activity.Idle;guard.wait=2;
            }
            leader.meeting=leader.formationY=leader.joinedAt=0;leader.formed=false;
            if(!delivered)leader.route.style=TravelStyle.Local;
        }

        // Test both exits before moving either ship. The two gate slots never overlap.
        bool CrossTogether(Vessel leader,Place landing,int next)
        {
            if(!FollowLeader(leader))return false;
            var guard=ships[leader.wing-1];
            var point=landing+Up*leader.formationY;
            if(!OpenExit(leader,next,landing) || !OpenExit(guard,next,point))
            {
                ledger.gateHolds++;leader.pace=guard.pace=0;
                return false;
            }
            if(!Transit(guard,people[guard.captain],next,point))throw new InvalidOperationException("Reserved escort exit lost");
            guard.sweep=0;guard.sweepHeight=0;
            ledger.escortedHops++;
            return true;
        }

        bool Intercept(Vessel leader,int roll)
        {
            if(!leader.formed || leader.wing==0 || roll<Threat(leader,leader.sector,true))return false;
            var guard=ships[leader.wing-1];
            if(guard.sector!=leader.sector || Length2(guard.pos-leader.pos)>180*180)return false;
            ledger.defended++;
            int hit=2+Roll(8)+(AtRisk(guard.owner,guard.sector)?17:0);
            HitHull(guard,hit,AtRisk(guard.owner,guard.sector)?CurrentWar(guard.owner):null,LossCause.Ambush);
            if(!guard.Active)return true;
            var pilot=people[guard.captain];
            pilot.fatigue=Math.Min(100,pilot.fatigue+6);
            pilot.Remember("Прикрыл "+leader.CallSign+" · "+Atlas.Names[leader.sector]);
            people[leader.captain].Remember(guard.CallSign+" отразил нападение у перехода");
            News(guard.CallSign+" прикрыл "+leader.CallSign+" в секторе "+Atlas.Names[leader.sector],
                leader.sector,-1,pilot.id,4);
            return true;
        }
    }
}
