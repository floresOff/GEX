using System;
using System.Collections.Generic;

namespace Gex.Universe
{
    public enum Mandate { Autonomous, Supply, Export, Shuttle, Patrol, Survey, Transit }
    public enum Conduct { Balanced, Prudent, Rapid, Guarded }

    [Serializable]
    public sealed class Directive
    {
        public Mandate mode;
        public Conduct policy;
        public int origin=-1, target=-1, sector=-1, radius, good=-1;
        public int trips, completed, minMargin, cashFloor;
        public Directive Copy()=>new Directive {mode=mode,policy=policy,origin=origin,target=target,
            sector=sector,radius=radius,good=good,trips=trips,minMargin=minMargin,cashFloor=cashFloor};
        public bool Source=>mode==Mandate.Export || mode==Mandate.Shuttle;
        public bool Buyer=>mode==Mandate.Supply || mode==Mandate.Shuttle;
    }

    [Serializable]
    public sealed class TaskForce
    {
        public int governor;
        public int id, lead, flagship, sequence=1, recalled, founded, sorties, completed, escorts;
        public int delivered, surveyed, patrols, builds;
        public string name, last;
        public bool dissolved, paused;
        public List<Directive> orders=new List<Directive>();
        public Directive Current=>orders.Count==0?null:orders[0];
    }

    public sealed partial class World
    {
        public static readonly string[] Missions={"Свободная работа","Снабжение","Вывоз продукции","Линия А → Б",
            "Патруль","Разведка","Пассажиры"};
        public static readonly string[] Policies={"Баланс","Осторожно","Скорость","Конвой"};
        public List<TaskForce> forces=new List<TaskForce>();

        public TaskForce Group(int id)=>id>0 && id<=forces.Count && !forces[id-1].dissolved?forces[id-1]:null;
        public TaskForce Group(Vessel v)=>Group(v.group);
        public Directive Orders(Vessel v)=>Group(v)?.Current;
        public bool FleetName(string name)=>Pilot.ValidName(name) && !forces.Exists(
            f=>!f.dissolved && string.Equals(f.name,name,StringComparison.OrdinalIgnoreCase));
        public int CreateFleet(string name)
        {
            name=name?.Trim();
            if(!FleetName(name)){Say("Введи уникальное название флота");return 0;}
            var f=new TaskForce {id=forces.Count+1,name=name,founded=tick,last="Флот сформирован"};
            f.paused=true;
            forces.Add(f);
            Say("Создан флот · "+name,true);
            return f.id;
        }
        public bool RenameFleet(int id,string name)
        {
            name=name?.Trim();var f=Group(id);
            if(f==null || name!=f.name && !FleetName(name))return Say("Нужно уникальное название флота");
            f.name=name;return Say("Флот · "+f.name,true);
        }
        public bool Join(int shipId,int id)
        {
            var f=Group(id);
            if((uint)shipId>=ships.Count || shipId==personalShip || f==null && id!=0)return Say("Проверь флот и корабль");
            var v=ships[shipId];
            if(v.owner!=Player || !v.Active)return Say("Чужой корабль");
            if(v.group==id)return Say("Корабль уже в этом подразделении");
            if(f!=null && f.governor>0 || FlightOffice(v)>0)return Say("Сначала верни управление флотом");
            Detach(v);
            v.group=id;v.restrictSector=v.restrictGood=-1;
            if(f!=null){ApplyGroup(v,f);ChooseLeader(f);}
            return Say(v.CallSign+(f==null?" · выведен из флота":" · "+f.name),true);
        }

        void Detach(Vessel v)
        {
            var prev=Group(v);
            if(prev==null)return;
            v.group=0;
            if(prev.flagship==v.id+1)prev.flagship=0;
            ChooseLeader(prev);
        }
        public bool Disband(int id)
        {
            var f=Group(id);
            if(f==null)return Say("Такого флота нет");
            if(f.governor>0)return Say("Сначала верни управление флотом");
            foreach(var v in ActiveShips)if(v.group==id)
            {
                v.group=0;
                if(v.captain>=0 && Staff(v.captain)?.leaving!=true)
                {
                    v.hold=true;v.rendezvous=0;
                }
            }
            f.lead=f.flagship=f.recalled=0;f.orders.Clear();f.dissolved=true;
            return Say("Флот распущен · корабли закончат рейсы и остановятся",true);
        }

