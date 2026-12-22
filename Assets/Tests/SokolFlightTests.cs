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
}
