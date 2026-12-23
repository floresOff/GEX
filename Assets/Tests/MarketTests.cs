using System.Linq;
using Gex.Universe;
using NUnit.Framework;
using UnityEngine;
using static Gex.Universe.Goods;

public class MarketTests
{
    static void Dock(World world,Station station)
    {
        world.Undock();
        world.Flagship.sector=station.sector;
        world.Flagship.pos=station.pos+new Place(0,0,190);
        Assert.IsTrue(world.Dock(station.id),world.message);
    }

    [Test]
    public void TheBookIsFreeUntilSignedThenReservesStockSpaceAndTheExactPriceLadder()
    {
        var world=World.Found(484);
        var farm=world.sites.First(s=>s.kind==Site.Farm);
        var city=world.sites.First(s=>s.kind==Site.City);
        int demand=world.MarketDemand(city,Food);
        int quoted=world.Total(city,Food,10,false);
        long cash=world.Available(city.owner);
        int price=world.Bid(city,Food);
        Assert.Greater(demand,10);
        Assert.IsEmpty(world.jobs);
        Assert.IsFalse(world.Sign(city.id,Food,10,quoted+1));
        Assert.IsFalse(world.Sign(city.id,Food,demand+1,0));
        Assert.AreEqual(0,city.incoming[Food]);
        Assert.AreEqual(cash,world.Available(city.owner));
        Assert.IsTrue(world.Sign(city.id,Food,10,quoted),world.message);
        Assert.AreEqual(cash-quoted,world.Available(city.owner));
        Assert.AreEqual(demand-10,world.MarketDemand(city,Food));
        Assert.Less(world.Bid(city,Food),price);
        Assert.IsFalse(world.Sign(city.id,Food,10,quoted));
        Dock(world,farm);
        int stock=farm.stock[Food];
        int cost=world.Total(farm,Food,10,true);
        long before=world.Cash;
        Assert.IsTrue(world.Trade(farm.id,Food,10,true),world.message);
        Assert.AreEqual(stock-10,farm.stock[Food]);
        Assert.AreEqual(before-cost,world.Cash);
        Dock(world,city);
        int first=world.Total(city,Food,3,false);
        Assert.IsTrue(world.Trade(city.id,Food,3,false));
        Assert.AreEqual(first,world.Cash-(before-cost));
        Assert.AreEqual(7,city.incoming[Food]);
        Assert.AreEqual(quoted-first,world.jobs.Single().Outstanding);
        Assert.AreEqual(demand-10,world.Demand(city,Food));
        world.Validate();

        var restored=JsonUtility.FromJson<World>(JsonUtility.ToJson(world));
        restored.Validate();
        restored.Advance(32);
        Assert.AreEqual(quoted-first,restored.Total(restored.sites[city.id],Food,7,false));
        Assert.IsTrue(restored.Trade(city.id,Food,7,false),restored.message);
        Assert.AreEqual(before-cost+quoted,restored.Cash);
        Assert.IsEmpty(restored.jobs);
        Assert.AreEqual(1,restored.ledger.fulfilled);
        restored.Validate();
    }

    [Test]
    public void DemandIsSharedWithShipsAndCannotExceedActualStockNeedsOrFunds()
    {
        var w=World.Found(321);
        var station=w.sites.First(s=>s.kind==Site.City);
        int n=w.Demand(station,Medicine);
        int reserved=w.Total(station,Medicine,n,false);
        Assert.IsTrue(w.Sign(station.id,Medicine,n,reserved));
        Assert.AreEqual(0,w.Demand(station,Medicine));
        Assert.AreEqual(0,w.Supply(station,Medicine));
        Assert.AreEqual(0,w.Demand(station,Engine));
        long available=w.Available(station.owner);
        var request=w.jobs.Single();
        Assert.IsTrue(w.ReturnOrder(request));
        Assert.AreEqual(available+reserved,w.Available(station.owner));
        Assert.AreEqual(n,w.Demand(station,Medicine));
        Assert.IsFalse(w.ReturnOrder(request));
        w.Validate();
        long left=w.Available(station.owner);
        w.bank[World.Player]+=left;w.bank[station.owner]-=left;
        Assert.AreEqual(0,w.MarketDemand(station,Medicine));
        Assert.IsFalse(w.Sign(station.id,Medicine,1,w.Bid(station,Medicine)));
        w.Validate();
    }

    [Test]
    public void AnExpiredOrderReleasesOnlyTheUndeliveredPartWithoutAnyCashReward()
    {
        var w=World.Found(12);
        var city=w.sites.First(s=>s.kind==Site.City);
        var food=w.sites.First(s=>s.kind==Site.Farm);
        Assert.IsTrue(w.Sign(city.id,Food,8,w.Total(city,Food,8,false)));
        Dock(w,food);
        Assert.IsTrue(w.Trade(food.id,Food,3,true));
        Dock(w,city);
        Assert.IsTrue(w.Trade(city.id,Food,3,false));
        long balance=w.Cash;
        w.Advance(World.Day);
        Assert.AreEqual(balance,w.Cash);
        Assert.AreEqual(0,w.ledger.fulfilled);
        Assert.IsEmpty(w.jobs);
        w.Validate();
    }

    [Test]
    public void PromisingAndCancellingAnInboundLotCannotLowerYourOwnAskAtAPort()
    {
        var world=World.Found(197);
        var port=world.sites.First(s=>s.kind==Site.Port);
        int ask=world.Total(port,Ore,10,true);
        int pay=world.Total(port,Ore,10,false);
        Assert.IsTrue(world.Sign(port.id,Ore,10,pay));
        Assert.AreEqual(ask,world.Total(port,Ore,10,true));
        Assert.Greater(ask,pay);
        Assert.IsTrue(world.ReturnOrder(world.jobs.Single()));
        Assert.AreEqual(ask,world.Total(port,Ore,10,true));
        world.Validate();
    }

    [Test]
    public void ConstructionCreditsReturnToTheSiteIfItsSignedOrderIsWithdrawn()
    {
        var w=World.Found(903);
        Assert.IsTrue(w.Build(0,0,Site.Solar,0));
        var site=w.sites.Last();
        int fund=site.procurement;
        long available=w.Available(site.owner);
        Assert.IsTrue(w.Sign(site.id,Kit,2,w.Total(site,Kit,2,false)));
        Assert.Less(site.procurement,fund);
        Assert.AreEqual(available,w.Available(site.owner));
        w.Validate();
        Assert.IsTrue(w.ReturnOrder(w.jobs.Single()));
        Assert.AreEqual(fund,site.procurement);
        Assert.AreEqual(available,w.Available(site.owner));
        w.Validate();
    }
}
