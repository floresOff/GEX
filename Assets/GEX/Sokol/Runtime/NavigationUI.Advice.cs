using System;
using System.Collections.Generic;
using UnityEngine;
using Gex.Universe;
using Sim=Gex.Universe.World;
using static Gex.SectorNetwork;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        static readonly string[] intelTabs={"Переходы","Модели","Зонды","Операции","На старте"};
        int intelNation=-1,intelTab,signalTime,selectedModel,selectedRaid,selectedDevice;
        bool liveOnly;
        Flow trace;
        readonly List<Flow> traces=new();

        void ResetAdvice()
        {
            intelNation=-1;intelTab=signalTime=selectedModel=selectedRaid=selectedDevice=0;
            liveOnly=false;trace=null;traces.Clear();
        }
        void ChooseIntelligence(int id)
        {
            intelNation=game.Observing?id:Atlas.Player;
            scroll[0]=scroll[1]=scroll[2]=0;
            trace=null;signalTime=selectedRaid=selectedDevice=0;
        }
        void InspectSignal(Flow f)
        {
            ChooseIntelligence(f.observer);
            trace=f;intelTab=0;
            liveOnly=false;
        }
        void OpenAdvice()
        {
            Go(Page.Advice);
            if(intelNation<0 || !game.Observing)ChooseIntelligence(0);
            if(!game.Observing && intelTab==3)intelTab=0;
        }
        public bool OpenIntelligenceCase(string file)
        {
            bool Is(string name)=>file.EndsWith("-"+name+".gex",StringComparison.OrdinalIgnoreCase);
            if(Is("signals") || Is("miss"))
            {
                bool error=Is("miss");
                Flow best=null;int mark=-1;
                foreach(var f in sim.channels)
                {
                    if(error?(f.reviewed!=sim.tick || f.lastOutcome!=0 || f.watches<36 || f.before<700):
                        (f.observer==f.actor || f.coverage<=sim.tick || f.watches<24 || f.predicted<500))continue;
                    int rating=error?f.before:f.predicted;
                    if(rating<=mark)continue;
                    best=f;mark=rating;
                }
                OpenAdvice();
                if(best!=null){InspectSignal(best);if(error)signalTime=best.reviewed;}
                return true;
            }
            if(Is("warning") || Is("sensors"))
            {
                OpenAdvice();
                var mine=sim.hazards.FindLast(c=>c.war==0);
                if(mine!=null){ChooseIntelligence(mine.owner);selectedDevice=-mine.id;}
                else if(sim.satellites.Count>0)ChooseIntelligence(sim.satellites[0].owner);
                intelTab=2;return true;
            }
            if(Is("models")){OpenAdvice();intelTab=1;return true;}
            if(Is("ambush") || Is("raid"))
            {
                var r=sim.raiders.FindLast(q=>q.firstShot>0 && (!Is("ambush") || q.observed));
                if(r==null && sim.raiders.Count>0)r=sim.raiders[sim.raiders.Count-1];
                OpenAdvice();
                if(r!=null){ChooseIntelligence(r.aggressor);selectedRaid=r.id;}
                intelTab=3;return true;
            }
            if(Is("intercept") || Is("ruins") || Is("rebuilt") || Is("cargo"))
            {
                var kind=Is("intercept")?LandmarkEvent.Ambush:Is("rebuilt")?LandmarkEvent.Rebuilt:
                    Is("ruins")?LandmarkEvent.Outage:LandmarkEvent.Sinking;
                OpenHistory(2);eventFilter=4;
                selectedEntry=sim.history.FindLastIndex(e=>e.kind==kind);return true;
            }
            return false;
        }
        static string Probability(int value)=>(value/10f).ToString("0.#")+"%";
        Color NationalInk(int actor)=>actor==Atlas.Player?mint:FactionInk(actor);
        string MilitaryName(int f)=>f==Atlas.Player?sim.Organization(f):Atlas.NationsLong[f];

        void Observatory()
        {
            if(!game.Observing)intelNation=Atlas.Player;
            if(intelNation<0)ChooseIntelligence(0);
            float x=X+20,b=Mid-40,r=Right+20;
            Head(40,181,game.Observing?"Наблюдатель":"Моя сеть",278,game.Observing?"АРХИВ":"БОРТ",mint);
            if(game.Observing)
            {
                for(int i=0;i<Atlas.Nations;i++)
                {
                    int actor=i;
                    Btn(40+94*(i%3),220+(i/3)*40,89,Atlas.States[actor],()=>ChooseIntelligence(actor),
                        intelNation==actor,35,NationalInk(actor));
                }
            }
            else
            {
                Text(40,235,sim.Organization(Atlas.Player),18,mint,Left,278);
                Copy(40,268,278,"Доступны только свои наблюдения.",15,2);
            }
            int total=game.Observing?intelTabs.Length:3;
            float cell=(b+5)/total;
            for(int i=0;i<total;i++)
            {
                int k=i;
                Btn(x+i*cell,161,cell-5,intelTabs[i],()=>{intelTab=k;scroll[1]=0;},k==intelTab,38,cyan,16);
            }
            if(intelTab==0){LaneList();LaneChart(x,b,r);return;}
            NetworkOverview();
            switch(intelTab)
            {
                case 1: LearningPage(x,b,r);break;
                case 2: DevicesPage(x,b,r);break;
                case 3: StrikePage(x,b,r);break;
                case 4: OriginsPage(x,b,r);break;
            }
        }

        void NetworkOverview()
        {
            int id=intelNation;
            var n=sim.networks[id];
            Text(40,335,MilitaryName(id),17,NationalInk(id),Left,278);
            int ore=id==Atlas.Player?sim.beacons.Count:sim.satellites.FindAll(t=>t.owner==id).Count;
            int gates=0,live=0;
            foreach(var relay in sim.relays)if(relay.owner==id)gates++;
            foreach(var f in sim.channels)if(f.observer==id && f.coverage>0)live++;
            PairLine(40,389,278,"У переходов",id==Atlas.Player?"свои зонды":gates.ToString());
            PairLine(40,426,278,"Ресурсные зонды",ore.ToString());
            PairLine(40,463,278,"Потоки в эфире",live.ToString(),cyan);
            PairLine(40,500,278,"Сканирований",n.scans.ToString("N0"));
            PairLine(40,537,278,"Проверок прогноза",n.samples.ToString("N0"));
            Box(40,569,278,1,faint);
            if(id!=Atlas.Player)
            {
                PairLine(40,607,278,"Снято чужих зондов",n.hidden.ToString("N0"));
                PairLine(40,643,278,"Снято мин",n.intercepted.ToString("N0"));
                PairLine(40,679,278,"Новых залежей",n.readings.ToString("N0"),mint);
            }
            else Copy(40,606,278,"N   Найти объекты рядом с кораблём. P   Установить зонд или забрать его в радиусе 190 м.",16,5);
        }

        void LaneList()
        {
            traces.Clear();
            foreach(var f in sim.channels)if(f.observer==intelNation && (!liveOnly || f.coverage>0))traces.Add(f);
            traces.Sort((a,b)=>
            {
                int on=(b.coverage>0).CompareTo(a.coverage>0);
                if(on!=0)return on;
                int value=b.valuable.CompareTo(a.valuable);
                if(value!=0)return value;
                int start=a.to.CompareTo(b.to);
                if(start!=0)return start;
                return a.from==b.from?a.actor.CompareTo(b.actor):a.from.CompareTo(b.from);
            });
            if(!traces.Contains(trace)){trace=null;signalTime=0;}
            if(trace==null && traces.Count>0)trace=traces[0];
            int pos=traces.IndexOf(trace);
            if(pos>=0 && pos!=0){traces.RemoveAt(pos);traces.Insert(0,trace);}
            Btn(40,314,135,"Все   "+traces.Count,()=>{liveOnly=false;scroll[0]=0;},!liveOnly,34,cyan,15);
            Btn(181,314,137,"Есть связь",()=>{liveOnly=true;scroll[0]=0;},liveOnly,34,cyan,15);
            ListArea(0,33,366,294,End-377,55,traces.Count,(i,y)=>
            {
                var f=traces[i];bool on=f.coverage>0;
                var c=NationalInk(f.actor);
                Row(33,y,291,54,trace==f,()=>{trace=f;signalTime=0;},c);
                Text(44,y+15,f.Lane,16,white,Left,270);
                Text(44,y+38,Atlas.States[f.actor]+"   ·   "+f.loads.ToString("N0")+" с грузом",14,c,Left,186);
                Text(311,y+38,on?Probability(f.predicted):"нет связи",14,on?mint:dim,RightAlign,80);
            });
        }

        void LaneChart(float x,float b,float r)
        {
            var f=trace;
            Head(r,181,"Сканер",317,Atlas.States[intelNation],NationalInk(intelNation));
            if(f==null)
            {
                Head(x,243,"Переходы без наблюдения",b);
                Copy(x,305,b,intelNation==Atlas.Player?
                    "Размести зонд рядом с входящими вратами клавишей P. Первый проход гражданского корабля откроет поток. На накопление данных нужно несколько игровых часов.":
                    "Для выбранной фракции пока нет сообщений от зондов или диспетчеров.",18,6,white);
                Copy(r,239,317,"Радиус зонда 1,06 км. Датчик видит только близкие входы. Пропущенные часы не считаются пустыми.",16,7);
                return;
            }
            var tintActor=NationalInk(f.actor);
            bool live=f.coverage>0;
            Text(x,244,f.Lane,25,white,Left,b-125);
            Text(x+b,244,Atlas.States[f.actor],21,tintActor,RightAlign,112);
            Text(x,282,"Перевозчик   /   "+MilitaryName(f.actor),16,tintActor,Left,b);
            Box(x,308,b,76,tint);
            Text(x+16,331,live?"ВЕРОЯТНОСТЬ ПРОХОДА":"ПОСЛЕДНИЙ СИГНАЛ",14,dim);
            Text(x+16,361,live?"До "+Sim.Calendar(f.coverage):Sim.Calendar(f.last),18,white);
            Text(x+b-18,346,live?Probability(f.predicted):"Нет связи",live?31:21,live?cyan:dim,RightAlign,b*.34f);
            Text(x,415,"Груз от "+Sim.RichLoad+" кр.   /   последние сутки",17,white,Left,b-210);
            Text(x+b,415,"Прогноз     •     Факт",15,cyan,RightAlign,205);
            int last=sim.tick/Sim.Window*Sim.Window;
            float dx=(b-35)/Sim.Slots;
            const float floor=562;
            for(int j=0;j<=2;j++)
            {
                float row=floor-55*j;
                Text(x+27,row,(j*50).ToString(),13,dim,RightAlign,34);
                Box(x+35,row,b-35,1,faint);
            }
            if(signalTime>last || signalTime<=last-Sim.Day)signalTime=0;
            int focus=signalTime>0?signalTime:f.reviewed;
            for(int i=0;i<Sim.Slots;i++)
            {
                int start=last-(Sim.Slots-i)*Sim.Window;
                int stop=start+Sim.Window;
                int slot=(start/Sim.Window+Sim.Slots)%Sim.Slots;
                float px=x+35+dx*i;
                bool known=stop>0 && f.moments[slot]==stop;
                bool picked=known && focus==stop;
                bool hover=Hit(px,437,dx,180,known?()=>signalTime=stop:null);
                if(picked || hover)Box(px+1,438,dx-2,179,Fade(cyan,picked?.13f:.06f));
                if(known)
                {
                    float top=floor-110*f.forecasts[slot]/1000f;
                    Box(px+dx*.23f,top,dx*.54f,Math.Max(1,floor-top),picked?white:cyan);
                    Text(px+dx*.5f,top-12,(f.forecasts[slot]/10f).ToString("0"),13,picked?white:cyan,Center,dx);
                }
                int outcome=known?f.results[slot]:0;
                Text(px+dx*.5f,579,outcome>0?"да":outcome<0?"нет":"—",14,outcome>0?mint:dim,Center,dx);
                Text(px+dx*.5f,604,(slot*2).ToString("00")+"ч",13,dim,Center,dx);
            }
            Box(x,628,b,1,faint);
            if(focus<=0 || focus<=last-Sim.Day)
            {
                Copy(x,667,b,"Нет полных интервалов за последние сутки. Прочерк означает отсутствие данных.",16,3);LaneInformation(f,r);return;
            }
            int k=(focus/Sim.Window-1)%Sim.Slots;
            int result=f.results[k],prediction=f.forecasts[k];
            bool mistake=result!=0 && (prediction>=500)!=(result==1);
            Text(x,658,Sim.Calendar(focus-Sim.Window)+"   /   2 ч",17,white);
            Text(x+b,658,result==0?"Нет отметки":mistake?result>0?"Пропуск":"Ложная тревога":
                result>0?"Проход предсказан":"Без ценного груза",17,result==0?dim:mistake?amber:mint,RightAlign,b*.47f);
            Text(x,695,"Прогноз   "+Probability(prediction)+"    ·    Все грузы за 2 ч    "+Money(f.values[k]),16,white,Left,b);
            LaneInformation(f,r);
        }

        void LaneInformation(Flow f,float r)
        {
            PairLine(r,238,317,"Всего проходов",f.contacts.ToString("N0"));
            PairLine(r,275,317,"С грузом",f.loads.ToString("N0"));
            PairLine(r,312,317,"От "+Sim.RichLoad+" кр.",f.valuable.ToString("N0"),mint);
            PairLine(r,349,317,"С охраной",f.convoy.ToString("N0"));
            Head(r,403,"Последний груз",317);
            Text(r,456,f.cargo<0?"Нет данных":Goods.Name[f.cargo],19,white,Left,317);
            if(f.cargo>=0)
            {
                PairLine(r,493,317,"Рынок за единицу",Money(f.unitPrice));
                Text(r,527,"Куда   /   "+((uint)f.nextPort<sim.sites.Count?sim.sites[f.nextPort].name:"неизвестно"),15,dim,Left,317);
            }
            Head(r,581,"Порог 50%",317,f.watches.ToString("N0")+" окон");
            PairLine(r,629,317,"Верных тревог",f.hits.ToString("N0"),mint);
            PairLine(r,665,317,"Ложных тревог",f.falseAlarms.ToString("N0"),amber);
            PairLine(r,701,317,"Пропущено",f.misses.ToString("N0"));
        }
    }
}
