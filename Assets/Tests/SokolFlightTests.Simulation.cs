using NUnit.Framework;
using Gex;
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
        for(int i=0;i<4500 && f.transits<4;i++) Tick(f);
        Assert.AreEqual(4,f.transits);
        Assert.AreEqual(15,f.visited);
        Assert.AreEqual(0,f.sector);
        f.Join();
        Tick(f);
        Assert.AreEqual(Guidance.Manual,f.mode);
        Assert.Greater(f.velocity.magnitude,200);
    }
    [Test]
    public void AutopilotCanReachAllStationsFromEachSector()
    {
        for(int i=0;i<Size;i++)for(int j=0;j<Size;j++)
        {
            var f=new FlightModel {sector=i};
            f.Navigate(new Destination(j,Landmark.Port));
            for(int t=0;t<6500 && f.mode==Guidance.Pilot;t++)Tick(f);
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
            Assert.AreEqual(Gate(i,Prev(i)),Lane(i,0));
            Assert.AreEqual(Gate(i,Next(i)),Lane(i,1));
            Assert.AreEqual(Vector3.zero,Lane(i,.5f));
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
