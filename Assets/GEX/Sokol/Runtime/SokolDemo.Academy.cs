using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Gex.Universe;
using Identity=Gex.Universe.Pilot;

namespace Gex
{
    public sealed partial class SokolDemo
    {
        public bool atAcademy {get; private set;}
        public bool enrolling {get; private set;}
        public bool canCancel {get; private set;}
        bool previousView,previousDesk;
        int previousRate;
        public Identity draftPilot {get; private set;}
        public int entryField {get; private set;}
        bool replaceEntry;
        bool editingIdentity=>entryField!=0;
        Keyboard typingOn;
        int rollName;
        bool academyChosen;
        public float bayAngle {get; private set;}=325;
        float bayTime;
        static readonly string[,] StudentNames={
            {"Илья Ветров","Мира Грин","Рэй Кадо","Ада Рид"},
            {"Ари Хио","Ио Эри","Лэй Лоа","Эн Аий"},
            {"Кет Арк","Сун Лакт","Орт Вар","Вет Тэк"},
            {"Отблеск Дождя","Шёпот Тени","Зерно Фазы","Свет Соли"}
        };
        static readonly string[] TradeNames={"За горизонтом","Дальний рейс","Северный свет","Чистая орбита","Равновесие","Парус"};

        void EnterBay()
        {
            previousView=cockpit;
            previousDesk=deskOpen;
            previousRate=rate;
            Desk(false); Map(false); SetMouse(false);
            help=false; atAcademy=true;
            ship.gameObject.SetActive(true);
            ship.glazing.enabled=true;
            if(enrolling)FitModel(true);
            space.PresentAcademy(draftPilot.academy);
            bayAngle=325;
            bayTime=Time.unscaledTime;
            ShowShip();
        }
        public void Enroll(bool cancel)
        {
            if(atAcademy)return;
            canCancel=cancel;
            rollName=0;enrolling=true;academyChosen=false;
            draftPilot=new Identity {name=StudentNames[0,0], company=TradeNames[0],portrait=0};
            EnterBay();
        }
        public void Origin(int state)
        {
            if(!enrolling || (uint)state>=Atlas.Nations)return;
            academyChosen=true;
            draftPilot.academy=state;
            space.PresentAcademy(state);
        }
        public void Species(int race)
        {
            if(!enrolling || (uint)race>=Atlas.Species.Length || race==draftPilot.race)return;
            bool keepName=true;
            foreach(string generated in StudentNames)if(draftPilot.name==generated)keepName=false;
            draftPilot.race=race;
            draftPilot.portrait=Identity.PortraitStart(race);
            if(!keepName)draftPilot.name=StudentNames[race,rollName%4];
            if(!academyChosen)
            {
                draftPilot.academy=Identity.NativeAcademy(race);
                space.PresentAcademy(draftPilot.academy);
            }
        }
        public void TurnPortrait(int move)
        {
            int start=Identity.PortraitStart(draftPilot.race);
            int count=Identity.PortraitCount(draftPilot.race);
            draftPilot.portrait=start+(draftPilot.portrait-start+count+move)%count;
        }
        public void TurnShip(int sign)=>bayAngle=Mathf.Repeat(bayAngle+sign*45,360);
        public void Suggest(int field)
        {
            if(field==1)draftPilot.name=StudentNames[draftPilot.race,(++rollName)%4];
            else draftPilot.company=TradeNames[(Array.IndexOf(TradeNames,draftPilot.company)+1)%TradeNames.Length];
        }
        string Entry
        {
            get=>entryField==1?draftPilot.name:draftPilot.company;
            set {if(entryField==1)draftPilot.name=value;else draftPilot.company=value;}
        }
        public void BeginIdentity(int field)
        {
            EndIdentity();
            if(!enrolling || field<1 || field>2)return;
            entryField=field;
            replaceEntry=true;
            typingOn=Keyboard.current;
            if(typingOn!=null)typingOn.onTextInput+=Letter;
        }
        void Letter(char c)
        {
            if(!editingIdentity || !Identity.ValidCharacter(c))return;
            if(replaceEntry){Entry="";replaceEntry=false;}
            if(Entry.Length<Identity.Limit)Entry+=c;
        }
        void EndIdentity()
        {
            if(typingOn!=null)typingOn.onTextInput-=Letter;
            if(editingIdentity)Entry=Entry.Trim();
            typingOn=null; entryField=0;
        }
        void EnrollmentInput(Keyboard k,Mouse m,Func<Key,bool> tap)
        {
            if(tap(Key.Escape)){if(editingIdentity)EndIdentity();else CancelEnrollment();return;}
            if(tap(Key.Tab)){BeginIdentity(entryField==1?2:1);return;}
            if(tap(Key.Enter) || tap(Key.NumpadEnter))
            {
                if(entryField==1)BeginIdentity(2);
                else {EndIdentity();Graduate();}
                return;
            }
            if(editingIdentity && k!=null)
            {
                if(tap(Key.Backspace))
                {
                    if(replaceEntry)Entry="";
                    else if(Entry.Length>0)Entry=Entry.Substring(0,Entry.Length-1);
                    replaceEntry=false;
                }
                if(k.ctrlKey.isPressed && tap(Key.A))replaceEntry=true;
                if(k.ctrlKey.isPressed && tap(Key.V))
                {
                    string value=GUIUtility.systemCopyBuffer;
                    if(!string.IsNullOrEmpty(value))
                        foreach(char c in value){Letter(c);if(!replaceEntry && Entry.Length>=Identity.Limit)break;}
                }
            }
            if(m!=null && m.leftButton.wasPressedThisFrame)EndIdentity();
            hud.InputDesk();
        }

