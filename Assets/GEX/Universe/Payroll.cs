using System;
using System.Collections.Generic;

namespace Gex.Universe
{
    public sealed partial class World
    {
        public int Proficiency(Person p,Discipline skill)
        {
            if(p.employee==0)return p.skill;
            var e=Staff(p.id);
            return Clamp(Ability(p,skill)+(e.morale-50)/6-Math.Max(0,p.fatigue-60)/3,1,100);
        }

        int StationSkill(Station s)
        {
            int speed=75;
            if(s.manager>=0)
            {
                var manager=people[s.manager];
                if(manager.plan!=Intention.Rest)speed+=Proficiency(manager,Discipline.Command)/3;
            }
            if(s.workers>0)foreach(var e in payroll)
            {
                if(e.ended)continue;
                var p=people[e.person];
                if(p.job==Profession.Technician && p.post==s.id && p.plan!=Intention.Rest)
                    speed+=3+Proficiency(p,Discipline.Engineering)/8;
            }
            return speed;
        }

        public bool SetTraining(int id,Discipline subject)
        {
            var e=Staff(id);
            if(e==null || e.leaving || (uint)subject>=Skills.Length)return Say("Нужен действующий сотрудник");
            e.study=subject;
            if(people[id].job==Profession.Recruit)people[id].Remember("Учебный план · "+Skills[(int)subject]);
            return Say("Специализация · "+Skills[(int)subject],true);
        }

        static void Practice(Person p,Discipline type)
        {
            switch(type)
            {
                case Discipline.Navigation: p.navigation=Math.Min(65,p.navigation+1);break;
                case Discipline.Commerce: p.commerce=Math.Min(65,p.commerce+1);break;
                case Discipline.Command: p.command=Math.Min(65,p.command+1);break;
                case Discipline.Engineering: p.engineering=Math.Min(65,p.engineering+1);break;
            }
        }

        void LogDuty(Vessel v,Person p)
        {
            var e=Staff(p.id);
            if(e==null)return;
            e.trips++;
            if(e.trips%6==0)Practice(p,Specialty(v.Plan.duty));
            if(e.trips%10==0)Practice(p,Discipline.Navigation);
            if(e.trips%8==0 && e.unpaidDays==0)e.morale=Math.Min(100,e.morale+1);
        }

        void StaffChoice(Person p)
        {
            var e=Staff(p.id);
            if(e.leaving || p.ship>=0 || p.preferred>=0)return;
            if(p.job==Profession.Recruit)
            {
                p.fatigue=Math.Max(0,p.fatigue-28);
                p.plan=p.fatigue>35?Intention.Rest:Intention.Study;
                if(p.fatigue==0 && tick-e.lastLesson>=Day/2)
                {
                    if(Ability(p,e.study)<96)Practice(p,e.study);
                    e.lastLesson=tick;
                    p.Remember("Подготовка · "+Skills[(int)e.study]+" · "+Ability(p,e.study)+"/100");
                }
                return;
            }
            var depot=sites[p.post];
            int shift=p.job==Profession.Technician?13:9;
            if(p.fatigue>76 || depot.paused)
            {
                p.plan=Intention.Rest;p.fatigue=Math.Max(0,p.fatigue-42);
                return;
            }
            p.fatigue=Math.Min(100,p.fatigue+shift);
            if(p.job==Profession.Director)
            {
                p.plan=depot.shortage>=0?Intention.Supply:Intention.Profit;
                p.Remember(depot.shortage>=0?"Нужна поставка · "+Goods.Name[depot.shortage]:
                    "Контроль выпуска · "+depot.name);
            }
            else
            {
                p.plan=Intention.Career;
                p.Remember("Смена · "+depot.name);
            }
            if(tick-e.lastLesson>=Day)
            {
                Practice(p,p.job==Profession.Director?Discipline.Command:Discipline.Engineering);
                e.lastLesson=tick;p.jobs++;
                if(p.jobs%5==0)p.skill=Math.Min(100,p.skill+1);
            }
        }

