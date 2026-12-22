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
        for(int i=0;i<35 && sim.transits<4;i++)Call("Fly",1f,0f,Vector3.zero);
        Assert.AreEqual(15,sim.visited);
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
            KeyDown(Key.W);yield return null;
            Assert.Greater((float)type.GetField("speed").GetValue(controller),0);
            Release();yield return null;
            KeyDown(Key.F);yield return null;
            var model=(Gex.FlightModel)type.GetField("flight").GetValue(controller);
            Assert.AreNotEqual(Gex.Guidance.Manual,model.mode);
            Release();yield return null;
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.updateMode=oldMode;
            InputSystem.settings.backgroundBehavior=oldBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode=oldFocus;
        }
        LogAssert.NoUnexpectedReceived();
    }
#endif
}
