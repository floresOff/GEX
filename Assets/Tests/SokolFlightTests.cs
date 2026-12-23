using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class SokolFlightTests
{
    [UnityTest]
    public IEnumerator PilotAndModules()
    {
        yield return SceneManager.LoadSceneAsync("Assets/GEX/Sokol/SokolFlight.unity");
        yield return null;
        var cam=Camera.main;
        Assert.IsNotNull(cam);
        var demo=cam.GetComponent("SokolDemo");
        demo.GetType().GetMethod("OpenTestFlight").Invoke(demo,null);
        Assert.IsNotNull(demo);
        var type=demo.GetType();
        object Call(string method,params object[] args) => type.GetMethod(method).Invoke(demo,args);
        object Field(string name) => type.GetField(name).GetValue(demo);
        var ship=(Component)Field("ship");
        var glass=ship.transform.Find("Canopy").GetComponent<Renderer>();
        Call("SetView",true);
        yield return null;
        Assert.AreEqual(ship.transform.Find("PilotEye").position,cam.transform.position);
        Assert.IsFalse(glass.enabled);
        Call("SetView",false);
        Assert.IsTrue(glass.enabled);
        Assert.Less(cam.transform.position.z,-10);
        foreach(var name in new[]{"gun","engine","shield"})
        {
            var model=Field(name);
            Call("Toggle",model);
            yield return null;
            Assert.AreEqual(0,Call("Count",model));
            if(name=="gun")
            {
                Call("Pulse");
                Assert.IsNull(GameObject.Find("Pulse"));
            }
            if(name=="engine")
            {
                Call("Fly",.1f,1f,Vector3.zero);
                Assert.AreEqual(0f,Field("speed"));
            }
            Call("Toggle",model);
            yield return null;
            Assert.AreEqual(name=="shield"?1:2,Call("Count",model));
        }
        Call("Fly",.1f,1f,Vector3.zero);
        Assert.Greater(ship.transform.position.z,0);
        Call("Pulse");
        Assert.IsNotNull(GameObject.Find("Pulse"));
        yield return new WaitForSeconds(.12f);
        Assert.IsNull(GameObject.Find("Pulse"));
        LogAssert.NoUnexpectedReceived();
    }

    [UnityTest]
    public IEnumerator ChartAndSectorHandoff()
    {
        yield return SceneManager.LoadSceneAsync("Assets/GEX/Sokol/SokolFlight.unity");
        yield return null;
        var controller=Camera.main.GetComponent("SokolDemo");
        controller.GetType().GetMethod("OpenTestFlight").Invoke(controller,null);
        var type=controller.GetType();
        var sim=(Gex.FlightModel)type.GetField("flight").GetValue(controller);
        void Call(string name,params object[] args)=>type.GetMethod(name).Invoke(controller,args);
        Call("Map",true);
        Assert.IsTrue((bool)type.GetField("mapOpen").GetValue(controller));
        var chart=type.GetField("hud",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(controller);
        var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        var chartType=chart.GetType();
        chartType.GetMethod("Dimensions",flags).Invoke(chart,null);
        foreach(var p in Gex.SectorNetwork.Hex)
        {
            var screen=chartType.GetMethod("Project",flags).Invoke(chart,new object[]{p});
            var hex=(Vector2)chartType.GetMethod("Inverse",flags).Invoke(chart,new object[]{screen});
            Assert.Less((p-hex).magnitude,.0001f);
        }
        var pick=chartType.GetMethod("World",flags).Invoke(chart,new object[]{2,Gex.SectorNetwork.Port[2]});
        chartType.GetField("mouse",flags).SetValue(chart,pick);
        chartType.GetMethod("Choose",flags).Invoke(chart,new object[]{true});
        Assert.AreEqual(2,sim.target.sector);
        Assert.AreEqual(Gex.Guidance.Pilot,sim.mode);
        Assert.IsFalse((bool)type.GetField("mapOpen").GetValue(controller));
        for(int i=0;i<60 && sim.mode==Gex.Guidance.Pilot;i++)Call("Fly",1f,0f,Vector3.zero);
        Assert.AreEqual(2,sim.sector);
        Assert.IsNotNull(GameObject.Find(Gex.SectorNetwork.Names[2]));
        Assert.IsNull(GameObject.Find(Gex.SectorNetwork.Names[0]));
        Assert.IsTrue(Resources.Load<Shader>("DeepSpace").isSupported);
        Call("ResetFlight");
        sim=(Gex.FlightModel)type.GetField("flight").GetValue(controller);
        sim.Join();
        int mask=0;
        foreach(int s in Gex.Universe.Atlas.Ring)mask|=1<<s;
        int stops=Gex.Universe.Atlas.Ring.Length;
        for(int i=0;i<stops*10 && sim.transits<stops;i++)Call("Fly",1f,0f,Vector3.zero);
        Assert.AreEqual(mask,sim.visited);
        Assert.AreEqual(0,sim.sector);
        yield return null;
        LogAssert.NoUnexpectedReceived();
    }

#if UNITY_EDITOR
    [UnityTest]
    public IEnumerator KeyboardMapCameraAndThrust()
    {
        yield return SceneManager.LoadSceneAsync("Assets/GEX/Sokol/SokolFlight.unity");
        yield return null;
        var controller=Camera.main.GetComponent("SokolDemo");
        controller.GetType().GetMethod("OpenTestFlight").Invoke(controller,null);
        var type=controller.GetType();
        bool Flag(string name)=>(bool)type.GetField(name).GetValue(controller);
        // Batch mode has no focused Game view. Deliver one deterministic input update per frame.
        var oldMode=InputSystem.settings.updateMode;
        var oldBackground=InputSystem.settings.backgroundBehavior;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        var oldFocus=InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.updateMode=InputSettings.UpdateMode.ProcessEventsManually;
        var keyboard=InputSystem.AddDevice<Keyboard>();
        var mouse=InputSystem.AddDevice<Mouse>();
        try
        {
            void KeyDown(Key key)
            {
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(key));
                InputSystem.Update();
                Assert.IsTrue(keyboard[key].isPressed,key.ToString());
            }
            void Release(){InputSystem.QueueStateEvent(keyboard,new KeyboardState()); InputSystem.Update();}
            Release();
            yield return null;
            var before=(float)type.GetField("clock").GetValue(controller);
            KeyDown(Key.M);
            var active=(System.Collections.Generic.HashSet<Key>)type.GetField("presses",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(controller);
            var queued=active.Contains(Key.M);
            yield return null;
            Assert.IsTrue(Flag("mapOpen"),$"queued={queued}, after={active.Contains(Key.M)}, time={before} to {type.GetField("clock").GetValue(controller)}, enabled={((Behaviour)controller).enabled}, current={Keyboard.current==keyboard}, button={keyboard.mKey.isPressed}, focus={Application.isFocused}");
            Release();yield return null;
            KeyDown(Key.Escape);
            yield return null;
            Assert.IsFalse(Flag("mapOpen"));
            Release();yield return null;
            KeyDown(Key.V);yield return null;
            Assert.IsTrue(Flag("cockpit"));
            Release();yield return null;
            var sim=(Gex.FlightModel)type.GetField("flight").GetValue(controller);
            foreach(var key in new[]{Key.A,Key.D,Key.LeftShift,Key.RightShift,Key.C})
            {
                sim.velocity=Vector3.zero;
                KeyDown(key);yield return null;
                var axis=key==Key.A?Vector3.left:key==Key.D?Vector3.right:key==Key.C?Vector3.down:Vector3.up;
                Assert.Greater(Vector3.Dot(sim.velocity,axis),0,key.ToString());
                Assert.AreEqual(Vector3.zero,sim.angular);
                Assert.AreEqual(1,sim.boost);
                Release();yield return null;
            }
            KeyDown(Key.F2);yield return null;
            Assert.IsTrue(Flag("settingsOpen"));
            var initial=sim.position;
            Release();yield return null;
            KeyDown(Key.D);yield return null;
            Assert.AreEqual(initial,sim.position);
            Release();yield return null;
            KeyDown(Key.Escape);yield return null;
            Assert.IsFalse(Flag("settingsOpen"));
            Release();yield return null;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.LeftShift,Key.Space));
            InputSystem.Update();yield return null;
            Assert.IsTrue(Flag("mouseSteering"));
            Assert.IsNull(GameObject.Find("Pulse"));
            Release();yield return null;
            KeyDown(Key.Escape);yield return null;
            Assert.IsFalse(Flag("mouseSteering"));
            Release();yield return null;
            foreach(bool inside in new[]{false,true})
            {
                type.GetMethod("SetView").Invoke(controller,new object[]{inside});
                var aim=(Vector2)Camera.main.WorldToScreenPoint(sim.position+sim.Forward*1700);
                var state=new MouseState{position=aim+Vector2.right*(Screen.height*.16f)};
                InputSystem.QueueStateEvent(mouse,state.WithButton(MouseButton.Left));
                InputSystem.Update();
                yield return null;
                Assert.Greater(sim.helm.Stick.x,.65f,"Cursor displacement");
                Assert.Greater(sim.angular.y,0,"Steering must yaw to the right in either camera");
                Assert.IsNull(GameObject.Find("Pulse"));
                InputSystem.QueueStateEvent(mouse,state.WithButton(MouseButton.Left,false));
                InputSystem.Update();
                yield return null;
                Assert.AreEqual(Vector2.zero,sim.helm.Stick);
            }
            KeyDown(Key.W);yield return null;
            Assert.Greater((float)type.GetField("speed").GetValue(controller),0);
            Release();yield return null;
            KeyDown(Key.F);yield return null;
            var model=(Gex.FlightModel)type.GetField("flight").GetValue(controller);
            Assert.AreNotEqual(Gex.Guidance.Manual,model.mode);
            Release();yield return null;
            bool ConsoleOpen()=>(bool)type.GetProperty("deskOpen").GetValue(controller);
            // Both edges may arrive before the next game update.
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.B));
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            InputSystem.Update();yield return null;
            Assert.IsTrue(ConsoleOpen(),"short B press");
            KeyDown(Key.Space);yield return null;
            Assert.AreEqual(0,(int)type.GetField("rate").GetValue(controller));
            Release();yield return null;
            var world=(Gex.Universe.World)type.GetField("world").GetValue(controller);
            int tick=world.tick;
            string temp=System.IO.Path.Combine(Application.temporaryCachePath,"GexTests",System.Guid.NewGuid().ToString("N"));
            type.GetField("testDirectory").SetValue(controller,temp);
            KeyDown(Key.F5);yield return null;
            Assert.AreEqual(tick,world.tick);
            string save=System.IO.Path.Combine(temp,"belts.save");
            Assert.IsTrue(System.IO.File.Exists(save));
            Release();yield return null;
            world.Advance(10);
            KeyDown(Key.F9);yield return null;
            var loaded=(Gex.Universe.World)type.GetField("world").GetValue(controller);
            Assert.AreNotSame(world,loaded);
            Assert.AreEqual(tick,loaded.tick);
            Assert.IsFalse(ConsoleOpen());
            Release();yield return null;
            System.IO.File.Delete(save);
            System.IO.Directory.Delete(temp);
        }
        finally
        {
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.updateMode=oldMode;
            InputSystem.settings.backgroundBehavior=oldBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode=oldFocus;
        }
        LogAssert.NoUnexpectedReceived();
    }
#endif
}
