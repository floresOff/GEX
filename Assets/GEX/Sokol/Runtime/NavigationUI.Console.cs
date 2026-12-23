using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Gex.Universe;
using Sim = Gex.Universe.World;
using static Gex.SectorNetwork;

namespace Gex
{
    // One retained hit map per repaint. Dispatch only on an input frame, never from Layout or Repaint.
    public sealed partial class NavigationUI
    {
        enum Page { Overview, Sector, Market, Freight, Build, Yards, Fleet, Citizens, Council, Fuel, History, Company, Advice }
        static readonly string[] Tabs={"Обзор","Секторы","Рынок","Контракты","Стройки","Верфи","Флот","Жители","Совет","Заправки","Хроника","Компания","Разведка"};
        readonly Color mint=new Color32(95,235,180,255), bad=new Color32(255,132,107,255),
            paper=new Color32(12,24,39,249), tint=new Color32(19,37,54,252), faint=new Color32(39,60,78,255);
        readonly List<(Rect area,Action run)> clicks=new();
        readonly List<(Rect area,Action<int> run)> wheels=new();
        readonly int[] scroll=new int[4];
        readonly List<Station> stations=new();
        readonly List<Vessel> fleet=new();
        readonly List<Person> roster=new();
        Page page;
        int sector, selected, good=Goods.Metal, qty=1, jobIndex, plot, yard=1, vessel, person, pair;
        int personMode, fleetMode, offers, shipPage, crewShip=-1, crewSite=-1, confirmNew, eventsMode;
        Site plan=Site.Solar;
        Hull order=Hull.Courier;
        Sim sim=>game.world;
        float X=>356;
        float Right=>w-377;
        float Mid=>Right-X-22;
        float End=>h-60;
        const float Top=143;
        const TextAnchor Left=TextAnchor.MiddleLeft, Center=TextAnchor.MiddleCenter, RightAlign=TextAnchor.MiddleRight;
        string Money(long amount)=>amount.ToString("N0")+" кр.";
        string DayTime(int t)=>Sim.Calendar(t);
        static string Sign(int n)=>(n>0?"+":"")+n;
        Color Civic(int s)=>Factions[sim.rulers[s]];
        Color Tone(int n)=>n<-27?bad:n<0?amber:n<30?white:mint;

