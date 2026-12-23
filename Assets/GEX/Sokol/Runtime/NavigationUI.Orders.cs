using UnityEngine;
using Gex.Universe;
using static Gex.SectorNetwork;
using Sim = Gex.Universe.World;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        void Materials(float x,float y,float width,Amount[] parts,Station src=null,int max=11)
        {
            int row=0;
            foreach(var p in parts)
            {
                if(row>=max)break;
                float top=y+row*32;
                int item=p.good;
                Row(x,top,width,32,false,()=>GoodPage(item));
                Text(x+9,top+15,Goods.Name[item],15,white,Left,width*.56f);
                if(src==null)
                {
                    Text(x+width*.69f,top+15,"× "+p.count,15,dim,RightAlign);
                    Text(x+width-10,top+15,Money(p.Value),15,white,RightAlign,110);
                }
                else
                {
                    int available=src.Free(item);
                    if(src.orderLeft>0 && src.order==order)available+=p.count;
                    Text(x+width*.72f,top+15,available+" / "+p.count,15,available<p.count?amber:mint,RightAlign,108);
                    Text(x+width-10,top+15,"+"+src.incoming[item],15,dim,RightAlign,62);
                }
                row++;
            }
        }
        void Projects()
        {
            Head(40,181,"План станции",278,Plans.Sites.Length+" типов");
            ListArea(0,30,215,299,End-232,42,Plans.Sites.Length,(i,y)=>
            {
                Site kind=(Site)i;
                Row(30,y,299,42,plan==kind,()=>plan=kind);
                Text(43,y+20,Plans.Sites[i].name,16,white,Left,274);
            });
            float x=X+20,b=Mid-40,r=Right+20;
            var spec=Plans.For(plan);
            Head(x,181,spec.name,b,spec.seconds+" с");
            Text(x,232,"СТРОЙМАТЕРИАЛЫ",14,dim);
            Text(x+b-10,232,"БАЗОВАЯ ЦЕНА",14,dim,RightAlign);
            Materials(x,251,b,spec.build);
            int budget=spec.fee+Sim.BuildReserve(plan);
            PairLine(x,407,b,"Право на участок",Money(spec.fee));
            PairLine(x,439,b,"Плата и резерв",Money(budget),sim.Cash>=budget?mint:bad);
            Head(x,494,"Назначение",b);
            if(spec.lines.Length==0)
            {
                Copy(x,551,b,plan==Site.Yard?"Производит корабли из секций и готовых модулей. Свой стапель не берёт плату за сборку.":plan==Site.Depot?"Закупает топливо у заводов и продаёт его пилотам. Деньги проходят по счёту владельца.":plan==Site.City?
                    "Принимает переселенцев, получает плату за проживание. Нужны еда, вода, энергия, медикаменты и ремонт.":"Покупает товары для хранения и перепродажи. Склад доступен вашим кораблям.",16,4,white);
            }
            else
            {
                int i=0;
                foreach(var recipe in spec.lines)
                {
                    float y=541+i++*33;
                    Text(x,y,Goods.Name[recipe.product],16,white,Left,b*.68f);
                    Text(x+b,y,"× "+recipe.batch+"    /    "+recipe.seconds+" с",16,mint,RightAlign);
                }
            }
            Text(x,End-38,"Нажми на материал, чтобы найти его поставщиков.",15,dim,Left,b);
            Head(r,181,"Орбита",317,Atlas.States[sim.rulers[sector]]);
            Sectors(r,221,317,id=>{sector=id;plot=0;});
            Text(r,402,"УЧАСТОК   /   "+Names[sector].ToUpperInvariant(),14,dim,Left,317);
            for(int i=0;i<6;i++)
            {
                int index=i;
                bool free=sim.Vacant(sector,i);
                Btn(r+i*54,424,47,Code(i),()=>plot=index,i==plot,38,free?cyan:amber);
            }
            var site=sim.sites.Find(t=>t.sector==sector && t.plot==plot);
            if(site!=null)
            {
                Text(r,508,site.name,17,white,Left,318);
                Text(r,543,sim.Status(site),16,amber,Left,318);
                if(site.Building)
                {
                    Gauge(r,573,317,1-site.buildLeft/(float)site.Plan.seconds,mint);
                    PairLine(r,605,317,"Резерв",Money(site.procurement));
                }
                Btn(r,End-106,317,"Склад участка",()=>Inspect(site.id));
                Btn(r,End-56,317,"Курс к доку",()=>Navigate(site),true);
            }
            else
            {
                Copy(r,508,318,"Резерв на материалы "+Money(budget-spec.fee)+". После сдачи станции остаток снова доступен. Строитель прилетит сам.",16,5);
                bool allowed=sim.Allowed(sim.rulers[sector],Atlas.Player,Goods.Kit);
                Btn(r,End-106,317,"Осмотреть участок",()=>game.SetCourse(new Destination(sector,Landmark.Point,Atlas.Plot(sector,plot).Vector())));
                Btn(r,End-56,317,allowed?"Начать   −"+Money(spec.fee):"Нет доступа",
                    allowed && sim.Cash>=budget?()=>
                {
                    bool ok=sim.Build(sector,plot,plan);Check(ok);
                    if(ok)EstatePage(sim.sites[sim.sites.Count-1]);
                }:null,true);
            }
        }
        void Yards()
        {
            Head(40,181,"Корабли",278,"S — XL");
            ListArea(0,30,215,299,End-229,44,Plans.Ships.Length,(i,y)=>
            {
                var design=Plans.Ships[i];
                Row(30,y,299,44,(int)order==i,()=>order=(Hull)i);
                Text(43,y+21,design.size,15,cyan);
                Text(84,y+21,design.name,16,white,Left,234);
            });
            var s=sim.sites[yard];
            float x=X+19,b=Mid-38,r=Right+20;
            var spec=Plans.For(order);
            Head(x,181,spec.name,b,(spec.Electric?"Электро · ":"Топливо · ")+spec.size,spec.Electric?mint:amber);
            Text(x,233,$"Трюм   {spec.space} м³       Сборка   {spec.seconds} с       Рейсовая скорость   {spec.speed} м/с",16,white,Left,b);
            Text(x,276,"КОМПЛЕКТАЦИЯ",14,dim);
            Text(x+b*.72f,276,"СКЛАД  /  НУЖНО",14,dim,RightAlign);
            Text(x+b-8,276,"В ПУТИ",14,dim,RightAlign);
            Materials(x,293,b,spec.parts,s);
            int price=sim.PriceOf(s,order);
            PairLine(x,End-91,b,price==0?"Стоимость сборки":"Заказ с пошлиной "+sim.Tariff(s.owner,Atlas.Player)+"%",price==0?"Свой стапель":Money(price),mint);
            Btn(x,End-59,b,s.Ordered?"Стапель занят":"Разместить заказ",
                !s.Ordered && !s.paused && price<=sim.Cash?()=>Check(sim.OrderShip(s.id,order,price)):null,true);
            Head(r,181,"Верфь",317);
            stations.Clear();
            foreach(var site in sim.sites)if(site.kind==Site.Yard && !site.Building)stations.Add(site);
            ListArea(1,r,216,317,265,54,stations.Count,(i,y)=>
            {
                var item=stations[i];
                Row(r,y,317,54,item.id==yard,()=>yard=item.id);
                Text(r+10,y+17,item.name,16,white,Left,303);
                Text(r+10,y+38,Names[item.sector]+"   /   "+sim.Status(item),14,item.Ordered?amber:dim,Left,303);
            });
            if(s.Ordered)
            {
                Text(r,510,Plans.For(s.order).name+"    /    "+Atlas.States[s.orderOwner],17,white,Left,317);
                Text(r,544,sim.Status(s),16,amber,Left,317);
                if(s.orderLeft>0)Gauge(r,569,317,1-s.orderLeft/(float)Plans.For(s.order).seconds,mint);
                Btn(r,End-106,317,"Показать текущий заказ",()=>order=s.order);
            }
            else
            {
                PairLine(r,505,317,"Комплектующие",Money(sim.EquipmentCost(s,order)));
                if(price>0)PairLine(r,537,317,"Работа верфи",Money(spec.price*2/7));
                Copy(r,579,317,"Стоимость зависит от рынка и запасов. Сборка начнётся после доставки всех деталей.",15,4);
            }
            Btn(r,End-56,317,"Товары верфи",()=>Inspect(s.id));
        }

        static readonly string[] Duties={"Торговля","Добыча руды","Сбор газа","Пассажиры","Строительство","Патруль","Добыча нефти"};
        void Fleet()
        {
            float x=X+20,b=Mid-40,r=Right+20;
            Head(40,181,fleetMode==0 && sim.pilot!=null?sim.pilot.company:"Корабли",278);
            if(!FlightList())return;
            var v=sim.ships[vessel]; bool own=v.owner==Atlas.Player,helm=v.id==sim.personalShip;
            Head(x,181,helm?game.CraftName:v.Plan.name,b,v.CallSign,mint);
            PairLine(x,230,b,"Местоположение",Names[v.sector],Civic(v.sector));
            PairLine(x,263,b,"Задача",helm?"Вы у штурвала":v.raid>0?sim.OperationName(v):Sim.Tasks[(int)v.task]);
            PairLine(x,296,b,"Капитан",helm?(sim.pilot?.name??"Вы"):v.captain<0?"Вакансия":sim.people[v.captain].name);
            PairLine(x,329,b,"Состояние корпуса",v.health+"%",v.health>55?mint:amber);
            Gauge(x,353,b,v.health/100f,mint);
            if(helm)
            {
                if(sim.charter>0)
                {
                    var traveller=sim.people[sim.charter-1];
                    Btn(x+b*.5f,377,b*.5f,(traveller.ship<0?"Забрать  ·  ":"На борту  ·  ")+traveller.name,
                        ()=>OpenCharters(traveller.id),false,35,amber,15);
                }
                Text(x,395,"ТРЮМ     "+(sim.Capacity-sim.Room)+" / "+sim.Capacity+" м³",16,cyan);
                products.Clear();
                for(int g=0;g<Goods.Count;g++)if(sim.cargo[g]>0)products.Add(g);
                ListArea(1,x,419,b,End-486,36,products.Count,(i,y)=>
                {
                    int id=products[i];
                    Row(x,y,b,36,false,()=>GoodPage(id,2));
                    Text(x+10,y+17,Goods.Name[id],16,white);
                    Text(x+b-10,y+17,"× "+sim.cargo[id],16,mint,RightAlign);
                });
                Btn(x+b*.5f,End-57,b*.50f,"Флоты и задания",()=>OpenCompany(1));
                Btn(x,End-57,b*.48f,game.InPort?"Рынок в доке":"Ближайшие станции",()=>
                    {if(game.InPort)Inspect(sim.dock);else OpenSector(ship.sector);});
            }
            else
            {
                int target=v.task==Activity.ToPickup || v.task==Activity.Embark?v.pickup:v.goal;
                PairLine(x,393,b,"Роль",Duties[(int)v.Plan.duty]);
                PairLine(x,426,b,"Курс",v.task==Activity.ToField || v.task==Activity.Extract?"Месторождение":
                    v.task==Activity.Scout?sim.bands[v.prospect].Name:
                    v.escorted!=0?sim.ships[v.escorted-1].CallSign:target<0?"—":sim.sites[target].name);
                PairLine(x,459,b,"Груз",v.goods<0?"—":Goods.Name[v.goods]+"   "+v.load+"/"+v.quantity);
                PairLine(x,492,b,"Рейсы  /  пробег",v.trips.ToString("N0")+"   /   "+(v.miles/1000).ToString("N0")+" км");
                PairLine(x,525,b,"Доход корабля",Money(v.profit),v.profit>=0?mint:bad);
                if(v.dock>=0)
                    PairLine(x,565,b,"Причал",sim.sites[v.dock].name,cyan);
                if(v.passenger>=0)
                    PairLine(x,596,b,"Пассажир",sim.people[v.passenger].name,cyan);
                else if(!own)
                    PairLine(x,596,b,"До ТО  /  заменено",Mathf.Max(0,100-v.WearPercent)+"%   /   "+v.services+" мод.",
                        v.WearPercent>=100?amber:mint);
                if(v.captain>=0)Btn(x,End-106,b*.49f,"Профиль капитана",()=>Profile(v.captain));
                else if(own && v.Active)Btn(x,End-106,b*.49f,sim.ReservedPost(Profession.Captain,v.id)>0?"Капитан в пути":"Назначить капитана",()=>FillPost(Profession.Captain,v.id),true);
                Btn(x+b*.51f,End-106,b*.49f,"Перехватить курс",v.Active?()=>game.SetCourse(Destination.For(v)):null);
                if(!own)Btn(x,End-56,b,"Показать маршрут на карте",v.Active?()=>ShowPlan(v):null);
                if(own)
                {
                    bool here=game.InPort && v.dock==sim.dock && (v.task==Activity.Standby || v.task==Activity.Idle);
                    Btn(x,End-56,b*.49f,v.hold?"Начать работу":"Пауза после рейса",v.captain<0?null:()=>Check(sim.Assign(v.id,!v.hold,v.restrictSector,v.restrictGood)));
                    Btn(x+b*.51f,End-56,b*.49f,here?"Взять управление":"К кораблю",v.dock<0?null:()=>
                    {
                        if(here)game.ChangeShip(v.id);else if(v.dock>=0)Navigate(sim.sites[v.dock]);
                    },here);
                }
            }
            if(!helm && (!own && shipPage==0 || own && shipPage==1)) {FlightCard(v,r);return;}
            if(!helm && own)
            {
                Head(r,181,"Приказы",317);
                Btn(r+207,161,110,"Маршрут",()=>shipPage=1,false,35,cyan,14);
                Btn(r,214,317,v.group>0?"Флот   /   "+sim.Group(v).name:"Флоты и задания",()=>FleetPage(v),false,35,cyan,16);
                Sectors(r,258,317,id=>Check(sim.Assign(v.id,v.hold,id,v.restrictGood)),v.restrictSector);
                Btn(r,417,317,"Все секторы",()=>Check(sim.Assign(v.id,v.hold,-1,v.restrictGood)),v.restrictSector<0);
                PairLine(r,486,317,"Район",v.restrictSector<0?"Любой":Names[v.restrictSector]);
                if(v.Plan.duty==Duty.Trade || v.Plan.duty==Duty.Ore || v.Plan.duty==Duty.Gas || v.Plan.duty==Duty.Oil)
                {
                    Text(r,532,"Специализация",16,white);
                    Btn(r,557,317,v.restrictGood<0?"Все грузы   ›":Goods.Name[v.restrictGood]+"   ›",()=>
                    {
                        int g=v.restrictGood+1;
                        if(v.Plan.duty==Duty.Ore)g=g<Goods.Ore?Goods.Ore:g>Goods.Crystal?-1:g;
                        if(v.Plan.duty==Duty.Gas)g=g<=0?Goods.Gas:-1;
                        if(v.Plan.duty==Duty.Oil)g=g<=0?Goods.Oil:-1;
                        if(g>=Goods.Count)g=-1;
                        Check(sim.Assign(v.id,v.hold,v.restrictSector,g));
                    });
                }
                int meet=game.InPort ? sim.dock : ship.target.IsStation ?
                    (ship.target.kind==Landmark.Port?ship.target.sector:ship.target.id) : ship.sector;
                int destination=v.rendezvous>0?v.rendezvous-1:meet;
                Text(r,End-111,v.rendezvous>0?"Приказ на возврат":"После рейса к доку",15,v.rendezvous>0?amber:dim,Left,317);
                Text(r,End-84,sim.sites[destination].name,16,white,Left,317);
                Btn(r,End-56,317,v.rendezvous==meet+1?"Возвращается":game.InPort?"Вызвать в мой док":"Вызвать к станции",
                    v.captain<0 || v.rendezvous==meet+1 ? null:()=>Check(sim.Recall(v.id,meet)));
                return;
            }
            Head(r,181,"Оснащение",317);
            if(!helm)Btn(r+207,161,110,"Маршрут",()=>shipPage=0,false,35,cyan,14);
            for(int i=Goods.Engine;i<=Goods.Probe;i++)
            {
                int item=i,installed=v.fittings[i];
                float y=219+(i-Goods.Engine)*43;
                Text(r,y+18,Goods.Name[i],15,white,Left,164);
                Text(r+193,y+18,installed.ToString(),16,installed>0?mint:dim,RightAlign,41);
                if(!helm)continue;
                Btn(r+209,y,49,"−",game.InPort && installed>(item==Goods.Engine?1:0) && sim.Room>=Goods.Size[item]?()=>game.Fit(item,false):null,false,36,cyan,20);
                Btn(r+265,y,49,"+",game.InPort && sim.cargo[i]>0?()=>game.Fit(item,true):null,false,36,cyan,20);
            }
            PairLine(r,627,317,v.Plan.Electric?"Заряд · "+v.Plan.packs+" мод.":"Топливо",FuelGauge(v),v.Fill<=15?bad:mint);
            Gauge(r,652,317,v.Fill*.01f,mint);
            if(helm)Btn(r,End-57,317,v.Plan.Electric?"Y    Зарядные станции":"Y    Заправки",game.FuelAction);
            else PairLine(r,End-42,317,"Запас хода",(v.Range*.001f).ToString("0.#")+" км");
        }
    }
}
