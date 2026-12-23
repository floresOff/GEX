using System;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        public static readonly string[] Jobs = { "Житель", "Капитан", "Управляющий", "Техник", "Делегат", "Специалист" };
        public static readonly string[] Motives = { "Обустроить дом", "Повысить квалификацию", "Отдохнуть", "Получить прибыль",
            "Помочь с поставкой", "Защитить путь", "Вернуться к семье", "Найти лучшую должность",
            "Переехать", "Обеспечить поставки", "Восстановить корабль" };
        public static readonly string[] Tasks = { "Выбор рейса", "За грузом", "Доставка", "К месторождению", "Добыча",
            "На стройку", "Монтаж", "Перевозка", "Патруль", "В порт", "В доке", "Ремонт", "Списан", "К пассажиру", "Снабжение", "Разведка", "К месту сбора", "Вылет к фронту", "На позиции", "Сопровождение", "В ремонтный док", "На разборку" };

        public string Description(Person p)
        {
            if(charter==p.id+1)
                return (p.ship<0?"Ожидает посадки · "+sites[p.station].name:"На борту · рейс в "+sites[p.preferred].name);
            if(p.reservation>0)return "Ждёт "+ships[p.reservation-1].CallSign+" · "+sites[p.preferred].name;
            if(p.ship<0 && p.preferred>=0)return "Ищет рейс в "+sites[p.preferred].name;
            if(p.ship>=0)
            {
                var v=ships[p.ship];
                string reason=v.goods>=0 ? " · "+Name[v.goods]+" "+v.load+"/"+v.quantity : "";
                return v.CallSign+" · "+Tasks[(int)v.task]+reason;
            }
            return sites[p.station].name;
        }

        public int Candidate(int sector,Profession role)
        {
            int best=-1,score=int.MinValue;
            foreach(var p in people)
            {
                if(p.ship>=0 || p.preferred>=0 || p.job!=Profession.Local || sites[p.station].sector!=sector) continue;
                int suitability=p.skill+(role==Profession.Captain ? p.courage :
                    role==Profession.Director ? p.ambition : role==Profession.Delegate ? p.empathy : 0);
                if(p.fatigue>75) suitability-=30;
                if(suitability<=score) continue;
                best=p.id; score=suitability;
            }
            return best;
        }

        void Appoint(Station s)
        {
            int id=Candidate(s.sector,Profession.Director);
            if(id<0) return;
            Appoint(s,people[id]);
        }
        void Appoint(Station s,Person p)
        {
            s.manager=p.id; p.job=Profession.Director; p.preferred=-1;
            p.station=p.post=s.id; p.plan=Intention.Supply;
            p.Remember("Назначение · "+s.name);
        }
        void AssignWorker(Station s,int id)
        {
            if(id<0) return;
            var p=people[id];
            p.job=Profession.Technician; p.station=p.post=s.id; p.preferred=-1;
            p.plan=Intention.Career; s.workers++;
            p.Remember("Смена · "+s.name);
        }
        void SignOn(Vessel v,Person p)
        {
            v.captain=p.id; p.ship=v.id; p.station=p.post=-1;
            p.job=Profession.Captain; p.plan=Intention.Career; p.preferred=-1;
            p.Remember("Принято командование · "+v.CallSign);
        }
        void CountHomes()
        {
            foreach(var site in sites) { site.residents=0; site.homeCount=0; }
            foreach(var p in people)
            {
                sites[p.home].homeCount++;
                if(p.station>=0) sites[p.station].residents++;
            }
        }

        public int Salary(Person p) => Math.Max(250,500+p.skill*19+p.ambition*5-p.relation*5);
        public bool Hire(int who,int ship=-1,int manager=-1)
        {
            if(who<0 || who>=people.Count || (ship<0)==(manager<0)) return Say("Выбери одно назначение");
            var p=people[who];
            if(p.ship>=0 || p.preferred>=0 || p.job!=Profession.Local) return Say("Кандидат уже занят");
            int fee=Salary(p);
            if(fee>Cash) return Say("Не хватает на контракт");
            if(ship>=0)
            {
                if(ship>=ships.Count || ship==personalShip) return Say("Выбери свободный корабль");
                var v=ships[ship];
                if(v.owner!=Player || v.captain>=0 || !v.Active || v.dock<0 ||
                    v.sector!=Location(p)) return Say("Нужен свободный корабль в этом секторе");
                SignOn(v,p); v.hold=false; v.task=Activity.Idle;
            }
            else
            {
                if(manager>=sites.Count) return Say("Станция недоступна");
                var s=sites[manager];
                if(s.owner!=Player || s.manager>=0 || s.Building || s.sector!=Location(p)) return Say("Нужна вакансия в этом секторе");
                Appoint(s,p);
            }
            bank[Player]-=fee; p.wealth+=fee; p.relation=Math.Min(100,p.relation+8);
            ledger.hires++;
            News("Контракт подписан · "+p.name,Location(p),manager,who,3);
            return Say("В команде · "+p.name,true);
        }

        void Pay(int faction,Person p,int sum)
        {
            if(sum<=0 || Available(faction)<sum) return;
            bank[faction]-=sum; p.wealth+=sum;
        }
        void PayCaptain(Vessel v,int amount)
        {
            var p=people[v.captain];
            long before=p.wealth;
            Pay(v.owner,p,amount);
            v.profit-=p.wealth-before;
            p.influence=Math.Min(100,p.influence+1);
        }

        void Decide(Person p)
        {
            p.nextChoice=tick+65+Roll(65);
            var city=sites[p.home];
            if(p.ship>=0) return;
            if(p.job==Profession.Delegate)
            {
                p.plan=city.condition<65 ? Intention.Aid : Intention.Security;
                return;
            }
            if(p.job==Profession.Director)
            {
                var office=sites[p.station];
                p.plan=office.shortage>=0 ? Intention.Supply : Intention.Profit;
                if(office.shortage>=0) p.Remember("Поиск поставщика · "+Name[office.shortage]);
                return;
            }
            if(p.job==Profession.Technician)
            {
                var factory=sites[p.station];
                if(p.fatigue>80 && p.ambition+Roll(50)>85 && factory.workers>1)
                {
                    p.Remember("Закончен контракт · "+factory.name);
                    factory.workers--; p.job=Profession.Local; p.post=-1; p.station=p.home;
                    p.plan=Intention.Rest; p.fatigue=15;
                }
                else
                {
                    p.fatigue+=10;
                    if(p.fatigue>85) { p.fatigue=15; p.plan=Intention.Rest; }
                    else p.plan=Intention.Career;
                    if(p.skill<98 && Roll(6)==0) p.skill++;
                }
                return;
            }
            int sector=Location(p);
            p.fatigue=Math.Max(0,p.fatigue-10);
            if(p.preferred>=0) return;
            int residence=p.lastMove==0 ? 180+(p.id*173)%(Day*4) : Day*(p.race==1 ? 3 : 6)+p.age*4;
            if((tick-p.lastMove>=residence || (city.condition<32 && tick-p.lastMove>Day/2)) && (p.wealth>55 || city.condition<40))
            {
                int best=city.condition+10+Roll(19), target=-1;
                foreach(var other in sites)
                {
                    if(other.kind!=Site.City || other.Building || other.id==city.id ||
                        !Allowed(p.faction,other.owner,Frame)) continue;
                    int family=people[p.kin].home==other.id ? p.empathy/3 : 0;
                    int vacancies=0;
                    foreach(var office in sites)
                        if(office.sector==other.sector && !office.Building)
                            vacancies+=Math.Max(0,2-office.workers)+(office.kind==Site.Yard ? 2 : 0);
                    int career=(other.homeCount<52 ? p.ambition/7 : 0)+Math.Min(16,vacancies*p.ambition/15);
                    if(p.race==1) career+=5;
                    int score=other.condition+family+career-Atlas.Distance(sector,other.sector)*3;
                    if(Front(other.sector)!=null)score-=24;
                    if(Front(sector)!=null)score+=18;
                    if(score<=best) continue;
                    best=score; target=other.id;
                }
                if(target>=0)
                {
                    p.preferred=target; p.openBoarding=tick+65;
                    p.plan=people[p.kin].home==target ? Intention.Family : Intention.Travel;
                    p.Remember("Ищет рейс · "+sites[target].name);
                    return;
                }
                p.preferred=-1;
            }
            if(p.ambition+Roll(100)>108)
            {
                foreach(var site in sites)
                {
                    if(site.sector!=sector || site.workers>=2 || site.Building || site.paused ||
                        (site.owner==Player && site.manager<0)) continue;
                    AssignWorker(site,p.id);
                    return;
                }
            }
            p.plan=p.wealth<140 || p.ambition>70 ? Intention.Study : Intention.Home;
            if(p.plan==Intention.Study && p.skill<93) p.skill++;
        }

        void Society()
        {
            // Decisions are staggered. Daily wages return to the local economy as rent and consumption.
            for(int i=tick%10;i<people.Count;i+=10)
            {
                var p=people[i];
                if(tick>=p.nextChoice) Decide(p);
            }
            if(tick%20==0) CountHomes();
            if(tick%Day!=0) return;
            foreach(var p in people)
            {
                if(p.station>=0)
                {
                    var employer=sites[p.station];
                    int wage=p.job==Profession.Director ? 110 : p.job==Profession.Technician ? 70 :
                        p.job==Profession.Delegate ? 90 : 22;
                    int before=p.wealth;
                    Pay(employer.owner,p,wage);
                    employer.balance-=p.wealth-before;
                    if(p.job==Profession.Director && employer.owner==Player && p.relation<90) p.relation++;
                }
                var home=sites[p.home];
                int living=Math.Min(p.wealth,18+p.wealth/12);
                p.wealth-=living; bank[home.owner]+=living;
                home.balance+=living;
                if(tick%(Day*365)==0) p.age++;
            }
        }

        bool Board(Vessel v,Person pilot)
        {
            Person passenger=null;
            int value=int.MinValue;
            foreach(var p in people)
            {
                if(!LookingForPassage(p) || p.openBoarding>tick)continue;
                var town=sites[p.preferred];
                if(!RouteAllowed(v,town.sector)) continue;
                int origin=Location(p);
                int approach=Atlas.Distance(v.sector,origin);
                int flight=Atlas.Distance(origin,town.sector);
                int priority=Math.Min(240,(tick-p.openBoarding)/2)+100-sites[p.home].condition;
                if(p.plan==Intention.Family)priority+=pilot.empathy;
                int score=priority+PassageFare(p)*pilot.ambition/100
                    -approach*54-flight*13-Risk(v,pilot,origin)-Risk(v,pilot,town.sector);
                if(score>value) { passenger=p; value=score; }
            }
            // An empty liner waits for an actual reservation before leaving its port.
            if(passenger==null)return false;
            v.passenger=passenger.id; v.pickup=passenger.station; v.goal=passenger.preferred;
            v.task=Activity.Embark; pilot.plan=Intention.Aid;
            passenger.reservation=v.id+1;
            passenger.Remember("Ожидает посадки · "+v.CallSign);
            return true;
        }

        void Embark(Vessel v)
        {
            var p=people[v.passenger];
            p.reservation=0;
            p.ship=v.id;p.station=-1;
            v.task=Activity.Ferry;
            v.pickup=-1;v.wait=2;
            p.Remember("На борту · "+v.CallSign);
        }

        void Arrive(Vessel v)
        {
            var p=people[v.passenger];
            int fare=Math.Min(p.wealth,65+Atlas.Distance(sites[p.home].sector,v.sector)*25);
            p.wealth-=fare; bank[v.owner]+=fare; v.profit+=fare;
            p.home=p.station=v.goal; p.ship=p.preferred=-1;
            p.lastMove=tick; p.plan=Intention.Home; p.friend=v.captain;
            p.Remember("Новый дом · "+sites[p.home].name);
            people[v.captain].Remember("Пассажир · "+p.name);
            News(p.name+" · "+p.memory,v.sector,p.home,p.id,3);
            v.passenger=-1; ledger.migrations++;
            PayCaptain(v,Math.Min(18,fare));
            Finish(v);
        }
    }
}
