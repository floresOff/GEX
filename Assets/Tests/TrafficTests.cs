using System;
using System.Collections.Generic;
using System.Linq;
using Gex.Universe;
using NUnit.Framework;

public class TrafficTests
{
    static float DistanceSquared(Place origin,Place relative)
    {
        float motion=Place.Dot(relative,relative);
        float t=motion==0?0:Math.Max(0,Math.Min(1,-Place.Dot(relative,origin)/motion));
        var point=origin+relative*t;
        return Place.Dot(point,point);
    }
    [Test]
    public void CourageAndStormChooseDifferentGatesForTheSameDestination()
    {
        var world=World.Found(217);
        var ship=world.ships.First(v=>v.hull==Hull.Courier);
        ship.sector=0;ship.pos=default;
        var pilot=world.people[ship.captain];
        foreach(var treaty in world.treaties)treaty.value=50;
        Array.Clear(world.danger,0,world.danger.Length);
        world.danger[4]=90;world.storm=4;
        pilot.fatigue=0;pilot.courage=100;pilot.ambition=95;
        var urgent=world.Plot(ship,5,default);
        pilot.courage=0;pilot.ambition=5;
        var careful=world.Plot(ship,5,default);
        Assert.IsTrue(urgent.Express);
        Assert.AreEqual(4,urgent.Next);
        Assert.AreEqual(TravelStyle.Risk,urgent.style);
        Assert.AreEqual(1,careful.Next);
        Assert.AreEqual(TravelStyle.Careful,careful.style);
        Assert.Less(careful.exposure,urgent.exposure);
        Assert.Greater(careful.seconds,urgent.seconds);
        Assert.AreEqual(urgent.seconds,careful.fastest);
        var heavy=world.ships.First(v=>v.hull==Hull.Heavy);
        Assert.AreEqual(0,world.Plot(heavy,5,default).lanes);
    }

    [Test]
    public void CrossingTrafficReservesTheSweptSpaceAndMinersUseDifferentFaces()
    {
        var world=World.Found(70419);
        var local=new List<Vessel>[Atlas.Count];
        for(int i=0;i<local.Length;i++)local[i]=new List<Vessel>();
        int pickups=0,jumps=0,boarding=0;
        for(int tick=0;tick<200;tick++)
        {
            world.Step();
            foreach(var list in local)list.Clear();
            foreach(var v in world.ships)
            {
                if(!v.Active || v.id==world.personalShip)continue;
                if(v.task==Activity.ToPickup)
                {
                    if(v.pay>0 && v.cost>0 && v.pay<=v.cost)Assert.Fail("Unfunded third-party route");
                    pickups++;
                }
                if(v.task==Activity.Embark)
                {
                    if(world.people[v.passenger].reservation!=v.id+1)Assert.Fail("Missing passenger");
                    boarding++;
                }
                if(v.launches>0)jumps++;
                var motion=v.pos-v.last;
                foreach(var other in local[v.sector])
                {
                    float gap=v.Radius+other.Radius;
                    if(DistanceSquared(v.last-other.last,motion-(other.pos-other.last))<gap*gap)
                        Assert.Fail($"Close approach at {tick}: {v.CallSign} / {other.CallSign}");
                }
                foreach(var station in world.LocalStations(v.sector))
                {
                    float gap=(station.id<Atlas.Count?150:96)+v.Radius;
                    if(DistanceSquared(v.last-station.pos,motion)<gap*gap)
                        Assert.Fail($"Unsafe arrival at {tick}: {v.CallSign} / {station.name}");
                }
                local[v.sector].Add(v);
            }
        }
        Assert.Greater(pickups,0);
        Assert.Greater(jumps,0);
        Assert.Greater(boarding,0);
        Assert.Greater(world.ledger.sidesteps,0);
        Assert.Greater(world.ledger.voyages,200);
        world.Validate();
    }

    [Test]
    public void APassengerLineDoesNotLeaveWithoutAReservation()
    {
        var w=World.Found(173);
        var liner=w.ships.First(v=>v.hull==Hull.Liner);
        var origin=liner.pos;
        foreach(var p in w.people)if(w.LookingForPassage(p))p.openBoarding=500;
        w.Advance(40);
        Assert.AreEqual(0,liner.launches);
        Assert.AreEqual(0,(liner.pos-origin).Length);
        var customer=w.people.First(p=>w.LookingForPassage(p) && w.Location(p)!=liner.sector);
        customer.openBoarding=0;
        liner.wait=0;
        foreach(var ship in w.ships)
            if(ship!=liner && ship.hull==Hull.Liner)ship.wait=120;
        w.Step();
        Assert.AreEqual(Activity.Embark,liner.task);
        Assert.AreEqual(liner.id+1,customer.reservation);
        Assert.AreEqual(-1,customer.ship);
        var destination=customer.preferred;
        for(int i=0;i<600 && customer.home!=destination;i++)w.Step();
        Assert.AreEqual(destination,customer.home);
        Assert.AreEqual(0,customer.reservation);
        Assert.Greater(liner.launches,0);
        w.Validate();
    }
}
