using System;
using System.IO;
using Gex.Universe;
using UnityEngine;
using UnityEngine.InputSystem;
using static Gex.SectorNetwork;

namespace Gex
{
    public sealed partial class SokolDemo
    {
        [NonSerialized] public World world;
        public bool deskOpen { get; private set; }
        public bool InPort => world!=null && world.dock>=0;
        public bool IsSokol => world==null || world.Flagship.hull==Hull.Fighter;
        public float fraction { get; private set; }
        public int rate=1;
        public int autoDock=-1;
        public int nearestStation=-1, nearestField=-1;
        public string feedback="";
        public float feedbackUntil;
        int autoDue,disabled;
        bool autosave=true, activeSession;
        [NonSerialized] public string testDirectory;
        string Slot(bool automatic)
        {
            string root=Application.isEditor && !string.IsNullOrEmpty(testDirectory)?
                testDirectory:Path.Combine(Application.persistentDataPath,"GEX");
            if(Observing)return Path.Combine(root,"Experiments",experiment+(automatic?".auto":".save"));
            return Path.Combine(root,automatic?"belts.auto":"belts.save");
        }
        public string CraftName => IsSokol ? "Сокол" : world.Flagship.Plan.name;

        void BeginCampaign()
        {
            FindArchives();
            world=World.Found();
            flight.world=world;
            if(!Application.isBatchMode && !Application.isEditor && (File.Exists(Slot(true)) || File.Exists(Slot(true)+".bak")))
            {
                if(Campaign.TryRead(Slot(true),out var saved,out string status))
                {
                    world=saved.world; flight=saved.flight; cockpit=saved.cockpit; fraction=saved.fraction;
                    disabled=saved.disabled; autoDock=saved.pendingBerth-1; profiles=saved.profiles;
                    if(status.Contains("резерв")) Report(status);
                }
                else { autosave=false; Report(status); }
            }
            autoDue=world.tick+120;
            activeSession=true;
            InstallPanel(); UpdateFittings();
            Track();
        }

        public void Report(string note)
        {
            feedback=note; feedbackUntil=Time.unscaledTime+4.5f;
            if(!deskOpen) Say(note);
        }
        public bool Store(bool automatic=false)
        {
            if(enrolling || !activeSession || (automatic && (Observing || !autosave || Application.isBatchMode || Application.isEditor))) return false;
            try
            {
                Track();
                var snapshot=new Campaign
                {
                    world=world,flight=flight,cockpit=panelsOpen?!outside:cockpit,profiles=profiles,fraction=fraction,
                    pendingBerth=flight.mode==Guidance.Pilot && flight.target.IsStation?autoDock+1:0,disabled=disabled
                };
                snapshot.Write(Slot(automatic));
                if(!automatic) { Report((Observing?"Архивная партия сохранена отдельно":"Игра сохранена")+" · день "+world.Date); autosave=true; }
                return true;
            }
            catch(Exception e)
            {
                Report("Сохранение не удалось · "+e.Message);
                if(automatic) autosave=false;
                return false;
            }
        }
        public void Restore()
        {
            if(!Campaign.TryRead(Slot(false),out var saved,out string status))
            { Report(status); return; }
            if(atAcademy)CloseBay();
            ReplaceSession(saved.world,saved.flight,saved.cockpit,saved.fraction,saved.disabled,saved.pendingBerth-1,saved.profiles);
            if(!Observing && world.pilot!=null && !world.pilot.departed && InPort && IsSokol)ShowBay();
            if(Observing){rate=0;hud.OpenHistory();}
            Report(status);
        }
        public void NewSession()=>Enroll(true);
        void ReplaceSession(World next,FlightModel model,bool inside,float remainder,int switches=0,int berth=-1,CockpitProfiles presets=null)
        {
            scanStarted=-20;
            world=next; flight=model; flight.world=world;
            profiles=presets??new CockpitProfiles(); InstallPanel();
            fraction=remainder; disabled=switches; autoDock=berth; rate=1;
            speed=flight.velocity.magnitude; autosave=true; autoDue=world.tick+120;
            distance=28; azimuth=0; elevation=11;
            ship.transform.SetPositionAndRotation(flight.position,flight.attitude);
            LoadControls(); SetMouse(false); Map(false); Desk(false);
            UpdateFittings(); Track(); hud.ResetDesk(); hud.Home();
            space.Rewind();
            SetView(inside);
            if(InPort) { hud.Inspect(world.dock); Desk(true); }
        }
        void OnApplicationQuit() => Store(true);

