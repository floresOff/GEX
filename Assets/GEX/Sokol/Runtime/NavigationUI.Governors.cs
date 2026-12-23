using UnityEngine;
using Gex.Universe;
using static Gex.SectorNetwork;
using Sim=Gex.Universe.World;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        void Delegation(Station hub,float x,float b,float r)
        {
            var o=sim.Office(hub.governor);
            bool established=o!=null;
            int amount=grants[grantIndex];
            Head(r,181,"Мандат",317,Names[hub.sector]);
            Text(r,240,established?"ДОБАВИТЬ К БЮДЖЕТУ":"БЮДЖЕТ НА ОПЕРАЦИИ",14,dim);
            AmountPicker(r,260,317,grantIndex,1,i=>{grantIndex=i;confirmGrant=0;});
            PairLine(r,330,317,"Свободно",Money(sim.Cash),sim.Cash<amount?amber:mint);
            PairLine(r,362,317,"Зарплаты",Money(sim.DailyPayroll())+" / сут.");
            if(!established)
            {
                Head(x,297,"Передача управления",b);
                PairLine(x,355,b,"Главная станция",hub.name,cyan);
                PairLine(x,391,b,"Ответственный",hub.manager<0?"Вакансия":sim.people[hub.manager].name,hub.manager<0?amber:mint);
                Copy(x,451,b,"Директор сможет открывать рынок, снабжать станцию и распоряжаться переданным флотом. Власть ограничена твоими объектами в этом секторе.",18,4,white);
                Copy(x,564,b,"Зарплаты остаются на счёте компании. Доход от продаж поступает в твою казну. На другие сектора, найм и дипломатию полномочия не распространяются.",16,4);
                Btn(x,End-57,b,hub.manager<0?"Назначить директора":"Посмотреть директора",hub.manager<0?
                    ()=>FillPost(Profession.Director,hub.id):()=>StaffPage(hub.manager));
                Btn(r,409,317,development?"Расширение разрешено":"Расширение запрещено",
                    ()=>{development=!development;confirmGrant=0;},development,39,development?amber:cyan,15);
                Copy(r,490,317,development?"Директор вправе строить дополнительные секции за счёт выделенных средств.":
                    "Директору доступны только торговля и управление переданными активами.",16,5,white);
                Copy(r,619,317,"Вернуть контроль и остаток бюджета можно в любой момент.",15,3);
                Btn(r,End-57,317,confirmGrant==hub.id+1?"Подтвердить передачу":"Передать комплекс",hub.manager>=0 && sim.Cash>=amount &&
                    !hub.Project && !hub.paused?()=>
                {
                    if(confirmGrant!=hub.id+1){confirmGrant=hub.id+1;return;}
                    Check(sim.Grant(hub.id,amount,development));confirmGrant=0;
                }:null,true,39,amber);
                return;
            }
            var director=sim.people[o.director];
            Head(x,291,director.name,b,"Приказы "+o.orders,mint);
            PairLine(x,339,b,"Выделено",Money(o.authorized));
            PairLine(x,372,b,"Взято в работу",Money(o.spent),amber);
            PairLine(x,405,b,"Осталось",Money(o.funds),mint);
            Gauge(x,426,b,o.funds/(float)o.authorized,mint);
            Copy(x,456,b,o.last,15,2,white);
            Btn(x,507,b*.49f,"Флоты",()=>{moreLand=false;scroll[1]=0;},!moreLand,35);
            Btn(x+b*.5f,507,b*.5f,"Комплексы",()=>{moreLand=true;scroll[1]=0;},moreLand,35);
            concessions.Clear();
            if(moreLand)
            {
                foreach(var s in properties)
                    if(s.hub==0 && s.sector==o.sector && s.id!=o.seat && (s.governor==0 || s.governor==o.id))concessions.Add(s.id);
            }
            else foreach(var f in sim.forces)if(!f.dissolved && (f.governor==0 || f.governor==o.id))concessions.Add(f.id);
            ListArea(1,x,555,b,End-569,48,concessions.Count,(i,y)=>
            {
                int id=concessions[i];
                var s=moreLand?sim.sites[id]:null;
                var f=moreLand?null:sim.Group(id);
                bool attached=(moreLand?s.governor:f.governor)==o.id;
                string state=moreLand?sim.Status(s):f.lead==0?"Нет капитана":f.paused && f.orders.Count==0?"Свободен":
                    f.governor>0?sim.OrderSummary(f.Current):"Занят";
                Row(x,y,b,48,false,()=>{if(moreLand)EstatePage(s);else{OpenCompany(1);Team(id);}});
                Text(x+9,y+22,moreLand?s.name:f.name,16,white,Left,b*.41f);
                Text(x+b*.43f,y+22,state,14,dim,Left,b*.32f);
                Btn(x+b-141,y+5,139,attached?"Вернуть":"Передать",()=>
                    Check(moreLand?sim.GrantEstate(o.id,id,!attached):sim.GrantFleet(o.id,id,!attached)),false,36,attached?amber:cyan,15);
            });
            Btn(r,407,317,"Пополнить бюджет",sim.Cash>=amount?()=>Check(sim.AddBudget(o.id,amount)):null);
            PairLine(r,483,317,"Станций и секций",sim.Domains(o.id).ToString());
            PairLine(r,516,317,"Расширение",o.develop?"Разрешено":"Закрыто",o.develop?amber:dim);
            PairLine(r,550,317,"Новых секций",o.expanded.ToString());
            Copy(r,596,317,"Для передачи флота назначь капитана и освободи очередь. При отзыве оплаченные рейсы будут завершены.",15,4);
            Btn(r,End-57,317,confirmGrant==-o.id?"Подтвердить отзыв":"Отозвать полномочия",()=>
            {
                if(confirmGrant!=-o.id){confirmGrant=-o.id;return;}
                Check(sim.CancelOffice(o.id));confirmGrant=0;
            },confirmGrant==-o.id,39,amber);
        }
    }
}
