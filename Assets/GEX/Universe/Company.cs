using System;
using System.Collections.Generic;

namespace Gex.Universe
{
    // Personnel retain their native citizenship and a single physical location.
    // The payroll entry points to that resident. A vacancy in another sector stays
    // reserved while a scheduled passenger ship is actually carrying the employee.
    [Serializable]
    public sealed class Employment
    {
        public int person, hired, morale, earned, due, unpaidDays, lastPay, lastLevel;
        public int destination=-1, fare, trips, reviewed, lastLesson;
        public long received;
        public Profession posting=Profession.Recruit;
        public Discipline study;
        public bool leaving, ended;
        public bool Pending=>destination>=0;
    }

    public enum Discipline { Navigation, Commerce, Engineering, Command }

    public sealed partial class World
    {
        public List<Employment> payroll=new List<Employment>();
        public static readonly string[] Skills={"Пилотирование","Торговля","Инженерия","Управление"};
        public const int WorkerLimit=3;

        void UpgradeCompany()
        {
            opening??=new Beginnings();
            payroll=new List<Employment>();forces=new List<TaskForce>();
            raiders=new List<Expedition>();
            satellites??=new List<SampleBeacon>();
            if(networks==null || networks.Length!=Player+1)networks=OpenNetworks();
            channels??=new List<Flow>();relays??=new List<Listener>();hazards??=new List<Cordon>();
            ledger.casualties=new int[7];ledger.cargoDestroyed=new int[Goods.Count];ledger.storesDestroyed=new int[Goods.Count];
            advisers=OpenAdvisers();districts=new List<Stewardship>();
            foreach(var s in sites){s.integrity=100;s.forecast=new Estimate();}
            foreach(var v in ships)v.forecast=new Estimate();
            foreach(var w in wars){w.outlookA=new Estimate();w.outlookB=new Estimate();}
            ledger.combatLosses=ledger.wrecks;
            ledger.casualties[(int)Duty.Escort]=ledger.wrecks;
            foreach(var p in people)
            {
                p.employee=0;
                if((p.job==Profession.Captain && ships[p.ship].owner==Player) ||
                    ((p.job==Profession.Technician || p.job==Profession.Director) && sites[p.post].owner==Player))
                    Register(p);
            }
            version=Format;
        }

        public Employment Staff(int id)=>(uint)id<people.Count && people[id].employee>0?payroll[people[id].employee-1]:null;
        public bool Applicant(Person p)=>p.job==Profession.Local && p.employee==0 && p.ship<0 && p.preferred<0 && p.reservation==0;
        public int Level(Person p)=>1+Math.Min(9,(p.skill*2+Math.Min(100,p.jobs/2)+
            Math.Min(100,p.navigation+p.commerce+p.engineering+p.command))/40);
        public int Ability(Person p,Discipline d)
        {
            // Profile and aptitude are stable, practice belongs to a person even between jobs.
            int ability=d switch
            {
                Discipline.Navigation=>p.skill*6+p.courage*3+p.empathy+10*p.navigation,
                Discipline.Commerce=>p.skill*5+p.ambition*3+p.empathy*2+10*p.commerce,
                Discipline.Engineering=>p.skill*7+(100-p.courage)+p.ambition*2+10*p.engineering,
                _=>p.skill*4+p.empathy*3+p.ambition*2+p.courage+10*p.command
            };
            return Math.Min(100,ability/10);
        }

        public static Discipline Specialty(Duty duty)=>duty switch
        {
            Duty.Trade=>Discipline.Commerce,
            Duty.Oil or Duty.Gas or Duty.Ore or Duty.Build=>Discipline.Engineering,
            Duty.Escort=>Discipline.Command,
            _=>Discipline.Navigation
        };

        public int FitFor(Person p,Profession role,int post=-1)
        {
            int nav=Ability(p,Discipline.Navigation),trade=Ability(p,Discipline.Commerce);
            int tech=Ability(p,Discipline.Engineering),command=Ability(p,Discipline.Command);
            if(role==Profession.Captain)
            {
                if((uint)post>=ships.Count)return nav;
                return (2*nav+3*Ability(p,Specialty(ships[post].Plan.duty)))/5;
            }
            if(role==Profession.Director)return (3*command+trade+tech)/5;
            if(role==Profession.Technician)return tech;
            return (nav+tech+command+trade)/4;
        }