        // earned is denominated in 1/Day of a credit. It accrues at the actual
        // position's rate, including transfers, study and mid-day promotions.
        void CompanyDay()
        {
            for(int i=0;i<payroll.Count;i++)
            {
                var e=payroll[i];
                if(e.ended)continue;
                var p=people[e.person];
                // Accrue the operating cost against the asset staffed this second, even
                // when a person changes posts or the actual cash payment runs late.
                int wage=Salary(p);
                int accrual=(e.earned+wage)/Day-e.earned/Day;
                if(p.job==Profession.Captain)ships[p.ship].profit-=accrual;
                if(p.job==Profession.Director || p.job==Profession.Technician)sites[p.post].balance-=accrual;
                e.earned+=wage;
                if(e.leaving && CanRelieve(p)){Release(e,p,true);continue;}
                if(e.Pending && p.ship<0 && p.preferred<0 && !e.leaving)StartShift(p,e);
                if(Level(p)>e.lastLevel)
                {
                    e.lastLevel=Level(p);ledger.promotions++;
                    e.morale=Math.Min(100,e.morale+4);
                    News(p.name+" · квалификация "+e.lastLevel+" · "+Salary(p)+" кр./сут.",Location(p),p.station,p.id,3);
                }
            }
            if(tick%Day!=0)return;
            // Rotate first payment when funds are scarce. Never spend the price
            // of a delivery, a charter or a construction reservation on salaries.
            for(int i=0;i<payroll.Count;i++)
            {
                var e=payroll[(tick/Day+i)%payroll.Count];
                if(e.ended && e.due==0)continue;
                var p=people[e.person];
                e.due+=e.earned/Day;e.earned%=Day;
                e.lastPay=PayBalance(e,p);
                if(e.ended)continue;
                if(e.due>0)
                {
                    e.unpaidDays++;ledger.missedPayroll++;
                    p.relation=Math.Max(-100,p.relation-7);
                    e.morale=Math.Max(0,e.morale-14-p.ambition/12);
                    p.Remember("Задолженность компании · "+e.due+" кр.");
                    if(e.unpaidDays==1)News(p.name+" · не выплачена зарплата",Location(p),p.station,p.id,3);
                }
                else
                {
                    e.unpaidDays=0;
                    int fatigue=p.fatigue>72?5:0;
                    int homesick=Location(p)!=Location(people[p.kin]) && p.empathy>80?2:0;
                    int idle=p.job==Profession.Recruit && !e.Pending && p.ambition>=65 && tick-e.hired>3*Day?6:0;
                    int earned=e.lastPay>0?4:0;
                    e.morale=Clamp(e.morale+earned-fatigue-homesick-idle,0,100);
                    if(e.morale>=60 && tick-e.hired>=Day)p.relation=Math.Min(100,p.relation+1);
                }
                if(!e.leaving && (e.unpaidDays>=2+(p.empathy+p.relation>=100?1:0) || e.morale<10))
                    RequestDeparture(p,e);
            }
        }

        int PayBalance(Employment e,Person p)
        {
            int amount=(int)Math.Min(Cash,e.due);
            if(amount<=0)return 0;
            Pay(Player,p,amount);e.received+=amount;ledger.wages+=amount;e.due-=amount;
            return amount;
        }
        public bool SettlePayroll()
        {
            if(Cash==0 || WageArrears()<=0)return Say("Нет свободных средств или долгов");
            int sum=0;
            foreach(var e in payroll)
            {
                if(e.due<=0)continue;
                var p=people[e.person];
                sum+=PayBalance(e,p);
                if(e.due==0 && !e.ended)
                {
                    e.unpaidDays=0;e.morale=Math.Min(100,e.morale+8);
                    p.Remember("Долг по зарплате погашен");
                }
            }
            return Say("Выплачено сотрудникам · "+sum+" кр.",true);
        }

        void RequestDeparture(Person p,Employment e)
        {
            e.leaving=true;
            if(CanRelieve(p)){Release(e,p,true);return;}
            if(p.job==Profession.Captain)
            {
                var v=ships[p.ship];
                v.hold=true;
                if(v.rendezvous==0)v.rendezvous=v.home+1;
                v.wait=0;
            }
            p.Remember("Покидаю компанию после рейса");
            News(p.name+" · "+p.memory,Location(p),p.station,p.id,3);
        }