        public void Graduate()
        {
            if(!enrolling)return;
            EndIdentity();
            if(!draftPilot.Valid){Report("Нужно имя пилота и название компании");return;}
            var d=draftPilot;
            var next=World.Graduate(d.name,d.company,d.race,d.academy,d.portrait,Guid.NewGuid().GetHashCode()&int.MaxValue);
            var port=next.sites[next.dock];
            var start=new FlightModel {world=next, sector=port.sector,visited=1<<port.sector,
                position=next.Flagship.pos.Vector(),attitude=Quaternion.LookRotation(next.Flagship.facing.Vector()),
                target=Destination.For(port)};
            CloseBay();
            experiment="";
            ReplaceSession(next,start,false,0);
            ShowBay();
            Store(true);
        }
        public void CancelEnrollment()
        {
            if(!enrolling || !canCancel)return;
            CloseBay();
            Desk(previousDesk);rate=previousRate;
        }
        public void ShowBay()
        {
            if(!InPort || world.pilot==null || !IsSokol || world.pilot.graduationCity!=world.dock || atAcademy)return;
            draftPilot=world.pilot;
            enrolling=canCancel=false;
            EnterBay();
        }
        void ShowShip()
        {
            var elapsed=Time.unscaledTime-bayTime;
            var angle=bayAngle+Mathf.Sin(elapsed*.21f)*3.2f;
            ship.transform.SetPositionAndRotation(Vector3.zero,Quaternion.Euler(0,37-angle,0));
            view.fieldOfView=43;
            view.nearClipPlane=.18f;
            var eye=new Vector3(16f,8.35f,20.8f);
            var focus=new Vector3(0,-.52f,0);
            var rotation=Quaternion.LookRotation(focus-eye);
            float extent=(focus-eye).magnitude*Mathf.Tan(view.fieldOfView*.5f*Mathf.Deg2Rad);
            eye-=rotation*Vector3.right*(.375f*extent*Mathf.Min(1.7778f,view.aspect));
            transform.SetPositionAndRotation(eye,rotation);
            space.BayEye(eye,ship.transform.rotation);
        }
        void CloseBay()
        {
            EndIdentity();
            atAcademy=enrolling=false;
            space.LeaveAcademy();
            ship.transform.SetPositionAndRotation(flight.position,flight.attitude);
            UpdateFittings(); SetView(previousView);
            waitForRelease=true;
        }
        public void CityDesk()
        {
            if(!atAcademy || enrolling)return;
            CloseBay();
            Desk(true);hud.Inspect(world.dock);
            rate=0;
        }
        public void LeaveCity()
        {
            if(!atAcademy || enrolling)return;
            CloseBay();
            Berth();
            Say("Свободный полёт · M  карта     B  мир     H  управление");
        }
#if UNITY_EDITOR
        // Explicit fixture for the flight, trade and instrument suites. Play itself always uses the real start.
        public void OpenTestFlight()
        {
            if(atAcademy)CloseBay();
            Desk(false);
            SetView(false);
        }
#endif
    }
}
