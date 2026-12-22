using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Gex
{
    [RequireComponent(typeof(Camera))]
    public sealed class SokolDemo : MonoBehaviour
    {
        public SokolRig ship;
        public SokolModule gun, engine, shield;
        public Material starlight, beam;
        public bool cockpit;
        public float speed;
        float azimuth, elevation = 19, distance = 25, nextPulse;
        bool showHelp = true;
        Camera view;
        Transform sky;

        void Start()
        {
            // Fixed stars and a sparse nearby field for motion cues.
            var random = new System.Random(737);
            float Sample() => (float)random.NextDouble();
            var points = new Vector3[3200*3];
            var indices = new int[points.Length];
            for (int i=0; i<points.Length; i+=3)
            {
                float y = Sample()*2-1, r = Mathf.Sqrt(1-y*y), a = Sample()*Mathf.PI*2;
                var dir = new Vector3(Mathf.Cos(a)*r,y,Mathf.Sin(a)*r);
                var xAxis = Vector3.Cross(dir,Vector3.up).normalized * (.42f+Sample()*1.25f);
                var yAxis = Vector3.Cross(dir,xAxis);
                var center = dir*890;
                points[i] = center-xAxis-yAxis;
                points[i+1] = center+yAxis;
                points[i+2] = center+xAxis-yAxis;
                for(int j=i;j<i+3;j++) indices[j]=j;
            }
            sky = new GameObject("Sky").transform;
            sky.gameObject.AddComponent<MeshFilter>().mesh = new Mesh {vertices=points,triangles=indices};
            sky.gameObject.AddComponent<MeshRenderer>().sharedMaterial = starlight;
            SetView(cockpit);
        }

        public void Toggle(SokolModule model)
        {
            foreach(var slot in ship.mounts)
                if (slot.Accepts(model))
                {
                    if(slot.installed) slot.Remove();
                    else slot.Install(model);
                }
        }

        public int Count(SokolModule model)
        {
            int n=0;
            foreach(var slot in ship.mounts)
                if (slot.Accepts(model) && slot.installed) n++;
            return n;
        }

        public void SetView(bool inside)
        {
            cockpit=inside;
            if(!view) view=GetComponent<Camera>();
            view.nearClipPlane = inside ? .025f : .2f;
            view.fieldOfView = inside ? 67 : 49;
            ship.glazing.enabled = !inside;
            var t=ship.transform;
            if(inside) transform.SetPositionAndRotation(ship.pilotEye.position,ship.pilotEye.rotation);
            else
            {
                var look=t.rotation*Quaternion.Euler(elevation,azimuth,0);
                transform.SetPositionAndRotation(t.position+t.up*.72f-look*Vector3.forward*distance,look);
            }
            if(sky) sky.position=transform.position;
        }

        public void Fly(float dt,float thrust, Vector3 turn)
        {
            int engines=Count(engine);
            speed=Mathf.Clamp(speed+thrust*dt*28*engines, -15, 75*engines);
            if(engines==0) speed=0;
            ship.transform.Rotate(turn*dt*56);
            ship.transform.position+=ship.transform.forward*(speed*dt);
        }

        public void Pulse()
        {
            foreach(var slot in ship.mounts)
            {
                if(!slot.Accepts(gun) || !slot.installed) continue;
                var outlet=slot.installed.outlet;
                var trace=new GameObject("Pulse").AddComponent<LineRenderer>();
                trace.sharedMaterial=beam;
                trace.startWidth=.09f;
                trace.endWidth=.025f;
                trace.SetPosition(0,outlet.position);
                trace.SetPosition(1,outlet.position+outlet.forward*175);
                Destroy(trace.gameObject,.055f);
            }
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var k=Keyboard.current;
            if(k==null) return;
            bool Held(Key key) => k[key].isPressed;
            bool Tap(Key key) => k[key].wasPressedThisFrame;
            float Axis(Key plus,Key minus) => (Held(plus)?1:0)-(Held(minus)?1:0);
            if(Tap(Key.V)) SetView(!cockpit);
            if(Tap(Key.H)) showHelp=!showHelp;
            if(Tap(Key.Digit1)) Toggle(gun);
            if(Tap(Key.Digit2)) Toggle(engine);
            if(Tap(Key.Digit3)) Toggle(shield);
            if(Tap(Key.R))
            {
                ship.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                speed=azimuth=0; distance=25; elevation=19;
            }
            if(Held(Key.Space) && Time.time>=nextPulse) {Pulse(); nextPulse=Time.time+.17f;}
            var mouse=Mouse.current;
            if(mouse!=null && !cockpit)
            {
                if(mouse.leftButton.isPressed)
                {
                    var delta=mouse.delta.ReadValue()*.19f;
                    azimuth+=delta.x;
                    elevation=Mathf.Clamp(elevation-delta.y,-89,89);
                }
                distance=Mathf.Clamp(distance-mouse.scroll.ReadValue().y*.02f,16,55);
            }
            Fly(Time.deltaTime, Axis(Key.W,Key.S),new Vector3(Axis(Key.DownArrow,Key.UpArrow),
                Axis(Key.D,Key.A),Axis(Key.Q,Key.E)*1.5f));
#endif
            SetView(cockpit);
        }

        void OnGUI()
        {
            if (!showHelp) return;
            GUI.Box(new Rect(16,16,410,80),"");
            GUI.Label(new Rect(30,22,390,68),
                $"ОТЗ   /   СОКОЛ   ·   S      {speed:F0} м/с     V  Камера    H  Скрыть\n"+
                $"1  Пушки ({Count(gun)})     2  Двигатели ({Count(engine)})     3  Щит ({Count(shield)})\n"+
                "W S   /   A D   /   ↑ ↓   /   Q E      Пробел  Огонь     R  Сброс");
        }
    }
}
