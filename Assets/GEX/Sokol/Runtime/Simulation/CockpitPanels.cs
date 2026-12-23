using System;
using System.Collections.Generic;
using System.IO;
using Gex.Universe;
using UnityEngine;

namespace Gex
{
    // Width first. The same slot dimensions drive the actual console and its editor.
    public enum PaneShape { Square, Tall, Vertical, Wide, Cinema, Strip, Standard }
    public enum Readout { Flight, Radar, Hold, Navigation, Traffic, Modules, Job, Market,
        Reserve, Health, Danger, Clock, Drift, Deposit, Power, Fuel, Blank }

    public readonly struct PanelSlot
    {
        public readonly PaneShape shape;
        public readonly Readout preset;
        // Dimensions in metres, relative to the centre of the instrument tray. y grows down.
        public readonly Rect face;
        public bool Slim=>shape==PaneShape.Strip || shape==PaneShape.Vertical;
        public string Format=>Dashboard.Ratios[(int)shape];
        public PanelSlot(PaneShape shape,Readout preset,Rect face)
        {
            this.shape=shape;this.preset=preset;this.face=face;
        }
        public bool Accepts(Readout widget) => (uint)widget<=(uint)Readout.Blank && (!Slim ||
            widget==Readout.Flight || widget==Readout.Hold || widget==Readout.Reserve ||
            widget==Readout.Health || widget==Readout.Danger || widget==Readout.Navigation || widget==Readout.Fuel || widget==Readout.Blank);
    }

    public sealed class Dashboard
    {
        public const float Width=1.289f, Height=.303f;
        public static readonly string[] Ratios={"1:1","2:3","1:5","3:2","16:9","5:1","4:3"};
        public static readonly float[] RatiosNumeric={1,2f/3,.2f,1.5f,16f/9,5,4f/3};
        public static readonly float[] Ranges={500,1000,1450,3000,6000};
        public static readonly string[] Widgets={"Пилотаж","Радар","Трюм","Маршрут","Трафик","Оснащение",
            "Рейс","Цена товара","Форсаж","Корпус","Опасность","Время","Снос","Месторождение","Системы","Топливо","Выключить"};
        public readonly string name;
        public readonly PanelSlot[] slots;

        Dashboard(string name,params (PaneShape shape,Readout initial)[] entries)
        {
            this.name=name;
            slots=new PanelSlot[entries.Length];
            float total=0;
            foreach(var item in entries)total+=RatiosNumeric[(int)item.shape];
            float height=Mathf.Min(Height,(Width-.036f*(entries.Length-1))/total);
            float gap=Mathf.Min(.115f,(Width-height*total)/(entries.Length-1));
            float x=-.5f*(height*total+gap*(entries.Length-1));
            for(int i=0;i<entries.Length;i++)
            {
                var item=entries[i];
                float width=height*RatiosNumeric[(int)item.shape];
                slots[i]=new PanelSlot(item.shape,item.initial,new Rect(x,-height/2,width,height));
                x+=width+gap;
            }
        }

        Dashboard(string name,PanelSlot[] fixedSlots){this.name=name;slots=fixedSlots;}
        static Dashboard Stacked()
        {
            var chips=new PanelSlot[5];
            chips[0]=new PanelSlot(PaneShape.Square,Readout.Flight,new Rect(-.622f,-.15f,.3f,.3f));
            chips[1]=new PanelSlot(PaneShape.Square,Readout.Radar,new Rect(-.257f,-.15f,.3f,.3f));
            for(int j=0;j<3;j++)
                chips[2+j]=new PanelSlot(PaneShape.Strip,j==0?Readout.Hold:j==1?Readout.Health:Readout.Reserve,
                    new Rect(.134f,-.15f+j*.106f,.44f,.088f));
            return new Dashboard("Телеметрия",chips);
        }
        const PaneShape S=PaneShape.Square,T=PaneShape.Tall,V=PaneShape.Vertical,W=PaneShape.Wide,
            C=PaneShape.Cinema,F=PaneShape.Standard;
        public static readonly Dashboard[] Layouts={
            new("Пилот",(S,Readout.Flight),(S,Readout.Radar),(S,Readout.Hold)),
            new("Добыча",(V,Readout.Reserve),(T,Readout.Flight),(F,Readout.Deposit),(T,Readout.Radar),(V,Readout.Hold)),
            new("Транспорт",(W,Readout.Hold),(W,Readout.Radar),(W,Readout.Market)),
            new("Лайнер",(T,Readout.Flight),(C,Readout.Job),(S,Readout.Radar),(V,Readout.Reserve)),
            Stacked(),
            new("Дозор",(V,Readout.Health),(V,Readout.Reserve),(S,Readout.Traffic),(S,Readout.Radar),
                (S,Readout.Flight),(V,Readout.Danger),(V,Readout.Hold)),
            new("Мостик",(C,Readout.Traffic),(T,Readout.Flight),(C,Readout.Radar)),
            new("Навигатор",(S,Readout.Navigation),(T,Readout.Flight),(T,Readout.Hold),(S,Readout.Radar))
        };
        public static int Standard(Hull hull)=>hull switch
        {
            Hull.Rock or Hull.Gas or Hull.Prospector=>1,Hull.Courier=>7,Hull.Freighter=>2,Hull.Heavy=>4,
            Hull.Liner=>3,Hull.Builder=>7,Hull.Corvette or Hull.Destroyer=>5,Hull.Carrier=>6,_=>0
        };
    }

