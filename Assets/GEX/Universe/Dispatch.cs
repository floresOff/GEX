using System;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        public bool Capable(Vessel v,Directive d)
        {
            if(d==null || v.fittings[Engine]==0)return false;
            var duty=v.Plan.duty;
            if(d.mode==Mandate.Survey)return true;
            if(duty==Duty.Escort)return v.fittings[Gun]+v.fittings[Turret]>0;
            if(d.mode==Mandate.Patrol)return false;
            if(d.mode==Mandate.Transit)return duty==Duty.Transport;
            if(duty==Duty.Transport)return d.mode==Mandate.Autonomous;
            if(d.Source && duty!=Duty.Trade && duty!=Duty.Build)return false;
            if(duty==Duty.Oil)return v.fittings[Probe]!=0 && (d.good<0 || d.good==Oil);
            if(duty==Duty.Ore)return v.fittings[Drill]!=0 && (d.good<0 || Solid(d.good));
            if(duty==Duty.Gas)return v.fittings[Intake]!=0 && (d.good<0 || d.good==Gas);
            return true;
        }

        public float Attitude(Vessel ship,float concern)
        {
            var f=Group(ship);
            var order=f?.Current;
            if(order==null)return concern;
            var leader=Commander(f);
            if(leader!=null)
            {
                float coordination=.12f+.0026f*Proficiency(leader,Discipline.Command);
                concern+=(103-leader.courage+leader.fatigue*.18f-concern)*coordination;
            }
            return order.policy switch
            {
                Conduct.Prudent=>concern+65,
                Conduct.Rapid=>concern*.41f,
                Conduct.Guarded=>ship.formed?concern*.65f:concern+40,
                _=>concern
            };
        }

        static bool Within(Directive d,int sector)=>d==null || d.sector<0 || Atlas.Distance(d.sector,sector)<=d.radius;
        bool ServesOrder(Vessel v,Station station)
        {
            var d=Orders(v);
            return d==null || (d.mode==Mandate.Autonomous && Within(d,station.sector) ||
                d.mode==Mandate.Supply && d.target==station.id && d.good<0);
        }
        int PatrolArea(Vessel v)
        {
            if(v.group==0)return v.restrictSector;
            var d=Orders(v);
            if(d==null)return v.sector;
            if(d.mode==Mandate.Patrol || d.sector>=0)
            {
                int best=d.sector,value=int.MinValue;
                for(int s=0;s<Atlas.Count;s++)
                {
                    if(!Within(d,s) || !Allowed(rulers[s],v.owner,Gun))continue;
                    int score=danger[s]-protection[s]-6*Atlas.Distance(v.sector,s);
                    foreach(var other in ActiveShips)if(other!=v && other.group==v.group && other.task==Activity.Patrol &&
                        other.goal>=0 && sites[other.goal].sector==s)score-=18;
                    if(score>value){best=s;value=score;}
                }
                return best;
            }
            if(d.Source)return sites[d.origin].sector;
            if(d.Buyer)return sites[d.target].sector;
            return v.restrictSector;
        }

        // Station at the upcoming loading port before a risky departure. Joining the
        // escort still requires sufficient range, an actual rendezvous and a free exit.
        bool ScreenCargo(Vessel v,Person p,TaskForce f)
        {
            if(v.Plan.duty!=Duty.Escort || v.Radius>16 || f.Current.mode==Mandate.Patrol)return false;
            int destination=-1,highest=int.MinValue;
            foreach(var freight in ActiveShips)
            {
                if(freight.group!=v.group || freight.wing>0 || freight.pickup<0 ||
                    freight.task!=Activity.ToPickup && freight.task!=Activity.Embark)continue;
                int distance=Atlas.Distance(v.sector,sites[freight.pickup].sector);
                int risk=Threat(freight,sites[freight.goal].sector);
                int value=freight.goods<0?35:Math.Min(45,freight.quantity*ticker[freight.goods]/180);
                int score=risk+value-distance*16;
                if(f.Current.policy!=Conduct.Guarded && score<48)continue;
                if(score>highest){destination=freight.pickup;highest=score;}
            }
            if(destination<0)return false;
            p.plan=Intention.Security;
            v.rationale="Иду к месту погрузки · "+sites[destination].name+". Проверю запас хода перед выходом в конвой.";
            if(v.dock==destination){v.wait=3;return true;}
            v.task=Activity.Patrol;v.goal=destination;
            return true;
        }
        bool FindWork(Vessel v,Person p)
        {
            if(v.owner!=Player)return MatchDuty(v,p);
            var f=Group(v);var d=f?.Current;
            v.rationale=null;
            if(f!=null)
            {
                if(f.paused || d==null){v.hold=true;v.task=Activity.Standby;return true;}
                if(!Capable(v,d)){v.rationale="Для этого приказа нужны другой класс корабля или оснащение.";return false;}
                if(ScreenCargo(v,p,f))return true;
                if(d.trips>0 && d.completed+InProgress(f)>=d.trips)
                {
                    v.rationale="Все оставшиеся рейсы уже распределены. Жду следующего приказа.";return false;
                }
                if(d.mode==Mandate.Survey)
                {
                    bool ok=Scout(v,p,BandType.Asteroids) || Scout(v,p,BandType.Nebula) || Scout(v,p,BandType.Shale);
                    if(ok)BeginRun(v);
                    else v.rationale="В этом районе не осталось доступных неразведанных залежей. Проверю снова после обновления полей.";
                    return ok;
                }
            }
            bool success=MatchDuty(v,p);
            if(success)
            {
                BeginRun(v);
                if(v.task==Activity.ToPickup)
                {
                    string detail=sites[v.goal].owner==Player?"Пополнение собственного склада":
                        "Разница по счетам "+(v.pay-v.cost)+" кр. до расходов на полёт";
                    v.rationale=Name[v.goods]+" × "+v.quantity+". "+detail+".";
                }
                if(v.task==Activity.ToField)v.rationale="Выбрана жила класса "+fields[v.field].grade+
                    ". Склад зарезервировал "+v.quantity+" ед. сырья.";
            }
            else v.rationale=WaitingFor(v,d);
            return success;
        }

        string WaitingFor(Vessel v,Directive d)
        {
            if(v.fittings[Engine]==0)return "Не установлен двигатель.";
            if(v.Plan.duty==Duty.Transport)return "Ожидаю пассажира с пунктом назначения в указанном районе.";
            if(d!=null && d.Source)
            {
                var a=sites[d.origin];
                if(a.paused || a.Building)return "Отправитель пока не работает.";
                if(d.good>=0 && Supply(a,d.good)==0)return "У отправителя нет свободного запаса · "+Name[d.good]+".";
            }
            if(d!=null && d.Buyer)
            {
                var b=sites[d.target];
                if(b.paused)return "Получатель приостановил работу.";
                if(d.good>=0 && Demand(b,d.good)==0)return "Склад уже обеспечен с учётом поставок в пути.";
            }
            if(d!=null && Cash<=d.cashFloor)return "Не расходую минимальный остаток на счёте компании.";
            if(v.Plan.duty==Duty.Gas || v.Plan.duty==Duty.Ore || v.Plan.duty==Duty.Oil)
                return "Проверяю открытые жилы и заказы покупателей. Нужен спрос на доступное сырьё.";
            return "Жду подходящую пару заявок с учётом цен, пошлин, запаса хода и лимитов.";
        }

        float DealPreference(Vessel v,Person captain,Directive d,int bill,int receipts,int fuel,int distance,int risk,int value)
        {
            if(v.owner!=Player)return 0;
            float talent=.25f+.008f*Proficiency(captain,Discipline.Commerce);
            float gain=(receipts-bill-fuel)/(float)Math.Max(1,value);
            float score=Math.Max(-32,Math.Min(85,gain*95))*talent;
            if(d==null)return score;
            var chief=Commander(Group(v));
            if(chief!=null)score+=Math.Min(10,Proficiency(chief,Discipline.Command)*.10f);
            if(d.policy==Conduct.Prudent)score-=risk*.91f;
            if(d.policy==Conduct.Rapid)score+=risk*.53f-5*distance;
            if(d.policy==Conduct.Guarded && Group(v)!=null)score+=risk*.25f;
            return score;
        }

        public string OrderSummary(Directive d)
        {
            if(d==null)return "Ожидает приказа";
            string scope=d.sector<0?"Все сектора":Atlas.Names[d.sector]+(d.radius>0?" + "+d.radius:"");
            if(d.Source)scope=sites[d.origin].name;
            if(d.Buyer)scope=(d.Source?scope+" → ":"")+sites[d.target].name;
            return Missions[(int)d.mode]+" · "+scope+(d.good<0?"":" · "+Name[d.good]);
        }
    }
}
