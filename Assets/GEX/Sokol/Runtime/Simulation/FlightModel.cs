using UnityEngine;
using Gex.Universe;
using static Gex.SectorNetwork;

namespace Gex
{
    public enum Guidance { Manual, Pilot, Joining, Highway }
    [System.Serializable]
    public sealed class FlightModel
    {
        public const float TurnSpeed=68;
        public readonly MouseHelm helm=new();
        [System.NonSerialized] public Universe.World world;
        [System.NonSerialized] public float cruise=205, agility=1;
        [System.NonSerialized] public int engineSlots=2;
        public bool Emergency=>world!=null && world.Flagship.fuel==0;
        public float CruiseLimit(int engines)=>Emergency?Mathf.Min(48,cruise*engines*.5f):cruise*engines*.5f;
        public float ThrustRatio(int engines)=>agility*engines/Mathf.Max(1,engineSlots);
        public void SetAirframe(Universe.ShipPlan plan)
        {
            engineSlots=1;
            foreach(var part in plan.parts)if(part.good==Universe.Goods.Engine)engineSlots=part.count;
            bool medium=plan.size=="M";
            bool fighter=plan==Universe.Plans.For(Universe.Hull.Fighter);
            cruise=fighter?205:plan.speed*2f/engineSlots;
            agility=fighter?1:medium?.63f:plan.size=="S"?.86f:plan.size=="L"?.41f:.28f;
        }
        public int sector, visited=1, transits;
        public Vector3 position, velocity, angular;
        public Quaternion attitude=Quaternion.identity;
        public Destination target=new Destination(0,Landmark.Port);
        public Guidance mode;
        public bool assist=true, approachRing, outsideRing;
        public float ringTimeout;
        public int direction=1;
        [System.NonSerialized] public Vector3 gaze;
        public float throttle, boost=1, lane=.5f;
        public Vector3 Forward => attitude*Vector3.forward;
        public bool AtBoundary=>position.magnitude>Radius*.91f;
        public Vector3 Waypoint=>mode==Guidance.Joining?Rail(sector,lane,direction):target.Aim(sector);
        public void Cancel(bool stop=false)
        {
            if(mode==Guidance.Highway || mode==Guidance.Joining)
            {
                velocity=Vector3.ClampMagnitude(velocity,325);
                ringTimeout=2;
                outsideRing=false;
            }
            mode=Guidance.Manual;
            approachRing=false;
            throttle=stop?0:Mathf.Clamp(Vector3.Dot(velocity,Forward),-48,205);
        }
        public int RingExit=>GreatRing.Exit(sector,direction);
        public int FlowFor(Vector3 gaze,float t)
        {
            float dot=Vector3.Dot(gaze,Tangent(sector,t));
            return dot<0?-1:1;
        }
        public void Join()=>JoinFacing(Forward);
        public void JoinFacing(Vector3 gaze)
        {
            helm.Center();
            if(mode==Guidance.Highway || mode==Guidance.Joining || approachRing){Cancel();return;}
            if(!Universe.Atlas.OnRing(sector))
            {
                Navigate(new Destination(Universe.Atlas.NearestRing(sector),Landmark.Point));
                approachRing=true;
                return;
            }
            lane=Mathf.Clamp(Nearest(sector,position),.025f,.975f);
            direction=FlowFor(gaze,lane);
            mode=Guidance.Joining;
        }
        public void CaptureRing(Vector3 gaze)
        {
            if(mode!=Guidance.Manual || !Universe.Atlas.OnRing(sector) || ringTimeout>0)return;
            float t=Nearest(sector,position);
            float d=(Lane(sector,t)-position).sqrMagnitude;
            if(d>93*93){outsideRing=true;return;}
            if(!outsideRing || d>62*62 || t<.055f || t>.945f || velocity.sqrMagnitude<15*15)return;
            if(Mathf.Abs(Vector3.Dot(gaze,Tangent(sector,t)))<.12f)return;
            outsideRing=false;
            JoinFacing(gaze);
        }
        public void Navigate(Destination to)
        {
            if(mode==Guidance.Highway)Cancel();
            helm.Center();
            approachRing=false;
            target=to;
            if(target.kind==Landmark.Point && (to.Position-Port[to.sector]).sqrMagnitude<180*180)
                target=new Destination(to.sector,Landmark.Port);
            if(world!=null && target.kind==Landmark.Point)
                foreach(var site in world.sites)
                    if(site.sector==to.sector && (to.Position-site.pos.Vector()).sqrMagnitude<145*145)
                    { target=Destination.For(site); break; }
            mode=Guidance.Pilot;
        }
        void Face(Vector3 aim,float dt,float degrees)
        {
            angular=Vector3.zero;
            if(aim.sqrMagnitude<.001f)return;
            var up=Mathf.Abs(aim.normalized.y)>.995f?attitude*Vector3.up:Vector3.up;
            attitude=Quaternion.RotateTowards(attitude,Quaternion.LookRotation(aim,up),degrees*dt);
        }
        void Enter(int to)
        {
            helm.Center();
            int from=sector;
            sector=to; visited|=1<<to; transits++;
            outsideRing=false;
            Vector3 gate=Gate(to,from);
            position=gate-gate.normalized*145;
            velocity=-gate.normalized*Mathf.Clamp(velocity.magnitude,75,330);
            attitude=Quaternion.LookRotation(-gate.normalized);
            angular=Vector3.zero;
            if(approachRing && Universe.Atlas.OnRing(to))
            {
                approachRing=false;
                target=new Destination(to,Landmark.Port);
                JoinFacing(gaze.sqrMagnitude>.01f?gaze:Forward);
            }
            else if(target.sector==from && target.IsGate && target.Other==to)
            {
                target=new Destination(to,Landmark.Port);
                Cancel();
            }
        }
        void Ride(float dt)
        {
            float meters=GreatRing.Along(sector,lane,direction)+direction*dt*GreatRing.Speed;
            float length=GreatRing.Length(sector,direction);
            while(meters<0 || meters>=length)
            {
                if(direction>0)meters-=length;
                sector=RingExit;
                visited|=1<<sector; transits++;
                length=GreatRing.Length(sector,direction);
                if(direction<0)meters+=length;
            }
            lane=GreatRing.Parameter(sector,meters,direction);
            position=Rail(sector,lane,direction);
            velocity=GreatRing.Heading(sector,lane,direction).Vector()*GreatRing.Speed;
            Face(velocity,dt,190);
        }
        void Guide(float dt,int engines)
        {
            var delta=Waypoint-position;
            float distance=delta.magnitude;
            bool joining=mode==Guidance.Joining;
            bool gate=!joining && (target.sector!=sector || target.IsGate);
            float standOff=joining||gate ? 0 : target.kind switch
            {
                Landmark.Port=>225, Landmark.Facility=>180, Landmark.Resource or Landmark.Belt=>175,
                Landmark.SurveyArea=>260, Landmark.Beacon=>80, Landmark.Ship=>95, _=>8
            };
            if(distance<standOff+8 && !gate)
            {
                if(joining){mode=Guidance.Highway;Ride(dt);}
                else { velocity=Vector3.zero; Cancel(true); }
                return;
            }
            if(gate && distance<60)
            {
                Enter(target.sector==sector?target.Other:Step(sector,target.sector));
                return;
            }
            var direction=delta.normalized;
            // Use the nearest obstructing hull. The correction always points away from
            // the line of sight, even during a vertical approach or when departing a berth.
            float closest=Mathf.Min(780,distance-2);
            Vector3 correction=default;
            void Bypass(Vector3 center,float radius)
            {
                var offset=center-position;
                float ahead=Vector3.Dot(offset,direction);
                if(ahead<=0 || ahead>=closest)return;
                var side=direction*ahead-offset;
                if(side.sqrMagnitude>=radius*radius)return;
                if(side.sqrMagnitude<.001f)
                    side=Vector3.Cross(direction,Mathf.Abs(direction.y)>.9f ? Vector3.forward : Vector3.up);
                closest=ahead;
                correction=side.normalized*Mathf.Clamp(2.2f*radius/Mathf.Max(1,ahead),.55f,3.8f);
            }
            Bypass(Port[sector],206);
            if(world!=null)
                foreach(var s in world.LocalStations(sector))
                    if(s.id>=Size)Bypass(s.pos.Vector(),150);
            direction=(direction+correction).normalized;
            float thrust=ThrustRatio(engines);
            float travel=CruiseLimit(engines)*(!Emergency && agility>=.999f?335f/205:1);
            Face(direction,dt,105*Mathf.Sqrt(agility));
            float desired=Mathf.Min(travel,Mathf.Sqrt(2*70*thrust*Mathf.Max(distance-standOff,0)));
            if(gate)desired=Mathf.Max(Mathf.Min(120,travel),desired);
            velocity=Vector3.MoveTowards(velocity,direction*desired,135*thrust*dt);
            position+=velocity*dt;
        }

