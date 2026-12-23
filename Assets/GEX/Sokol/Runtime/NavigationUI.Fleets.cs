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
        readonly List<TaskForce> teamList=new();
        int teamId,teamTab,member=-1,breakup,pickScreen,focusSite;
        bool adding;
        Directive draft=new();
        static readonly string[] teamTabs={"Корабли","Задание","Очередь","Отчёт"};
        static readonly string[] missionTags={"По классу","Снабжение","Вывоз","Линия А → Б","Патруль","Разведка","Пассажиры"};
        void ResetTeams()
        {
            teamId=teamTab=breakup=pickScreen=focusSite=0;
            member=-1;adding=false;draft=new Directive();
        }
        void Team(int id,int tab=0)
        {
            teamId=id;teamTab=tab;breakup=pickScreen=0;adding=false;
            scroll[1]=scroll[2]=0;
            if(tab==1){draft=sim.Group(id)?.Current?.Copy()??new Directive();}
            ResetLookup();
        }
        void FleetPage(Vessel v)
        {
            OpenCompany(1);Team(v.group);member=v.id;adding=v.group==0;
        }
        void TaskForces(float x,float b,float r)
        {
            teamList.Clear();
            foreach(var group in sim.forces)if(!group.dissolved)teamList.Add(group);
            if(sim.Group(teamId)==null && teamList.Count>0)teamId=teamList[0].id;
            var f=sim.Group(teamId);
            ListArea(0,30,268,299,End-441,60,teamList.Count,(i,y)=>
            {
                var item=teamList[i];
                Row(30,y,299,60,teamId==item.id,()=>{Team(item.id);member=-1;});
                Text(43,y+18,item.name,17,white,Left,224);
                Text(316,y+18,sim.Members(item.id).ToString(),16,cyan,RightAlign,56);
                Text(43,y+41,item.recalled>0?"Сбор у причала":item.paused?"Приостановлен":sim.OrderSummary(item.Current),
                    14,item.paused?amber:dim,Left,272);
            });
            float ly=End-147;
            bool hover=Hit(35,ly,289,38,BeginLookup);
            Box(35,ly,289,38,tint);if(hover || Typing)Box(35,ly+36,289,2,cyan);
            Text(46,ly+19,Typing?lookup+"▏":lookup.Length==0?"Название флота":lookup,16,Typing?white:dim,Left,268);
            string proposed=lookup.Trim();
            Btn(35,ly+47,141,"+ Создать",()=>
            {
                int id=sim.CreateFleet(proposed.Length>0?proposed:"Флот "+(sim.forces.Count+1).ToString("00"));
                Check(id!=0);if(id==0)return;
                Team(id);adding=true;scroll[0]=Math.Max(0,teamList.Count-2);
            },true,36,cyan,15);
            Btn(181,ly+47,143,"Переименовать",proposed.Length==0 || f==null?null:()=>
            {Check(sim.RenameFleet(f.id,proposed));ResetLookup();},false,36,dim,14);
            if(f==null)
            {
                Head(x,181,"Первый флот",b);
                Copy(x,241,b,"Создай флот и добавь корабли. В одном отряде могут служить шахтёры, грузовые корабли и охрана. Для каждого нужен капитан.",18,5,white);
                Head(x,392,"Приказы и подчинение",b);
                Copy(x,451,b,"Командир координирует маршруты и прикрытие. Для одиночного задания достаточно флота из одного судна. Корабли ждут твоего приказа.",17,5);
                Head(r,181,"Подготовка",317);
                Btn(r,236,317,"Верфь",()=>Go(Page.Yards));
                Btn(r,287,317,"Найм и назначения",()=>OpenCompany(0));
                return;
            }
            if(f.governor>0)
                Btn(35,End-56,289,"К управляющему",()=>EstatePage(sim.sites[sim.Office(f.governor).seat],3),false,36,mint,15);
            else Btn(35,End-56,289,breakup==f.id?"Подтвердить роспуск":"Распустить флот",()=>
            {
                if(breakup!=f.id){breakup=f.id;return;}
                Check(sim.Disband(f.id));Team(0);
            },breakup==f.id,36,amber,15);
            Head(x,181,f.name,b,f.paused?"Пауза":"В работе",f.paused?amber:mint);
            for(int i=0;i<teamTabs.Length;i++)
            {
                int n=i;
                Btn(x+i*b/4,218,b/4-5,teamTabs[i],()=>Team(f.id,n),teamTab==i,36,cyan,16);
            }
            if(teamTab==1){OrdersPanel(f,x,b,r);return;}
            if(teamTab==0){TeamMembers(f,x,b,r);return;}
            if(teamTab==2)
            {
                if(f.orders.Count==0)
                {
                    Copy(x,302,b,"Очередь пуста. Укажи число рейсов, чтобы после выполнения отряд приступил к следующей задаче.",17,4,white);
                    Btn(x,410,b,"Назначить задачу",()=>Team(f.id,1),true);
                }
                else ListArea(1,x,269,b,End-340,76,f.orders.Count,(i,y)=>
                {
                    var d=f.orders[i];
                    Row(x,y,b,76,i==0,null);
                    Text(x+13,y+20,(i+1).ToString("00")+"    "+sim.OrderSummary(d),16,white,Left,b-109);
                    string active=i==0?"   /   В пути "+sim.InProgress(f):"";
                    Text(x+13,y+49,Sim.Policies[(int)d.policy]+"   /   "+d.completed+" из "+(d.trips==0?"∞":d.trips.ToString())+active,
                        15,i==0?mint:dim,Left,b-109);
                    Btn(x+b-86,y+17,78,"Снять",()=>{if(i<f.orders.Count && f.orders[i]==d)Check(sim.CancelDirective(f.id,i));},false,38,amber,15);
                });
                Btn(x,End-57,b,"Настроить новый приказ",()=>Team(f.id,1));
            }
            else
            {
                PairLine(x,292,b,"Рейсов флота",f.sorties.ToString("N0"));
                PairLine(x,328,b,"Выполнено заданий",f.completed.ToString());
                PairLine(x,364,b,"Доставлено грузов",f.delivered.ToString("N0")+" ед.",mint);
                PairLine(x,400,b,"Конвои   /   патрули",f.escorts+"    /    "+f.patrols);
                PairLine(x,436,b,"Разведка   /   стройки",f.surveyed+"    /    "+f.builds);
                Head(x,493,"Сводка командира",b);
                Copy(x,549,b,f.last,17,3,white);
                Copy(x,641,b,sim.OrderSummary(f.Current),16,3);
            }
            CommandCard(f,r);
        }

        void TeamMembers(TaskForce f,float x,float b,float r)
        {
            Btn(x,269,b*.49f,"В составе",()=>{adding=false;scroll[1]=0;},!adding,35,white,15);
            Btn(x+b*.51f,269,b*.49f,"Добавить корабли",()=>{adding=true;scroll[1]=0;},adding,35,white,15);
            fleet.Clear();
            foreach(var v in sim.ActiveShips)if(v.owner==Atlas.Player && v.id!=sim.personalShip && (v.group!=f.id)==adding)fleet.Add(v);
            if(!fleet.Exists(v=>v.id==member))member=fleet.Count>0?fleet[0].id:-1;
            ListArea(1,x,317,b,End-394,59,fleet.Count,(i,y)=>
            {
                var v=fleet[i];
                bool lead=f.lead==v.id+1;
                Row(x,y,b,59,v.id==member,()=>member=v.id,lead?mint:cyan);
                Text(x+12,y+17,(lead?"◆   ":"")+v.Serial+"    "+v.Plan.name,16,lead?mint:white,Left,b*.61f);
                Text(x+12,y+39,v.captain<0?"Нет капитана":sim.people[v.captain].name+"   ·   "+Names[v.sector],14,dim,Left,b*.63f);
                string info=adding && v.group>0?sim.Group(v).name:v.hold?"Ожидание":Sim.Tasks[(int)v.task];
                Text(x+b-108,y+28,info,15,v.hold?amber:cyan,RightAlign,b*.32f-84);
                Btn(x+b-94,y+10,86,adding?v.group>0?"Перевести":"Включить":"Вывести",
                    ()=>Check(sim.Join(v.id,adding?f.id:0)),adding,38,adding?cyan:dim,14);
            });
            if(fleet.Count==0)
            {
                Copy(x,406,b,adding?"У компании нет других кораблей. Можно заказать их на верфи.":
                    "В составе пока нет судов. Открой «Добавить корабли» и выбери один или несколько корпусов.",17,4,white);
                if(adding)Btn(x,502,b,"Заказать корабль",()=>Go(Page.Yards));
            }
            Btn(x,End-57,b*.49f,"Новый приказ",()=>Team(f.id,1),true);
            Btn(x+b*.51f,End-57,b*.49f,"Управление флотом",()=>Team(f.id,2));
            if(member<0){CommandCard(f,r);return;}
            var selectedShip=sim.ships[member];
            Head(r,181,selectedShip.Plan.name,317,selectedShip.Serial);
            if(selectedShip.captain<0)
            {
                Copy(r,254,315,sim.ReservedPost(Profession.Captain,member)>0?"Капитан уже в пути.":"Для выполнения приказов требуется капитан.",16,3);
                Btn(r,346,317,"Назначить капитана",()=>FillPost(Profession.Captain,selectedShip.id),true);
            }
            else
            {
                var captain=sim.people[selectedShip.captain];
                Portrait(captain,r,225,68);
                Text(r+82,244,captain.name,17,white,Left,235);
                Text(r+82,276,"Управление  "+sim.Ability(captain,Discipline.Command)+"   /   Ур. "+sim.Level(captain),15,mint,Left,233);
                PairLine(r,328,317,"Корпус",selectedShip.health+"%");
                PairLine(r,362,317,"Баланс",Money(selectedShip.profit),selectedShip.profit>=0?mint:amber);
                Copy(r,408,317,sim.Decision(selectedShip),15,5,white);
                if(selectedShip.forecast.Active)
                    Text(r,535,"Прогноз рейса   "+selectedShip.forecast.predicted/10f+"%",15,cyan);
                Btn(r,End-156,317,"Профиль капитана",()=>StaffPage(captain.id));
                if(!adding)Btn(r,End-106,317,f.flagship==selectedShip.id+1?"Снять приоритет командира":"Назначить командиром",()=>
                    Check(sim.Promote(f.id,f.flagship==selectedShip.id+1?-1:selectedShip.id)));
            }
            Btn(r,End-57,317,"Открыть корабль",()=>VesselPage(selectedShip.id));
        }

        void CommandCard(TaskForce f,float r)
        {
            Head(r,181,"Командование",317,sim.Members(f.id)+" ед.");
            var leader=sim.Commander(f);
            if(leader!=null)
            {
                Portrait(leader,r,224,69);
                Text(r+84,242,leader.name,17,white,Left,232);
                Text(r+84,276,sim.ships[leader.ship].Serial+"   /   Ур. "+sim.Level(leader),15,mint,Left,230);
            }
            else Text(r,252,"Нужен капитан",17,amber);
            PairLine(r,337,317,"Заданий",f.orders.Count+" / 8");
            PairLine(r,372,317,"В рейсе",sim.InProgress(f).ToString(),mint);
            if(f.Current!=null)Copy(r,419,317,sim.OrderSummary(f.Current),16,4,white);
            Text(r,531,"СБОР ПОСЛЕ РЕЙСА",14,dim);
            int meet=game.InPort?sim.dock:ship.target.IsStation?(ship.target.kind==Landmark.Port?ship.target.sector:ship.target.id):ship.sector;
            Text(r,567,sim.sites[meet].name,16,white,Left,317);
            Btn(r,End-106,317,"Собрать у причала",()=>Check(sim.Standby(f.id,true,meet)));
            Btn(r,End-57,317,f.paused?"Возобновить работу":"Пауза после рейса",
                f.Current==null?null:()=>Check(sim.Standby(f.id,!f.paused)),f.paused);
        }
    }
}
