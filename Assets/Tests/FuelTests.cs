using Gex;
using Gex.Universe;
using NUnit.Framework;
using UnityEngine;
using static Gex.SectorNetwork;

public class FuelTests
{
    // Independent flight cases reuse the same atlas. Each starts with a new opening balance.
    public static void FreshTank(World w)
    {
        var v=w.Flagship;
        w.ledger.opening[Goods.Fuel]+=v.Plan.tank-v.fuel;
        v.fuel=v.Plan.tank;
        v.spentRange=0;
    }

    [Test]
    public void DriftBoostAndTwoExpressDirectionsHaveDifferentCosts()
    {
        var w=World.Found();
        var v=w.Flagship;
        var model=new FlightModel {world=w,velocity=Vector3.forward*100,assist=false};
        for(int i=0;i<75;i++)
            model.Advance(.02f,0,Vector3.zero,Vector2.zero,false,false,2);
        Assert.Greater(model.position.magnitude,145);
        Assert.AreEqual(0,v.spentRange);
        var before=model.position;
        model.Advance(.02f,1,Vector3.zero,Vector2.zero,true,false,2);
        Assert.AreEqual((model.position-before).magnitude*World.BoostRate,v.spentRange,.01f);
        foreach(int sign in new[]{-1,1})
        {
            FreshTank(w);
            var f=new FlightModel {world=w,sector=0,mode=Guidance.Highway,lane=.5f,direction=sign,position=Rail(0,.5f,sign)};
            for(int i=0;i<430;i++)f.Advance(.02f,0,Vector3.zero,Vector2.zero,false,false,2);
            Assert.Greater(f.transits,0);
            Assert.AreEqual(8.6f*World.RailRate*GreatRing.Speed,v.spentRange,2f);
        }
        w.Validate();
    }

    [Test]
    public void EmergencyThrustGetsToDockAndMeteredPumpResumesFlight()
    {
        var w=World.Graduate("Ада Рид","Полярная",0,0,5);
        var v=w.Flagship;
        var dock=w.sites[w.dock];
        w.Burn(v,v.Range+1);
        var f=new FlightModel {world=w,sector=dock.sector};
        Assert.IsTrue(f.Emergency);
        for(int i=0;i<100;i++)
            f.Advance(.02f,1,Vector3.zero,Vector2.right,true,false,1);
        Assert.AreEqual(1,f.boost);
        Assert.AreEqual(48,f.velocity.magnitude,.01f);
        f.Navigate(Destination.For(dock));
        for(int i=0;i<5500 && f.mode==Guidance.Pilot;i++)
            f.Advance(.02f,0,Vector3.zero,Vector2.zero,false,false,1);
        Assert.AreEqual(Guidance.Manual,f.mode);
        Assert.Less((f.position-dock.pos.Vector()).magnitude,330f);
        long cash=w.Cash;
        int stock=dock.stock[Goods.Fuel];
        int amount=w.FuelQuote(dock,v,5,out var bill);
        Assert.AreEqual(5,amount);
        Assert.Greater(bill,0);
        Assert.IsTrue(w.Refuel(5));
        Assert.AreEqual(cash-bill,w.Cash);
        Assert.AreEqual(stock-amount,dock.stock[Goods.Fuel]);
        Assert.IsFalse(f.Emergency);
        Assert.Greater(f.CruiseLimit(1),48);
        w.Validate();
    }
}
