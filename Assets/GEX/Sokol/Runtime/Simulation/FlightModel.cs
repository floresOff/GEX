using UnityEngine;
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
        public float CruiseLimit(int engines)=>cruise*engines*.5f;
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
        public bool assist=true, approachRing;
        public float throttle, boost=1, lane=.5f;
        public Vector3 Forward => attitude*Vector3.forward;
        public bool AtBoundary=>position.magnitude>Radius*.91f;
        public Vector3 Waypoint=>mode==Guidance.Joining?Lane(sector,lane):target.Aim(sector);
        public void Cancel(bool stop=false)
        {
            if(mode==Guidance.Highway)velocity=Vector3.ClampMagnitude(velocity,325);
            mode=Guidance.Manual;
            approachRing=false;
            throttle=stop?0:Mathf.Clamp(Vector3.Dot(velocity,Forward),-48,205);
        }
        public void Join()
        {
            helm.Center();
            if(mode==Guidance.Highway || mode==Guidance.Joining || approachRing){Cancel();return;}
            if(!Universe.Atlas.OnRing(sector))
            {
                Navigate(new Destination(Universe.Atlas.NearestRing(sector),Landmark.Point));
                approachRing=true;
                return;
            }
            lane=Nearest(sector,position);
            mode=Guidance.Joining;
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
            Vector3 gate=Gate(to,from);
            position=gate-gate.normalized*145;
            velocity=-gate.normalized*Mathf.Clamp(velocity.magnitude,75,330);
            attitude=Quaternion.LookRotation(-gate.normalized);
            angular=Vector3.zero;
            if(approachRing && Universe.Atlas.OnRing(to))
            {
                approachRing=false;
                target=new Destination(to,Landmark.Port);
                Join();
            }
            else if(target.sector==from && target.IsGate && target.Other==to)
            {
                target=new Destination(to,Landmark.Port);
                Cancel();
            }
        }
        void Ride(float dt)
        {
            lane+=dt*850/Mathf.Max(1,Tangent(sector,lane).magnitude);
            if(lane>=1)
            {
                lane-=1;
                sector=Next(sector);
                visited|=1<<sector; transits++;
            }
            position=Lane(sector,lane);
            velocity=Tangent(sector,lane).normalized*850;
            Face(velocity,dt,185);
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
                Landmark.Ship=>95, _=>8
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
            float travel=CruiseLimit(engines)*(agility>=.999f?335f/205:1);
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

        public void Advance(float dt,float power,Vector3 turn,Vector2 strafe,bool burn,bool brake,int engines)
        {
            if(dt<=0)return;
            if(engines==0){helm.Center();Cancel(true);velocity=Vector3.zero;angular=Vector3.zero;return;}
            var command=helm.Command();
            var tilt=Vector2.ClampMagnitude(new Vector2(turn.x-command.y,turn.y+command.x),1);
            turn=new Vector3(tilt.x,tilt.y,turn.z);
            if(brake || power!=0 || turn.sqrMagnitude>.0001f || strafe.sqrMagnitude>0 || burn)
                if(mode!=Guidance.Manual)Cancel();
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
                    velocity=Vector3.MoveTowards(velocity,desired,(boosting?212:96)*thrust*dt);
                }
                else
                {
                    velocity+=((boosting?2.45f:power)*Forward+local*.75f)*(96*thrust*dt);
                    velocity=Vector3.ClampMagnitude(velocity,limit*2.7f);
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
