using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Gex;
using Gex.Universe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class LivingWorldTests
{
    const string Scene="Assets/GEX/Sokol/SokolFlight.unity";

    [Test]
    public void EveryHullHasItsOwnThrustAndDockingProfile()
    {
        var world=World.Found();
        float speedAfterOneSecond=0;
        foreach(Hull hull in Enum.GetValues(typeof(Hull)))
        {
            FuelTests.FreshTank(world);
            var f=new FlightModel {world=world};
            var plan=Plans.For(hull);
            f.SetAirframe(plan);
            Assert.AreEqual(hull==Hull.Fighter?205:plan.speed,f.CruiseLimit(f.engineSlots),.1f,plan.name);
            for(int i=0;i<50;i++)f.Advance(.02f,1,Vector3.zero,Vector2.zero,false,false,f.engineSlots);
            if(hull==Hull.Fighter)speedAfterOneSecond=f.velocity.magnitude;
            if(plan.size=="L" || plan.size=="XL")Assert.Less(f.velocity.magnitude,speedAfterOneSecond*.5f,plan.name);
            var shop=world.sites[5];
            f.Navigate(Destination.For(shop));
            for(int i=0;i<9500 && f.mode==Guidance.Pilot;i++)f.Advance(.02f,0,Vector3.zero,Vector2.zero,false,false,f.engineSlots);
            Assert.AreEqual(shop.sector,f.sector,plan.name);
            Assert.AreEqual(Guidance.Manual,f.mode,plan.name);
            Assert.Less((f.position-shop.pos.Vector()).magnitude,330f,plan.name);
            Assert.Less(f.velocity.magnitude,1f,plan.name);
        }
    }

    [Test]
    public void TravelToEveryOrbitalDistrictAndResource()
    {
        var world=World.Found();
        foreach(var site in world.sites)
        {
            FuelTests.FreshTank(world);
            var f=new FlightModel { sector=(site.sector+4)%Atlas.Count, world=world };
            f.Navigate(Destination.For(site));
            int allowed=1000*(Atlas.Distance(f.sector,site.sector)+1);
            for(int i=0;i<allowed && f.mode==Guidance.Pilot;i++)f.Advance(.02f,0,Vector3.zero,Vector2.zero,false,false,2);
            Assert.AreEqual(site.sector,f.sector,site.name);
            Assert.AreEqual(Guidance.Manual,f.mode,site.name);
            Assert.Less((f.position-site.pos.Vector()).magnitude,330f,site.name);
            Assert.Less(f.velocity.magnitude,1f,site.name);
        }
        foreach(var field in world.fields)
        {
            FuelTests.FreshTank(world);
            var f=new FlightModel {sector=field.sector,world=world};
            f.Navigate(Destination.For(field));
            for(int i=0;i<2200 && f.mode==Guidance.Pilot;i++)f.Advance(.02f,0,Vector3.zero,Vector2.zero,false,false,2);
            Assert.AreEqual(Guidance.Manual,f.mode,field.id.ToString());
            Assert.Less((f.position-field.pos.Vector()).magnitude,360f);
        }
    }

    [Test]
    public void AutopilotAndManualFlightRespectIndustrialStations()
    {
        var world=World.Found(97);
        var station=world.sites.First(s=>s.id>=Atlas.Count && s.sector==0);
        var center=station.pos.Vector();
        var axis=Vector3.up;
        var f=new FlightModel { world=world,position=center-axis*430,attitude=Quaternion.FromToRotation(Vector3.forward,axis) };
        for(int i=0;i<480;i++)
        {
            f.Advance(.02f,1,Vector3.zero,Vector2.zero,false,false,2);
            Assert.GreaterOrEqual((f.position-center).magnitude,104.98f,"industrial hull penetration");
        }
        f.position=center-axis*530;
        f.velocity=Vector3.zero;
        f.Navigate(new Destination(0,Landmark.Point,center+axis*475));
        for(int i=0;i<1750 && f.mode==Guidance.Pilot;i++)f.Advance(.02f,0,Vector3.zero,Vector2.zero,false,false,2);
        Assert.AreEqual(Guidance.Manual,f.mode);
        Assert.Less((f.position-f.target.Position).magnitude,20f,"detour around station");
        f.Navigate(new Destination(0,Landmark.Point,center));
        Assert.AreEqual(station.id,f.target.id,"snap interior waypoint to berth");
    }

    [Test]
    public void FileRoundTripWithTradeAndConstructionInProgress()
    {
        var w=World.Found(219);
        Assert.IsTrue(w.Build(3,1,Site.City));
        Assert.IsTrue(w.OrderShip(1,Hull.Courier));
        w.Advance(23);
        var f=new FlightModel {world=w};
        f.Navigate(Destination.For(w.sites[10]));
        var save=new Campaign { world=w,flight=f,cockpit=true,fraction=.35f,pendingBerth=11,disabled=1<<Goods.Gun };
        string path=Path.Combine(Application.temporaryCachePath,"GexTests",Guid.NewGuid()+".test");
        save.Write(path);
        var copy=Campaign.Read(path);
        Assert.IsTrue(copy.cockpit);
        Assert.AreEqual(.35f,copy.fraction);
        Assert.AreEqual(11,copy.pendingBerth);
        Assert.AreEqual(1<<Goods.Gun,copy.disabled);
        Assert.AreEqual(f.target.id,copy.flight.target.id);
        Assert.AreEqual(f.target.label,copy.flight.target.label);
        Assert.AreEqual(w.ledger.money,copy.world.TotalMoney());
        Assert.IsTrue(copy.world.ships.Any(s=>s.quantity>0));
        Assert.IsTrue(copy.world.sites.Last().Building);
        copy.world.Advance(130); w.Advance(130);
        copy.world.Validate();w.Validate();
        Assert.AreEqual(JsonUtility.ToJson(w),JsonUtility.ToJson(copy.world));
        save.Write(path);
        Assert.AreEqual(153,Campaign.Read(path).world.tick);
        File.WriteAllText(path,"truncated");
        Assert.IsTrue(Campaign.TryRead(path,out var fallback,out var message),message);
        Assert.AreEqual(23,fallback.world.tick);
        Assert.IsFalse(Campaign.TryRead(path+".absent",out _,out _));
        foreach(string file in new[]{path,path+".bak"}) if(File.Exists(file)) File.Delete(file);
    }

    [Test]
    public void NoTradeDuplicatesOrFreeShips()
    {
        var w=World.Found();
        var yard=w.sites[1];
        var supplier=w.sites.First(s=>s.kind==Site.Engines);
        Assert.Greater(yard.stock[Goods.Engine],0);
        // Test an actual stockout without hard-coding it in the opening galaxy.
        supplier.stock[Goods.Engine]+=yard.stock[Goods.Engine];
        yard.stock[Goods.Engine]=0;
        Assert.IsTrue(w.OrderShip(1,Hull.Courier));
        w.Step();
        Assert.AreEqual(0,yard.orderLeft);
        Assert.Greater(w.MarketDemand(yard,Goods.Engine)+yard.incoming[Goods.Engine],0);
        Assert.IsFalse(w.Trade(0,Goods.Water,2,true));
        w.Advance(1000);
        w.Validate();
        Assert.Greater(w.ledger.voyages,200);
        Assert.Greater(w.ledger.ballots,0);
        Assert.Greater(w.ledger.batches,200);
        Assert.Greater(w.ledger.extracted[Goods.Ore],50);
        Assert.Greater(w.ledger.extracted[Goods.Gas],50);
        Assert.Greater(w.ledger.installed[Goods.Frame],4);
        Assert.AreEqual(1,w.ships.Count(s=>s.owner==World.Player && s.hull==Hull.Courier));
        Assert.AreEqual(w.people.Count,w.people.Select(p=>p.name).Distinct().Count());
    }

    [UnityTest]
    public IEnumerator CarryAResidentBetweenTwoCities()
    {
        yield return SceneManager.LoadSceneAsync(Scene);
        yield return null;
        var controller=Camera.main.GetComponent("SokolDemo");
        controller.GetType().GetMethod("OpenTestFlight").Invoke(controller,null);
        var type=controller.GetType();
        object Call(string method,params object[] args)=>type.GetMethod(method).Invoke(controller,args);
        var w=(World)type.GetField("world").GetValue(controller);
        var model=(FlightModel)type.GetField("flight").GetValue(controller);
        void Land(int site)
        {
            Call("SetCourse",Destination.For(w.sites[site]),true);
            for(int i=0;i<140 && model.mode==Guidance.Pilot;i++)Call("Fly",1f,0f,Vector3.zero);
            Assert.AreEqual(site,w.dock,"autodock · "+w.sites[site].name);
        }
        var guest=w.people.First(p=>w.LookingForPassage(p) && w.Location(p)==0);
        int start=guest.station, goal=guest.preferred;
        Assert.IsTrue(w.AcceptCharter(guest.id));
        Assert.IsTrue(w.OrderShip(5,Hull.Liner));
        for(int i=0;i<600 && w.sites[5].Ordered;i++)w.Step();
        var liner=w.ships.First(v=>v.owner==World.Player && v.hull==Hull.Liner);
        Land(start);
        Assert.IsTrue(guest.ship<0);
        var flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var ui=type.GetField("hud",flags).GetValue(controller);
        ui.GetType().GetMethod("OpenCharters",flags).Invoke(ui,new object[]{guest.id});
        yield return null;
        yield return null;
        Land(5);
        Call("ChangeShip",liner.id);
        Assert.AreEqual(liner.id,w.personalShip);
        yield return null;
        GameObject player=GameObject.Find(liner.CallSign+" · "+liner.Plan.name);
        Assert.IsNotNull(player);
        var meshes=player.GetComponentsInChildren<MeshFilter>();
        Assert.Greater(meshes.Length,3);
        Assert.IsTrue(meshes.All(m=>m.sharedMesh.vertexCount>0));
        Assert.Greater(meshes.Sum(m=>m.sharedMesh.vertexCount),1000);
        Call("Fit",Goods.Engine,false);
        yield return null;
        var refit=GameObject.Find(liner.CallSign+" · "+liner.Plan.name);
        Assert.IsNotNull(refit);
        Assert.AreNotSame(player,refit);
        Call("Fit",Goods.Engine,true);
        Land(start);
        Assert.AreEqual(liner.id,guest.ship);
        Assert.AreEqual(guest.id,liner.passenger);
        var copy=JsonUtility.FromJson<World>(JsonUtility.ToJson(w));
        copy.Validate();
        Assert.AreEqual(guest.id,copy.Flagship.passenger);
        long expected=w.Cash+w.fareHeld+w.grantHeld;
        Land(goal);
        Assert.AreEqual(expected,w.Cash);
        Assert.AreEqual(goal,guest.home);
        Assert.IsTrue(guest.followed);
        Assert.AreEqual(1,w.ledger.charters);
        Assert.AreEqual(0,w.charter);
        Assert.AreEqual(-1,liner.passenger);
        w.Validate();
        yield return null;
        LogAssert.NoUnexpectedReceived();
    }

    [UnityTest]
    public IEnumerator PilotFromMineToMillAndCheckAllPanels()
    {
        yield return SceneManager.LoadSceneAsync(Scene);
        yield return null;
        var controller=Camera.main.GetComponent("SokolDemo");
        controller.GetType().GetMethod("OpenTestFlight").Invoke(controller,null);
        var type=controller.GetType();
        object Call(string method,params object[] args)=>type.GetMethod(method).Invoke(controller,args);
        object Field(string name)=>type.GetField(name).GetValue(controller);
        var w=(World)Field("world");
        var model=(FlightModel)Field("flight");
        var field=w.fields.Find(d=>d.good==Goods.Ore && d.sector==0);
        var mill=w.sites.Find(s=>s.kind==Site.Metals && s.sector==0);
        int invoice=w.Total(mill,Goods.Ore,12,false);
        Assert.IsTrue(w.Sign(mill.id,Goods.Ore,12,invoice));
        Call("SetCourse",Destination.For(w.bands[field.band]),false);
        for(int i=0;i<60 && model.mode==Guidance.Pilot;i++)Call("Fly",1f,0f,Vector3.zero);
        Call("Survey",false);
        Call("SetCourse",Destination.For(field),false);
        for(int i=0;i<60 && model.mode==Guidance.Pilot;i++) Call("Fly",1f,0f,Vector3.zero);
        Call("Track");
        long old=w.Cash;
        for(int i=0;i<12;i++)
        {
            Assert.IsTrue(w.Mine(field.id),w.message);
            w.Step();
        }
        Call("SetCourse",Destination.For(mill),true);
        for(int i=0;i<60 && model.mode==Guidance.Pilot;i++) Call("Fly",1f,0f,Vector3.zero);
        Assert.AreEqual(mill.id,w.dock);
        Assert.IsTrue(w.Trade(mill.id,Goods.Ore,12,false),w.message);
        Assert.AreEqual(old+invoice,w.Cash);
        Assert.AreEqual(1,w.ledger.fulfilled);
        Assert.IsTrue((bool)type.GetProperty("deskOpen").GetValue(controller));
        var flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var ui=type.GetField("hud",flags).GetValue(controller);
        var page=ui.GetType().GetField("page",flags);
        foreach(var tab in Enum.GetValues(page.FieldType))
        {
            page.SetValue(ui,tab);
            yield return null;
            yield return null;
        }
        Call("Berth");
        Assert.AreEqual(-1,w.dock);
        Call("SetCourse",Destination.For(w.sites[7]),true);
        for(int i=0;i<80 && model.mode==Guidance.Pilot;i++)Call("Fly",1f,0f,Vector3.zero);
        Assert.AreEqual(7,model.sector);
        Assert.AreEqual(7,w.dock);
        Assert.IsNotNull(GameObject.Find(Atlas.Names[7]));
        w.Validate();
        Assert.IsTrue(Resources.Load<Shader>("DriftGas").isSupported);
        var portraits=Resources.Load<Texture2D>("Citizens");
        Assert.IsNotNull(portraits);
        Assert.AreEqual(portraits.width,portraits.height);
        Assert.GreaterOrEqual(portraits.width,800);
        Assert.IsTrue(w.people.All(p=>p.race==0?p.portrait<10:p.portrait/5==p.race+1));
        LogAssert.NoUnexpectedReceived();
    }
}