        public void InputDesk()
        {
            Dimensions();
            var m=Mouse.current;if(m==null)return;
            var delta=m.scroll.ReadValue().y;
            if(delta!=0)
            {
                for(int i=wheels.Count-1;i>=0;i--)
                    if(wheels[i].area.Contains(mouse)){wheels[i].run(delta>0?-2:2);return;}
            }
            if(!m.leftButton.wasPressedThisFrame)return;
            for(int i=clicks.Count-1;i>=0;i--)
                if(clicks[i].area.Contains(mouse))
                {
                    var action=clicks[i].run;
                    clicks.Clear(); wheels.Clear();
                    action();
                    return;
                }
        }
        public void ResetDesk()
        {
            localVersion=bookTime=bookCancel=-1; bookMode=bookQty=bookPosition=0; pilotFile=false; ResetLookup(); passengerBoard=false; client=-1;
            clicks.Clear();wheels.Clear(); Array.Clear(scroll,0,scroll.Length);
            sector=ship.sector; selected=sector; page=Page.Overview;
            person=vessel=jobIndex=pair=0; yard=1; crewShip=crewSite=-1;
            fleetMode=personMode=offers=shipPage=offset=0;
            ResetCompany();ResetChronicle();ResetAdvice();flightFilter=chartPilot=-1;
        }
        void Go(Page next)
        {
            Array.Clear(scroll,0,scroll.Length);
            scroll[3]=Math.Max(0,sector/6*6);
            confirmNew=0;budgetNation=-1;
            ResetLookup();
            if(next!=Page.Citizens)crewShip=crewSite=-1;
            if(next==Page.Overview)pilotFile=false;
            if(next==Page.Freight){bookTime=-1;bookCancel=-1;}
            page=next;
        }
        public void Inspect(int id)
        {
            if(id<0 || id>=sim.sites.Count)return;
            Go(Page.Market); selected=id; sector=sim.sites[id].sector; qty=1; offers=0;
            var site=sim.sites[id];
            if(site.kind==Site.Yard)yard=id;
            good=site.shortage;
            if(good<0)
            {
                int first=-1;
                for(int i=0;i<Goods.Count;i++)
                {
                    if(site.target[i]>0 && sim.cargo[i]>0) {first=i;break;}
                    if(first<0 && (sim.Supply(site,i)>0 || sim.Demand(site,i)>0))first=i;
                }
                good=Mathf.Max(0,first);
            }
            foreach(var c in sim.jobs)
                if(c.site==id || (sim.Supply(site,c.good)>0 && sim.cargo[c.good]<c.remaining))
                {
                    good=c.good;qty=c.site==id ? c.remaining : c.remaining-sim.cargo[c.good];break;
                }
            scroll[0]=Math.Max(0,good-5);
        }
        public void OpenSector(int index)
        {
            Go(Page.Sector);sector=index; selected=index;scroll[2]=Math.Max(0,index-2);
        }
        void Navigate(Station site) => game.SetCourse(Destination.For(site),true);
        void Profile(int id)
        {
            if(id<0 || id>=sim.people.Count)return;
            Go(Page.Citizens);
            person=id;personMode=0;scroll[0]=Mathf.Max(0,id-2);crewShip=crewSite=-1;
            sector=sim.Location(sim.people[id]);
        }
        void VesselPage(int id)
        {
            Go(Page.Fleet);vessel=id;fleetMode=sim.ships[id].owner==Atlas.Player?0:1;
            sector=sim.ships[id].sector;shipPage=0;
            if(fleetMode==1){int count=0;foreach(var v in sim.ActiveShips){if(v.id==id)break;if(v.sector==sector)count++;}scroll[0]=Mathf.Max(0,count-2);}
        }
        void Check(bool success)
        {
            if(!string.IsNullOrEmpty(sim.message))game.Report(sim.message);
            if(success)confirmNew=0;
        }
        bool Hit(float x,float y,float a,float b,Action action)
        {
            var area=new Rect(x,y,a,b);
            if(action!=null)clicks.Add((area,action));
            return action!=null && area.Contains(mouse);
        }
        void Btn(float x,float y,float width,string label,Action action,bool strong=false,float height=39,Color color=default,int size=16)
        {
            if(color==default)color=cyan;
            bool hover=Hit(x,y,width,height,action);
            bool on=action!=null;
            var bg=!on ? Fade(faint,.47f) : strong ? Color.Lerp(color,white,hover?.31f:.02f) :
                Color.Lerp(tint,color,hover?.22f:.025f);
            Box(x,y,width,height,bg);
            if(!strong && hover)Box(x,y+height-2,width,2,color);
            Text(x+width/2,y+height/2,label,size,on ? strong?ink:color:Fade(dim,.62f),Center,width-8);
        }
        void Gauge(float x,float y,float width,float value,Color color,float height=5)
        {
            Box(x,y,width,height,faint);
            if(value>0)Box(x,y,width*Mathf.Clamp01(value),height,color);
        }
        void Head(float x,float y,string title,float width,string tag=null,Color color=default)
        {
            Text(x,y,title,20,white,Left,width-(tag==null?0:90));
            if(tag!=null) Text(x+width,y,tag,14,color==default?cyan:color,RightAlign,121);
            Box(x,y+23,width,1,faint);
        }
        void PairLine(float x,float y,float width,string label,string value,Color color=default)
        {
            Text(x,y,label,15,dim,Left,width*.54f);
            Text(x+width,y,value,16,color==default?white:color,RightAlign,width*.59f);
        }
        void Copy(float x,float y,float width,string story,int size=16,int maxRows=4,Color color=default)
        {
            if(string.IsNullOrWhiteSpace(story))return;
            string line="";
            int i=0;
            foreach(var word in story.Split(' '))
            {
                string s=line.Length==0?word:line+" "+word;
                if(line.Length!=0 && Measure(s,size)>width-4)
                {
                    Text(x,y+i*(size+7),line,size,color==default?dim:color,Left,width);
                    if(++i>=maxRows)return;
                    line=word;
                }
                else line=s;
            }
            Text(x,y+i*(size+7),line,size,color==default?dim:color,Left,width);
        }
        bool Row(float x,float y,float width,float height,bool selectedRow,Action action,Color accent=default)
        {
            bool hover=Hit(x,y,width,height,action);
            if(accent==default)accent=cyan;
            if(selectedRow || hover) Box(x,y,width,height-1,Color.Lerp(paper,accent,selectedRow?.15f:.07f));
            else Box(x,y+height-1,width,1,Fade(faint,.54f));
            if(selectedRow)Box(x,y,3,height-1,accent);
            return hover;
        }
        void ListArea(int slot,float x,float y,float width,float height,float rowHeight,int total,Action<int,float> paintRow)
        {
            int shown=Mathf.Max(1,Mathf.FloorToInt((height-34)/rowHeight));
            int max=Math.Max(0,total-shown);
            scroll[slot]=Mathf.Clamp(scroll[slot],0,max);
            int start=scroll[slot];
            if(total==0)Text(x+10,y+30,"Нет записей",16,dim);
            for(int i=start;i<Math.Min(start+shown,total);i++)paintRow(i,y+(i-start)*rowHeight);
            if(max<=0)return;
            var area=new Rect(x,y,width,height);
            wheels.Add((area,amount=>scroll[slot]=Mathf.Clamp(scroll[slot]+amount,0,max)));
            float bottom=y+height-31;
            Box(x+width-3,y+(area.height-35)*start/total,3,(area.height-35)*shown/total,Fade(cyan,.65f));
            Text(x+8,bottom+15,$"{start+1}–{Math.Min(start+shown,total)}   /   {total}",14,dim);
            Btn(x+width-102,bottom,47,"‹",start==0?null:()=>scroll[slot]=Math.Max(0,start-shown),false,30,cyan,21);
            Btn(x+width-50,bottom,47,"›",start>=max?null:()=>scroll[slot]=Math.Min(max,start+shown),false,30,cyan,21);
        }

