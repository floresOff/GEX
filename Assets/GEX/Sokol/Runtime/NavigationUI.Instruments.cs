using Gex.Universe;
using UnityEngine;
using UnityEngine.InputSystem;
using static Gex.SectorNetwork;
using Sim = Gex.Universe.World;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        CockpitGlass glass;
        int hoverScreen=-1;
        Vector2 panelPointer;
        readonly Vessel[] nearby=new Vessel[3];
        readonly float[] proximity=new float[3];
        bool holdingContactList;
        readonly Color32[] phosphors={new(88,221,255,255),new(94,247,180,255),
            new(255,191,84,255),new(180,157,255,255),new(239,246,255,255)};
        readonly Color32 faceColor=new(6,19,32,255),midnight=new(2,7,14,255),rim=new(42,65,84,255);
        CockpitProfile ProfileInSight=>game.draft??game.instruments;

        public bool QuickEditor(){Dimensions();return new Rect(25,160,142,38).Contains(mouse);}
        public bool QuickFocus(){Dimensions();return new Rect(173,160,142,38).Contains(mouse);}

        void InstrumentTips()
        {
            if(!game.cockpit || game.help)return;
            Box(25,160,142,38,QuickEditor()?Fade(cyan,.23f):Fade(ink,.91f));
            Text(96,179,"F3   ЭКРАНЫ",15,cyan,Center,135);
            Box(173,160,142,38,QuickFocus()?Fade(cyan,.23f):Fade(ink,.91f));
            Text(244,179,game.focused?"F4   ВПЕРЁД":"F4   БЛИЖЕ",15,white,Center,135);
            if(hoverScreen<0 && !game.LookingAround)return;
            var hint=hoverScreen<0?"СКМ   Осмотреться     /     Home   Взгляд вперёд":
                Hint(ProfileInSight.screens[hoverScreen])+"      ПКМ    Настроить";
            float y=game.focused?130:Mathf.Min(.646f*h,h*.5f+147);
            float width=Mathf.Clamp(Measure(hint,15)+37,220,650);
            Box(w/2-width/2,y-19,width,38,Fade(ink,.94f));
            Text(w/2,y,hint,15,white,Center,width-12);
        }
        string Hint(ScreenSetup screen)=>screen.widget switch
        {
            Readout.Flight or Readout.Drift=>"ЛКМ    "+(ship.assist?"Свободный дрейф":"Стабилизация"),
            Readout.Radar=>"ЛКМ    Выбрать контакт     Колесо    Масштаб",
            Readout.Hold or Readout.Health=>"ЛКМ    Открыть свой корабль",
            Readout.Navigation=>"ЛКМ    "+(ship.mode==Guidance.Pilot?"Отключить автопилот":"Автопилот к цели"),
            Readout.Traffic=>"ЛКМ    Выбрать корабль",
            Readout.Modules=>"ЛКМ    Переключить выбранную систему",
            Readout.Market=>"ЛКМ    Рынок     Колесо    Сменить товар",
            Readout.Job=>"ЛКМ    Открыть заявку",
            Readout.Fuel=>"ЛКМ    Заправки и запасные канистры",
            Readout.Reserve=>"Удерживать ЛКМ    Форсаж",
            Readout.Deposit=>"ЛКМ    К жиле или добыть     Колесо    Выбрать",
            Readout.Power=>"ЛКМ    Переключить щит",
            Readout.Clock=>"ЛКМ    Обзор мира",
            Readout.Danger=>"ЛКМ    Сводка сектора",
            _=>"ЛКМ    Выбрать прибор"
        };

        bool BoardPointer(out Vector2 point,out int index)
        {
            index=-1;point=default;
            if(Mouse.current==null || game.Steering || !game.cockpit || game.help)return false;
            var ray=game.View.ScreenPointToRay(Mouse.current.position.ReadValue());
            if(!CockpitGlass.Intersect(game.ship.transform,ray,out point))return false;
            var slots=ProfileInSight.Rack.slots;
            for(int i=0;i<slots.Length;i++)if(CockpitGlass.Area(slots[i]).Contains(point)){index=i;break;}
            return true;
        }

        public bool InputGlass(bool leftReady)
        {
            if(!BoardPointer(out var point,out int index))return false;
            var m=Mouse.current;
            bool click=leftReady && m.leftButton.wasPressedThisFrame;
            if(m.rightButton.wasPressedThisFrame){game.Configure(Mathf.Max(0,index));return true;}
            if(index<0)return click;
            var screens=game.instruments.screens;
            var entry=screens[index];
            int scroll=Mathf.RoundToInt(Mathf.Sign(m.scroll.ReadValue().y));
            if(m.scroll.ReadValue().y!=0)
            {
                if(entry.widget==Readout.Radar)
                    entry.range=Mathf.Clamp(entry.range-scroll,0,Dashboard.Ranges.Length-1);
                else if(entry.widget==Readout.Market)
                    entry.product=(entry.product-scroll+Goods.Count)%Goods.Count;
                else if(entry.widget==Readout.Deposit)
                    entry.product=NextSeam(entry.product,scroll);
                else return click;
                screens[index]=entry;
                game.profiles.Put(game.instruments);
                return true;
            }
            if(!click)return false;
            var area=CockpitGlass.Area(game.instruments.Rack.slots[index]);
            int row=Mathf.Clamp(Mathf.FloorToInt(((point.y-area.y)/area.height-.24f)/.25f),0,2);
            switch(entry.widget)
            {
                case Readout.Flight:
                case Readout.Drift: game.ToggleAssist();break;
                case Readout.Radar:
                    if(RadarContact(area,entry,point,false,out var pick))game.PickContact(pick);
                    else game.Map(true);
                    break;
                case Readout.Hold:case Readout.Health:game.Desk(true);VesselPage(sim.personalShip);break;
                case Readout.Navigation:game.Pilot();break;
                case Readout.Traffic:
                    if(nearby[row]!=null && nearby[row].Active && nearby[row].sector==ship.sector)
                        game.PickContact(Destination.For(nearby[row]));
                    else game.Map(true);
                    break;
                case Readout.Modules:game.Toggle(row==0?game.gun:row==1?game.engine:game.shield);break;
                case Readout.Job:
                    game.Desk(true);
                    if(sim.charter>0)OpenCharters(sim.charter-1);
                    else {Go(Page.Freight);passengerBoard=false;jobIndex=Mathf.Max(0,sim.jobs.FindIndex(c=>c.taken));}
                    break;
                case Readout.Market:
                    game.Desk(true);Inspect(game.InPort?sim.dock:ship.sector);GoodPage(entry.product,sim.cargo[entry.product]>0?2:1);break;
                case Readout.Fuel:game.FuelAction();break;
                case Readout.Reserve:game.panelBurn=true;break;
                case Readout.Danger:game.Desk(true);OpenSector(ship.sector);break;
                case Readout.Clock:game.Desk(true);Go(Page.Overview);break;
                case Readout.Deposit:
                    var f=LocalDeposit(entry.product);
                    if(f==null){game.Map(true);break;}
                    if(game.nearestField==f.id)game.SampleDeposit();else game.SetCourse(Destination.For(f));
                    break;
                case Readout.Power:game.Toggle(game.shield);break;
                default:game.Configure(index);break;
            }
            return true;
        }

        void Neighbours()
        {
            // Keep each row on the same vessel while the pointer is over the list.
            bool pinned=hoverScreen>=0 && ProfileInSight.screens[hoverScreen].widget==Readout.Traffic;
            if(pinned && holdingContactList)
            {
                for(int i=0;i<3;i++)
                {
                    var v=nearby[i];if(v==null) continue;
                    if(!v.Active || v.dock>=0 || v.sector!=ship.sector){nearby[i]=null;continue;}
                    proximity[i]=(Vector3.Lerp(v.last.Vector(),v.pos.Vector(),game.fraction)-ship.position).magnitude;
                }
                return;
            }
            holdingContactList=pinned;
            for(int i=0;i<3;i++){nearby[i]=null;proximity[i]=float.MaxValue;}
            foreach(var v in sim.ships)
            {
                if(v.id==sim.personalShip || v.sector!=ship.sector || !v.Active || v.dock>=0)continue;
                var p=Vector3.Lerp(v.last.Vector(),v.pos.Vector(),game.fraction);
                float d=(p-ship.position).magnitude;
                for(int i=0;i<3;i++)
                {
                    if(d>=proximity[i])continue;
                    for(int j=2;j>i;j--){nearby[j]=nearby[j-1];proximity[j]=proximity[j-1];}
                    nearby[i]=v;proximity[i]=d;break;
                }
            }
        }
        Deposit LocalDeposit(int item)
        {
            Deposit first=null;
            foreach(var d in sim.fields)
            {
                if(d.sector!=ship.sector)continue;
                first??=d;
                if(d.good==item)return d;
            }
            return first;
        }
        int NextSeam(int item,int delta)
        {
            var current=LocalDeposit(item);
            for(int j=1;j<=sim.fields.Count && current!=null;j++)
            {
                var d=sim.fields[(current.id+j*delta+sim.fields.Count)%sim.fields.Count];
                if(d.sector==ship.sector)return d.good;
            }
            return item;
        }

        public void RefreshPanel()
        {
            hoverScreen=-1;
            if(game.atAcademy || !game.cockpit || (!game.panelsOpen && (game.deskOpen || game.mapOpen)) || game.instruments==null)
            {holdingContactList=false;glass?.Hide();return;}
            glass??=new CockpitGlass(game.ship.transform);
            BoardPointer(out panelPointer,out hoverScreen);
            if(game.settingsOpen || game.panelsOpen)hoverScreen=-1;
            if(hoverScreen<0)holdingContactList=false;
            var profile=ProfileInSight;
            var slots=profile.Rack.slots;
            glass.Begin();
            glass.Fill(CockpitGlass.Plate,midnight);
            glass.Fill(CockpitGlass.Plate,new Color32(18,30,44,255),-2);
            glass.Box(-333,-86,666,2,rim);
            for(int d=-1;d<=1;d+=2)
            {
                glass.Circle(new Vector2(329*d,79),3,dim,8,1);
                glass.Circle(new Vector2(329*d,-78),3,dim,8,1);
                for(int i=0;i<6;i++)glass.Box(328*d-3,i*9-24,6,3,rim);
            }
            for(int i=0;i<slots.Length;i++)
            {
                var r=CockpitGlass.Area(slots[i]);
                var instrument=profile.screens[i];
                var tint=phosphors[instrument.tint];
                bool chosen=game.panelsOpen && game.screenIndex==i;
                glass.Fill(r,chosen?amber:i==hoverScreen?cyan:rim,5);
                glass.Fill(r,midnight,3);
                glass.Fill(r,faceColor);
                glass.Box(r.x,r.y,r.width,1.8f,instrument.widget==Readout.Blank?rim:tint);
                PaintScreen(r,instrument,slots[i],i==hoverScreen);
            }
            glass.Finish();
        }

        bool RadarContact(Rect area,ScreenSetup entry,Vector2 pointer,bool paint,out Destination result)
        {
            float radius=Mathf.Min(area.width,area.height)*.427f;
            Vector2 origin=area.center;
            var inverse=entry.north?Quaternion.identity:Quaternion.Inverse(ship.attitude);
            float reach=Dashboard.Ranges[entry.range];
            Color tone=phosphors[entry.tint];
            if(paint)
            {
                glass.Circle(origin,radius,Fade(tone,.52f),44);
                glass.Circle(origin,radius*.5f,Fade(tone,.32f),26);
                glass.Line(origin-Vector2.up*radius,origin+Vector2.up*radius,Fade(dim,.33f));
                glass.Line(origin-Vector2.right*radius,origin+Vector2.right*radius,Fade(dim,.33f));
                var facing=inverse*ship.Forward;
                var up=new Vector2(facing.x,-facing.z).normalized;
                if(up.sqrMagnitude<.01f)up=Vector2.down;
                var side=new Vector2(-up.y,up.x);
                glass.Line(origin+up*6,origin-up*3+side*4,white,2.4f);
                glass.Line(origin+up*6,origin-up*3-side*4,white,2.4f);
                float angle=(sim.tick+game.fraction)*1.3f;
                glass.Line(origin,origin+new Vector2(Mathf.Sin(angle),-Mathf.Cos(angle))*radius,Fade(tone,.67f),1.9f);
            }
            int station=-1,vessel=-1;
            float closest=10*10;
            bool saw=false;
            void Echo(Vector3 world,Color color,int id,bool site,bool waypoint=false)
            {
                Vector3 p=inverse*(world-ship.position);
                if(!waypoint && p.sqrMagnitude>reach*reach)return;
                Vector2 pos=origin+Vector2.ClampMagnitude(new Vector2(p.x,-p.z)/reach,1)*radius;
                float squared=(pos-pointer).sqrMagnitude;
                if(squared<closest && !waypoint)
                {
                    saw=true;closest=squared;station=site?id:-1;vessel=site?-1:id;
                }
                if(!paint)return;
                if(waypoint)
                {
                    glass.Circle(pos,5.2f,amber,4,2);
                    if(Mathf.Abs(p.y)>80)
                        glass.Line(pos,pos+Vector2.down*Mathf.Clamp(p.y/55,-8,8),amber,1.7f);
                }
                else if(site)glass.Circle(pos,3.8f,color,6,1.7f);
                else glass.Box(pos.x-2,pos.y-2,4,4,color);
                if(!waypoint && squared<100 && hoverScreen>=0)glass.Circle(pos,6.7f,white,12);
            }
            if(entry.contacts!=2)
                foreach(var s in sim.LocalStations(ship.sector))
                    Echo(s.pos.Vector(),s.owner==Atlas.Player?mint:dim,s.id,true);
            if(entry.contacts!=1)
                foreach(var v in sim.ships)
                    if(v.Active && v.id!=sim.personalShip && v.sector==ship.sector && v.dock<0)
                        Echo(Vector3.Lerp(v.last.Vector(),v.pos.Vector(),game.fraction),v.owner==Atlas.Player?mint:tone,v.id,false);
            if(paint)
            {
                Echo(ship.mode==Guidance.Highway?Gate(ship.sector,ship.RingExit):ship.Waypoint,amber,-1,false,true);
                glass.Label(area.x+6,area.yMax-10,46,reach.ToString("0"),12,tone);
                glass.Label(area.xMax-5,area.y+13,45,entry.north?"N":"КУРС",12,dim,1);
            }
            result=station>=0?Destination.For(sim.sites[station]):vessel>=0?Destination.For(sim.ships[vessel]):default;
            return saw;
        }
    }
}