        void Release(Employment e,Person p,bool resigned)
        {
            e.due+=(e.earned+Day-1)/Day;e.earned=0;
            PayBalance(e,p);
            StandDown(e,p);
            e.ended=true;e.leaving=false;p.employee=0;
            p.job=Profession.Local;p.plan=Intention.Rest;p.lastMove=tick;
            p.station=p.home=HomeCity(sites[p.station].sector);
            if(resigned)ledger.resignations++;
            p.Remember(resigned?"Уход из компании · "+(e.due>0?"долг "+e.due+" кр.":"условия труда"):"Контракт завершён");
            News(p.name+" · "+p.memory,Location(p),p.station,p.id,3);
        }
        public bool Dismiss(int who)
        {
            var e=Staff(who);
            if(e==null)return Say("Договор уже закрыт");
            var p=people[who];
            if(!CanRelieve(p))return Say("Сначала заверши рейс и верни корабль в док");
            if(Cash+e.fare<e.due+(e.earned+Day-1)/Day)return Say("Не хватает на окончательный расчёт");
            if(e.fare>0){reserved[Player]-=e.fare;e.fare=0;}
            Release(e,p,false);
            return Say("Договор закрыт · "+p.name,true);
        }

        void VerifyStaff()
        {
            Require(payroll!=null,"missing payroll");
            var occupied=new HashSet<int>();
            var technicians=new int[sites.Count];
            int staffCount=0;
            long wages=0;
            for(int i=0;i<payroll.Count;i++)
            {
                var e=payroll[i];
                Require(e!=null && (uint)e.person<people.Count && e.hired>=0 && e.hired<=tick && e.earned>=0 && e.due>=0 &&
                    e.fare>=0 && e.received>=0 && (uint)e.morale<=100 && (uint)e.study<Skills.Length,"salary record");
                var p=people[e.person];
                wages+=e.received;
                if(e.ended){Require(e.fare==0 && !e.Pending && e.earned==0 && p.employee!=i+1,"closed contract");continue;}
                staffCount++;
                Require(p.employee==i+1 && occupied.Add(e.person),"duplicate payroll");
                Require(p.job==Profession.Recruit || p.job==Profession.Director || p.job==Profession.Captain ||
                    p.job==Profession.Technician,"invalid position");
                if(p.job==Profession.Captain)Require(ships[p.ship].owner==Player,"foreign command");
                if(p.job==Profession.Director || p.job==Profession.Technician)
                    Require(p.station==p.post && sites[p.post].owner==Player && !sites[p.post].Building,"foreign office");
                if(p.job==Profession.Technician)technicians[p.post]++;
                if(!e.Pending)
                {
                    Require(e.posting==Profession.Recruit && p.preferred<0 && e.fare==0 &&
                        (p.job!=Profession.Recruit || p.ship<0),"orphan transfer");
                    continue;
                }
                Require(p.job==Profession.Recruit && (e.posting==Profession.Captain ||
                    e.posting==Profession.Director || e.posting==Profession.Technician),"transfer");
                int post=e.destination;
                int reservedSlots=ReservedPost(e.posting,post);
                if(e.posting==Profession.Captain)
                    Require(post<ships.Count && ships[post].owner==Player && ships[post].Active && ships[post].captain<0 &&
                        post!=personalShip && ships[post].dock>=0 && reservedSlots==1,"captain vacancy");
                else Require(post<sites.Count && sites[post].owner==Player && (e.posting==Profession.Technician?
                    reservedSlots+sites[post].workers<=WorkerLimit:sites[post].manager<0 && reservedSlots==1),"station vacancy");
                int dest=PostSector(e.posting,post);
                Require(p.preferred>=0 ? (p.preferred==HomeCity(dest) && e.fare>0) :
                    (e.fare==0 && Location(p)==dest),"employee ticket");
            }
            Require(wages==ledger.wages,"salary conservation");
            int roster=0;
            foreach(var p in people)
            {
                bool onboard=p.job==Profession.Captain && ships[p.ship].owner==Player;
                bool office=(p.job==Profession.Technician || p.job==Profession.Director) && sites[p.post].owner==Player;
                bool works=onboard || office || p.job==Profession.Recruit;
                Require((p.employee>0)==works && (!works || occupied.Contains(p.id)),"unregistered employee");
                if(works)roster++;
            }
            Require(roster==staffCount,"roster count");
            foreach(var s in sites)if(s.owner==Player)
                Require(s.workers==technicians[s.id] && s.workers<=WorkerLimit,"technician count");
        }
    }
}
