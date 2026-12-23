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
        int companyTab,employee=-1,position=-1,confirmFire=-1;
        Profession vacancy=Profession.Recruit;
        bool hiring,localPool;
        readonly List<int> seats=new();
        static readonly string[] officeNames={"Состав","Флоты","Станции"};
        static readonly string[] posts={"Резерв","Капитан","Управл.","Техник"};
        static readonly Profession[] roles={Profession.Recruit,Profession.Captain,Profession.Director,Profession.Technician};

        void ResetCompany()
        {
            companyTab=0;hiring=false;localPool=false;employee=position=confirmFire=-1;
            vacancy=Profession.Recruit;
            ResetTeams();ResetEstates();
        }
        void OpenCompany(int tab=0)
        {
            Go(Page.Company);companyTab=tab;confirmFire=-1;
        }
        public void OpenDelegation()
        {
            OpenCompany(2);
            var s=sim.sites.Find(t=>t.owner==Atlas.Player && t.governor>0 && t.hub==0);
            if(s!=null)EstatePage(s,3);
            else OpenCompany(1);
        }
        void StaffPage(int who)
        {
            OpenCompany();
            employee=who;hiring=sim.Staff(who)==null;localPool=false;
            vacancy=Profession.Recruit;position=-1;
        }
        void FillPost(Profession role,int post)
        {
            OpenCompany();vacancy=role;position=post;employee=-1;
            sector=sim.PostSector(role,post);localPool=false;
            foreach(var e in sim.payroll)if(!e.ended && e.Pending && e.destination==post && e.posting==role)
            {
                StaffPage(e.person);return;
            }
            hiring=!sim.payroll.Exists(e=>!e.ended && !e.Pending && sim.people[e.person].job==Profession.Recruit);
        }
        void CompanyDesk()
        {
            Head(40,181,sim.Organization(Atlas.Player),278);
            for(int i=0;i<officeNames.Length;i++)
            {
                int index=i;
                Btn(33+i*100,215,96,officeNames[i],()=>OpenCompany(index),companyTab==i,36,cyan,15);
            }
            float x=X+20,b=Mid-40,r=Right+20;
            if(companyTab==1){TaskForces(x,b,r);return;}
            if(companyTab==2){Estates(x,b,r);return;}
            Personnel(x,b,r);
        }

        string CrewStatus(Person p,Employment e)
        {
            if(e.leaving)return "Завершает договор";
            if(e.Pending)
            {
                string name=sim.PostName(e.posting,e.destination);
                return p.preferred<0?"Ожидает сдачи · "+name:p.ship>=0?"В пути · "+name:
                    p.reservation>0?"Рейс забронирован · "+name:"Ожидает лайнер · "+name;
            }
            return p.job==Profession.Recruit?"Резерв · "+Sim.Skills[(int)e.study]:
                p.job==Profession.Captain?sim.Description(p):Sim.Jobs[(int)p.job]+" · "+sim.sites[p.post].name;
        }

        void Personnel(float x,float b,float r)
        {
            void Switch(bool applicants)
            {
                hiring=applicants;employee=confirmFire=-1; scroll[0]=0;
            }
            Btn(34,264,145,"Штат",()=>Switch(false),!hiring,34,white,15);
            Btn(184,264,144,"Кандидаты",()=>Switch(true),hiring,34,white,15);
            int focus=position>=0 && vacancy!=Profession.Recruit?sim.PostSector(vacancy,position):ship.sector;
            roster.Clear();
            if(hiring)
            {
                foreach(var p in sim.people)
                    if(sim.Applicant(p) && (!localPool || sim.Location(p)==focus))roster.Add(p);
                roster.Sort((left,right)=>
                {
                    int local=sim.Location(left)==focus?1:0;
                    local-=sim.Location(right)==focus?1:0;
                    if(local!=0 && position>=0)return -local;
                    int delta=sim.FitFor(right,vacancy,position)-sim.FitFor(left,vacancy,position);
                    return delta==0?left.id-right.id:delta;
                });
                Btn(34,309,293,localPool?Names[focus]+"   /   "+roster.Count+"   ›":"Все секторы   /   "+roster.Count+"   ›",
                    ()=>{localPool=!localPool;Switch(true);},false,32,dim,14);
            }
            else
            {
                foreach(var e in sim.payroll)if(!e.ended)roster.Add(sim.people[e.person]);
                Text(43,326,"В штате   "+roster.Count,15,white);
                Text(316,326,Money(sim.DailyPayroll())+"/сут.",15,mint,RightAlign,159);
            }
            if(roster.Count>0 && ((uint)employee>=sim.people.Count || !roster.Contains(sim.people[employee])))
            {
                employee=roster[0].id;confirmFire=-1;
                if(!hiring && position>=0)
                    foreach(var p in roster)if(p.job==Profession.Recruit && !sim.Staff(p.id).Pending){employee=p.id;break;}
            }
            int debt=sim.WageArrears();
            ListArea(0,30,351,299,End-(debt>0?424:362),59,roster.Count,(i,y)=>
            {
                var p=roster[i];var e=sim.Staff(p.id);
                Row(30,y,299,59,p.id==employee,()=>{employee=p.id;confirmFire=-1;},e!=null && e.due>0?bad:cyan);
                Portrait(p,38,y+7,44);
                Text(91,y+18,p.name,16,white,Left,178);
                Text(316,y+18,hiring?sim.FitFor(p,vacancy,position)+"%":"Ур. "+sim.Level(p),15,mint,RightAlign,50);
                string job=hiring?Names[sim.Location(p)]:e.Pending?"Перевод":p.job==Profession.Recruit?"Резерв":Sim.Jobs[(int)p.job];
                Text(91,y+40,job,14,dim,Left,130);
                Text(316,y+40,(hiring?sim.Wage(p,vacancy,position):sim.Salary(p))+" кр./сут.",14,dim,RightAlign,108);
            });
            if(debt>0)Btn(35,End-58,289,"Погасить долг · "+Money(debt),()=>Check(sim.SettlePayroll()),true,39,amber,15);
            var active=roster.Count==0?null:sim.people[employee];
            if(active==null)
            {
                Head(x,181,hiring?"Поиск сотрудников":"Собери команду",b);
                Copy(x,241,b,hiring?"Свободных кандидатов здесь пока нет. Открой поиск во всех секторах.":
                    "Найми специалиста в резерв для обучения или сразу предложи ему должность. Для работы капитану нужен свободный корабль в доке.",18,4,white);
                Btn(x,362,b,"Смотреть кандидатов",()=>{localPool=false;Switch(true);},true);
                Head(x,462,"Оплата труда",b);
                Copy(x,519,b,"Расчёт в полночь за фактическое время на каждом посту. С ростом квалификации повышается ставка. Перевод между секторами занимает время и требует оплаты проезда.",16,5);
            }
            else StaffCard(active,x,b);
            Appointments(active,r);
        }

        void StaffCard(Person p,float x,float b)
        {
            var e=sim.Staff(p.id);int level=sim.Level(p);
            Head(x,181,p.name,b,"Уровень  "+level,mint);
            Portrait(p,x,220,150);
            float info=x+169,width=b-169;
            Text(info,235,Atlas.Species[p.race]+"   ·   "+Years(p.age)+"   ·   "+Names[sim.Location(p)],17,white,Left,width);
            for(int i=0;i<4;i++)
            {
                float y=267+i*29;
                int value=sim.Ability(p,(Discipline)i);
                Text(info,y,Sim.Skills[i],15,dim,Left,150);
                Gauge(info+150,y-3,width-200,value*.01f,mint,6);
                Text(info+width,y,value.ToString(),15,white,RightAlign,46);
            }
            Text(x,401,e==null?"СВОБОДЕН   /   "+sim.sites[p.station].name:CrewStatus(p,e),17,cyan,Left,b);
            if(e==null)
            {
                PairLine(x,448,b,"Смелость   /   эмпатия   /   амбиции",p.courage+"   /   "+p.empathy+"   /   "+p.ambition);
                PairLine(x,481,b,"Опыт   /   усталость",p.skill+"   /   "+p.fatigue);
                PairLine(x,514,b,"Отношение к тебе",Sign(p.relation),Tone(p.relation));
                Head(x,564,"Что важно кандидату",b);
                Copy(x,613,b,Sim.Motives[(int)p.plan]+" · "+p.memory,16,3,white);
                Btn(x,End-57,b,"Биография и связи",()=>Profile(p.id));
                return;
            }
            PairLine(x,440,b,"Настроение   /   усталость",e.morale+"   /   "+p.fatigue,e.morale<30?bad:mint);
            PairLine(x,473,b,"Ставка   /   выплачено за всё время",sim.Salary(p)+" кр./сут.    /    "+Money(e.received));
            PairLine(x,506,b,"Расчёт за прошлые сутки",e.due>0?"Долг "+Money(e.due):Money(e.lastPay),e.due>0?bad:mint);
            if(p.job==Profession.Recruit && p.preferred<0 && !e.leaving)
            {
                Text(x,545,"ПОДГОТОВКА В РЕЗЕРВЕ",14,dim);
                for(int i=0;i<4;i++)
                {
                    int subject=i;
                    Btn(x+i*b/4,565,b/4-4,Sim.Skills[i],()=>Check(sim.SetTraining(p.id,(Discipline)subject)),
                        (int)e.study==subject,36,cyan,14);
                }
            }
            else
            {
                string infoLine=p.job==Profession.Captain?sim.Decision(sim.ships[p.ship]):p.memory;
                Copy(x,551,b,infoLine,16,3,white);
            }
            Btn(x,End-107,b*.49f,"Профиль",()=>Profile(p.id));
            if(p.ship>=0)Btn(x+b*.51f,End-107,b*.49f,"К кораблю",()=>VesselPage(p.ship));
            else Btn(x+b*.51f,End-107,b*.49f,"К месту работы",()=>Inspect(p.station));
            bool can=sim.CanRelieve(p);
            if(p.job==Profession.Captain && !can)
            {
                var v=sim.ships[p.ship];
                Btn(x,End-57,b,v.rendezvous>0?"Возвращается в док":"Вызвать для смены экипажа",
                    v.rendezvous==0?()=>Check(sim.Recall(v.id,game.InPort?sim.dock:v.home)):null);
                return;
            }
            Btn(x,End-57,b*.49f,e.Pending?"Отменить перевод":"В резерв",
                can && (e.Pending || p.job!=Profession.Recruit)?()=>Check(sim.Post(p.id,Profession.Recruit)):null);
            Btn(x+b*.51f,End-57,b*.49f,confirmFire==p.id?"Подтвердить расчёт":"Завершить контракт",!can?null:()=>
            {
                if(confirmFire!=p.id){confirmFire=p.id;return;}
                Check(sim.Dismiss(p.id));confirmFire=-1;
            },confirmFire==p.id,39,amber);
        }

        void Appointments(Person p,float r)
        {
            Head(r,181,"Назначение",317);
            for(int i=0;i<roles.Length;i++)
            {
                int option=i;
                Btn(r+i*80,218,77,posts[i],()=>
                {
                    vacancy=roles[option];position=confirmFire=-1;scroll[1]=0;
                    if(hiring)scroll[0]=0;
                },roles[i]==vacancy,36,cyan,14);
            }
            seats.Clear();
            if(vacancy==Profession.Captain)
            {
                foreach(var v in sim.ActiveShips)if(sim.Vacancy(vacancy,v.id))seats.Add(v.id);
            }
            else if(vacancy!=Profession.Recruit)
                foreach(var site in sim.sites)if(sim.Vacancy(vacancy,site.id))seats.Add(site.id);
            if(vacancy==Profession.Recruit)
            {
                position=-1;
                Copy(r,300,314,"Специалист может учиться в резерве. Выбери корабль или станцию, когда появится вакансия.",16,4,white);
                Copy(r,420,314,"Выплата в полночь. При увольнении остаток за день выплачивается сразу.",15,4);
            }
            else if(seats.Count==0)
            {
                position=-1;
                Copy(r,304,314,vacancy==Profession.Captain?"Нет свободного корабля в доке. Закажи корабль на верфи или освободи место капитана.":
                    "Нет свободной должности. Предложить работу можно ещё во время строительства.",16,4,white);
                Btn(r,422,317,vacancy==Profession.Captain?"Верфи":"Строительство",()=>Go(vacancy==Profession.Captain?Page.Yards:Page.Build));
                return;
            }
            else
            {
                if(!seats.Contains(position))position=seats[0];
                ListArea(1,r,268,317,239,50,seats.Count,(i,y)=>
                {
                    int post=seats[i],district=sim.PostSector(vacancy,post);
                    Row(r,y,317,50,position==post,()=>position=post);
                    string job=vacancy==Profession.Captain?sim.ships[post].Plan.name+"   /   "+sim.ships[post].Serial:sim.sites[post].name;
                    Text(r+10,y+15,job,16,white,Left,299);
                    Text(r+10,y+35,Names[district],14,dim,Left,142);
                    Text(r+309,y+35,vacancy!=Profession.Captain && sim.sites[post].Building?"Строится":p!=null && sim.Location(p)==district?"На месте":"Перевод",14,mint,RightAlign,134);
                });
            }
            if(p==null)return;
            var e=sim.Staff(p.id);
            int salary=sim.Wage(p,vacancy,position),fee=sim.TransferFare(p,vacancy,position);
            int after=sim.DailyPayroll()+salary-(e==null?0:sim.Salary(p));
            PairLine(r,529,317,"Соответствие",sim.FitFor(p,vacancy,position)+"%");
            PairLine(r,561,317,"Ставка в сутки",Money(salary),mint);
            PairLine(r,593,317,"Проезд",fee<=0?"Не нужен":Money(fee));
            PairLine(r,625,317,"Новый фонд в сутки",Money(after),after>sim.Cash?amber:white);
            bool allowed=hiring || sim.CanRelieve(p) && !e.leaving && !e.Pending && (p.job!=Profession.Recruit || vacancy!=Profession.Recruit);
            if(!allowed)Text(r,660,e.Pending?"Дождись завершения перевода":"Проверь должность и стоянку",14,amber,Left,317);
            else if(fee>0)Text(r,660,"До прибытия действует ставка резерва",14,dim,Left,317);
            Btn(r,End-57,317,hiring?"Принять в компанию":"Назначить",allowed?()=>
            {
                bool ok=hiring?sim.Employ(p.id,vacancy,position):sim.Post(p.id,vacancy,position);
                Check(ok);if(ok)StaffPage(p.id);
            }:null,true);
        }
    }
}