        public int Wage(Person p,Profession role,int post=-1)
        {
            int basic=role switch
            {
                Profession.Director=>54,Profession.Captain=>46,Profession.Technician=>25,_=>12
            };
            int scale=role==Profession.Recruit?1:role==Profession.Technician?2:3;
            return basic+scale*(3*Level(p)+FitFor(p,role,post)/3);
        }
        public int Salary(Person p)=>Wage(p,p.employee==0?Profession.Recruit:p.job,p.job==Profession.Captain?p.ship:p.post);
        public int DailyPayroll()
        {
            int total=0;
            foreach(var e in payroll)if(!e.ended)total+=Salary(people[e.person]);
            return total;
        }
        public int WageArrears()
        {
            int total=0;
            foreach(var e in payroll)total+=e.due;
            return total;
        }
        public int ReservedPost(Profession role,int post)
        {
            int n=0;
            foreach(var e in payroll)if(!e.ended && e.Pending && e.posting==role && e.destination==post)n++;
            return n;
        }
        public bool Vacancy(Profession role,int post)
        {
            int pending=ReservedPost(role,post);
            if(role==Profession.Captain)
            {
                if((uint)post>=ships.Count || post==personalShip)return false;
                var v=ships[post];
                return pending==0 && v.owner==Player && v.Active && v.captain<0 && v.dock>=0 &&
                    (v.task==Activity.Standby || v.task==Activity.Idle);
            }
            if((uint)post>=sites.Count || sites[post].owner!=Player)return false;
            var s=sites[post];
            return role==Profession.Director?s.manager<0 && pending==0:
                role==Profession.Technician && s.workers+pending<WorkerLimit;
        }

        public bool CanRelieve(Person p)
        {
            if(p.ship<0)return p.reservation==0;
            var v=ships[p.ship];
            return v.captain==p.id && v.dock>=0 && v.rendezvous==0 && v.passenger<0 && v.goods<0 &&
                v.escorted==0 && v.wing==0 && (v.task==Activity.Idle || v.task==Activity.Standby);
        }
        public int PostSector(Profession role,int id)=>role==Profession.Captain?ships[id].sector:sites[id].sector;
        public string PostName(Profession role,int id)=>role==Profession.Captain?ships[id].CallSign:sites[id].name;
        public int TransferFare(Person p,Profession role,int post)
        {
            if(role==Profession.Recruit)return 0;
            int destination=PostSector(role,post);
            int jumps=Atlas.Distance(Location(p),destination);
            return jumps==0?0:65+25*jumps;
        }

        Employment Register(Person p)
        {
            var e=new Employment {person=p.id,hired=tick,morale=Clamp(57+p.relation/4+p.empathy/12,30,95),
                lastLevel=Level(p),lastLesson=tick,reviewed=tick};
            payroll.Add(e);p.employee=payroll.Count;
            return e;
        }

        // Without a posting the employee joins the reserve and can train or transfer.
        public bool Hire(int who,int ship=-1,int manager=-1)
        {
            if(ship>=0 && manager>=0)return Say("Выбери одно назначение");
            return Employ(who,ship>=0?Profession.Captain:manager>=0?Profession.Director:Profession.Recruit,Math.Max(ship,manager));
        }
        public bool Employ(int who,Profession role,int post=-1)
        {
            if((uint)who>=people.Count || !Applicant(people[who]))return Say("Кандидат уже занят");
            var p=people[who];
            if(role!=Profession.Recruit && !Vacancy(role,post))return Say("Место уже занято или недоступно");
            if(p.relation< -35)return Say("Кандидат отказался от контракта");
            if(Cash<Wage(p,role,post)+TransferFare(p,role,post))return Say("Не хватает на проезд и одну смену");
            foreach(var old in payroll)if(old.person==who && old.due>0)return Say("Несколько смен ещё не оплачены");
            var e=Register(p);
            p.job=Profession.Recruit; p.relation=Math.Min(100,p.relation+4);
            ledger.hires++;
            News("В штате · "+p.name,Location(p),p.station,p.id,3);
            return AssignPost(e,p,role,post);
        }