        public bool capturing { get; private set; }
        void Photograph()
        {
            if(capturing)return;
            try
            {
                string dir=Path.Combine(Application.persistentDataPath,"GEX","Photos");
                Directory.CreateDirectory(dir);
                string name="GEX-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".png";
                ScreenCapture.CaptureScreenshot(Path.Combine(dir,name));
                capturing=true;
                StartCoroutine(PhotoNotice(Path.Combine(dir,name)));
            }
            catch(Exception e) { Report("Снимок не сохранён · "+e.Message); }
        }
        System.Collections.IEnumerator PhotoNotice(string path)
        {
            yield return null;
            capturing=false;
            float deadline=Time.unscaledTime+4;
            while(Time.unscaledTime<deadline && !File.Exists(path))yield return null;
            Report(File.Exists(path)?"Снимок · GEX/Photos/"+Path.GetFileName(path):"Проверь папку GEX/Photos");
        }

        public void Desk(bool open)
        {
            deskOpen=open;
            if(open)
            {
                if(mapOpen){rate=deskRateBeforeMap;hud?.EndRoutePreview();}
                SetMouse(false); mapOpen=false; help=false;
                if(settingsOpen) Settings(false);
            }
            else { hud?.EndLookup(); rate=1; waitForRelease=true; }
        }
        public void Track()
        {
            if(world==null) return;
            var player=world.Flagship;
            player.sector=flight.sector; player.pos=player.last=flight.position.Coordinates();
            player.facing=flight.Forward.Coordinates();
            nearestStation=nearestField=-1;
            float closest=330,fieldRange=360;
            foreach(var s in world.sites)
            {
                if(s.sector!=flight.sector) continue;
                float r=(s.pos.Vector()-flight.position).magnitude;
                if(r<closest) { closest=r; nearestStation=s.id; }
            }
            foreach(var d in world.Deposits(flight.sector))
            {
                if(d.Free<=0)continue;
                float r=(d.pos.Vector()-flight.position).magnitude;
                if(r<fieldRange) { fieldRange=r; nearestField=d.id; }
            }
        }
        public void SetCourse(Destination point,bool berth=false)
        {
            if(Count(engine)==0) { Report("Включи двигатели клавишей 2"); return; }
            if(InPort) world.Undock();
            if(mapOpen) Map(false);
            Desk(false); SetMouse(false);
            if(flight.mode!=Guidance.Manual) flight.Cancel();
            autoDock=berth && point.IsStation ? (point.kind==Landmark.Port?point.sector:point.id) : -1;
            flight.Navigate(point);
            Say((autoDock>=0 ? "К доку · " : "Автопилот · ")+point.Title);
        }
        public void Berth()
        {
            if(InPort) { world.Undock(); Desk(false); Say("Отстыковка"); return; }
            Track();
            if(autoDock>=0 && world.sites[autoDock].sector==flight.sector && (world.sites[autoDock].pos.Vector()-flight.position).sqrMagnitude<=330*330)
                nearestStation=autoDock;
            if(nearestStation<0)
            {
                if(flight.target.IsStation) { SetCourse(flight.target,true); return; }
                Say("Выбери станцию на карте"); return;
            }
            if(speed>48) { Say("Снизь скорость до 48 м/с"); return; }
            if(!world.Dock(nearestStation)) { Say(world.message); return; }
            flight.Cancel(true); flight.velocity=flight.angular=Vector3.zero; speed=0;
            autoDock=-1; Desk(true); hud.Inspect(world.dock); Report(world.message);
        }
        public void ChangeShip(int id)
        {
            if(!world.TakeHelm(id)) { Report(world.message); return; }
            disabled=0;
            InstallPanel(); UpdateFittings(); Track(); SetView(cockpit); Report(world.message);
        }

