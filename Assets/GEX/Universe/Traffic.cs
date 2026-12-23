using System;
using System.Collections.Generic;

namespace Gex.Universe
{
    public sealed partial class World
    {
        // Within each second, a pilot yields to the swept path of any earlier mover
        // and to the current position of any later one. Dispatch order rotates every tick.
        [NonSerialized] List<Vessel>[] traffic;
        static readonly Place Up=new Place(0,1,0);
        static float Length2(Place v)=>Place.Dot(v,v);
        static Place RightOf(Place direction)
        {
            if(Math.Abs(direction.y)>.995f)return new Place(1,0,0);
            return new Place(direction.z,0,-direction.x).Unit;
        }

        void BeginTraffic()
        {
            if(traffic==null)
            {
                traffic=new List<Vessel>[Atlas.Count];
                for(int i=0;i<traffic.Length;i++)traffic[i]=new List<Vessel>(24);
            }
            foreach(var local in traffic)local.Clear();
            foreach(var v in ActiveShips)
            {
                if(!v.Active)continue;
                v.last=v.pos;
                v.sweep=0;v.sweepHeight=0;
                traffic[v.sector].Add(v);
            }
        }

        // Even mines have working faces. Reserve an individual, stable parking point
        // during the final approach instead of sending every pilot into the same rock.
        Place ChooseBerth(Vessel v,int berth,Place center,List<Vessel> local)
        {
            var best=center;
            float bestGap=float.MinValue;
            for(int i=0;i<48;i++)
            {
                int k=v.id+23*i;
                double angle=k*2.39996323;
                float radius=(berth<0?86:berth<=Atlas.Count?218:161)+(k%4)*13;
                var point=center+new Place((float)Math.Sin(angle)*radius,23*((k*3)%7-3),(float)Math.Cos(angle)*radius);
                float shortest=float.MaxValue;
                foreach(var other in local)
                {
                    if(other==v || !other.Active || other.sector!=v.sector)continue;
                    float gap=v.Radius+other.Radius+14;
                    float d=Length2(other.pos-point);
                    if(other.berth!=0)d=Math.Min(d,Length2(other.anchor-point));
                    shortest=Math.Min(shortest,d-gap*gap);
                }
                foreach(var s in LocalStations(v.sector))
                {
                    float gap=(s.id<Atlas.Count?153:100)+v.Radius;
                    shortest=Math.Min(shortest,Length2(point-s.pos)-gap*gap);
                }
                if(shortest>bestGap){best=point;bestGap=shortest;}
                if(shortest>0)break;
            }
            v.berth=berth;
            v.anchor=best;
            return best;
        }

        static int TargetBerth(Vessel v)
        {
            if(v.task==Activity.ToField || v.task==Activity.Extract)return -v.field-1;
            return 1+(v.task==Activity.ToPickup || v.task==Activity.Embark?v.pickup:v.goal);
        }
        Place Rendezvous(Vessel v,int berth,Place center)
        {
            if(v.berth!=berth || v.yielding>=5)
            {
                v.yielding=0;
                return ChooseBerth(v,berth,center,traffic[v.sector]);
            }
            return v.anchor;
        }

        // Continuous closest approach between two points moving over the same time interval.
        // An object already inside the safety envelope may back out of it.
        static bool Intersects(Place separation,Place relative,float gap,out float time)
        {
            time=0;
            float closing=-Place.Dot(separation,relative);
            if(closing<=0)return false;
            time=Math.Min(1,closing/Math.Max(.000001f,Length2(relative)));
            return Length2(separation+relative*time)<gap*gap;
        }
        const int CurveChecks=8;
        static bool CrossesBend(Place start,Place motion,Vessel other,float gap,out float time)
        {
            time=0;
            if(other.sweep==0 || Length2(start-other.last)>1600*1600)return false;
            var a=start-other.last;
            for(int i=1;i<=CurveChecks;i++)
            {
                float t=(float)i/CurveChecks;
                var b=start+motion*t-other.Sample(t);
                if(Intersects(a,b-a,gap+2,out float u))
                {
                    time=(i-1+u)/CurveChecks;return true;
                }
                a=b;
            }
            return false;
        }
        bool LaneFree(Vessel v,Place point,float from,float to,int direction,float height=0)
        {
            if(!Clear(v,point-v.pos,out _,out _))return false;
            var a=v.pos;
            for(int i=1;i<=CurveChecks;i++)
            {
                float t=(float)i/CurveChecks;
                var b=i==CurveChecks?point:GreatRing.Point(v.sector,GreatRing.Parameter(v.sector,from+(to-from)*t,direction),direction)+Up*height;
                foreach(var s in LocalStations(v.sector))
                    if(Intersects(a-s.pos,b-a,v.Radius+(s.id<Atlas.Count?155:103),out _))return false;
                foreach(var other in traffic[v.sector])
                {
                    if(other==v || other.sector!=v.sector || !other.Active || Length2(a-other.last)>1300*1300)continue;
                    float gap=v.Radius+other.Radius+9;
                    var first=a-other.Sample(t-1f/CurveChecks);
                    var last=b-other.Sample(t);
                    if(Intersects(first,last-first,gap,out _))return false;
                }
                a=b;
            }
            return true;
        }

