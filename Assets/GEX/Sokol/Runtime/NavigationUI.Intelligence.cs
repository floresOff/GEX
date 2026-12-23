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
        static readonly string[] questions={
            "Пройдёт ли груз ценой от 600 кр. за два игровых часа?",
            "Завершит ли капитан рейс вовремя и без повреждений?",
            "Остановит ли нехватка деталей работу в ближайшие 4 ч 48 мин?",
            "Нанесёт ли залп ощутимый урон или добьёт цель?",
            "Сможет ли сторона улучшить положение на фронте за двое суток?",
            "Будет ли обеспеченность города через сутки не ниже 84%?"
        };
        static readonly string[] applications={
            "Планирование налётов и наблюдение за входящими судами.",
            "Выбор между доступными заказами и маршрутами капитана.",
            "Приоритет поставок, заказ кораблей и выбор новых производств.",
            "Выбор цели внутри доступной боевой группы.",
            "Совет фракции, отправка сил и переговоры о прекращении огня.",
            "Выбор места жительства, пассажирские перевозки и снабжение."
        };
        static string Loss(long error,int n)=>n==0?"—":(error/(n*1000000.0)).ToString("0.0000");

        void LearningPage(float x,float b,float r)
        {
            Text(x,244,"Прогнозы   /   "+Atlas.States[intelNation],22,white,Left,b-198);
            Text(x+b,244,"Меньше ошибка — лучше",15,dim,RightAlign,215);
            float labels=x+b*.48f,rule=x+b*.73f,nn=x+b-12;
            Text(x+12,287,"Задача",15,dim);
            Text(labels,287,"Проверок",15,dim,RightAlign,102);
            Text(rule,287,"Правило",15,dim,RightAlign,105);
            Text(nn,287,"Нейросеть",15,cyan,RightAlign,113);
            for(int i=0;i<Sim.Subjects.Length;i++)
            {
                int id=i;
                var m=sim.Adviser(intelNation,(Forecast)i);
                bool enough=m.samples>=100;
                Color indicator=!enough?dim:m.squareError<m.statisticalError?mint:amber;
                float y=310+i*50;
                Row(x,y,b,49,selectedModel==i,()=>selectedModel=id);
                Text(x+12,y+23,Sim.Subjects[i],17,white,Left,b*.28f);
                Text(labels,y+23,m.samples.ToString("N0"),16,white,RightAlign,b*.22f);
                Text(rule,y+23,Loss(m.statisticalError,m.samples),16,dim,RightAlign,b*.2f);
                Text(nn,y+23,Loss(m.squareError,m.samples),17,indicator,RightAlign,b*.23f);
            }
            Copy(x,646,b,"Ошибка Брайера показывает средний квадрат разницы между прогнозом и фактом. Обе оценки получены до события. Серый цвет у сети означает меньше 100 проверок.",15,4);
            var n=sim.Adviser(intelNation,(Forecast)selectedModel);
            Head(r,181,Sim.Subjects[selectedModel],317,Atlas.States[intelNation],NationalInk(intelNation));
            Copy(r,234,317,questions[selectedModel],17,4,white);
            PairLine(r,333,317,"Событий",n.positive.ToString("N0"));
            PairLine(r,369,317,"До адаптации",Loss(n.fixedError,n.samples));
            PairLine(r,405,317,"Сейчас",Loss(n.squareError,n.samples),cyan);
            PairLine(r,441,317,"Обновлений",n.learned.ToString("N0"));
            PairLine(r,477,317,"Обращений",n.consultations.ToString("N0"));
            if(n.lastDecision>0 && !string.IsNullOrEmpty(n.advice))
            {
                Text(r,542,Sim.Calendar(n.lastDecision),16,amber);
                Copy(r,583,317,n.advice,16,6,white);
            }
            else Copy(r,542,317,intelNation==Atlas.Player?
                "Прогноз служит подсказкой. Право управлять активами ты выдаёшь в разделе компании.":
                applications[selectedModel],16,6,white);
        }

        readonly struct Instrument
        {
            public readonly int key,owner,zone,time,until,ship,readings;
            public readonly string kind,where,status;
            public readonly Place point;
            public Instrument(int id,int actor,int sector,int start,int expiry,int craft,string title,string label,
                string description,int scans,Place pos)
            {
                key=id;owner=actor;zone=sector;time=start;until=expiry;ship=craft;kind=title;where=label;
                status=description;readings=scans;point=pos;
            }
        }
        readonly List<Instrument> devices=new();
        void DevicesPage(float x,float b,float r)
        {
            int id=intelNation;
            bool Visible(int owner,int seen)=>id==owner || id==Atlas.Player && (seen&(1<<id))!=0;
            devices.Clear();
            if(id==Atlas.Player)foreach(var a in sim.beacons)
                devices.Add(new Instrument(3000000+a.id,id,a.sector,a.placed,0,sim.personalShip,"Мой зонд",Names[a.sector],
                    "Сканирует залежи и переходы на расстоянии до 1,06 км.",0,a.pos));
            foreach(var a in sim.hazards)if(Visible(a.owner,a.seen))
            {
                string mode=sim.Armed(a)?"Активна":"Ожидание";
                string text=id==a.owner?mode+". Цель · "+Atlas.States[a.victim]+". Прогноз при выборе рубежа · "+Probability(a.predicted)+".":mode+". Обнаружена сканером.";
                devices.Add(new Instrument(-a.id,a.owner,a.to,a.placed,a.expires,a.craft,"Мина",a.Lane,text,0,a.pos));
            }
            foreach(var a in sim.relays)if(Visible(a.owner,a.seen))
                devices.Add(new Instrument(a.id,a.owner,a.sector,a.placed,a.expires,a.craft,"Разведка",Names[a.from]+" → "+Names[a.sector],
                    "Сканирует гражданские суда с одного направления.",a.contacts,a.pos));
            foreach(var a in sim.satellites)if(Visible(a.owner,a.seen))
            {
                var band=sim.bands[a.band];
                devices.Add(new Instrument(1000000+a.id,a.owner,band.sector,a.placed,a.expires,a.craft,"Ресурсы",Names[band.sector]+" · "+band.Name,
                    band.Name+". Радиус 1,06 км."+(id==a.owner?" Повторных открытий · "+a.renewed+".":""),a.discoveries,a.pos));
            }
            devices.Sort((l,h)=>h.time.CompareTo(l.time));
            Head(x,245,"Приборы в космосе",b,devices.Count.ToString("N0"));
            if(devices.Count==0)
            {
                Copy(x,310,b,"Здесь появятся собственные зонды и обнаруженные чужие устройства.",17,4,white);
                Head(r,181,"Установка зонда",317);
                Copy(r,241,317,"Купи ресурсный зонд на рынке. Выйди из дока, подлети к поясу или к вратам и нажми P. В начале игры один зонд уже на борту.",16,7);
                return;
            }
            int current=devices.FindIndex(a=>a.key==selectedDevice);
            var item=devices[Math.Max(0,current)];selectedDevice=item.key;
            ListArea(1,x,285,b,End-302,54,devices.Count,(i,y)=>
            {
                var a=devices[i];
                var c=a.key<0?amber:NationalInk(a.owner);
                Row(x,y,b-5,53,item.key==a.key,()=>selectedDevice=a.key,c);
                Text(x+12,y+25,a.kind,16,c,Left,102);
                Text(x+126,y+25,a.where,16,white,Left,b-218);
                Text(x+b-17,y+25,Atlas.States[a.owner],15,c,RightAlign,68);
            });
            bool own=item.owner==id;
            Head(r,181,item.kind,317,Atlas.States[item.owner],NationalInk(item.owner));
            Copy(r,241,317,item.where,18,3,white);
            PairLine(r,332,317,"Сектор",Names[item.zone]);
            if(own)
            {
                PairLine(r,370,317,"Установка",Sim.Calendar(item.time));
                if(item.until>0)PairLine(r,408,317,"Ресурс до",Sim.Calendar(item.until));
                if(item.key>0 && item.key<3000000)PairLine(r,446,317,item.key>=1000000?"Участков":"Кораблей",item.readings.ToString("N0"),mint);
            }
            if(item.zone==sim.Flagship.sector)
                PairLine(r,484,317,"Расстояние",(item.point-sim.Flagship.pos).Length.ToString("N0")+" м");
            Copy(r,531,317,item.status,16,5,white);
            if(own && (uint)item.ship<sim.ships.Count && item.owner!=Atlas.Player)
                Btn(r,End-111,317,sim.ships[item.ship].CallSign+"   /   корабль",()=>VesselPage(item.ship),false,37);
            Btn(r,End-61,317,"Открыть сектор",()=>OpenSector(item.zone),false,38);
        }

        readonly List<Expedition> actionsByNation=new();
        void StrikePage(float x,float b,float r)
        {
            actionsByNation.Clear();
            for(int i=sim.raiders.Count-1;i>=0;i--)
                if(sim.raiders[i].aggressor==intelNation)actionsByNation.Add(sim.raiders[i]);
            Head(x,244,"Планы и результаты налётов",b,actionsByNation.Count.ToString("N0"));
            var raid=actionsByNation.Find(a=>a.id==selectedRaid);
            if(raid==null && actionsByNation.Count>0)raid=actionsByNation[0];
            if(raid==null)
            {
                Copy(x,310,b,"У этой фракции пока нет операций против инфраструктуры.",17,4);
                Head(r,181,"Данные",317);
                Copy(r,244,317,"В архиве можно проследить, как наблюдение за потоком грузов повлияло на решение совета.",16,6);
                return;
            }
            selectedRaid=raid.id;
            ListArea(1,x,282,b,217,58,actionsByNation.Count,(i,y)=>
            {
                var a=actionsByNation[i];
                var s=sim.sites[a.site];
                Row(x,y,b-4,57,selectedRaid==a.id,()=>selectedRaid=a.id);
                Text(x+11,y+17,s.name,17,white,Left,b-184);
                Text(x+11,y+40,Sim.Calendar(a.begin)+"   ·   "+Names[s.sector],14,dim,Left,b-150);
                Text(x+b-16,y+18,a.end>0?"Завершён":"Идёт",15,a.end>0?dim:amber,RightAlign,121);
                Text(x+b-16,y+40,a.observed?"По разведданным":"По рынку",14,cyan,RightAlign,165);
            });
            Text(x,536,"Цель   /   "+sim.sites[raid.site].name,20,white,Left,b);
            Copy(x,580,b,raid.objective,16,4,white);
            Text(x,End-46,raid.end>0?raid.outcome:"Операция в процессе",16,raid.end>0?dim:amber,Left,b);
            Head(r,181,"Отчёт",317,Atlas.States[raid.aggressor]+" → "+Atlas.States[raid.victim]);
            PairLine(r,236,317,"Урон объекту",raid.damage+"%");
            PairLine(r,273,317,"Атак на суда",raid.interruptions.ToString());
            PairLine(r,310,317,"Потоплено",raid.losses.ToString(),raid.losses>0?bad:dim);
            Head(r,363,"Время налёта",317);
            if(raid.observed)
            {
                PairLine(r,414,317,"Грузов в истории",raid.evidence.ToString("N0"));
                PairLine(r,449,317,"Шанс в окне",Probability(raid.chance),cyan);
                PairLine(r,484,317,"План",Sim.Calendar(raid.strikeAt));
                string result=raid.windowMet?"Груз замечен":raid.verified?"Пустое окно":sim.tick<=raid.strikeAt+Sim.Window?"Ждём":"Нет данных";
                PairLine(r,520,317,"Наблюдение",result,raid.windowMet?mint:dim);
                PairLine(r,555,317,"Атак с грузом",raid.intercepted.ToString("N0"));
                var lane=sim.Signal(raid.aggressor,raid.victim,raid.gate-1,sim.sites[raid.site].sector);
                if(lane!=null)Btn(r,End-109,317,"Поток у перехода",()=>InspectSignal(lane),true,38);
            }
            else Copy(r,415,317,"Надёжного графика движения нет. Командование выбрало объект по типу производства и рынку.",16,7);
            Btn(r,End-60,317,"Война   /   "+raid.war,()=>OpenWar(raid.war),false,38);
        }

        void OriginsPage(float x,float b,float r)
        {
            var o=sim.opening;
            bool varied=o!=null && o.Variable;
            int[] map=varied?o.district:Atlas.Rulers;
            Head(x,244,"Распределение секторов",b,Atlas.Count.ToString());
            for(int i=0;i<Atlas.Nations;i++)
            {
                int f=i;var c=NationalInk(f);
                var names=new List<string>();
                for(int s=0;s<map.Length;s++)if(map[s]==f)names.Add(Names[s]);
                float y=285+i*61;
                Row(x,y,b,60,f==intelNation,()=>ChooseIntelligence(f),c);
                Text(x+12,y+18,Atlas.NationsLong[f],17,c,Left,b-99);
                Text(x+b-14,y+18,names.Count+" сект.",15,c,RightAlign,82);
                Text(x+12,y+43,string.Join("   ·   ",names),15,white,Left,b-25);
            }
            Text(x,697,"Мир "+sim.seed+"    /    "+(varied?Sim.Climates[o.climate]:"Базовые условия"),17,cyan,Left,b);
            int k=intelNation;
            Head(r,181,"Исходные условия",317,Atlas.States[k],NationalInk(k));
            PairLine(r,240,317,"Столица",Names[Atlas.Capitals[k]]);
            PairLine(r,279,317,"Свет в столице",sim.sunlight[Atlas.Capitals[k]]+"%");
            if(varied)
            {
                PairLine(r,318,317,"Казна",Money(o.endowment[k]));
                PairLine(r,357,317,"Малый запас",Goods.Name[o.imports[k]],amber);
                Text(r,412,"ПЕРВАЯ СТРАТЕГИЯ",14,dim);
                Text(r,451,Sim.Tendencies[o.theme[k]],20,white,Left,317);
            }
            PairLine(r,508,317,"Секторов сейчас",sim.nations[k].sectors.ToString());
            Copy(r,567,317,"На старте у каждой фракции свои постоянные сектора. Границы меняются по итогам войн.",16,6);
            Btn(r,End-61,317,"Бюджет фракции",()=>{Go(Page.Council);budgetNation=k;},false,38,NationalInk(k));
        }
    }
}
