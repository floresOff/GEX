using Gex.Universe;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Gex
{
    public sealed partial class SokolDemo
    {
        public CockpitProfiles profiles { get; private set; }=new CockpitProfiles();
        public CockpitProfile instruments { get; private set; }
        public CockpitProfile draft { get; private set; }
        public bool panelsOpen=>draft!=null;
        public bool focused { get; private set; }
        public bool LookingAround=>focused || head.sqrMagnitude>.001f;
        public int screenIndex;
        public bool panelBurn;
        bool outside, wasFocused;
        Vector2 head, oldHead;

        void InstallPanel()
        {
            draft=null;
            instruments=profiles.Find(world.Flagship);
            Recenter();
        }
        public void Recenter()
        {
            head=Vector2.zero;focused=false;panelBurn=false;
        }
        public void FocusPanel()
        {
            SetMouse(false);help=false;
            bool approach=!focused;
            Recenter();focused=approach;
            SetView(true);waitForRelease=true;
        }
        void EyePose()
        {
            var eye=ship.pilotEye;
            if(focused && !panelsOpen)
            {
                view.fieldOfView=Mathf.Max(36,2*Mathf.Atan(.56f/Mathf.Max(.3f,view.aspect))*Mathf.Rad2Deg);
                transform.SetPositionAndRotation(eye.position,eye.rotation*Quaternion.Euler(22.8f,0,0));
            }
            else
            {
                if(panelsOpen)view.fieldOfView=67;
                transform.SetPositionAndRotation(eye.position,eye.rotation*Quaternion.Euler(head.y,head.x,0));
            }
        }
        public void Configure(int index=0)
        {
            if(panelsOpen || mapOpen)return;
            if(settingsOpen)Settings(false);
            hud.EndLookup();help=false;
            SetMouse(false);
            outside=!cockpit;
            wasFocused=focused;
            oldHead=head;
            Recenter();
            draft=instruments.Copy();
            screenIndex=Mathf.Clamp(index,0,draft.screens.Length-1);
            hud.ResetInstruments();
            SetView(true);
            waitForRelease=true;
        }
        public void FinishPanel(bool apply)
        {
            if(!panelsOpen)return;
            if(apply)
            {
                profiles.Put(draft);
                instruments=profiles.Find(world.Flagship);
            }
            draft=null;hud.ResetInstruments();
            head=oldHead;focused=wasFocused;
            SetView(!outside);
            waitForRelease=true;
            if(apply)
            {
                Report("Приборы сохранены · "+world.Flagship.Serial);
                Store(true);
            }
        }
        public void ToggleAssist()
        {
            autoDock=-1;flight.Cancel();flight.assist=!flight.assist;
            Say(flight.assist?"Стабилизация включена":"Свободный дрейф");
        }
        public void PickContact(Destination target)
        {
            autoDock=-1;
            if(flight.mode==Guidance.Pilot)flight.Cancel();
            flight.target=target;
            Say("Цель · "+target.Title);
        }
        void Look(Mouse m)
        {
            if(!cockpit || m==null || Steering || !m.middleButton.isPressed)return;
            var delta=m.delta.ReadValue();
            if(delta.sqrMagnitude<.01f)return;
            if(focused)head=new Vector2(0,22.8f);
            focused=false;
            head.x=Mathf.Clamp(head.x+delta.x*.19f,-73,73);
            head.y=Mathf.Clamp(head.y-delta.y*.19f,-46,35);
        }
        public void SampleDeposit()=>Mine();
    }
}