        void Sectors(float x,float y,float width,Action<int> choose,int? active=null)
        {
            const int batch=6;
            int last=(Size-1)/batch*batch;
            void MovePage(int pages)=>scroll[3]=Mathf.Clamp(scroll[3]+batch*pages,0,last);
            scroll[3]=Mathf.Clamp(scroll[3],0,last);
            int start=scroll[3], end=Mathf.Min(start+batch,Size);
            wheels.Add((new Rect(x,y,width,148),delta=>MovePage(Math.Sign(delta))));
            for(int i=start;i<end;i++)
            {
                int index=i;
                float col=(i%2)*(width*.5f+2), top=y+((i-start)/2)*37;
                Btn(x+col,top,width*.5f-3,Names[i],()=>choose(index),i==(active??sector),33,Civic(i),15);
            }
            Btn(x,y+111,54,"‹",start==0?null:()=>MovePage(-1),false,33,cyan,21);
            Text(x+width/2,y+127,$"{start+1}–{end}    /    {Size}",15,dim,Center);
            Btn(x+width-54,y+111,54,"›",end==Size?null:()=>MovePage(1),false,33,cyan,21);
        }
        void Emblem(float x,float y,Color color)
        {
            for(int i=0;i<2;i++)
            {
                var c=new Vector2(x+i*15-8,y);
                for(int j=0;j<6;j++)
                    Line(c+Vertex(j)*15,c+Vertex(j+1)*15,i==0?color:white,2.4f);
            }
        }

