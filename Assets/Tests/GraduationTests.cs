using System.Collections;
using System.IO;
using System.Linq;
using Gex;
using Gex.Universe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class GraduationTests
{
    [Test]
    public void AllAcademiesAcceptAnySpeciesWithoutAllegiance()
    {
        for(int a=0;a<Atlas.Nations;a++)
        for(int r=0;r<Atlas.Species.Length;r++)
        {
            var w=World.Graduate("Алекс Вега","Ветер",r,a,Pilot.PortraitStart(r),44+4*a+r);
            Assert.AreEqual(Atlas.Capitals[a],w.Flagship.sector);
            Assert.AreEqual(w.HomeCity(w.Flagship.sector),w.dock);
            Assert.AreEqual(Site.City,w.sites[w.dock].kind);
            Assert.AreEqual(a,w.sites[w.dock].owner);
            Assert.AreEqual(Atlas.Player,w.Flagship.owner);
            Assert.AreEqual(r,w.people[w.pilot.father].race);
            Assert.AreNotEqual(w.pilot.portrait,w.people[w.pilot.father].portrait);
            Assert.IsTrue(w.standing.All(x=>x==0));
            Assert.AreEqual(750,w.Cash);
            Assert.AreEqual(1,w.locker[Goods.Gun]);
            Assert.AreEqual(1,w.locker[Goods.Engine]);
            Assert.AreEqual(0,w.locker[Goods.Shield]);
            var job=w.jobs.First(c=>w.sites[c.site].sector==w.Flagship.sector && c.quantity==8 && !c.taken);
            var fields=new System.Collections.Generic.List<Deposit>();
            var flight=new FlightModel {world=w,sector=w.Flagship.sector,position=w.Flagship.pos.Vector()};
            flight.NearbyDeposits(job.good,fields);
            Assert.AreEqual(w.Flagship.sector,fields[0].sector);
            Assert.GreaterOrEqual(fields[0].reserve-fields[0].claimed,8);
            Assert.AreEqual(0,flight.FuelFor(Destination.For(w.sites[w.dock])));
            w.Validate();
        }
        Assert.IsFalse(Pilot.ValidName("   "));
        Assert.IsFalse(Pilot.ValidName("…"));
        Assert.IsFalse(Pilot.ValidName(new string('А',Pilot.Limit+1)));
        Assert.IsFalse(Pilot.ValidName("<b>Вега</b>"));
    }

    [UnityTest]
    public IEnumerator EnterNameChooseCapitalGraduateSaveLoadAndFly()
    {
        yield return SceneManager.LoadSceneAsync("Assets/GEX/Sokol/SokolFlight.unity");
        yield return null;
        var demo=Camera.main.GetComponent("SokolDemo");
        var type=demo.GetType();
        object Call(string method,params object[] args)=>type.GetMethod(method).Invoke(demo,args);
        object Prop(string name)=>type.GetProperty(name).GetValue(demo);
        World Current()=>(World)type.GetField("world").GetValue(demo);
        Assert.IsTrue((bool)Prop("enrolling"));
        Assert.IsNotNull(GameObject.Find("Город · выпускной ангар"));
        var oldMode=InputSystem.settings.updateMode;
        var bg=InputSystem.settings.backgroundBehavior;
        var focus=InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.updateMode=InputSettings.UpdateMode.ProcessEventsManually;
        var keys=InputSystem.AddDevice<Keyboard>();
        string temp=Path.Combine(Application.temporaryCachePath,"GexTests",System.Guid.NewGuid().ToString("N"));
        type.GetField("testDirectory").SetValue(demo,temp);
        try
        {
            Call("Species",3);
            Call("Origin",5);
            Call("TurnPortrait",-1);
            Call("BeginIdentity",1);
            void Enter(string text)
            {
                foreach(char ch in text)
                {
                    var letter=TextEvent.Create(keys.deviceId,ch);
                    InputSystem.QueueEvent(ref letter);
                }
                InputSystem.Update();
            }
            Enter("Свет Неба");
            InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W,Key.V,Key.Space,Key.B,Key.M,Key.F));
            InputSystem.Update();
            yield return null;
            Assert.IsFalse((bool)Prop("deskOpen"));
            Assert.IsFalse((bool)type.GetField("mapOpen").GetValue(demo));
            Assert.AreEqual(0,Current().tick);
            Assert.IsFalse((bool)Call("Store",false));
            InputSystem.QueueStateEvent(keys,new KeyboardState());InputSystem.Update();
            Call("BeginIdentity",2); Enter("Семь Лун");
            Call("Graduate");
            yield return null;
            var w=Current();
            Assert.AreEqual("Свет Неба",w.pilot.name);
            Assert.AreEqual("Семь Лун",w.pilot.company);
            Assert.AreEqual(24,w.pilot.portrait);
            Assert.AreEqual(3,w.Flagship.sector);
            Assert.AreEqual(0,w.tick);
            Assert.IsTrue((bool)Prop("atAcademy"));
            Assert.IsTrue((bool)Call("Store",false));
            Call("LeaveCity");
            yield return null;
            Assert.IsTrue(w.pilot.departed);
            Assert.AreEqual(-1,w.dock);
            Assert.IsNull(GameObject.Find("Город · выпускной ангар"));
            Call("Restore");
            yield return null;
            w=Current();
            Assert.IsTrue((bool)Prop("atAcademy"));
            Assert.AreEqual("Семь Лун",w.pilot.company);
            Assert.IsFalse(w.pilot.departed);
            Call("CityDesk");Call("NewSession");
            Call("CancelEnrollment");
            Assert.AreSame(w,Current());
            Assert.IsTrue((bool)Prop("deskOpen"));
            Assert.IsTrue(w.dock>=0);
            Call("ShowBay");Call("LeaveCity");Call("Fly",1f,1f,Vector3.zero);
            Assert.Greater((float)type.GetField("speed").GetValue(demo),1);
            Assert.AreEqual(1,Call("Count",type.GetField("engine").GetValue(demo)));
            w.Validate();
        }
        finally
        {
            InputSystem.RemoveDevice(keys);
            InputSystem.settings.updateMode=oldMode;
            InputSystem.settings.backgroundBehavior=bg;
            InputSystem.settings.editorInputBehaviorInPlayMode=focus;
            if(File.Exists(Path.Combine(temp,"ring.save")))File.Delete(Path.Combine(temp,"ring.save"));
            if(Directory.Exists(temp) && Directory.GetFileSystemEntries(temp).Length==0)Directory.Delete(temp);
        }
        LogAssert.NoUnexpectedReceived();
    }
}