        public int Leadership(Vessel v)
        {
            if(v.captain<0 || !v.Active || Staff(v.captain)?.leaving==true)return -1;
            var p=people[v.captain];
            return 2*Proficiency(p,Discipline.Command)+Level(p)*4+Math.Min(24,p.jobs/3)+v.health/5;
        }
        void ChooseLeader(TaskForce f)
        {
            int best=-1,next=0;
            foreach(var v in ActiveShips)if(v.group==f.id)
            {
                int score=Leadership(v);
                if(score<0)continue;
                if(v.id+1==f.flagship)score+=500;
                if(f.lead==v.id+1)score+=8;
                if(score<=best)continue;
                best=score;next=v.id+1;
            }
            if(next==f.lead)return;
            f.lead=next;
            f.last=next==0?"Требуется капитан":"Командует "+people[ships[next-1].captain].name;
            if(next!=0)
            {
                var v=ships[next-1];
                News(f.name+" · "+f.last,v.sector,v.dock,v.captain,3);
            }
        }
        void ReviewCommand(Vessel v)
        {
            var f=Group(v);
            if(f!=null)ChooseLeader(f);
        }
        public bool Promote(int id,int vessel)
        {
            var f=Group(id);
            if(f==null || vessel< -1 || vessel>=ships.Count ||
                vessel>=0 && (ships[vessel].group!=id || Leadership(ships[vessel])<0))return Say("Назначь капитана в составе флота");
            f.flagship=vessel+1;
            ChooseLeader(f);
            return Say(vessel<0?"Выбор командира поручен капитанам":"Командование · "+people[ships[vessel].captain].name,true);
        }
        public Person Commander(TaskForce f)
        {
            if(f==null || f.lead<=0)return null;
            var v=ships[f.lead-1];
            return v.captain<0?null:people[v.captain];
        }
        public int Members(int id)
        {
            int count=0;
            foreach(var v in ActiveShips)if(v.group==id && v.owner==Player && v.id!=personalShip)count++;
            return count;
        }

        void ApplyGroup(Vessel v,TaskForce f)
        {
            if(v.captain<0 || Staff(v.captain)?.leaving==true)return;
            if(f.recalled>0){Recall(v.id,f.recalled-1);return;}
            v.hold=f.paused || f.Current==null;
            v.rendezvous=0;
            if(!v.hold && (v.task==Activity.Standby || v.task==Activity.Idle)){v.task=Activity.Idle;v.wait=0;}
        }
        public bool Standby(int id,bool pause,int berth=-1)
        {
            var f=Group(id);
            if(f!=null && f.governor>0)return Say("Сначала верни управление флотом");
            if(f==null || berth< -1 || berth>=sites.Count || !pause && f.Current==null)return Say("Нужен новый приказ");
            f.paused=pause;f.recalled=pause?berth+1:0;
            foreach(var v in ActiveShips)if(v.group==id)ApplyGroup(v,f);
            f.last=!pause?"Работа возобновлена":berth<0?"Остановиться после рейса":"Сбор · "+sites[berth].name;
            return Say(f.last,true);
        }

        public bool ValidDirective(Directive d)=>d!=null && (uint)d.mode<Missions.Length && (uint)d.policy<Policies.Length &&
            d.sector>=-1 && d.sector<Atlas.Count && d.radius>=0 && d.radius<=Atlas.Count && d.good>=-1 && d.good<Goods.Count &&
            d.minMargin>=0 && d.minMargin<=1000000 && d.cashFloor>=0 && d.cashFloor<=100000000 &&
            d.trips>=0 && d.trips<=9999 && d.completed>=0 && (d.trips==0 || d.completed<d.trips) &&
            (!d.Source || (uint)d.origin<sites.Count) && (!d.Buyer || (uint)d.target<sites.Count) &&
            (d.mode!=Mandate.Shuttle || d.origin!=d.target) && (d.mode!=Mandate.Patrol || d.sector>=0);

        public bool Command(int id,Directive d,bool append=false)
        {
            return Dispatch(id,d,append,0);
        }

        bool Dispatch(int id,Directive d,bool append,int governor)
        {
            var f=Group(id);
            if(f!=null && f.governor!=governor)return Say("Сначала верни управление флотом");
            if(f==null || !ValidDirective(d))return Say("Проверь станции, район и параметры");
            if(append && f.orders.Count>=8)return Say("В очереди уже восемь заданий");
            if(append && f.orders.Count>0 && f.orders[f.orders.Count-1].trips==0)
                return Say("Сначала задай число рейсов у бессрочного приказа");
            if(!append){f.orders.Clear();f.sequence++;}
            f.orders.Add(d.Copy());
            if(f.orders.Count==1)
            {
                f.paused=false;f.recalled=0;
                foreach(var v in ActiveShips)if(v.group==id)
                {
                    v.restrictSector=v.restrictGood=-1;
                    ApplyGroup(v,f);
                }
            }
            f.last=(append?"В очереди · ":"Назначено · ")+Missions[(int)d.mode];
            return Say(f.name+" · "+f.last,true);
        }
        public bool CancelDirective(int id,int index)
        {
            var f=Group(id);
            if(f!=null && f.governor>0)return Say("Сначала верни управление флотом");
            if(f==null || (uint)index>=f.orders.Count)return Say("Задача уже завершена");
            f.orders.RemoveAt(index);
            if(index==0)
            {
                f.sequence++;
                if(f.orders.Count==0)Standby(id,true);
            }
            f.last="Приказ снят · оплаченные рейсы будут завершены";
            return Say(f.last,true);
        }

