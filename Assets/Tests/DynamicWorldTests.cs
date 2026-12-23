using System.Linq;
using Gex.Universe;
using NUnit.Framework;
using UnityEngine;
using static Gex.Universe.Goods;

public class DynamicWorldTests
{
    [Test]
    public void CalendarAndHistoricalSamplesUseSimulationTime()
    {
        Assert.AreEqual("28.02.001",World.Calendar(58*World.Day,false));
        Assert.AreEqual("01.03.001",World.Calendar(59*World.Day,false));
        Assert.AreEqual("01.01.002  00:00",World.Calendar(World.Year));
        var world=World.Graduate("Алекс Вега","Орбита",0,0,0,70419);
        var first=world.almanac.Single();
        Assert.AreNotSame(world.bank,first.bank);
        var money=world.TotalMoney();
        world.Advance(World.Day);
        world.Validate();
        Assert.AreEqual(2,world.almanac.Count);
        var end=world.almanac.Last();
        Assert.AreEqual(world.tick,end.tick);
        Assert.Greater(end.volume.Sum(),0);
        Assert.IsTrue(end.cents.Where((c,i)=>end.volume[i]>0).Any(c=>c%100!=0));
        Assert.AreEqual(first.prices[Fuel]*100,first.Hundredths(Fuel));
        var legacy=new Snapshot {cents=null};
        legacy.prices[Fuel]=8;
        Assert.AreEqual(800,legacy.Hundredths(Fuel));
        Assert.Greater(end.deliveries,0);
        Assert.AreEqual(world.ActiveShips.Count(v=>v.owner!=World.Player),end.fleet.Sum());
        Assert.AreEqual(Atlas.Count,end.districts.Sum());
        Assert.AreEqual(21000000L,first.bank.Sum());
        Assert.AreEqual(world.opening.endowment[0],first.bank[0]);
        Assert.AreEqual(money,world.TotalMoney());
        Assert.AreEqual(Pilot.StartingCash,world.Cash);
    }

    [Test]
    public void LiveEscortsSurviveUnitySerializationAndReturnToDuty()
    {
        var world=World.Graduate("Алекс Вега","Орбита",0,0,0,70419);
        Vessel leader=null;
        for(int i=0;i<580 && leader==null;i++)
        {
            world.Step();
            leader=world.ActiveShips.Find(v=>v.formed && v.route.Active);
        }
        Assert.NotNull(leader);
        var guard=world.ships[leader.wing-1];
        Assert.AreEqual(Activity.Escort,guard.task);
        Assert.AreEqual(leader.id+1,guard.escorted);
        Assert.AreEqual(leader.sector,guard.sector);
        Assert.IsTrue(guard.Plan.duty==Duty.Escort);
        Assert.IsTrue(world.Decision(leader).Contains(guard.CallSign));
        Assert.AreEqual(world.RouteLine(leader),world.RouteLine(guard));
        var clone=JsonUtility.FromJson<World>(JsonUtility.ToJson(world));
        clone.Validate();
        Assert.AreEqual(leader.wing,clone.ships[leader.id].wing);
        var trips=guard.trips;
        for(int i=0;i<310 && guard.escorted!=0;i++)
        {
            world.Step();
            clone.Step();
            if(leader.wing>0)Assert.AreEqual(leader.sector,guard.sector);
        }
        Assert.AreEqual(0,guard.escorted);
        Assert.Greater(guard.trips,trips);
        Assert.Greater(world.ledger.escortedHops,0);
        world.Validate();clone.Validate();
        Assert.AreEqual(JsonUtility.ToJson(world),JsonUtility.ToJson(clone));
    }

    [Test]
    public void UpgradeRetainsThePilotBalancesCargoAndClaims()
    {
        var world=World.Graduate("Мира Грин","Дальний рейс",0,1,1,1776);
        world.Advance(10);
        var credits=world.bank.ToArray();
        var cargo=world.cargo.ToArray();
        var inbound=world.sites.Sum(s=>s.incoming.Sum());
        int date=world.tick,id=world.personalShip;
        world.version=4;
        world.wars=null;world.rulers=null;world.nations=null;world.almanac=null;world.history=null;
        world.UpgradeInstitutions();
        world.Validate();
        Assert.AreEqual(World.Format,world.version);
        Assert.AreEqual(credits,world.bank);
        Assert.AreEqual(cargo,world.cargo);
        Assert.AreEqual(inbound,world.sites.Sum(s=>s.incoming.Sum()));
        Assert.AreEqual(date,world.tick);
        Assert.AreEqual(id,world.personalShip);
        Assert.AreEqual("Мира Грин",world.pilot.name);
        Assert.AreEqual(Atlas.Nations,world.nations.Length);
        Assert.AreEqual(Atlas.Rulers,world.rulers);
        Assert.AreNotSame(Atlas.Rulers,world.rulers);
        Assert.AreEqual(0,world.wars.Count);
        world.Advance(12);world.Validate();
    }

