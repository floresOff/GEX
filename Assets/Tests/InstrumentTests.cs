using System;
using System.Collections;
using System.IO;
using Gex;
using Gex.Universe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class InstrumentTests
{
    [Test]
    public void ScreensHaveExactRatiosAndProfilesAreIndependent()
    {
        foreach(var rack in Dashboard.Layouts)
        for(int i=0;i<rack.slots.Length;i++)
        {
            var slot=rack.slots[i];
            Assert.AreEqual(Dashboard.RatiosNumeric[(int)slot.shape],slot.face.width/slot.face.height,.0001f);
            Assert.LessOrEqual(Mathf.Abs(slot.face.xMin),Dashboard.Width/2+.001f);
            Assert.LessOrEqual(Mathf.Abs(slot.face.xMax),Dashboard.Width/2+.001f);
            Assert.LessOrEqual(Mathf.Abs(slot.face.yMin),Dashboard.Height/2+.001f);
            Assert.LessOrEqual(Mathf.Abs(slot.face.yMax),Dashboard.Height/2+.001f);
            Assert.IsTrue(slot.Accepts(slot.preset),rack.name);
            for(int j=0;j<i;j++) Assert.IsFalse(slot.face.Overlaps(rack.slots[j].face),rack.name);
        }
        foreach(Hull hull in Enum.GetValues(typeof(Hull)))
            Assert.IsTrue(CockpitProfile.Default(new Vessel{hull=hull}).Valid());
        var book=new CockpitProfiles();
        var a=new Vessel {id=30,hull=Hull.Gas};
        var b=new Vessel {id=31,hull=Hull.Gas};
        var preset=book.Find(a);
        preset.screens[0].widget=Readout.Hold;
        preset.screens[2].tint=4;
        book.Put(preset);
        preset.screens[0].widget=Readout.Market;
        Assert.AreEqual(Readout.Hold,book.Find(a).screens[0].widget);
        Assert.AreEqual(Readout.Reserve,book.Find(b).screens[0].widget);
        Assert.IsFalse(preset.Valid(),"1:5 cannot render market labels");
        Assert.Throws<InvalidDataException>(()=>book.Put(preset));
    }

    [Test]
    public void CampaignStoresConfirmedProfilesOnly()
    {
        var world=World.Found(793);
        var state=new Campaign {world=world,flight=new FlightModel {world=world}};
        var profile=CockpitProfile.Default(world.Flagship);
        profile.SetLayout(5);
        profile.hideRepeaters=true;
        profile.screens[3].north=true;
        profile.screens[3].range=4;
        profile.screens[3].contacts=2;
        state.profiles.Put(profile);
        string path=Path.Combine(Application.temporaryCachePath,"GexTests",Guid.NewGuid()+".screen");
        try
        {
            state.Write(path);
            var copy=Campaign.Read(path);
            var restored=copy.profiles.Find(copy.world.Flagship);
            Assert.AreEqual(5,restored.layout);
            Assert.IsTrue(restored.hideRepeaters);
            Assert.IsTrue(restored.screens[3].north);
            Assert.AreEqual(4,restored.screens[3].range);
            Assert.AreEqual(2,restored.screens[3].contacts);
            restored.screens[3].range=-1;
            Assert.Throws<InvalidDataException>(()=>copy.Validate());
        }
        finally { if(File.Exists(path))File.Delete(path); }
    }

    [UnityTest]
    public IEnumerator SeatedClicksDriveSystemsAndNeverSteerTheHull()
    {
        yield return SceneManager.LoadSceneAsync("Assets/GEX/Sokol/SokolFlight.unity");
        yield return null;
        var camera=Camera.main;
        var demo=camera.GetComponent("SokolDemo");
        demo.GetType().GetMethod("OpenTestFlight").Invoke(demo,null);
        var type=demo.GetType();
        object Call(string method,params object[] args)=>type.GetMethod(method).Invoke(demo,args);
        object Prop(string name)=>type.GetProperty(name).GetValue(demo);
        var ship=(Component)type.GetField("ship").GetValue(demo);
        var model=(FlightModel)type.GetField("flight").GetValue(demo);
        var original=ship.transform.rotation;
        var oldMode=InputSystem.settings.updateMode;
        var oldBackground=InputSystem.settings.backgroundBehavior;
        var oldFocus=InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.updateMode=InputSettings.UpdateMode.ProcessEventsManually;
        var keys=InputSystem.AddDevice<Keyboard>();
        var mouse=InputSystem.AddDevice<Mouse>();
        try
        {
            void KeyPress(Key key)
            {
                InputSystem.QueueStateEvent(keys,key==Key.None?new KeyboardState():new KeyboardState(key));
                InputSystem.Update();
            }
            Vector2 Point(int index,float u=.5f,float v=.5f)
            {
                var slot=((CockpitProfile)Prop("instruments")).Rack.slots[index];
                var p=slot.face;
                var local=new Vector3(p.x+p.width*u,-p.y-p.height*v,0);
                return camera.WorldToScreenPoint(ship.transform.TransformPoint(new Vector3(0,.976f,3.588f)+local));
            }
            void Pointer(Vector2 position,int button=-1,Vector2 delta=default,Vector2 scroll=default)
            {
                var s=new MouseState{position=position,delta=delta,scroll=scroll};
                if(button>=0)s=s.WithButton((MouseButton)button);
                InputSystem.QueueStateEvent(mouse,s);
                InputSystem.Update();
            }
            KeyPress(Key.V);
            yield return null;
            KeyPress(Key.None);
            yield return null;
            Assert.IsTrue(Resources.Load<Shader>("CockpitGlass").isSupported);
            var panel=ship.transform.Find("Бортовые приборы");
            Assert.IsNotNull(panel);
            Assert.Greater(panel.GetComponent<MeshFilter>().sharedMesh.vertexCount,200);
            bool originalAssist=model.assist;
            Pointer(Point(0),(int)MouseButton.Left);
            yield return null;
            Assert.AreEqual(!originalAssist,model.assist,"flight toggle");
            Assert.IsFalse((bool)Prop("Steering"));
            Pointer(Point(0));yield return null;
            Pointer(Point(1),-1,default,new Vector2(0,120));
            yield return null;
            Assert.AreEqual(1,((CockpitProfile)Prop("instruments")).screens[1].range);
            Pointer(Point(1),(int)MouseButton.Right);yield return null;
            Assert.IsTrue((bool)Prop("panelsOpen"));
            Pointer(Point(1));yield return null;
            var draft=(CockpitProfile)Prop("draft");
            var world=(World)type.GetField("world").GetValue(demo);
            int tick=world.tick;
            for(int i=0;i<Dashboard.Layouts.Length;i++)
            {
                draft.SetLayout(i);
                yield return null;
                Assert.Greater(panel.GetComponent<MeshFilter>().sharedMesh.vertexCount,200);
            }
            draft.SetLayout(0);
            draft.screens[2].widget=Readout.Modules;
            Assert.AreEqual(tick,world.tick);
            KeyPress(Key.Enter);yield return null;
            KeyPress(Key.None);yield return null;
            Assert.IsFalse((bool)Prop("panelsOpen"));
            KeyPress(Key.F4);yield return null;
            KeyPress(Key.None);yield return null;
            Assert.IsTrue((bool)Prop("focused"));
            var shield=type.GetField("shield").GetValue(demo);
            Pointer(Point(2,.5f,.865f),(int)MouseButton.Left);yield return null;
            Assert.AreEqual(0,Call("Count",shield));
            Pointer(Point(2));yield return null;
            KeyPress(Key.Home);yield return null;
            KeyPress(Key.None);yield return null;
            var delta=new Vector2(26,-15);
            Pointer(Point(1),(int)MouseButton.Middle,delta);
            yield return null;
            Assert.IsTrue((bool)Prop("LookingAround"));
            Pointer(Point(2));yield return null;
            Pointer(Point(2,.5f,.865f),(int)MouseButton.Left);yield return null;
            Assert.AreEqual(1,Call("Count",shield),"perspective-correct hit after turning head");
            Assert.IsFalse((bool)Prop("Steering"));
            Assert.Less(Quaternion.Angle(original,ship.transform.rotation),.01f);
            Pointer(Point(2));yield return null;
            KeyPress(Key.F3);yield return null;
            KeyPress(Key.None);yield return null;
            ((CockpitProfile)Prop("draft")).SetLayout(7);
            KeyPress(Key.Escape);yield return null;
            Assert.AreEqual(0,((CockpitProfile)Prop("instruments")).layout,"cancel restores screen layout");
            LogAssert.NoUnexpectedReceived();
        }
        finally
        {
            InputSystem.RemoveDevice(mouse);InputSystem.RemoveDevice(keys);
            InputSystem.settings.updateMode=oldMode;
            InputSystem.settings.backgroundBehavior=oldBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode=oldFocus;
        }
    }
}
