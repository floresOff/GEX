using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Controls;
using static Gex.SectorNetwork;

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
        public FlightModel flight=new FlightModel();
        public bool mapOpen, help, mouseSteering;
        public float clock;
        public string notice="";
        public float until;
        Camera view;
        SectorView space;
        NavigationUI hud;
        float azimuth,elevation=11,distance=28,nextPulse;
        public bool settingsOpen;
        public bool Steering { get; private set; }
        bool waitForRelease, suppressFire;
        const string Pref="GEX.Helm.";
        AudioSource audioOut;
        AudioClip ping, jump;
        public Camera View=>view;
        void Start()
        {
            LoadControls();
            view=GetComponent<Camera>();
            view.farClipPlane=12500;
            space=new GameObject("Секторы").AddComponent<SectorView>();
            space.Setup(this);
            hud=new NavigationUI(this);
            audioOut=gameObject.AddComponent<AudioSource>();
            audioOut.playOnAwake=false;
            ping=Tone(620,1070,.12f);
            jump=Tone(220,48,.85f);
            SetView(cockpit);
        }
        AudioClip Tone(float a,float b,float duration)
        {
            var samples=new float[(int)(24000*duration)];
            float phase=0;
            for(int i=0;i<samples.Length;i++)
            {
                float t=(float)i/samples.Length;
                phase+=Mathf.Lerp(a,b,t)*Mathf.PI*2/24000;
                samples[i]=Mathf.Sin(phase)*Mathf.Sin(t*Mathf.PI)*(1-t)*.24f;
            }
            var clip=AudioClip.Create("Signal",samples.Length,1,24000,false);
            clip.SetData(samples,0);return clip;
        }
        public void Say(string msg,bool transit=false)
        {
            until=clock+2.35f;
            notice=msg;
            if(audioOut)audioOut.PlayOneShot(transit?jump:ping);
        }
        void OnDestroy()
        {
            if(space)Destroy(space.gameObject);
            if(ping)Destroy(ping);if(jump)Destroy(jump);
            hud?.Dispose();
            if(Steering)SetMouse(false);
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
            if(!view)view=GetComponent<Camera>();
            view.nearClipPlane=inside?.025f:.25f;
            view.fieldOfView=(inside?67:52)+Mathf.Clamp01(speed/700)*9;
            ship.glazing.enabled=!inside;
            var t=ship.transform;
            if(inside)transform.SetPositionAndRotation(ship.pilotEye.position,ship.pilotEye.rotation);
            else
            {
                var look=t.rotation*Quaternion.Euler(elevation,azimuth,0);
                var shift=Vector3.ClampMagnitude(flight.velocity-t.forward*Vector3.Dot(flight.velocity,t.forward),80)*.014f;
                transform.SetPositionAndRotation(t.position+t.up*1.6f-look*Vector3.forward*distance-shift,look);
            }
            if(space)space.Follow(transform.position,clock);
        }
        public void Fly(float dt,float thrust,Vector3 turn)=>Simulate(dt,thrust,turn,Vector2.zero,false,false);
        public void Simulate(float dt,float thrust,Vector3 turn,Vector2 strafe,bool boost,bool brake)
        {
            int engines=Count(engine);
            int sector=flight.sector;
            var old=flight.mode;
            // Keep the frame input constant, integrate short steps even on a slow frame.
            while(dt>0)
            {
                float step=Mathf.Min(dt,1/100f);
                flight.Advance(step,thrust,turn,strafe,boost,brake,engines);
                dt-=step;
            }
            speed=flight.velocity.magnitude;
            ship.transform.SetPositionAndRotation(flight.position,flight.attitude);
            if(sector!=flight.sector)
            {
                space.Show(flight.sector);
                Say("ПЕРЕХОД   /   "+Names[flight.sector].ToUpperInvariant(),true);
            }
            else if(old!=flight.mode && flight.mode==Guidance.Highway)Say("Захват магистрали");
            else if(old==Guidance.Pilot && flight.mode==Guidance.Manual && speed<.1f && engines>0)Say("Точка достигнута");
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


        void LoadControls()
        {
            var helm=flight.helm;
            helm.sensitivity=Mathf.Clamp(PlayerPrefs.GetFloat(Pref+"Gain",1),.2f,3);
            helm.deadZone=Mathf.Clamp(PlayerPrefs.GetFloat(Pref+"Dead",.045f),0,.25f);
            helm.response=Mathf.Clamp(PlayerPrefs.GetFloat(Pref+"Damping",.13f),.045f,.28f);
            helm.invertY=PlayerPrefs.GetInt(Pref+"Invert")==1;
        }
        public void Settings(bool open)
        {
            if(settingsOpen==open)return;
            settingsOpen=open;
            if(open)
            {
                SetMouse(false);help=false;
                hud.ResetSlider();
                return;
            }
            var helm=flight.helm;
            PlayerPrefs.SetFloat(Pref+"Gain",helm.sensitivity);
            PlayerPrefs.SetFloat(Pref+"Dead",helm.deadZone);
            PlayerPrefs.SetFloat(Pref+"Damping",helm.response);
            PlayerPrefs.SetInt(Pref+"Invert",helm.invertY?1:0);

            PlayerPrefs.Save();
            waitForRelease=true;
        }
        void Capture(bool active)
        {
            if(Steering==active)return;
            Steering=active;
            flight.helm.Center();
            if(active) { azimuth=0;elevation=11;SetView(cockpit); }
            Cursor.lockState=active?CursorLockMode.Locked:CursorLockMode.None;
            Cursor.visible=!active;
        }
        public void SetMouse(bool enabled)
        {
            mouseSteering=enabled;
            Capture(enabled);
            flight.helm.Center();
            if(!enabled)waitForRelease=true;
        }
        public void Map(bool open)
        {
            mapOpen=open;
            if(open){SetMouse(false);help=false;}
            else waitForRelease=true;
        }
        public void Pilot()
        {
            Map(false);
            if(Count(engine)==0){Say("Нет двигателей");return;}
            if(flight.mode==Guidance.Pilot){flight.Cancel();Say("Автопилот выключен");}
            else {flight.Navigate(flight.target);Say("Автопилот   /   "+flight.target.Title);}
        }
        public void ResetFlight()
        {
            flight=new FlightModel();LoadControls();
            space.Show(0);
            speed=clock=azimuth=until=0;
            distance=28;elevation=11;help=false;
            ship.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            SetMouse(false);Map(false);hud.Home();SetView(cockpit);
        }
        // A quick key press can start and end between frames. Keep the press until consumed.
        readonly System.Collections.Generic.HashSet<Key> presses=new();
        void OnEnable()=>InputSystem.onEvent+=ReadKey;
        void OnDisable()
        {
            InputSystem.onEvent-=ReadKey;
            if(Steering)SetMouse(false);
            presses.Clear();
        }
        void ReadKey(InputEventPtr evt,InputDevice device)
        {
            if(device is not Keyboard || (!evt.IsA<StateEvent>() && !evt.IsA<DeltaStateEvent>()))return;
            foreach(var key in evt.EnumerateChangedControls(device))
                if(key is KeyControl button && button.ReadValueFromEvent(evt)>.5f)
                    presses.Add(button.keyCode);
        }
        void OnApplicationFocus(bool focus)
        {
            if(!focus){presses.Clear();SetMouse(false);}
        }
        void Update()
        {
            try {ReadControls();}
            finally {presses.Clear();}
        }
        void ReadControls()
        {
            var k=Keyboard.current; var m=Mouse.current;
            bool Held(Key key)=>k!=null && k[key].isPressed;
            bool Tap(Key key)=>presses.Contains(key);
            float Axis(Key plus,Key minus)=>(Held(plus)?1:0)-(Held(minus)?1:0);
            if(Tap(Key.F2)){Settings(!settingsOpen);return;}
            if(settingsOpen)
            {
                if(Tap(Key.Escape) || Tap(Key.Enter))Settings(false);
                else hud.InputSettings();
                return;
            }
            if(Tap(Key.M)){Map(!mapOpen);return;}
            if(Tap(Key.Escape))
            {
                if(mapOpen)Map(false);
                else if(help)help=false;
                else if(Steering)SetMouse(false);
                else Settings(true);
                return;
            }
            if(mapOpen)
            {
                if(Tap(Key.G))Pilot();
                else if(Tap(Key.Home)||Tap(Key.R))hud.Home();
                else hud.InputMap();
                return;
            }
            if(m!=null && !m.leftButton.isPressed)waitForRelease=false;
            if(m!=null && !Steering && m.leftButton.wasPressedThisFrame && !waitForRelease)
            {
                if(hud.QuickMap()){Map(true);return;}
                if(hud.QuickSettings()){Settings(true);return;}
                if(hud.QuickCamera()){waitForRelease=true;azimuth=0;elevation=11;SetView(!cockpit);return;}
            }
            if(Tap(Key.H))help=!help;
            if(Tap(Key.R)){ResetFlight();return;}
            if(Tap(Key.V)){azimuth=0;elevation=11;SetView(!cockpit);}
            bool shift=Held(Key.LeftShift)||Held(Key.RightShift);
            if(!Held(Key.Space))suppressFire=false;
            bool toggle=shift && Tap(Key.Space);
            if(toggle)
            {
                suppressFire=true;
                SetMouse(!mouseSteering);
            }
            if(Tap(Key.Digit1))Toggle(gun);
            if(Tap(Key.Digit2))Toggle(engine);
            if(Tap(Key.Digit3))Toggle(shield);
            if(Tap(Key.G)){SetMouse(false);Pilot();}
            if(Tap(Key.F))
            {
                SetMouse(false);
                if(Count(engine)>0)flight.Join();else Say("Нет двигателей");
            }
            if(Tap(Key.Z))
            {
                flight.Cancel();flight.assist=!flight.assist;
                Say(flight.assist?"Стабилизация включена":"Свободный дрейф");
            }
            if(Tap(Key.T))
            {
                flight.Cancel();
                flight.target=new Destination(flight.sector,(Landmark)(((int)flight.target.kind+1)%4));
                Say(flight.target.Title);
            }
            if(Held(Key.Space) && !suppressFire && clock>=nextPulse)
            {Pulse();nextPulse=clock+.17f;}
            float dt=Mathf.Min(Time.deltaTime,.125f);
            clock+=dt;
            var turn=new Vector3(Axis(Key.DownArrow,Key.UpArrow), Axis(Key.RightArrow,Key.LeftArrow), Axis(Key.Q,Key.E));
            if(m!=null)
            {
                bool held=m.leftButton.isPressed;
                var pointer=m.position.ReadValue();
                bool wasSteering=Steering;
                Capture(mouseSteering || (held && !waitForRelease));
                if(Steering && !wasSteering && held)
                {
                    var nose=(Vector2)view.WorldToScreenPoint(flight.position+flight.Forward*1700);
                    flight.helm.Place(pointer-nose,Screen.height);
                }
                else if(Steering && wasSteering && !toggle)
                {
                    flight.helm.Move(m.delta.ReadValue(),Screen.height);
                }
                else if(!Steering && !cockpit && m.middleButton.isPressed)
                {
                    var delta=m.delta.ReadValue();
                    azimuth+=delta.x*.23f;elevation=Mathf.Clamp(elevation-delta.y*.23f,-80,80);
                }
                if(!cockpit)distance=Mathf.Clamp(distance-m.scroll.ReadValue().y*.027f,18,80);
            }
            var strafe=new Vector2(Axis(Key.D,Key.A),(shift && !suppressFire?1:0)-(Held(Key.C)?1:0));
            Simulate(dt,Axis(Key.W,Key.S),turn,strafe,Held(Key.Tab),Held(Key.X));
            SetView(cockpit);
        }
        void OnGUI(){hud?.Draw();}
    }
}