    [Test]
    public void YardQuotesReactToShortagesAndRejectStaleOrders()
    {
        var world=World.Found(7441);
        var yard=world.sites.First(s=>s.kind==Site.Yard && !s.Ordered);
        long cash=world.Cash;
        int normal=world.PriceOf(yard,Hull.Courier);
        int stock=yard.stock[Engine];
        yard.stock[Engine]=0;
        Assert.Greater(world.PriceOf(yard,Hull.Courier),normal);
        yard.stock[Engine]=stock;
        int original=world.ticker[Battery];
        world.ticker[Battery]*=2;
        Assert.Greater(world.PriceOf(yard,Hull.Courier),normal);
        Assert.IsFalse(world.OrderShip(yard.id,Hull.Courier,normal));
        Assert.AreEqual(cash,world.Cash);
        Assert.IsFalse(yard.Ordered);
        world.ticker[Battery]=original;
        Assert.IsTrue(world.OrderShip(yard.id,Hull.Courier,normal));
        Assert.AreEqual(cash-normal,world.Cash);
        world.Validate();
    }

    [Test]
    public void AnEmbargoRespectsSpecificTimeLimitedConcessions()
    {
        var world=World.Found(217);
        int owner=world.rulers[0];
        int visitor=(owner+1)%Atlas.Nations;
        var treaty=world.Pair(visitor,owner);
        treaty.value=-76;
        Assert.IsTrue(world.Allowed(visitor,owner,Medicine));
        Assert.IsFalse(world.CanMine(visitor,0,Ore));
        treaty.licensedSide=visitor;treaty.licenseSector=0;treaty.licenseGood=Ore;treaty.rightsUntil=2;
        Assert.IsTrue(world.CanMine(visitor,0,Ore));
        Assert.IsFalse(world.CanMine(visitor,0,Ice));
        world.Advance(2);
        Assert.IsFalse(world.CanMine(visitor,0,Ore));
        treaty.freeUntil=world.tick+1;
        Assert.AreEqual(0,world.Tariff(visitor,owner));
        Assert.IsTrue(world.Allowed(visitor,owner,Engine));
        world.Step();
        Assert.Greater(world.Tariff(visitor,owner),0);
        Assert.IsFalse(world.Allowed(visitor,owner,Engine));
        world.Validate();
    }

    [Test]
    public void ShipWearFollowsWorkAndRespectsPlayerOwnership()
    {
        var world=World.Graduate("Алекс Вега","Орбита",0,0,0,70419);
        var ship=world.ActiveShips.First(v=>v.owner!=World.Player && v.Plan.duty==Duty.Trade);
        var pilot=world.Flagship;
        long before=ship.Wear;
        ship.miles+=5000;ship.launches++;ship.trips++;ship.damageTaken+=2;
        Assert.AreEqual(before+5000+800+900+9000,ship.Wear);
        ship.miles+=(int)(ship.ServiceDue-ship.Wear);
        Assert.AreEqual(100,ship.WearPercent);
        Assert.Greater(ship.fittings[World.ServicePart(ship)],0);
        pilot.miles=(int)pilot.ServiceLife;
        Assert.AreEqual(-1,World.ServicePart(pilot));
        world.Advance(100);
        Assert.AreEqual(1,ship.services);
        Assert.Less(ship.WearPercent,100);
        Assert.AreEqual(0,pilot.services);
        Assert.AreEqual(Pilot.StartingCash,world.Cash);
        Assert.AreEqual(0,world.ledger.dismantled);
        world.Validate();
    }

    [Test]
    public void DamagedAutopilotMustReachTheSupplierBeforeRepair()
    {
        var world=World.Found(47362);
        var ship=world.ActiveShips.First(v=>v.owner!=World.Player && v.Plan.duty==Duty.Trade && v.dock>=0);
        ship.health=39;ship.wait=0;ship.dock=-1;
        ship.pos=ship.last=new Place(0,1760,0);
        ship.berth=0;
        var cash=world.TotalMoney();
        world.Step();
        Assert.AreEqual(Activity.Service,ship.task);
        Assert.AreEqual(39,ship.health);
        Assert.GreaterOrEqual(ship.goal,0);
        var resumed=JsonUtility.FromJson<World>(JsonUtility.ToJson(world));
        for(int i=0;i<320 && ship.health<50;i++)
        {
            world.Step();
            resumed.Step();
        }
        Assert.AreEqual(100,ship.health);
        Assert.GreaterOrEqual(ship.dock,0);
        Assert.Greater(world.ledger.repairs,0);
        Assert.AreEqual(cash,world.TotalMoney());
        Assert.AreEqual(JsonUtility.ToJson(world),JsonUtility.ToJson(resumed));
        world.Validate();
    }
}
