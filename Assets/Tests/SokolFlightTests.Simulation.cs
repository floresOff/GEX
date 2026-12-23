using NUnit.Framework;
using Gex;
using Gex.Universe;
using System.Linq;
using UnityEngine;
using static Gex.SectorNetwork;

public class SokolFlightTestsSimulation
{
    static void Tick(FlightModel model,float power=0,bool brake=false,float dt=.01f)
        =>model.Advance(dt,power,Vector3.zero,Vector2.zero,false,brake,2);

    [Test]
    public void DriftBrakeAndThrottle()
    {
        var f=new FlightModel();
        for(int i=0;i<100;i++) Tick(f,1);
        Assert.Greater(f.velocity.z,85);
        var v=f.velocity;
        f.assist=false;
        f.attitude=Quaternion.Euler(0,90,0);
        for(int i=0;i<50;i++) Tick(f);
        Assert.AreEqual(v,f.velocity);
        for(int i=0;i<110;i++) Tick(f,0,true);
        Assert.AreEqual(Vector3.zero,f.velocity);
        Tick(f,-1);
        Assert.Less(f.velocity.x,0);
    }
    [Test]
    public void EveryGateDirectionAndRimMiss()
    {
        for(int s=0;s<Size;s++)
        foreach(int to in Gex.Universe.Atlas.Links[s])
        {
            var gate=Gate(s,to);
            var d=gate.normalized;
            var f=new FlightModel{sector=s,position=gate-d,velocity=d*400,assist=false};
            Tick(f);
            Assert.AreEqual(to,f.sector);
            Assert.Less(Vector3.Dot(f.position,f.velocity),0);
            Assert.IsFalse(Crossed(gate-d+Vector3.up*108,gate+d+Vector3.up*108,gate));
        }
    }
    [Test]
    public void HighwayCircuitAndRelease()
    {
        var f=new FlightModel();
        f.Join();
        int mask=0;
        foreach(int s in Atlas.Ring)mask|=1<<s;
        Assert.AreEqual(Atlas.Nations,Atlas.Ring.Select(s=>Atlas.Rulers[s]).Distinct().Count());
        for(int i=0;i<1000*Atlas.Ring.Length && f.transits<Atlas.Ring.Length;i++) Tick(f);
        Assert.AreEqual(Atlas.Ring.Length,f.transits);
        Assert.AreEqual(mask,f.visited);
        Assert.AreEqual(0,f.sector);
        f.Join();
        Tick(f);
        Assert.AreEqual(Guidance.Manual,f.mode);
        Assert.Greater(f.velocity.magnitude,200);
    }
    [TestCase(-1)]
    [TestCase(1)]
    public void FacingChoosesTheLaneEvenWhenMapAndNoseDisagree(int sign)
    {
        foreach(int s in Atlas.Ring)
        {
            for(int j=0;j<=32;j++)
            {
                float t=j/32f;
                Assert.Greater((Rail(s,t,-1)-Rail(s,t,1)).magnitude,80);
                float meters=GreatRing.Along(s,t,sign);
                Assert.AreEqual(t,GreatRing.Parameter(s,meters,sign),.0001f);
                Assert.Less(Rail(s,t,sign).magnitude,Radius);
            }
            var eye=Tangent(s,.5f)*sign;
            var model=new FlightModel {sector=s,visited=1<<s,attitude=Quaternion.LookRotation(-eye),
                target=new Destination(GreatRing.Exit(s,-sign),Landmark.Port)};
            model.JoinFacing(eye);
            Assert.AreEqual(sign,model.direction);
            Assert.AreEqual(GreatRing.Exit(s,sign),model.RingExit);
            for(int n=0;n<5500 && model.transits<Atlas.Ring.Length;n++)Tick(model,1,dt:.02f);
            Assert.AreEqual(Atlas.Ring.Length,model.transits);
            Assert.AreEqual(s,model.sector);
            Assert.AreEqual(Guidance.Highway,model.mode);
            Assert.AreEqual(850,model.velocity.magnitude,.1f);
            model.Advance(.02f,0,Vector3.zero,Vector2.up,false,false,2);
            Assert.AreEqual(Guidance.Manual,model.mode);
            Assert.Greater(model.velocity.magnitude,200);
        }
    }

    [Test]
    public void ManualLaneEntryUsesGazeAndCannotInstantlyRecapture()
    {
        var f=new FlightModel{position=Vector3.up*150,velocity=Vector3.down*35};
        var gaze=-Tangent(0,.5f);
        f.CaptureRing(gaze);
        f.position=Vector3.up*50;
        f.CaptureRing(gaze);
        Assert.AreEqual(Guidance.Joining,f.mode);
        Assert.AreEqual(-1,f.direction);
        f.Cancel();f.CaptureRing(gaze);
        Assert.AreEqual(Guidance.Manual,f.mode);
    }

