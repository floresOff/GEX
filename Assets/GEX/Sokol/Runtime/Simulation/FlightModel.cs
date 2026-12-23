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
        public int sector, visited=1, transits;
        public Vector3 position, velocity, angular;
        public Quaternion attitude=Quaternion.identity;
        public Destination target=new Destination(0,Landmark.Port);
        public Guidance mode;
        public bool assist=true;
        public float throttle, boost=1, lane=.5f;
        public Vector3 Forward => attitude*Vector3.forward;
        public bool AtBoundary=>position.magnitude>Radius*.91f;
        public Vector3 Waypoint=>mode==Guidance.Joining?Lane(sector,lane):target.Aim(sector);
        public void Cancel(bool stop=false)
        {
            if(mode==Guidance.Highway)velocity=Vector3.ClampMagnitude(velocity,325);
            mode=Guidance.Manual;
            throttle=stop?0:Mathf.Clamp(Vector3.Dot(velocity,Forward),-48,205);
        }
        public void Join()
        {
            helm.Center();
            if(mode==Guidance.Highway || mode==Guidance.Joining){Cancel();return;}
            lane=Nearest(sector,position);
            mode=Guidance.Joining;
        }
        public void Navigate(Destination to)
        {
            if(mode==Guidance.Highway)Cancel();
            helm.Center();
            target=to;
            if(target.kind==Landmark.Point && (to.Position-Port[to.sector]).sqrMagnitude<180*180)
                target=new Destination(to.sector,Landmark.Port);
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
            if(target.sector==from && target.IsGate && target.Other==to)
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
                if(Prev(Next(sector))!=sector)
                {
                    Enter(Next(sector)); Cancel(); return;
                }
                sector=Next(sector);
                visited|=1<<sector; transits++;
            }
            position=Lane(sector,lane);
            velocity=Tangent(sector,lane).normalized*850;
            Face(velocity,dt,185);
        }
        void Guide(float dt)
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
            // Keep the guided approach clear of the large station core.
            var port=Port[sector]-position;
            float ahead=Vector3.Dot(port,direction);
            if(ahead>0 && ahead<distance-10 && (port-direction*ahead).magnitude<175 && ahead<650)
                direction=(direction+Vector3.up*1.35f).normalized;
            Face(direction,dt,105);
            float desired=Mathf.Min(335,Mathf.Sqrt(2*70*Mathf.Max(distance-standOff,0)));
            if(gate) desired=Mathf.Max(120,desired);
            velocity=Vector3.MoveTowards(velocity,direction*desired,135*dt);
            position+=velocity*dt;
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
                Guide(dt);
                if(startSector!=sector || mode==Guidance.Highway)return;
            }
            else
            {
                angular=Vector3.Lerp(angular,Vector3.Scale(turn,new Vector3(TurnSpeed,TurnSpeed,106)*agility),1-Mathf.Exp(-dt/helm.response));
                attitude=(attitude*Quaternion.Euler(angular*dt)).normalized;
                bool boosting=burn && boost>0 && !brake;
                boost=Mathf.Clamp01(boost+dt*(boosting?-.23f:burn?0:.092f));
                float limit=cruise*engines*.5f;
                throttle=Mathf.Clamp(throttle+power*dt*105,-48,limit);
                strafe=Vector2.ClampMagnitude(strafe,1);
                var local=attitude*new Vector3(strafe.x,strafe.y,0);
                if(brake)
                {
                    throttle=0;
                    velocity=Vector3.MoveTowards(velocity,Vector3.zero,168*dt);
                }
                else if(assist)
                {
                    var desired=Forward*(boosting?limit*2.7f:throttle)+local*75;
                    velocity=Vector3.MoveTowards(velocity,desired,(boosting?106:48)*engines*dt);
                }
                else
                {
                    velocity+=((boosting?2.45f:power)*Forward+local*.75f)*(48*engines*dt);
                    velocity=Vector3.ClampMagnitude(velocity,limit*2.7f);
                    throttle=Vector3.Dot(velocity,Forward);
                }
                position+=velocity*dt;
            }
            foreach(int destination in Universe.Atlas.Links[sector])
                if(Crossed(last,position,Gate(sector,destination))) {Enter(destination);return;}
            var away=position-Port[sector];
            if(away.sqrMagnitude<150*150)
            {
                var n=away.sqrMagnitude<.001f?Vector3.up:away.normalized;
                position=Port[sector]+n*150;
                velocity-=n*Mathf.Min(0,Vector3.Dot(velocity,n));
            }
            if(position.magnitude>Radius)
            {
                var n=position.normalized;
                position=n*Radius;
                velocity-=n*Mathf.Max(0,Vector3.Dot(velocity,n));
            }
        }
    }
}