        public int InProgress(TaskForce f)
        {
            int assigned=0;
            foreach(var v in ActiveShips)if(v.runFor==f.id && v.stage==f.sequence)assigned++;
            return assigned;
        }

        void BeginRun(Vessel v)
        {
            var f=Group(v);
            if(f==null || f.Current==null)return;
            if(v.task==Activity.Patrol && f.Current.mode!=Mandate.Patrol && f.Current.mode!=Mandate.Autonomous ||
                v.task==Activity.Scout && f.Current.mode!=Mandate.Survey ||
                v.task!=Activity.ToPickup && v.task!=Activity.ToField && v.task!=Activity.ToBuild &&
                v.task!=Activity.Patrol && v.task!=Activity.Embark && v.task!=Activity.Scout)return;
            v.runFor=f.id;v.stage=f.sequence;
        }

        void EndRun(Vessel v)
        {
            var f=Group(v.runFor);int sequence=v.stage;
            v.runFor=v.stage=0;
            if(f==null)return;
            f.sorties++;
            if(v.task==Activity.Deliver)f.delivered+=v.load;
            else if(v.task==Activity.Scout)f.surveyed++;
            else if(v.task==Activity.Patrol)f.patrols++;
            else if(v.task==Activity.Assemble)f.builds++;
            if(sequence!=f.sequence || f.Current==null)return;
            var d=f.Current;
            d.completed++;
            if(d.trips==0 || d.completed<d.trips)return;
            f.completed++;f.sequence++;f.orders.RemoveAt(0);
            string outcome="Выполнено · "+Missions[(int)d.mode]+" · "+d.completed+" рейс.";
            if(f.Current==null)
            {
                if(!f.paused)
                {
                    if(f.governor==0)Standby(f.id,true);
                    else HaltFleet(f);
                }
            }
            else outcome+=" Далее · "+Missions[(int)f.Current.mode];
            f.last=outcome;
            News(f.name+" · "+outcome,v.sector,v.dock,v.captain,2);
        }

        void CheckForces()
        {
            Require(forces!=null,"missing fleets");
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for(int i=0;i<forces.Count;i++)
            {
                var f=forces[i];
                Require(f.id==i+1 && f.sequence>0 && f.recalled>=0 && f.recalled<=sites.Count && (f.paused || f.recalled==0),"group id");
                if(f.dissolved){Require(f.orders.Count==0 && f.lead==0 && f.flagship==0,"dissolved force");continue;}
                Require(Pilot.ValidName(f.name) && names.Add(f.name) && f.orders!=null && f.orders.Count<=8 &&
                    (f.paused || f.orders.Count>0),"fleet name or queue");
                Require(f.lead==0 || (ships[f.lead-1].group==f.id && ships[f.lead-1].captain>=0),"fleet commander");
                Require(f.flagship==0 || ships[f.flagship-1].group==f.id,"designated flagship");
                for(int j=0;j<f.orders.Count;j++)
                {
                    var order=f.orders[j];
                    Require(ValidDirective(order) && (order.trips>0 || j==f.orders.Count-1) && (j==0 || order.completed==0),"fleet order");
                }
            }
            foreach(var v in ships)
            {
                Require(v.group==0 || Group(v)!=null && v.Active && v.owner==Player && v.id!=personalShip,"fleet membership");
                Require(v.runFor==0?v.stage==0:(v.owner==Player && v.runFor>0 && v.runFor<=forces.Count &&
                    v.stage>0 && v.stage<=forces[v.runFor-1].sequence && v.id!=personalShip && v.captain>=0 &&
                    (v.task==Activity.ToPickup || v.task==Activity.Deliver || v.task==Activity.ToField ||
                     v.task==Activity.Extract || v.task==Activity.ToBuild || v.task==Activity.Assemble ||
                     v.task==Activity.Embark || v.task==Activity.Ferry || v.task==Activity.Scout || v.task==Activity.Patrol)),"fleet run");
            }
        }
    }
}