    [Test]
    public void AutopilotCanReachAllStationsFromEachSector()
    {
        for(int i=0;i<Size;i++)for(int j=0;j<Size;j++)
        {
            var f=new FlightModel {sector=i};
            f.Navigate(new Destination(j,Landmark.Port));
            for(int t=0;t<1000*(Atlas.Distance(i,j)+1) && f.mode==Guidance.Pilot;t++)Tick(f,dt:.02f);
            Assert.AreEqual(j,f.sector,$"{i} to {j}");
            Assert.AreEqual(Guidance.Manual,f.mode,$"{i} to {j}");
            Assert.Less((f.position-Port[j]).magnitude,235);
            Assert.Less(f.velocity.magnitude,1);
        }
    }
    [Test]
    public void GateAndLaneShareEndpoints()
    {
        for(int i=0;i<Size;i++)
        {
            var neighbors=Atlas.Links[i];
            for(int j=0;j<neighbors.Length;j++)
            {
                Assert.AreEqual(neighbors[j],Destination.GateAt(i,j).Other);
                foreach(int other in neighbors)
                    if(other!=neighbors[j])Assert.Greater((Gate(i,neighbors[j])-Gate(i,other)).magnitude,400);
            }
            if(!Atlas.OnRing(i))continue;
            Assert.AreEqual(Gate(i,Prev(i)),Lane(i,0));
            Assert.AreEqual(Gate(i,Next(i)),Lane(i,1));
            Assert.AreEqual(Vector3.zero,Lane(i,.5f));
        }
    }

    [Test]
    public void ReachOneRingFromEverySectorWithAStarterEngine()
    {
        var world=World.Found();
        for(int i=0;i<Size;i++)
        {
            FuelTests.FreshTank(world);
            var f=new FlightModel {sector=i,world=world,visited=1<<i};
            f.Join();
            for(int t=0;t<7000 && f.mode!=Guidance.Highway;t++)
                f.Advance(.02f,0,Vector3.zero,Vector2.zero,false,false,1);
            Assert.AreEqual(Guidance.Highway,f.mode,Atlas.Names[i]);
            Assert.AreEqual(Atlas.NearestRing(i),f.sector);
            Assert.IsFalse(f.approachRing);
        }
    }

    [Test]
    public void PersistentMouseSteeringAndRecenter()
    {
        var f=new FlightModel();
        f.helm.Place(new Vector2(4,0),1000);
        Assert.AreEqual(Vector2.zero,f.helm.Command());
        f.helm.Move(new Vector2(96,0),1000);
        float half=f.helm.Command().x;
        Assert.Greater(half,0);Assert.Less(half,.5f);
        for(int i=0;i<50;i++)Tick(f);
        float first=f.attitude.eulerAngles.y;
        for(int i=0;i<50;i++)Tick(f);
        Assert.Greater(f.attitude.eulerAngles.y,first+6);
        f.helm.Center();
        float spin=f.angular.y;
        Tick(f);
        Assert.Less(f.angular.y,spin);Assert.Greater(f.angular.y,0);
        for(int i=0;i<120;i++)Tick(f);
        Assert.Less(f.angular.magnitude,.01f);
        Assert.AreEqual(Vector3.zero,f.position);
    }

    [Test]
    public void StrafeIsIndependentOfNoseAndBoost()
    {
        foreach(var axis in new[]{Vector2.left,Vector2.right,Vector2.up,Vector2.down})
        {
            var f=new FlightModel {attitude=Quaternion.Euler(13,50,24)};
            var first=f.attitude;
            for(int i=0;i<100;i++)f.Advance(.01f,0,Vector3.zero,axis,false,false,2);
            var expected=first*new Vector3(axis.x,axis.y,0);
            Assert.Greater(Vector3.Dot(f.velocity,expected),74);
            Assert.Less(Quaternion.Angle(f.attitude,first),.05f);
            Assert.Less(Mathf.Abs(Vector3.Dot(f.velocity,f.Forward)),.001f);
            Assert.AreEqual(1f,f.boost);
        }
    }

    [Test]
    public void CursorGainAndInversionPreserveSpeedLimit()
    {
        var h=new MouseHelm();
        h.Move(new Vector2(40,0),900);
        float slow=h.Command().x;
        h.Center();h.sensitivity=2;
        h.Move(new Vector2(40,0),900);
        Assert.Greater(h.Command().x,slow);
        h.Center();h.invertY=true;
        h.Move(new Vector2(0,2000),900);
        Assert.AreEqual(Vector2.down,h.Command());
        h.Move(new Vector2(2000,2000),900);
        Assert.LessOrEqual(h.Command().magnitude,1.00001f);
    }
}
