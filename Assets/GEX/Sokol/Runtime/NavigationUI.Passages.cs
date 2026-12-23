using Gex.Universe;
using static Gex.SectorNetwork;
using Sim = Gex.Universe.World;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        bool passengerBoard;
        int client=-1;

        void OpenCharters(int id)
        {
            Go(Page.Freight);
            passengerBoard=true;
            client=id;
        }

        void Passages()
        {
            float x=X+22,b=Mid-44,r=Right+20;
            roster.Clear();
            if(sim.charter>0)roster.Add(sim.people[sim.charter-1]);
            foreach(var resident in sim.people)
                if(sim.LookingForPassage(resident))roster.Add(resident);
            if(client<0 || (sim.charter!=client+1 && !sim.LookingForPassage(sim.people[client])))
                client=roster.Count==0?-1:roster[0].id;
            ListArea(0,30,260,299,End-275,64,roster.Count,(i,y)=>
            {
                var who=roster[i];
                bool ours=sim.charter==who.id+1;
                Row(30,y,299,64,client==who.id,()=>client=who.id,ours?mint:cyan);
                Portrait(who,38,y+7,49);
                Text(98,y+19,who.name,16,ours?mint:white,Left,222);
                Text(98,y+43,(who.ship>=0?"На борту":Names[sim.Location(who)])+"  →  "+
                    Names[sim.sites[who.preferred].sector],14,dim,Left,222);
            });

            Head(r,181,"Пассажирский флот",317);
            var current=sim.Flagship;
            PairLine(r,240,317,"Под управлением",game.IsSokol?game.CraftName:current.Serial);
            Vessel liner=current.hull==Hull.Liner?current:null;
            if(liner==null)
                foreach(var v in sim.ActiveShips)
                    if(v.Active && v.owner==Sim.Player && v.hull==Hull.Liner){liner=v;break;}
            Station building=null;
            foreach(var site in sim.sites)
                if(site.orderOwner==Sim.Player && site.order==Hull.Liner){building=site;break;}
            if(liner!=null)
            {
                bool onboard=liner==current;
                Text(r,279,onboard?(current.passenger<0?"Каюта доступна":"Пассажир на борту"):liner.CallSign+"   ·   "+Names[liner.sector],16,mint,Left,317);
                if(onboard && current.passenger>=0)
                    Text(r,313,sim.people[current.passenger].name,16,white,Left,317);
                Btn(r,344,317,"Открыть лайнер",()=>VesselPage(liner.id));
            }
            else if(building!=null)
            {
                Text(r,279,building.name,16,white,Left,317);
                Text(r,313,sim.Status(building),15,amber,Left,317);
                Btn(r,344,317,"Открыть заказ",()=>{yard=building.id;order=Hull.Liner;Go(Page.Yards);});
            }
            else
            {
                Text(r,279,"Для посадки нужен лайнер M",16,amber,Left,317);
                Btn(r,344,317,"Заказать лайнер на верфи",()=>{order=Hull.Liner;Go(Page.Yards);});
            }
            Head(r,432,"Как выполнить рейс",317);
            Copy(r,481,317,"Забронируй рейс на двое суток. Возьми управление лайнером у причала через раздел «Флот».",16,4);
            Copy(r,584,317,"Стыкуйся сначала в городе вылета, затем в городе назначения. Посадка и высадка автоматические.",16,4);
            PairLine(r,End-42,317,"Завершено рейсов",sim.ledger.charters.ToString(),mint);

            if(client<0)
            {
                Head(x,181,"Переезды",b);
                Copy(x,251,b,"Сейчас все жители нашли транспорт. Новые заявки появятся, когда кто-то решит переехать к родным или сменить место работы.");
                Btn(x,360,b,"Открыть справочник жителей",()=>Go(Page.Citizens));
                return;
            }
            var p=sim.people[client];
            var from=sim.sites[p.station>=0?p.station:p.home]; var to=sim.sites[p.preferred];
            bool booked=sim.charter==p.id+1, inFlight=p.ship>=0;
            int fare=booked?sim.fareHeld:sim.PassageFare(p), grant=booked?sim.grantHeld:sim.RelocationGrant(p);
            Head(x,181,"Переезд",b,booked?(inFlight?"На борту":"Бронь"):"Свободно",booked?mint:cyan);
            Portrait(p,x,220,123);
            Text(x+143,238,p.name,22,white,Left,b-143);
            Text(x+143,275,p.plan==Intention.Family?"Хочет вернуться к семье":"Ищет работу в другом городе",16,dim,Left,b-143);
            Btn(x+143,305,b-143,"Карточка жителя",()=>Profile(p.id),false,35);
            PairLine(x,382,b,"Город вылета   ·   "+Names[from.sector],from.name,Civic(from.sector));
            PairLine(x,420,b,"Назначение   ·   "+Names[to.sector],to.name,Civic(to.sector));
            PairLine(x,458,b,"Плата за билет",Money(fare));
            PairLine(x,496,b,"Субсидия города",Money(grant));
            PairLine(x,534,b,"Выплата после высадки",Money(fare+grant),mint);
            PairLine(x,580,b,inFlight?"В пути":"Срок посадки",inFlight?"Без ограничения":booked?DayTime(sim.pickupDeadline):"2 игровых дня",amber);
            if(booked)
            {
                var stop=inFlight?to:from;
                if(!inFlight)
                    Btn(x,End-102,b,"Отменить бронь и вернуть деньги",()=>Check(sim.CancelCharter()),false,39,amber);
                bool here=sim.dock==stop.id;
                Btn(x,End-55,b,here?"В доке   /   Выбрать лайнер":inFlight?"Доставить пассажира":"Лететь за пассажиром",()=>
                {
                    if(!here)Navigate(stop);
                    else if(liner!=null)VesselPage(liner.id);
                    else {order=Hull.Liner;Go(Page.Yards);}
                },true);
            }
            else
            {
                Btn(x,End-102,b,"Показать город вылета",()=>Inspect(from.id));
                Btn(x,End-55,b,sim.charter>0?"Уже есть бронь":"Принять рейс",sim.charter>0?null:()=>
                {
                    Check(sim.AcceptCharter(p.id)); scroll[0]=0;
                },sim.charter==0);
            }
        }
    }
}
