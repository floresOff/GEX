using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Controls;
using static Gex.SectorNetwork;

namespace Gex
{
    [RequireComponent(typeof(Camera))]
    public sealed partial class SokolDemo : MonoBehaviour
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
            BeginCampaign();
            LoadControls();
            ship.transform.SetPositionAndRotation(flight.position,flight.attitude);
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
            if(world.pilot==null)Enroll(false);
            else if(InPort && world.dock==world.pilot.graduationCity && !world.pilot.departed && IsSokol)ShowBay();
            else if(InPort){hud.Inspect(world.dock);Desk(true);}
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
            EndIdentity();
            if(space)Destroy(space.gameObject);
            if(ping)Destroy(ping);if(jump)Destroy(jump);
            hud?.Dispose();
            if(Steering)SetMouse(false);
        }

        public void Toggle(SokolModule model)
        {
            if(world!=null)
            {
                if(world.locker[Module(model)]==0) { Say("Нужен модуль из дока"); return; }
                disabled^=1<<Module(model);
                UpdateFittings();
                Say(Universe.Goods.Name[Module(model)]+(Enabled(model)>0?" · включено":" · отключено"));
                if(model==engine && Enabled(model)==0) { flight.Cancel(true); autoDock=-1; }
                return;
            }
            foreach(var slot in ship.mounts)
                if (slot.Accepts(model))
                {
                    if(slot.installed) slot.Remove();
                    else slot.Install(model);
                }
        }

        public int Count(SokolModule model)
        {
            if(world!=null && !IsSokol) return Enabled(model);
            int n=0;
            foreach(var slot in ship.mounts)
                if (slot.Accepts(model) && slot.installed) n++;
            return n;
        }


        public void SetView(bool inside)
        {
            cockpit=inside;
            if(!inside)Recenter();
            if(!view)view=GetComponent<Camera>();
            view.nearClipPlane=inside?.025f:.25f;
            view.fieldOfView=(inside?67:52)+Mathf.Clamp01(speed/700)*9;
            ship.glazing.enabled=!inside;
            bool show=inside || IsSokol;
            if(ship.gameObject.activeSelf!=show) ship.gameObject.SetActive(show);
            float offset=IsSokol ? 1f : (world.Flagship.Plan.size switch { "M"=>1.9f, "L"=>3.1f, "XL"=>4.5f,_=>1.2f });
            var t=ship.transform;
            if(inside)EyePose();
            else
            {
                var look=t.rotation*Quaternion.Euler(elevation,azimuth,0);
                var shift=Vector3.ClampMagnitude(flight.velocity-t.forward*Vector3.Dot(flight.velocity,t.forward),80)*.014f;
                transform.SetPositionAndRotation(t.position+t.up*(IsSokol?1.6f:offset*2.7f)-look*Vector3.forward*(distance*offset)-shift,look);
            }
            if(space)space.Follow(transform.position,clock);
        }
        public void Fly(float dt,float thrust,Vector3 turn)=>Simulate(dt,thrust,turn,Vector2.zero,false,false);
        public void Simulate(float dt,float thrust,Vector3 turn,Vector2 strafe,bool boost,bool brake)
        {
            int engines=Count(engine);
            int sector=flight.sector;
            int fuelMark=world.Flagship.Fill;
            bool hadFuel=!flight.Emergency;
            var old=flight.mode;
            flight.gaze=view.transform.forward;
            if(engines>0 && !brake && strafe.sqrMagnitude==0)flight.CaptureRing(flight.gaze);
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
            else if(old!=flight.mode && flight.mode==Guidance.Highway)Say("Великое кольцо · выход по F");
            else if(old==Guidance.Pilot && flight.mode==Guidance.Manual && speed<.1f && engines>0)
            {
                if(autoDock>=0 && world!=null && (world.sites[autoDock].pos.Vector()-flight.position).magnitude<=330)
                    Berth();
                else Say("Точка достигнута");
            }
            if(flight.mode!=Guidance.Pilot)autoDock=-1;
            if(fuelMark>15 && world.Flagship.Fill<=15)Say(world.Flagship.Plan.Electric?"Заряд 15% · Y  зарядка":"Остаток топлива 15% · Y  заправка");
            if(flight.Emergency && hadFuel)Say("Резервный привод · 48 м/с · Y  к станции");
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
            if(active) { Recenter();azimuth=0;elevation=11;SetView(cockpit); }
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
        int deskRateBeforeMap=1;
        public void Map(bool open)
        {
            if(open && !mapOpen)deskRateBeforeMap=deskOpen?rate:1;
            hud?.EndRoutePreview();
            mapOpen=open;
            if(open){Desk(false);SetMouse(false);help=false;}
            else waitForRelease=true;
        }
        public void Pilot()
        {
            Map(false);
            if(Count(engine)==0){Say("Нет двигателей");return;}
            if(flight.mode==Guidance.Pilot){autoDock=-1;flight.Cancel();Say("Автопилот выключен");}
            else SetCourse(flight.target);
        }
        public void ResetFlight()
        {
            if(world!=null) world.Undock();
            autoDock=-1; flight=new FlightModel{world=world};LoadControls();UpdateFittings();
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
            hud?.EndLookup();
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
            if(!focus){presses.Clear();panelBurn=false;SetMouse(false);}
        }
        void Update()
        {
            try
            {
                if(!atAcademy && !hud.ArchiveVisible)Economy(Mathf.Min(Time.deltaTime,.25f));
                ReadControls();
            }
            finally {presses.Clear();hud?.RefreshPanel();}
        }
        void ReadControls()
        {
            var k=Keyboard.current; var m=Mouse.current;
            bool Held(Key key)=>k!=null && k[key].isPressed;
            bool Tap(Key key)=>presses.Contains(key) || (k!=null && k[key].wasPressedThisFrame);
            float Axis(Key plus,Key minus)=>(Held(plus)?1:0)-(Held(minus)?1:0);
            if(hud.ArchiveVisible)
            {
                if(Tap(Key.Escape))hud.CloseArchive();
                else if(Tap(Key.F12))Photograph();
                else hud.InputDesk();
                return;
            }
            if(atAcademy)
            {
                if(Tap(Key.F12) || (m!=null && m.leftButton.wasPressedThisFrame && hud.QuickPhoto()))Photograph();
                else if(Tap(Key.F9) && enrolling && !editingIdentity)Restore();
                else if(enrolling)EnrollmentInput(k,m,Tap);
                else if(Tap(Key.Enter) || Tap(Key.E))LeaveCity();
                else if(Tap(Key.B) || Tap(Key.Escape))CityDesk();
                else hud.InputDesk();
                if(atAcademy)ShowShip();
                return;
            }
            if(deskOpen && hud.Typing)
            {
                if(Tap(Key.Escape) || Tap(Key.Enter)) hud.EndLookup();
                else if(Tap(Key.Backspace))hud.EraseLetter();
                else if(m!=null && m.leftButton.wasPressedThisFrame) { hud.EndLookup(); hud.InputDesk(); }
                return;
            }
            if(Tap(Key.F12) || (!Steering && m!=null && m.leftButton.wasPressedThisFrame && hud.QuickPhoto()))
            { Photograph();waitForRelease=true;return; }
            if(panelsOpen)
            {
                if(Tap(Key.Escape)){FinishPanel(false);return;}
                if(Tap(Key.F3) || Tap(Key.Enter)){FinishPanel(true);return;}
                int n=draft.screens.Length;
                if(Tap(Key.Tab) || Tap(Key.RightArrow))screenIndex=(screenIndex+1)%n;
                if(Tap(Key.LeftArrow))screenIndex=(screenIndex+n-1)%n;
                for(int i=0;i<n;i++)if(Tap((Key)((int)Key.Digit1+i)))screenIndex=i;
                hud.InputDesk();
                return;
            }
            if(Tap(Key.F3) && !mapOpen){Configure();return;}
            if(Tap(Key.F5)) { Store(); return; }
            if(Tap(Key.F9)) { Restore(); return; }
            if(Tap(Key.F2) && !deskOpen){Settings(!settingsOpen);return;}
            if(settingsOpen)
            {
                if(Tap(Key.Escape) || Tap(Key.Enter))Settings(false);
                else hud.InputSettings();
                return;
            }
            if(Tap(Key.Y) && !mapOpen){FuelAction();return;}
            if(Tap(Key.M)){Map(!mapOpen);return;}
            if(Tap(Key.B)) { Desk(!deskOpen); return; }
            if(deskOpen)
            {
                if(Tap(Key.Escape)){Desk(false);return;}
                if(Tap(Key.E) && InPort){Berth();return;}
                if(Tap(Key.Space)) rate=rate==0 ? 1 : 0;
                hud.InputDesk();
                if(!InPort && flight.mode!=Guidance.Manual && rate>0 && deskOpen)
                    Fly(Mathf.Min(Time.deltaTime,.125f),0,Vector3.zero);
                SetView(cockpit);
                return;
            }
            if(Tap(Key.Escape))
            {
                if(mapOpen)Map(false);
                else if(cockpit && LookingAround){Recenter();SetView(true);}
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
            if(Tap(Key.F4)){FocusPanel();return;}
            if(cockpit && Tap(Key.Home)){Recenter();SetView(true);return;}
            if(m!=null && !m.leftButton.isPressed){waitForRelease=false;panelBurn=false;}
            if(cockpit && !Steering && !help && m!=null && hud.InputGlass(!waitForRelease))
            {
                waitForRelease=true;
                if(deskOpen || panelsOpen || mapOpen || settingsOpen)return;
            }
            if(m!=null && !Steering && m.leftButton.wasPressedThisFrame && !waitForRelease)
            {
                if(cockpit && hud.QuickFocus()){FocusPanel();return;}
                if(cockpit && hud.QuickEditor()){Configure();return;}
                if(hud.QuickDesk()){Desk(true);return;}
                if(hud.QuickFuel()){FuelAction();return;}
                if(hud.QuickSurvey(false)){Survey(false);return;}
                if(hud.QuickSurvey(true)){Survey(true);return;}
                if(hud.QuickAction()){if(nearestField>=0 && nearestStation<0 && !InPort)Mine();else Berth();return;}
                if(hud.QuickMap()){Map(true);return;}
                if(hud.QuickSettings()){Settings(true);return;}
                if(hud.QuickCamera()){waitForRelease=true;azimuth=0;elevation=11;SetView(!cockpit);return;}
            }
            if(Tap(Key.H))help=!help;
            if(Tap(Key.N)){Survey(false);return;}
            if(Tap(Key.P)){Survey(true);return;}
            if(Tap(Key.R)){Recover();return;}
            if(Tap(Key.K) || (Tap(Key.E) && (InPort || (nearestStation>=0 && speed<=48)))){Berth();return;}
            if(Held(Key.J))Mine();
            if(Tap(Key.V)){azimuth=0;elevation=11;SetView(!cockpit);}
            if(InPort){clock+=Time.deltaTime;SetView(cockpit);return;}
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
                if(Count(engine)>0)
                {
                    autoDock=-1; flight.JoinFacing(view.transform.forward);
                    if(flight.approachRing)Say("К Великому кольцу · "+Names[flight.target.sector]);
                    else if(flight.mode==Guidance.Joining)Say("Вход в поток · "+Names[flight.RingExit]);
                }
                else Say("Нет двигателей");
            }
            if(Tap(Key.Z))ToggleAssist();
            if(Tap(Key.T))
            {
                flight.Cancel();
                autoDock=-1; flight.target=hud.NextLocal();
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
                Look(m);
                Capture(mouseSteering || (held && !waitForRelease && !focused && !m.middleButton.isPressed));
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
            Simulate(dt,Axis(Key.W,Key.S),turn,strafe,Held(Key.Tab)||panelBurn,Held(Key.X));
            SetView(cockpit);
        }
        void OnGUI(){hud?.Draw();}
    }
}
