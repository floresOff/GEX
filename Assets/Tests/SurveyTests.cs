using System.Collections;
using System.Linq;
using System.Reflection;
using Gex;
using Gex.Universe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class SurveyTests
{
    [Test]
    public void ANewAreaKeepsItsRegionButHasToBeDiscoveredAgain()
    {
        var world=World.Graduate("Ада Рид","Полярная",0,0,5,71);
        var field=world.fields.First(d=>Goods.Solid(d.good) && !d.Known(World.Player));
        int band=field.band;
        var point=field.pos;
        world.Undock();
        var ship=world.Flagship;
        ship.sector=field.sector;ship.pos=point;
        Assert.IsTrue(world.Pulse());
        Assert.IsTrue(field.Known(World.Player));
        Assert.IsFalse(world.Pulse());
        field.reserve=1;
        Assert.IsTrue(world.Mine(field.id));
        Assert.AreEqual(0,field.reserve);
        Assert.IsFalse(world.Mine(field.id));
        int until=field.respawnAt;
        ship.pos=new Place(0,2400,0);
        world.Advance(until-1);
        Assert.AreEqual(0,field.reserve);
        var restored=JsonUtility.FromJson<World>(JsonUtility.ToJson(world));
        world.Step();restored.Step();
        Assert.AreEqual(1,field.cycle);
        Assert.AreEqual(band,field.band);
        Assert.AreEqual(field.capacity,field.reserve);
        Assert.Greater((point-field.pos).Length,60);
        Assert.IsFalse(field.Known(World.Player));
        Assert.AreEqual(field.pos,restored.fields[field.id].pos);
        world.Validate();restored.Validate();
    }

    [Test]
    public void SunlightAndCloudsChangeActualFarmProduction()
    {
        var world=World.Found(9161);
        var farms=world.sites.Where(s=>s.kind==Site.Solar).OrderBy(s=>world.sunlight[s.sector]).ToArray();
        var dark=farms.First();var bright=farms.Last();
        Assert.Greater(world.sunlight[bright.sector],world.sunlight[dark.sector]*2);
        Assert.Greater(world.WorkRate(bright),world.WorkRate(dark));
        int clear=world.WorkRate(bright);
        world.storm=bright.sector;
        Assert.AreEqual(clear*23/100,world.WorkRate(bright));
        Assert.AreEqual(world.sunlight[bright.sector]*23/100,world.EffectiveLight(bright.sector));
    }

    [UnityTest]
    public IEnumerator PilotSurveysTheBeltDeploysAndRetrievesAProbe()
    {
        yield return SceneManager.LoadSceneAsync("Assets/GEX/Sokol/SokolFlight.unity");
        yield return null;
        var demo=Camera.main.GetComponent("SokolDemo");
        var type=demo.GetType();
        object Call(string method,params object[] args)=>type.GetMethod(method).Invoke(demo,args);
        Call("OpenTestFlight");
        var w=(World)type.GetField("world").GetValue(demo);
        var model=(FlightModel)type.GetField("flight").GetValue(demo);
        var field=w.fields.First(d=>d.good==Goods.Ore && d.sector==0);
        w.surveyRack=1;
        w.ledger.opening[Goods.Survey]++;
        Call("SetCourse",Destination.For(w.bands[field.band]),false);
        for(int i=0;i<60 && model.mode==Guidance.Pilot;i++)Call("Fly",1f,0f,Vector3.zero);
        Call("Survey",false);
        Assert.IsTrue(field.Known(World.Player));
        Call("SetCourse",Destination.For(field),false);
        for(int i=0;i<60 && model.mode==Guidance.Pilot;i++)Call("Fly",1f,0f,Vector3.zero);
        Call("Survey",true);
        yield return null;
        Assert.IsTrue(w.Covered(field));
        Assert.AreEqual(1,w.beacons.Count);
        Assert.IsNotNull(GameObject.Find("Разведка · "+Atlas.Names[0]));
        Assert.IsNotNull(GameObject.Find("Ресурсный зонд(Clone)"));
        Call("Map",true);
        var flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var hud=type.GetField("hud",flags).GetValue(demo);
        var layer=hud.GetType().GetField("layer",flags);
        hud.GetType().GetMethod("CenterOn",flags).Invoke(hud,new object[]{0,5f});
        layer.SetValue(hud,3);
        yield return null;
        yield return null;
        layer.SetValue(hud,4);
        yield return null;
        Call("Map",false);
        Call("Survey",true);
        yield return null;
        Assert.AreEqual(1,w.surveyRack);
        Assert.IsEmpty(w.beacons);
        Assert.IsTrue(w.Mine(field.id));
        w.Validate();
        LogAssert.NoUnexpectedReceived();
    }
}
