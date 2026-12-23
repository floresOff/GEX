using System.Linq;
using Gex.Universe;
using NUnit.Framework;
using UnityEngine;

public class GovernanceTests
{
    static World Start(int seed)=>World.Graduate("Алекс Вега","Орбита",0,0,0,seed);

    [Test]
    public void GeographyIsCanonicalButTheFirstDecisionsHaveDifferentInputs()
    {
        var worlds=new[]{Start(70419),Start(573010),Start(31415),Start(77733)};
        foreach(var w in worlds)
        {
            CollectionAssert.AreEqual(Atlas.Rulers,w.rulers);
            CollectionAssert.AreEqual(Atlas.Rulers,w.opening.district);
            Assert.AreEqual(0,w.opening.changed);
            Assert.AreEqual(21000000,w.opening.endowment.Sum());
            Assert.AreEqual(6,w.opening.theme.Distinct().Count());
            Assert.AreEqual(Atlas.Nations,Atlas.Ring.Select(s=>w.rulers[s]).Distinct().Count());
            Assert.AreEqual(750,w.Cash);
            Assert.IsEmpty(w.districts);
            Assert.IsEmpty(w.forces);
            Assert.IsEmpty(w.payroll);
            w.Validate();
        }
        Assert.AreEqual(worlds.Length,worlds.Select(w=>string.Join(",",w.opening.endowment)).Distinct().Count());
        Assert.AreEqual(worlds.Length,worlds.Select(w=>string.Join(",",w.sunlight)).Distinct().Count());
        Assert.AreEqual(worlds.Length,worlds.Select(w=>string.Join(",",w.sites.Select(s=>s.kind))).Distinct().Count());
        Assert.AreEqual(JsonUtility.ToJson(worlds[0]),JsonUtility.ToJson(Start(70419)));
    }

    [Test]
    public void LearningUsesCompletedObservationsAndSurvivesUnitySave()
    {
        var w=Start(77733);
        w.Advance(World.Window);
        Assert.IsNotEmpty(w.channels);
        Assert.IsTrue(w.networks.All(n=>n.learned==0));
        Assert.IsTrue(w.channels.Any(f=>f.coverage>0));
        w.Advance(3*World.Window);
        w.Validate();
        for(int i=0;i<Atlas.Nations;i++)
        {
            Assert.Greater(w.networks[i].learned,0);
            Assert.Greater(w.Adviser(i,Forecast.Voyage).learned,0);
            Assert.AreNotSame(w.networks[i].weights,w.networks[Atlas.Player].weights);
        }
        Assert.AreEqual(0,w.networks[Atlas.Player].scans);
        var fork=JsonUtility.FromJson<World>(JsonUtility.ToJson(w));
        fork.Validate();fork.Advance(120);w.Advance(120);
        Assert.AreEqual(JsonUtility.ToJson(w),JsonUtility.ToJson(fork));
        Assert.AreEqual(Pilot.StartingCash,w.Cash);
        Assert.AreEqual(w.pilot.graduationCity,w.dock);
    }

    [Test]
    public void SalaryIsAccruedAndOnlyTheOwnerCanAuthoriseWork()
    {
        var w=World.Found(7);long money=w.TotalMoney();
        int who=w.people.First(p=>w.Applicant(p) && w.Location(p)==0).id;
        long before=w.Cash;
        Assert.IsTrue(w.Hire(who));
        Assert.AreEqual(before,w.Cash);
        Assert.IsFalse(w.Hire(who));
        var p=w.people[who];
        int daily=w.Salary(p);
        w.Advance(100);
        Assert.AreEqual(before,w.Cash);
        Assert.IsTrue(w.Dismiss(who));
        Assert.AreEqual(before-(daily*100+World.Day-1)/World.Day,w.Cash);
        int team=w.CreateFleet("Звезда");
        Assert.IsTrue(w.Group(team).paused);
        Assert.IsFalse(w.Join(w.personalShip,team));
        Assert.IsFalse(w.Grant(0,1000,true));
        Assert.IsFalse(w.Permit(0,3,2000));
        Assert.IsFalse(w.Extend(0,Site.Port));
        Assert.AreEqual(money,w.TotalMoney());
        w.Validate();
    }

    [Test]
    public void PaidConstructionHasPrivateStoresAndARevocableBudget()
    {
        var w=World.Found(7);
        Assert.IsTrue(w.Build(0,0,Site.Solar));
        var hub=w.sites.Last();
        int who=w.people.First(p=>w.Applicant(p) && w.Location(p)==0).id;
        Assert.IsTrue(w.Hire(who,-1,hub.id));
        Assert.IsFalse(w.Extend(hub.id,Site.Farm));
        for(int t=0;t<2000 && hub.manager<0;t++)w.Step();
        Assert.AreEqual(who,hub.manager);
        Assert.AreEqual(0,hub.access);
        Assert.IsTrue(w.Extend(hub.id,Site.Water));
        var module=w.sites.Last();
        Assert.AreSame(hub,w.Root(module));
        Assert.Greater((module.pos-hub.pos).Length,417);
        Assert.IsTrue(module.Project);
        var prior=w.Cash;
        Assert.IsTrue(w.Grant(hub.id,12500,false));
        Assert.AreEqual(prior-12500,w.Cash);
        Assert.AreEqual(2,w.Domains(hub.governor));
        Assert.IsFalse(w.Extend(hub.id,Site.Metals));
        var fork=JsonUtility.FromJson<World>(JsonUtility.ToJson(w));
        fork.Validate();
        Assert.IsTrue(fork.CancelOffice(hub.governor));
        Assert.IsFalse(fork.CancelOffice(hub.governor));
        Assert.AreEqual(prior,fork.Cash);
        Assert.AreEqual(0,fork.sites[module.id].governor);
        Assert.IsTrue(w.Post(who,Profession.Recruit));
        Assert.IsNull(w.Office(1));
        Assert.AreEqual(prior,w.Cash);
        w.Validate();
    }
}