        bool Clear(Vessel v,Place motion,out Place hazard,out float clearance)
        {
            float earliest=2;
            hazard=default;
            clearance=0;
            int radius=v.Radius;
            foreach(var s in LocalStations(v.sector))
            {
                float gap=radius+(s.id<Atlas.Count?154:101);
                var offset=v.pos-s.pos;
                if(!Intersects(offset,motion,gap,out float t) || t>=earliest)continue;
                earliest=t;hazard=s.pos;clearance=gap;
            }
            foreach(var other in traffic[v.sector])
            {
                if(other==v || other.sector!=v.sector || !other.Active)continue;
                var offset=v.pos-other.last;
                var velocity=other.pos-other.last;
                var relative=motion-velocity;
                float gap=radius+other.Radius+6;
                if(CrossesBend(v.pos,motion,other,gap,out float bend) && bend<earliest)
                {
                    earliest=bend;hazard=other.Sample(bend);clearance=gap;continue;
                }
                if(Math.Abs(offset.x)>gap+Math.Abs(relative.x) || Math.Abs(offset.z)>gap+Math.Abs(relative.z) ||
                    Math.Abs(offset.y)>gap+Math.Abs(relative.y))continue;
                if(!Intersects(offset,relative,gap,out float t) || t>=earliest)continue;
                earliest=t;hazard=other.last+velocity*t;clearance=gap;
            }
            return earliest>1;
        }

        // Prefer a tangent to the obstruction. For a head-on encounter use the
        // starboard side, then try independent vertical and lateral escape paths.
        Place Pass(Vessel v,Place forward,float step,Place dangerPoint,float clearance)
        {
            var delta=dangerPoint-v.pos;
            float d=delta.Length;
            var toward=delta.Unit;
            var lateral=forward-toward*Place.Dot(forward,toward);
            var right=RightOf(forward);
            if(Length2(lateral)<.004f)lateral=right;
            float sin=Math.Min(1,(clearance+3)/Math.Max(1,d));
            float cos=(float)Math.Sqrt(1-sin*sin);
            var tangent=toward*cos+lateral.Unit*sin;
            var trial=tangent*Math.Min(step,d*cos+clearance*.61f);
            if(Clear(v,trial,out _,out _))return trial;
            var vertical=Math.Abs(forward.y)<.9f?Up:new Place(0,0,1);
            if(v.id%2==0)vertical=vertical*-1;
            for(int i=0;i<8;i++)
            {
                Place side=(i%4) switch { 0=>right,1=>vertical,2=>vertical*-1,_=>right*-1 };
                trial=(side+forward*(i<4?.9f:-.15f)).Unit*Math.Min(step,clearance+45);
                if(Clear(v,trial,out _,out _))return trial;
            }
            trial=forward*(step*.33f);
            return Clear(v,trial,out _,out _)?trial:default;
        }

        int Cruise(Vessel v,Person pilot)
        {
            int speed=Math.Max(35,v.Plan.speed*(80+Proficiency(pilot,Discipline.Navigation)/3)/100);
            if(v.health<50)speed=speed*2/3;
            if(v.owner!=Player && v.Wear>v.ServiceDue+v.Interval/6)speed=speed*4/5;
            if(v.sector==storm)speed=speed*3/4;
            if(v.fuel==0)speed=Math.Min(speed,48);
            return speed;
        }
        void Displace(Vessel v,Place motion,float rate=1)
        {
            float distance=motion.Length;
            if(distance>.001f)v.facing=motion.Unit;
            v.pos+=motion;
            v.pace=(int)distance;
            v.miles+=v.pace;
            Burn(v,distance*rate);
        }
        bool Approach(Vessel v,Place point,int speed,bool through=false)
        {
            var delta=point-v.pos;
            float distance=delta.Length;
            if(distance<.01f)return true;
            float acceleration=34+475f/v.Radius;
            float step=Math.Min(distance,Math.Min(speed,v.pace+acceleration));
            if(!through)step=Math.Min(step,(float)Math.Sqrt(2*acceleration*distance));
            bool reached=step>=distance;
            var motion=reached?delta:delta.Unit*step;
            if(!Clear(v,motion,out var obstacle,out float clearance))
            {
                reached=false;
                motion=Pass(v,delta.Unit,Math.Max(30,step),obstacle,clearance);
                if(Length2(motion)<1){v.yielding++;ledger.yields++;}
                else {v.yielding=0;ledger.sidesteps++;}
            }
            else v.yielding=0;
            Displace(v,motion);
            if(reached && !through)v.pace=0;
            return reached;
        }

        // Arriving and departing traffic use different sides of each aperture.
        static Place GatePoint(Vessel v,int sector,int other,bool entering)
        {
            var center=Atlas.Gate(sector,other);
            var forward=center.Unit*(entering?-1:1);
            float elevation=(v.id%3-1)*32;
            return center*(entering?.95f:1)+RightOf(forward)*52+Up*elevation;
        }
        bool OpenExit(Vessel v,int next,Place exit)
        {
            foreach(var other in traffic[next])
            {
                if(other==v || other.sector!=next || !other.Active)continue;
                float gap=v.Radius+other.Radius+8;
                if(Length2(other.last-exit)<gap*gap || Intersects(other.last-exit,other.pos-other.last,gap,out _) ||
                    CrossesBend(exit,default,other,gap,out _))
                    return false;
            }
            return true;
        }
        bool Transit(Vessel v,Person pilot,int next,Place exit)
        {
            if(!OpenExit(v,next,exit))
            {
                ledger.gateHolds++;
                v.pace=0;
                return false;
            }
            int origin=v.sector;
            v.facing=Atlas.Gate(v.sector,next).Unit;
            v.pos=v.last=exit;
            v.sector=next;
            v.launches++;
            traffic[next].Add(v);
            pilot.fatigue=Math.Min(100,pilot.fatigue+2);
            Contact(v,origin);
            CrossCordon(v,origin);
            if(!v.Active)return true;
            TransitInvoice(v);
            Incident(v,pilot);
            return true;
        }
    }
}