        void StayOutside(Vector3 core,float radius)
        {
            var away=position-core;
            if(away.sqrMagnitude>=radius*radius)return;
            var n=away.sqrMagnitude<.001f?Vector3.up:away.normalized;
            position=core+n*radius;
            velocity-=n*Mathf.Min(0,Vector3.Dot(velocity,n));
        }

        public float DistanceTo(Destination targetPoint)
        {
            int s=sector;
            float total=0;
            var here=position;
            for(int i=0;s!=targetPoint.sector && i<Size;i++)
            {
                int next=Step(s,targetPoint.sector);
                total+=(here-Gate(s,next)).magnitude;
                var entry=Gate(next,s);
                here=entry-entry.normalized*145;
                s=next;
            }
            return total+(here-targetPoint.Position).magnitude;
        }
        public void NearbyDeposits(int good,System.Collections.Generic.List<Deposit> list)
        {
            list.Clear();
            if(world==null || !Goods.Raw(good))return;
            foreach(var d in world.fields)
                if(d.good==good && d.Free>0 && d.Known(Atlas.Player))list.Add(d);
            list.Sort((a,b)=>
            {
                int hops=Atlas.Distance(sector,a.sector)-Atlas.Distance(sector,b.sector);
                if(hops!=0)return hops;
                float aDist=DistanceTo(Destination.For(a)), bDist=DistanceTo(Destination.For(b));
                return aDist==bDist?a.id-b.id:aDist.CompareTo(bDist);
            });
        }