        int Module(SokolModule item)=>item==gun?Goods.Gun:item==engine?Goods.Engine:Goods.Shield;
        int Enabled(SokolModule item) => (disabled & (1<<Module(item)))!=0 ? 0 : world.locker[Module(item)];
        public void UpdateFittings()
        {
            if(world==null) return;
            FitModel(false);
            flight.SetAirframe(world.Flagship.Plan);
        }
        void FitModel(bool gift)
        {
            foreach(var module in new[]{gun,engine,shield})
            {
                int n=gift ? (module==shield ? 0 : 1) : Enabled(module);
                foreach(var slot in ship.mounts)
                {
                    if(!slot.Accepts(module)) continue;
                    bool fit=n-->0;
                    if(fit && !slot.installed) slot.Install(module);
                    if(!fit && slot.installed) slot.Remove();
                }
            }
        }
        public void Fit(int good,bool install)
        {
            if(world.LoadModule(good,install))
            {
                disabled&=~(1<<good); UpdateFittings(); SetView(cockpit);
            }
            Report(world.message);
        }

        void Economy(float elapsed)
        {
            if(world==null || mapOpen || settingsOpen || panelsOpen)return;
            Track();
            fraction+=elapsed*(deskOpen ? rate : 1);
            while(fraction>=1)
            {
                fraction-=1;
                world.Step();
            }
            if(flight.target.kind==Landmark.Resource && (uint)flight.target.id<world.fields.Count)
            {
                var deposit=world.fields[flight.target.id];
                if(deposit.reserve==0 || (flight.target.Position-deposit.pos.Vector()).sqrMagnitude>4)
                {
                    if(flight.mode==Guidance.Pilot)flight.Cancel();
                    flight.target=Destination.For(world.bands[deposit.band]);
                    Say("Участок исчерпан · N  разведать пояс");
                }
            }
            if(flight.target.kind==Landmark.Ship && (uint)flight.target.id<world.ships.Count)
            {
                var tracked=world.ships[flight.target.id];
                flight.target=tracked.Active ? Destination.For(tracked) : new Destination(flight.sector,Landmark.Port);
            }
            if(world.tick>=autoDue)
            {
                autoDue=world.tick+120; Store(true);
            }
        }
        public float scanStarted {get;private set;}=-20;
        public void Survey(bool probe)
        {
            Track();
            if(probe)
            {
                var old=world.Recoverable();
                if(world.ToggleBeacon() && old!=null && flight.target.kind==Landmark.Beacon && flight.target.id==old.id)
                {
                    flight.target=new Destination(flight.sector,Landmark.Port);
                    if(flight.mode==Guidance.Pilot)flight.Cancel();
                }
            }
            else if(world.Pulse())
            {
                scanStarted=Time.unscaledTime;
                if(flight.target.kind==Landmark.SurveyArea || flight.mode==Guidance.Manual && !flight.target.IsStation)
                {
                    var course=flight.target;
                    float best=World.PulseRange*World.PulseRange;
                    foreach(var d in world.Deposits(flight.sector))
                    {
                        if(!d.Known(World.Player) || d.Free<=0)continue;
                        float rank=(flight.position-d.pos.Vector()).sqrMagnitude;
                        if(flight.target.kind==Landmark.SurveyArea && d.band==flight.target.id)rank*=.1f;
                        if(rank>=best)continue;
                        best=rank;course=Destination.For(d);
                    }
                    if(flight.mode==Guidance.Manual)flight.target=course;
                }
            }
            Report(world.message);
        }
        void Mine()
        {
            if(nearestField<0) { Say("Подлети к месторождению на 360 м"); return; }
            if(speed>50) { Say("Снизь скорость до 50 м/с"); return; }
            if(world.tick<world.mineTime) return;
            if(Goods.Solid(world.fields[nearestField].good) && world.locker[Goods.Drill]==0 && Enabled(gun)==0)
            { Say("Нужен бур или включённая пушка"); return; }
            if(world.Mine(nearestField)) space.Harvest(world.fields[nearestField],ship.transform.position);
            Say(world.message);
        }
        public void FuelAction()
        {
            Desk(true);hud.OpenFuel();
        }

        void Recover()
        {
            if(InPort) { Say("Покинь причал"); return; }
            int sector=flight.sector,visited=flight.visited,transits=flight.transits;
            flight=new FlightModel { sector=sector,visited=visited,transits=transits,world=world,
                target=new Destination(sector,Landmark.Port) };
            autoDock=-1;
            LoadControls(); UpdateFittings(); SetMouse(false); Simulate(.001f,0,Vector3.zero,Vector2.zero,false,true);
            SetView(cockpit); Track(); Say("Возврат к центру · "+Names[sector]);
        }
    }
}