        void Desk()
        {
            clicks.Clear(); wheels.Clear();
            Box(0,0,w,h,new Color32(4,11,21,249));
            Box(0,0,w,78,paper);
            Emblem(47,39,cyan);
            if(game.Observing)Btn(82,9,211,"АРХИВ   /   "+sim.seed,ShowArchive,false,32,amber,16);
            else Text(87,30,"ПЕРЕСЕЧЕНИЕ",20,white);
            Text(87,55,Names[ship.sector].ToUpperInvariant()+"   /   "+(game.IsSokol?"СОКОЛ":sim.Flagship.Serial),14,dim,Left,211);
            Text(357,40,Sim.Calendar(sim.tick),18,white,Left,199);
            int[] rates={0,1,5,20};
            for(int i=0;i<rates.Length;i++)
            {
                int r=rates[i];
                Btn(565+i*66,20,61,r==0?"II":"×"+r,()=>game.rate=r,game.rate==r,38,cyan,16);
            }
            Text(w-388,40,Money(sim.Cash),23,mint,RightAlign,216);
            Btn(w-366,19,161,game.InPort?"E  Отстыковка":"M   Карта",()=>{if(game.InPort)game.Berth();else game.Map(true);});
            Btn(w-198,19,174,"B   Закрыть",()=>game.Desk(false),false,39,white);
            float tab=(w-44)/Tabs.Length;
            for(int i=0;i<Tabs.Length;i++)
            {
                int index=i; float x=22+tab*i;
                bool active=i==(int)page;
                bool hover=Hit(x,80,tab,50,()=>
                {
                    if(index==(int)Page.Sector) {OpenSector(ship.sector); if(game.InPort)selected=sim.dock; }
                    else if(index==(int)Page.Advice) OpenAdvice();
                    else if(index==(int)Page.Company) OpenCompany(companyTab);
                    else if(index==(int)Page.Fuel) OpenFuel();
                    else if(index==(int)Page.Market) Inspect(game.InPort?sim.dock:ship.sector);
                    else { Go((Page)index); if(page==Page.Citizens){personMode=0;crewSite=crewShip=-1;person=Mathf.Max(0,person); scroll[0]=Mathf.Max(0,person-2);} }
                });
                if(hover || active)Box(x,80,tab,49,Fade(cyan,active?.11f:.06f));
                if(active)Box(x,127,tab,3,cyan);
                Text(x+tab/2,104,i==(int)Page.Fuel && sim.Flagship.Plan.Electric?"Зарядка":Tabs[i],17,active?cyan:hover?white:dim,Center,tab-4);
            }
            Box(20,Top,319,End-Top,paper);
            Box(X,Top,Mid,End-Top,paper);
            Box(Right,Top,357,End-Top,paper);
            switch(page)
            {
                case Page.Overview: Overview();break;
                case Page.Sector: District();break;
                case Page.Market: Market();break;
                case Page.Freight: JobsBoard();break;
                case Page.Build: Projects();break;
                case Page.Yards: Yards();break;
                case Page.Fleet: Fleet();break;
                case Page.Citizens: Citizens();break;
                case Page.Council: Council();break;
                case Page.Fuel: FuelBoard();break;
                case Page.History: ChroniclePage();break;
                case Page.Company: CompanyDesk();break;
                case Page.Advice: Observatory();break;
            }
            bool notice=Time.unscaledTime<game.feedbackUntil && game.feedback.Length>0;
            string status=game.InPort?"В доке   /   "+sim.sites[sim.dock].name:ship.mode==Guidance.Pilot?"Автопилот   /   "+ship.target.Title:"В полёте   /   "+Names[ship.sector];
            Text(26,h-31,notice?game.feedback:overflowHint??status,16,notice?amber:overflowHint!=null?white:dim,Left,w-684);
            // The same commands are accessible with the mouse while observing a campaign.
            Btn(w-646,h-49,192,game.rate==0?"Пробел   Продолжить":"Пробел   Пауза",()=>game.rate=game.rate==0?1:0,false,36,dim,15);
            Btn(w-447,h-49,146,"F5   Сохранить",()=>game.Store(),false,36,dim,15);
            Btn(w-294,h-49,139,"F9   Загрузить",game.Restore,false,36,dim,15);
            Btn(w-148,h-49,125,"Esc   Назад",()=>game.Desk(false),false,36,dim,15);
        }
    }
}
