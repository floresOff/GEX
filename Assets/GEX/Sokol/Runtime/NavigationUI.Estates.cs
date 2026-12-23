using System;
using System.Collections.Generic;
using UnityEngine;
using Gex.Universe;
using static Gex.SectorNetwork;
using Sim=Gex.Universe.World;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        static readonly string[] plantTabs={"Состояние","Расширение","Торговля","Полномочия"};
        static readonly int[] grants={0,500,1000,2500,5000,10000,15000,25000,50000,100000,250000,500000,1000000};
        int estate=-1,estateTab,permissions,limitIndex,grantIndex=6,confirmGrant;
        Site extension=Site.Water;
        bool development,moreLand;
        readonly List<Station> properties=new();
        readonly List<int> concessions=new();

        void ResetEstates()
        {
            estate=-1;estateTab=permissions=limitIndex=confirmGrant=0;
            grantIndex=6;development=moreLand=false;extension=Site.Water;
        }
        void EstatePage(Station s,int section=0)
        {
            if(page!=Page.Company || companyTab!=2)OpenCompany(2);
            estate=s.id;estateTab=section;scroll[1]=scroll[2]=0;
            permissions=s.access;limitIndex=Math.Max(0,Array.IndexOf(grants,s.dailyLimit));
            confirmGrant=0;development=false;moreLand=false;
        }

        void Estates(float x,float b,float r)
        {
            properties.Clear();
            foreach(var s in sim.sites)if(s.owner==Atlas.Player && s.hub==0)
            {
                properties.Add(s);
                foreach(var unit in sim.LocalStations(s.sector))if(unit.hub==s.id+1)properties.Add(unit);
            }
            if(estate<0 && properties.Count>0)EstatePage(properties[0]);
            ListArea(0,30,270,299,End-351,58,properties.Count,(i,y)=>
            {
                var item=properties[i];
                float shift=item.hub==0?0:15;
                Row(30,y,299,58,estate==item.id,()=>EstatePage(item,estateTab));
                if(shift>0){Box(42,y+9,1,37,faint);Box(42,y+17,10,1,cyan);}
                Text(43+shift,y+17,item.name,16,white,Left,272-shift);
                string status=item.Project?"Монтаж":item.governor>0?"Управляющий":item.paused?"Пауза":Sim.AccessModes[item.access];
                Text(43+shift,y+39,Names[item.sector]+"   /   "+status,14,item.Project?amber:item.governor>0?mint:dim,Left,273-shift);
            });
            Btn(34,End-59,292,"+ Занять участок",()=>{sector=ship.sector;Go(Page.Build);},properties.Count==0);
            if((uint)estate>=sim.sites.Count || sim.sites[estate].owner!=Atlas.Player)
            {
                Head(x,181,"Орбитальная недвижимость",b);
                Copy(x,243,b,"Выбери участок на орбите и оплати материалы. Строитель начнёт монтаж после поставки. К готовой станции можно подключить четыре производственные секции.",18,5,white);
                Head(x,397,"Управление",b);
                Copy(x,455,b,"Директор ускоряет работу станции. Для самостоятельных решений ему нужно отдельно передать полномочия, бюджет и свободный флот. Все эти разрешения можно отозвать.",17,5);
                Head(r,181,"Начать",317);
                Btn(r,232,317,"Выбрать проект",()=>Go(Page.Build),true);
                Btn(r,283,317,"Найти директора",()=>OpenCompany(0));
                return;
            }
            var station=sim.sites[estate];
            var root=sim.Root(station);
            Head(x,181,station.name,b,Names[station.sector],Civic(station.sector));
            for(int i=0;i<plantTabs.Length;i++)
            {
                int n=i;
                Btn(x+b/4*i,219,b/4-5,plantTabs[i],()=>EstatePage(station,n),estateTab==i,36,cyan,16);
            }
            if(estateTab==3){Delegation(root,x,b,r);return;}
            if(estateTab==1){Extension(root,x,b,r);return;}
            StaffStation(station,r);
            if(estateTab==2){Terms(station,x,b);return;}
            PairLine(x,291,b,"Работа",sim.Status(station),station.shortage>=0?amber:mint);
            PairLine(x,323,b,station.Project?"Резерв на материалы":"Темп производства",
                station.Project?Money(station.procurement):sim.WorkRate(station)+"%");
            PairLine(x,355,b,"Корпус",station.integrity+"%",station.integrity<75?amber:mint);
            Gauge(x,377,b,station.integrity*.01f,mint);
            if(station.Project)
            {
                Head(x,413,"Поставка материалов",b);
                Materials(x,447,b,station.Plan.build,station);
                PairLine(x,623,b,"Строитель",station.builder<0?"Поиск":sim.ships[station.builder].CallSign);
                Gauge(x,652,b,station.Ruin?0:1f-station.buildLeft/(float)station.Plan.seconds,cyan);
            }
            else
            {
                PairLine(x,410,b,"Баланс с учётом зарплат",Money(station.balance),station.balance>=0?mint:amber);
                PairLine(x,444,b,"Внешний оборот",Money(station.turnover));
                PairLine(x,478,b,"Подключено секций",sim.ModuleCount(root)+" из 4");
                PairLine(x,512,b,"По внутренней линии",station.linkedUnits.ToString("N0")+" ед.");
                if(station.forecast.Active)
                {
                    bool city=station.kind==Site.City;
                    int value=station.forecast.predicted;
                    PairLine(x,547,b,city?"Снабжение города завтра":"Риск остановки за 120 с",
                        (value/10f).ToString("0.#")+"%",(city?value<500:value>=500)?amber:mint);
                }
                Btn(x,595,b*.485f,station.isolated?"Подключить к комплексу":"Отключить линию",sim.ModuleCount(root)==0 || station.governor!=0?null:
                    ()=>station.isolated=!station.isolated,false,37,station.isolated?mint:dim);
                Btn(x+b*.5f,595,b*.5f,station.paused?"Возобновить":"Приостановить",()=>station.paused=!station.paused,false,37,amber);
            }
            Btn(x,End-57,b*.48f,"Склад и рынок",()=>Inspect(station.id));
            Btn(x+b*.5f,End-57,b*.5f,"Проложить курс",()=>Navigate(station),false,39,white);
        }

        void StaffStation(Station site,float r)
        {
            Head(r,181,"Сотрудники",317);
            Text(r,237,"ДИРЕКТОР",14,dim);
            if(site.manager>=0)
            {
                var p=sim.people[site.manager];
                Btn(r,258,317,p.name,()=>StaffPage(p.id),false,37,mint,16);
                PairLine(r,324,317,"Управление",sim.Proficiency(p,Discipline.Command)+" / 100");
            }
            else
            {
                bool fills=sim.ReservedPost(Profession.Director,site.id)>0;
                Btn(r,258,317,fills?"Кандидат в пути":"Назначить директора",()=>FillPost(Profession.Director,site.id),!fills,38);
            }
            int next=sim.ReservedPost(Profession.Technician,site.id);
            Head(r,371,"Техники",317,site.workers+" / "+Sim.WorkerLimit);
            int i=0;
            foreach(var e in sim.payroll)
            {
                if(e.ended)continue;
                int who=e.person;var person=sim.people[who];
                bool inbound=e.Pending && e.destination==site.id && e.posting==Profession.Technician;
                if(!inbound && (person.job!=Profession.Technician || person.post!=site.id))continue;
                Btn(r,411+45*i++,317,person.name+(inbound?" · в пути":"   /   "+sim.Proficiency(person,Discipline.Engineering)),
                    ()=>StaffPage(who),false,38,inbound?amber:white,15);
            }
            if(site.workers+next<Sim.WorkerLimit)Btn(r,411+45*i,317,"+ Назначить техника",()=>FillPost(Profession.Technician,site.id),false,38);
            PairLine(r,619,317,"Весь штат",Money(sim.DailyPayroll())+" / сут.");
            Btn(r,End-57,317,"Открыть состав",()=>OpenCompany(0),false,39,white);
        }

        void Extension(Station hub,float x,float b,float r)
        {
            int n=sim.ModuleCount(hub);
            var spec=Plans.For(extension);
            int reserve=Sim.BuildReserve(extension),price=Sim.ModuleQuote(extension);
            bool slot=sim.BerthFor(hub,out _,out int arm) && n<4;
            Head(r,181,"Секции",317,n+" / 4");
            ListArea(2,r,218,317,End-241,41,Plans.Sites.Length-1,(i,y)=>
            {
                var item=(Site)(i>=(int)Site.City?i+1:i);
                Row(r,y,317,41,extension==item,()=>extension=item);
                Text(r+10,y+19,Plans.For(item).name,16,white,Left,222);
                Text(r+307,y+19,Sim.ModuleQuote(item).ToString("N0"),14,dim,RightAlign,80);
            });
            PairLine(x,294,b,"Головной объект",hub.name,cyan);
            Head(x,343,spec.name,b,slot?"Узел "+arm:"Нет места",slot?mint:amber);
            Materials(x,381,b,spec.build);
            PairLine(x,536,b,"Монтажный узел",Money(Sim.ModuleFee(extension)));
            PairLine(x,569,b,"Резерв на закупки",Money(reserve));
            string reason=hub.governor!=0?"Развитие комплекса передано управляющему.":hub.Project?"Дождись ввода головной станции в строй.":
                !slot?"Свободные узлы заняты или на пути есть препятствие.":hub.isolated || hub.paused?"Подключи линию и возобнови работу.":sim.Cash<price?
                "Недостаточно свободных средств.":"Секция получает свой склад и причал. Запасы передаются без наценки и продажи.";
            Copy(x,613,b,reason,16,3,dim);
            Btn(x,End-57,b,"Пристроить   /   "+Money(price),slot && hub.governor==0 && !hub.Project && !hub.isolated && !hub.paused && sim.Cash>=price?()=>
            {
                bool ok=sim.Extend(hub.id,extension);Check(ok);
                if(ok)EstatePage(sim.sites[sim.sites.Count-1]);
            }:null,true);
        }

        void AmountPicker(float x,float y,float width,int index,int floor,Action<int> change)
        {
            Btn(x,y,49,"−",index>floor?()=>change(index-1):null,false,38,white,20);
            Text(x+width/2,y+18,Money(grants[index]),19,white,Center,width-110);
            Btn(x+width-49,y,49,"+",index<grants.Length-1?()=>change(index+1):null,false,38,white,20);
        }
        void Terms(Station site,float x,float b)
        {
            PairLine(x,292,b,"Доступ для других компаний",Sim.AccessModes[site.access],cyan);
            if(site.governor>0)
            {
                Copy(x,365,b,"Внешний рынок и расходы определяет управляющий. Отзови полномочия, чтобы самостоятельно задать условия.",18,4,white);
                Btn(x,End-57,b,"Полномочия",()=>EstatePage(site,3));
                return;
            }
            for(int i=0;i<4;i++)
            {
                int opt=i;
                Btn(x+i%2*b*.5f,332+i/2*47,b*.5f-5,Sim.AccessModes[i],()=>permissions=opt,permissions==i);
            }
            PairLine(x,459,b,"Зарезервировано сегодня",Money(site.booked)+" / "+Money(site.dailyLimit));
            Text(x,509,"СУТОЧНЫЙ ЛИМИТ ЗАКУПОК",14,dim);
            AmountPicker(x,533,b,limitIndex,0,j=>limitIndex=j);
            Copy(x,609,b,"Лимит действует на новые поставки внешних перевозчиков. Стройматериалы оплачиваются из отдельного резерва. Уже принятые заявки сохраняются.",16,3);
            Btn(x,End-57,b,"Сохранить условия",()=>Check(sim.Permit(site.id,permissions,grants[limitIndex])),true);
        }
    }
}