        public int FuelFor(Destination point)
        {
            if(world==null || (point.IsStation && world.dock>=0 &&
                (point.kind==Landmark.Port?point.sector:point.id)==world.dock))return 0;
            var vessel=world.Flagship;
            return Mathf.CeilToInt((DistanceTo(point)*1.12f+vessel.spentRange)/vessel.Plan.rangePerUnit);
        }

        public void Advance(float dt,float power,Vector3 turn,Vector2 strafe,bool burn,bool brake,int engines)
        {
            if(dt<=0)return;
            var previous=position;
            int region=sector;
            bool express=mode==Guidance.Highway;
            bool burnNow=burn && !Emergency && boost>0 && !brake;
            bool coasting=mode==Guidance.Manual && !assist && !burnNow && !brake && power==0 && strafe.sqrMagnitude==0;
            Integrate(dt,power,turn,strafe,burn && !Emergency,brake,engines);
            if(world==null || coasting || engines==0)return;
            float distance=region==sector?(position-previous).magnitude:velocity.magnitude*dt;
            world.Burn(world.Flagship,distance*(express?Universe.World.RailRate:burnNow?Universe.World.BoostRate:1));
        }

        void Integrate(float dt,float power,Vector3 turn,Vector2 strafe,bool burn,bool brake,int engines)
        {
            if(ringTimeout>0)ringTimeout=Mathf.Max(0,ringTimeout-dt);
            if(engines==0){helm.Center();Cancel(true);velocity=Vector3.zero;angular=Vector3.zero;return;}
            var command=helm.Command();
            var tilt=Vector2.ClampMagnitude(new Vector2(turn.x-command.y,turn.y+command.x),1);
            turn=new Vector3(tilt.x,tilt.y,turn.z);
            if(mode==Guidance.Pilot && (brake || power!=0 || turn.sqrMagnitude>.0001f || strafe.sqrMagnitude>0 || burn))
                Cancel();
            if((mode==Guidance.Joining || mode==Guidance.Highway) && (brake || power<0 || strafe.sqrMagnitude>0))
                Cancel();
            if(mode==Guidance.Highway){Ride(dt);return;}
            var last=position;
            int startSector=sector;
            if(mode!=Guidance.Manual)
            {
                Guide(dt,engines);
                if(startSector!=sector || mode==Guidance.Highway)return;
            }
            else
            {
                angular=Vector3.Lerp(angular,Vector3.Scale(turn,new Vector3(TurnSpeed,TurnSpeed,106)*agility),1-Mathf.Exp(-dt/helm.response));
                attitude=(attitude*Quaternion.Euler(angular*dt)).normalized;
                bool boosting=burn && boost>0 && !brake;
                boost=Mathf.Clamp01(boost+dt*(boosting?-.23f:burn?0:.092f));
                float limit=CruiseLimit(engines);
                float thrust=ThrustRatio(engines);
                throttle=Mathf.Clamp(throttle+power*dt*105*thrust,-48,limit);
                strafe=Vector2.ClampMagnitude(strafe,1);
                var local=attitude*new Vector3(strafe.x,strafe.y,0);
                if(brake)
                {
                    throttle=0;
                    velocity=Vector3.MoveTowards(velocity,Vector3.zero,168*Mathf.Sqrt(thrust)*dt);
                }
                else if(assist)
                {
                    var desired=Forward*(boosting?limit*2.7f:throttle)+local*(75*Mathf.Sqrt(thrust));
                    if(Emergency)desired=Vector3.ClampMagnitude(desired,limit);
                    velocity=Vector3.MoveTowards(velocity,desired,(boosting?212:96)*thrust*dt);
                }
                else
                {
                    float velocityBefore=velocity.magnitude;
                    velocity+=((boosting?2.45f:power)*Forward+local*.75f)*(96*thrust*dt);
                    velocity=Vector3.ClampMagnitude(velocity,Emergency?Mathf.Max(limit,velocityBefore):limit*2.7f);
                    throttle=Vector3.Dot(velocity,Forward);
                }
                position+=velocity*dt;
            }
            foreach(int destination in Universe.Atlas.Links[sector])
                if(Crossed(last,position,Gate(sector,destination))) {Enter(destination);return;}
            StayOutside(Port[sector],150);
            if(world!=null)
                foreach(var site in world.LocalStations(sector))
                    if(site.id>=Size)StayOutside(site.pos.Vector(),105);
            if(position.magnitude>Radius)
            {
                var n=position.normalized;
                position=n*Radius;
                velocity-=n*Mathf.Max(0,Vector3.Dot(velocity,n));
            }
        }
    }
}
