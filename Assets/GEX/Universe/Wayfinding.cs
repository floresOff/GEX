using System;

namespace Gex.Universe
{
    public sealed partial class World
    {
        [NonSerialized] RoutePlanner planner;

        // Both the planner and the encounter roll use these same risk points out of 1400.
        // Hostile neighbours project a weaker threat across their borders.
        public int Threat(Vessel v,int sector,bool convoy=false)
        {
            int border=0;
            foreach(int nearby in Atlas.Links[sector])
                border=Math.Max(border,(-28-Affinity(v.owner,rulers[nearby]))/3);
            int friction=Math.Max(0,-Affinity(v.owner,rulers[sector]));
            int skill=v.captain<0?0:people[v.captain].skill;
            var front=Front(sector);
            int conflict=front!=null?(front.attacker==v.owner || front.defender==v.owner?175:82):0;
            if(CurrentWar(v.owner)?.Other(v.owner)==rulers[sector])conflict+=48;
            if(AtRisk(v.owner,sector))conflict+=122;
            if(networks[v.owner].avoid[sector]>tick)conflict+=142;
            int baseRisk=conflict+danger[sector]-protection[sector]/2+friction+border-skill/6-v.fittings[Goods.Shield]*3;
            // An armed escort can repel an ambush but cannot stop a magnetic storm.
            return Math.Max(3,convoy?baseRisk/4:baseRisk)+(storm==sector?76:0);
        }

        public Itinerary Plot(Vessel v,int destination,Place point,bool convoy=false,int excluded=0)
        {
            if(v.captain<0 || (uint)destination>=Atlas.Count)throw new ArgumentException("Expected a crewed ship and destination");
            planner??=new RoutePlanner();
            return planner.Plot(this,v,destination,point,convoy,excluded);
        }

        void SetPath(Vessel v,Itinerary route,int waypoint)
        {
            v.route=route;
            route.waypoint=waypoint;
            v.rail=v.blockedRail=0;v.riding=false;
            ledger.plotted++;
            switch(route.style)
            {
                case TravelStyle.Careful:ledger.detours++;break;
                case TravelStyle.Risk:ledger.risks++;break;
                case TravelStyle.Direct: case TravelStyle.Express:ledger.direct++;break;
            }
        }

        void NavigateLeg(Vessel v,int target,int to,Place destination)
        {
            var route=v.route;
            if(route.waypoint!=target || route.End!=to || route.path[route.cursor]!=v.sector)
            {
                if(to!=v.sector)
                {
                    var path=Plot(v,to,destination,v.formed);
                    RequestWing(v,path);
                    SetPath(v,path,target);
                }
                else
                {
                    v.route=new Itinerary {path=new[]{to},waypoint=target,plannedAt=tick};
                    v.riding=false;v.rail=0;
                }
                return;
            }
            if(!route.Active || v.riding || v.wing>0 && !v.formed || tick<route.plannedAt+6)return;
            if((tick+v.id)%6!=0 || (route.storm==storm && Threat(v,route.Next,v.formed)<route.expectedThreat+31))return;
            int unsafeSectors=0;
            for(int j=route.cursor+1;j<route.path.Length;j++)
                if(route.path[j]==storm)unsafeSectors++;
            route.storm=storm;
            if(unsafeSectors==0 && Threat(v,route.Next,v.formed)<route.expectedThreat+31)return;
            // A replan may not send a convoy back through a gate already used on this leg.
            var updated=Plot(v,to,destination,v.formed,route.excluded);
            ledger.recharted++;
            SetPath(v,updated,target);
        }

        bool EnterNext(Vessel v,Person p,Place landing,bool express)
        {
            var route=v.route;
            int from=v.sector,direction=route.Direction;
            if(v.formed && !CrossTogether(v,landing,route.Next))return false;
            if(!Transit(v,p,route.Next,landing))return false;
            if(!v.Active)return true;
            if(Affinity(v.owner,rulers[v.sector])<=-28)ledger.hostileRuns++;
            if(express)
            {
                if(v.formed)ledger.convoyRails++;
                if(direction>0)ledger.railForward++;
                else ledger.railBack++;
            }
            route.excluded|=1<<from;
            route.cursor++;
            route.expectedThreat=route.Active?Threat(v,route.Next,v.formed):0;
            v.rail=v.blockedRail=v.sweep=0;
            v.riding=false;
            if(express && route.Direction==direction)
            {
                v.rail=direction;
                v.laneT=direction>0?0:1;
                v.riding=true;
            }
            return true;
        }

        void LeaveStream(Vessel v)
        {
            v.route.lanes&=~(1<<v.route.cursor);
            v.riding=false;v.rail=v.blockedRail=0;
            ledger.railFallback++;
        }

        void FollowStream(Vessel v,Person p,int speed)
        {
            int sector=v.sector,direction=v.route.Direction;
            if(v.rail==0)
            {
                v.rail=direction;
                v.laneT=RoutePlanner.BoardingPoint(sector,v.pos,direction);
                v.blockedRail=0;
            }
            if(!v.riding)
            {
                var point=GreatRing.Point(sector,v.laneT,direction);
                if(Approach(v,point,speed,true))
                {
                    v.riding=true;
                    v.blockedRail=0;
                }
                else if(Length2(point-v.pos)<160*160 && ++v.blockedRail>5)LeaveStream(v);
                return;
            }
            float meters=GreatRing.Along(sector,v.laneT,direction);
            float total=GreatRing.Length(sector,direction);
            float remaining=direction>0?total-meters:meters;
            float step=Math.Min(remaining,GreatRing.Speed);
            bool arrived=remaining<.01f;
            while(!arrived && step>.005f)
            {
                float finish=meters+direction*step;
                float t=GreatRing.Parameter(sector,finish,direction);
                var point=GreatRing.Point(sector,t,direction);
                var guard=v.formed?ships[v.wing-1]:null;
                var slot=point+Up*v.formationY;
                if(LaneFree(v,point,meters,finish,direction) &&
                    (guard==null || LaneFree(guard,slot,meters,finish,direction,v.formationY)))
                {
                    if(guard!=null)
                    {
                        guard.sweep=direction;guard.sweepHeight=v.formationY;
                        guard.meterStart=meters;guard.meterEnd=finish;
                        guard.pos=slot;guard.facing=GreatRing.Heading(sector,t,direction);
                        guard.movedAt=tick;guard.miles+=(int)step;guard.pace=(int)step;
                        Burn(guard,step*RailRate);
                    }
                    v.sweep=direction;
                    v.meterStart=meters;v.meterEnd=finish;
                    v.pos=point;
                    v.laneT=t;
                    v.facing=GreatRing.Heading(sector,t,direction);
                    v.miles+=(int)step;v.pace=(int)step;
                    Burn(v,step*RailRate);
                    v.blockedRail=0;
                    arrived=step>=remaining-.005f;
                    if(!arrived)return;
                }
                else
                {
                    if(step<65)
                    {
                        if(++v.blockedRail>2)LeaveStream(v);
                        ledger.yields++;
                        return;
                    }
                    step*=.5f;
                }
            }
            if(!arrived)return;
            var landing=GreatRing.Point(v.route.Next,direction>0?0:1,direction);
            if(!EnterNext(v,p,landing,true) && ++v.blockedRail>3)LeaveStream(v);
        }
    }
}