        public bool Post(int who,Profession role,int post=-1)
        {
            var e=Staff(who);
            if(e==null || e.leaving)return Say("Нет действующего договора");
            var p=people[who];
            if(!CanRelieve(p))return Say("Дождись завершения рейса и стоянки в доке");
            if(e.Pending && role!=Profession.Recruit)return Say("Сначала отмени прежнее назначение");
            if(role!=Profession.Recruit && !Vacancy(role,post))return Say("Место уже занято");
            if(role!=Profession.Recruit && Cash<TransferFare(p,role,post))return Say("Не хватает на переезд");
            StandDown(e,p);
            return AssignPost(e,p,role,post);
        }

        void StandDown(Employment e,Person p)
        {
            if(p.job==Profession.Captain)
            {
                var v=ships[p.ship];
                p.station=v.dock;p.ship=v.captain=-1;
                v.task=Activity.Standby;v.hold=true;v.wait=0;v.rendezvous=0;
                ReviewCommand(v);
            }
            else if(p.job==Profession.Director)
            {
                var policy=Office(sites[p.post].governor);
                if(policy!=null && policy.director==p.id)CancelOffice(policy.id);
                sites[p.post].manager=-1;
            }
            else if(p.job==Profession.Technician)sites[p.post].workers--;
            p.post=p.preferred=-1;
            if(e.Pending)
            {
                reserved[Player]-=e.fare;e.fare=0;e.destination=-1;e.posting=Profession.Recruit;
            }
            p.job=Profession.Recruit;
        }
        bool AssignPost(Employment e,Person p,Profession role,int post)
        {
            if(role==Profession.Recruit)
            {
                p.plan=Intention.Study; p.Remember("Резерв компании · "+Skills[(int)e.study]);
                return Say("В резерве · "+p.name,true);
            }
            e.destination=post;e.posting=role;
            e.fare=TransferFare(p,role,post);
            if(e.fare>0)
            {
                reserved[Player]+=e.fare;
                p.preferred=HomeCity(PostSector(role,post));
                p.openBoarding=tick;p.plan=Intention.Travel;
                p.Remember("Жду лайнер до сектора "+Atlas.Names[sites[p.preferred].sector]);
                return Say("Место закреплено · проезд "+e.fare+" кр.",true);
            }
            return StartShift(p,e)?Say(p.name+" · "+Jobs[(int)role],true):
                Say("Назначение принято · ожидает сдачи станции",true);
        }

        bool StartShift(Person p,Employment e)
        {
            if(p.ship>=0 || p.preferred>=0 || e.leaving)return false;
            int id=e.destination;
            if(e.posting==Profession.Captain)
            {
                var v=ships[id];
                SignOn(v,p); v.hold=true;v.task=Activity.Standby;v.wait=0;
                var f=Group(v);
                if(f!=null){ApplyGroup(v,f);ChooseLeader(f);}
            }
            else
            {
                var s=sites[id];
                if(s.Building){p.plan=Intention.Study;p.Remember("Ожидаю сдачи · "+s.name);return false;}
                if(e.posting==Profession.Director)Appoint(s,p);else AssignWorker(s,p.id);
            }
            e.destination=-1;e.posting=Profession.Recruit;
            e.morale=Math.Min(100,e.morale+2);
            News(p.name+" · "+Jobs[(int)p.job]+" · "+PostName(p.job,id),Location(p),p.station,p.id,3);
            return true;
        }

        bool CrewPassage(Person p)=>p.employee>0 && p.job==Profession.Recruit && p.preferred>=0 &&
            p.ship<0 && p.station>=0 && p.reservation==0;

        void TransferArrival(Vessel v,Person p)
        {
            var e=Staff(p.id);
            int fare=e.fare; reserved[Player]-=fare;e.fare=0;
            Transfer(Player,v.owner,fare);
            if(v.owner!=Player)v.profit+=fare;
            p.station=v.goal;p.preferred=p.ship=-1;p.lastMove=tick;p.friend=v.captain;
            p.plan=Intention.Career;p.Remember("Перевод · "+Atlas.Names[v.sector]);
            v.passenger=-1;ledger.staffTransfers++;
            people[v.captain].Remember("Доставка специалиста · "+p.name);
            PayCaptain(v,Math.Min(18,fare));
            Finish(v);
            if(!e.leaving)StartShift(p,e);
        }
    }
}
