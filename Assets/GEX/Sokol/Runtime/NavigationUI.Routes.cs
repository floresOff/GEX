using UnityEngine;
using Gex.Universe;
using static Gex.SectorNetwork;
using Sim=Gex.Universe.World;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        int flightFilter,chartPilot=-1;
        static readonly string[] flightFilters={"Все рейсы","Конвои","Риск","Обход","Фронт","Обслуживание"};
        bool Listed(Vessel v)
        {
            if(fleetMode==0)return v.owner==Atlas.Player;
            if(fleetMode==1)return v.sector==sector;
            if(v.captain<0)return false;
            return flightFilter switch
            {
                1=>v.wing!=0 || v.escorted!=0,
                2=>v.route.Active && v.route.style==TravelStyle.Risk && v.wing==0,
                3=>v.route.Active && v.route.style==TravelStyle.Careful && v.wing==0,
                4=>v.campaign!=0,
                5=>v.task==Activity.Service || v.task==Activity.Decommission || v.owner!=Atlas.Player && v.WearPercent>=100,
                _=>v.route.Active || v.campaign!=0 || v.wing!=0 || v.escorted!=0
            };
        }
        public void OpenFlights(int mode)
        {
            Go(Page.Fleet);fleetMode=2;flightFilter=mode;shipPage=0;vessel=-1;
        }
        bool FlightList()
        {
            Btn(39,218,75,"Мои",()=>{fleetMode=0;vessel=sim.personalShip;scroll[0]=0;shipPage=0;},fleetMode==0,34);
            Btn(119,218,107,"В секторе",()=>{fleetMode=1;sector=ship.sector;scroll[0]=0;vessel=-1;shipPage=0;},fleetMode==1,34,cyan,15);
            Btn(231,218,88,"Рейсы",()=>OpenFlights(0),fleetMode==2,34);
            bool flights=fleetMode==2;
            if(flights)
            {
                Btn(39,265,54,"‹",()=>OpenFlights((flightFilter+flightFilters.Length-1)%flightFilters.Length),false,35,cyan,20);
                Btn(98,265,162,flightFilters[flightFilter],()=>OpenFlights((flightFilter+1)%flightFilters.Length),false,35,white);
                Btn(265,265,54,"›",()=>OpenFlights((flightFilter+1)%flightFilters.Length),false,35,cyan,20);
            }
            fleet.Clear();
            bool found=false;
            foreach(var craft in sim.ActiveShips)
            {
                if(!Listed(craft))continue;
                if(vessel==craft.id)found=true;
                fleet.Add(craft);
            }
            if(flights && flightFilter==5)
                fleet.Sort((a,b)=>
                {
                    int Rank(Vessel s)=>s.task==Activity.Decommission?2:s.task==Activity.Service?1:0;
                    int c=Rank(b).CompareTo(Rank(a));
                    if(c==0)c=b.WearPercent.CompareTo(a.WearPercent);
                    return c==0?a.id.CompareTo(b.id):c;
                });
            // Keep the inspected vessel selected across sector crossings and filter changes
            // caused by time advancing. Never silently target a different ship under the cursor.
            if(!found && (uint)vessel<sim.ships.Count && sim.ships[vessel].Active && fleetMode!=0)
            {
                fleet.Insert(0,sim.ships[vessel]);
                found=true;
            }
            if(fleet.Count==0)
            {
                Copy(40,342,274,flights?"Сейчас таких рейсов нет. Измени фильтр или дай миру время.":"В списке нет кораблей.",16,5);
                Head(X+20,181,"Движение флота",Mid-40);
                if(flights)PairLine(X+20,234,Mid-40,"Фильтр",flightFilters[flightFilter],cyan);
                WorldTotals(Right+20);return false;
            }
            if(!found){vessel=fleet[0].id;shipPage=0;}
            float start=flights?313:268;
            ListArea(0,30,start,298,End-start-16,57,fleet.Count,(i,y)=>
            {
                var craft=fleet[i];
                Row(30,y,298,57,vessel==craft.id,()=>{vessel=craft.id;shipPage=0;scroll[1]=0;});
                Text(44,y+18,craft.CallSign,16,white,Left,132);
                Text(312,y+18,craft.id==sim.personalShip?"Пилот":Names[craft.sector],14,dim,RightAlign,136);
                Text(44,y+41,flights && flightFilter==5?Sim.Tasks[(int)craft.task]+"  ·  "+craft.WearPercent+"% ресурса":
                    flights?sim.RouteName(craft):craft.Plan.name,15,
                    craft.campaign>0?bad:craft.wing!=0 || craft.escorted!=0 || craft.owner==Atlas.Player?mint:dim,Left,269);
            });
            return true;
        }

        void FlightCard(Vessel v,float r)
        {
            var leader=sim.Leader(v);
            var leg=leader.route;
            Head(r,181,"План рейса",317,Atlas.States[v.owner]);
            Text(r,238,sim.RouteName(v),20,leader.wing!=0?mint:cyan,Left,317);
            Copy(r,279,317,sim.Decision(v),16,5,white);
            Text(r,401,"ОСТАЛОСЬ ПРОЙТИ",14,dim);
            Copy(r,431,317,sim.RouteLine(v),16,3,cyan);
            if(leg.Active)
            {
                PairLine(r,518,317,"План  /  быстро",leg.seconds+" с   /   "+leg.fastest+" с");
                PairLine(r,553,317,"Пиковый риск",(leg.peak/14f).ToString("0.#")+"% за вход",leg.peak>=68?amber:mint);
            }
            else
            {
                PairLine(r,518,317,"Запас хода",(v.Range*.001f).ToString("0.#")+" км");
                PairLine(r,553,317,v.Plan.Electric?"Заряд":"Топливо",v.Fill+"%",v.Fill>20?mint:amber);
            }
            if(v.wing!=0 || v.escorted!=0)
            {
                int id=(v.wing!=0?v.wing:v.escorted)-1;
                Btn(r,586,317,(v.wing!=0?"Охрана":"Ведущий")+"   /   "+sim.ships[id].CallSign,()=>VesselPage(id),false,35,mint);
            }
            else if(v.campaign>0)Btn(r,586,317,"Военная операция",()=>OpenWar(v.campaign),false,35,bad);
            else PairLine(r,600,317,"Владелец",sim.Organization(v.owner),cyan);
            if(v.owner==Atlas.Player)Btn(r,End-106,317,"На карте",()=>ShowPlan(v),false,39,cyan);
            else PairLine(r,End-85,317,"Скорость",v.dock<0?(v.pos-v.last).Length.ToString("0")+" м/с":"В доке",dim);
            Btn(r,End-57,317,v.owner==Atlas.Player?"Вернуться к приказам":"Оснащение",()=>shipPage=v.owner==Atlas.Player?0:1);
        }

        public void EndRoutePreview()=>chartPilot=-1;
        void ShowPlan(Vessel v)
        {
            game.Map(true);
            chartPilot=v.id;Home();
            layer=v.campaign!=0?5:1;
        }

        void PilotRoute()
        {
            var v=sim.Leader(sim.ships[chartPilot]);
            var leg=v.route;
            var color=new Color32(239,211,255,255);
            var location=v.Sample(game.fraction);
            var from=World(v.sector,location.Vector());
            void Segment(Vector2 a,Vector2 b,bool arrow)
            {
                if(Offscreen(a,unit*3) && Offscreen(b,unit*3))return;
                Line(a,b,ink,6.6f);Line(a,b,color,3.3f);
                if(arrow && (b-a).sqrMagnitude>144)
                    Arrow(Vector2.Lerp(a,b,.55f),(b-a).normalized,6,color);
            }
            Circle(from,10,color,12,2);
            for(int i=leg.cursor;i+1<leg.path.Length;i++)
            {
                int here=leg.path[i],next=leg.path[i+1];
                var enter=Gate(next,here);
                if((leg.lanes&(1<<i))!=0)
                {
                    int sign=GreatRing.Direction(here,next);
                    float t=i==leg.cursor && v.rail==sign?v.laneT:Sim.LaneEntry(here,location,sign);
                    float end=sign==1?1:0;
                    for(int j=0;j<=16;j++)
                    {
                        var sample=GreatRing.Point(here,Mathf.Lerp(t,end,j/16f),sign);
                        var p=World(here,sample.Vector());
                        Segment(from,p,false);from=p;
                    }
                    location=GreatRing.Point(next,1-end,sign);
                }
                else
                {
                    var exit=World(here,Gate(here,next));Segment(from,exit,false);
                    from=exit;location=new Place(enter.x,enter.y,enter.z);
                }
                var landing=World(next,location.Vector());
                Segment(from,landing,true);from=landing;
            }
            var endPoint=sim.Aim(v,out int region);
            var goal=World(region,endPoint.Vector());
            if(region==v.sector || region==leg.End)Segment(from,goal,false);
            Circle(goal,13,color,8,2);
        }
    }
}