    [Serializable]
    public struct ScreenSetup
    {
        public Readout widget;
        public int tint, range, contacts, product;
        public bool north;
        public ScreenSetup(Readout widget,int color=0)
        {
            this.widget=widget; tint=color; range=2; contacts=0; product=Goods.Ore; north=false;
        }
        public bool Valid(PanelSlot slot)=>slot.Accepts(widget) && (uint)tint<5 &&
            (uint)range<Dashboard.Ranges.Length && (uint)contacts<3 && (uint)product<Goods.Count;
    }

    [Serializable]
    public sealed class CockpitProfile
    {
        public int vessel, layout;
        public bool hideRepeaters;
        public ScreenSetup[] screens;
        public Dashboard Rack=>Dashboard.Layouts[layout];
        public static CockpitProfile Default(Vessel ship)
        {
            var p=new CockpitProfile {vessel=ship.id};
            p.SetLayout(Dashboard.Standard(ship.hull));
            if(ship.hull==Hull.Builder)p.screens[2]=new ScreenSetup(Readout.Modules);
            if(ship.hull==Hull.Gas)p.screens[2].product=Goods.Gas;
            if(ship.hull==Hull.Prospector)p.screens[2].product=Goods.Oil;
            if(ship.hull==Hull.Destroyer)p.screens[2]=new ScreenSetup(Readout.Modules);
            return p;
        }
        public void SetLayout(int index)
        {
            layout=index;
            screens=new ScreenSetup[Rack.slots.Length];
            for(int i=0;i<screens.Length;i++)
            {
                var initial=Rack.slots[i].preset;
                screens[i]=new ScreenSetup(initial,initial==Readout.Health || initial==Readout.Hold?1:initial==Readout.Danger?2:0);
            }
        }
        public CockpitProfile Copy() => new CockpitProfile {vessel=vessel,layout=layout,
            hideRepeaters=hideRepeaters,screens=(ScreenSetup[])screens.Clone()};
        public bool Valid()
        {
            if((uint)layout>=Dashboard.Layouts.Length || screens==null || screens.Length!=Rack.slots.Length)return false;
            for(int i=0;i<screens.Length;i++)if(!screens[i].Valid(Rack.slots[i]))return false;
            return true;
        }
    }

    [Serializable]
    public sealed class CockpitProfiles
    {
        public List<CockpitProfile> saved=new();
        public CockpitProfile Find(Vessel ship)
        {
            foreach(var profile in saved)if(profile.vessel==ship.id)return profile;
            return CockpitProfile.Default(ship);
        }
        public void Put(CockpitProfile profile)
        {
            if(!profile.Valid())throw new InvalidDataException("Проверь настройки приборов");
            int index=saved.FindIndex(p=>p.vessel==profile.vessel);
            if(index<0)saved.Add(profile.Copy());else saved[index]=profile.Copy();
        }
        public void Validate(World world)
        {
            saved??=new List<CockpitProfile>();
            var ids=new HashSet<int>();
            foreach(var profile in saved)
                if(profile==null || (uint)profile.vessel>=world.ships.Count ||
                   world.ships[profile.vessel].owner!=World.Player || !ids.Add(profile.vessel) || !profile.Valid())
                    throw new InvalidDataException("Неверная конфигурация кабины");
        }
    }
}
