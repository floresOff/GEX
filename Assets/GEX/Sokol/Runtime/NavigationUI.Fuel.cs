using UnityEngine;
using Gex.Universe;
using static Gex.SectorNetwork;
using Sim=Gex.Universe.World;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        int pump=-1;
        static string FuelGauge(Vessel v)
        {
            float units=v.Range/v.Plan.rangePerUnit;
            string actual=v.spentRange<.01f?v.fuel.ToString():units<.1f?"< 0,1":(Mathf.Floor(units*10)/10).ToString("0.#");
            return actual+" / "+v.Plan.tank+" ед.";
        }
        public bool QuickFuel(){Dimensions();return new Rect(w-313,109,288,44).Contains(mouse);}

        void FuelHud()
        {
            if(game.help || (game.focused && !ship.Emergency))return;
            var craft=sim.Flagship;
            var color=ship.Emergency?bad:craft.Fill<=20?amber:mint;
            Box(w-313,109,288,44,QuickFuel()?Fade(color,.23f):Fade(ink,.91f));
            Text(w-299,129,ship.Emergency?"Y    РЕЗЕРВ · 48 м/с":craft.Plan.Electric?"Y    ЗАРЯД":"Y    ТОПЛИВО",15,color,Left,166);
            Text(w-38,129,craft.Fill+"%",17,white,RightAlign,69);
            Gauge(w-299,144,261,craft.Fill*.01f,color,3);
        }

        public void OpenFuel(int id=-1)
        {
            Go(Page.Fuel);
            pump=id>=0?id:game.InPort && Sim.Serves(sim.sites[sim.dock],sim.Flagship.Plan.energy)?sim.dock:sim.FuelStop(sim.Flagship)?.id??-1;
        }

        void FuelBoard()
        {
            var v=sim.Flagship;
            bool electric=v.Plan.Electric;
            int energy=v.Plan.energy;
            string fill=electric?"Зарядить ":"Залить ";
            var color=v.Fill<18?amber:electric?cyan:mint;
            Head(40,181,electric?"Батарея":"Топливный бак",278,electric?v.Plan.packs+" мод. · "+v.Plan.size:v.Plan.size);
            Text(40,255,v.Fill+"%",41,color);
            Text(316,258,FuelGauge(v),19,white,RightAlign,186);
            Gauge(40,302,276,v.Fill*.01f,color,8);
            PairLine(40,349,277,"Запас хода",(v.Range*.001f).ToString("0.#")+" км");
            PairLine(40,388,277,"На единицу",(v.Plan.rangePerUnit*.001f).ToString("0.##")+" км");
            PairLine(40,427,277,"В трюме",sim.cargo[energy]+" ед.");
            int need=ship.FuelFor(ship.target);
            PairLine(40,467,277,"До цели",need+" ед.",need>v.fuel?bad:mint);
            Copy(40,513,270,v.fuel==0?
                "Включён резервный привод. На малой тяге можно дойти до станции или заработать добычей.":
                "Расчёт для обычного полёта с запасом. На Кольце расход падает в 10 раз. Форсаж расходует в 2,7 раза больше.",15,5,dim);
            Btn(39,End-106,279,electric?"Зарядить из трюма":"Перелить из трюма",v.fuel>=v.Plan.tank || sim.cargo[energy]==0?null:()=>Check(sim.UseCanisters()));
            Btn(39,End-56,279,electric?"Купить энергоячейки":"Купить топливо в трюм",()=>GoodPage(energy));

            float x=X+18,b=Mid-36, r=Right+20;
            stations.Clear();
            foreach(var s in sim.sites)if(Sim.Serves(s,energy))stations.Add(s);
            int DistanceRank(Station item)
            {
                if(item.id==sim.dock)return -1;
                return (sim.PowerStock(item,v)==0?1000000:0)+(int)ship.DistanceTo(Destination.For(item));
            }
            stations.Sort((a,d)=>{int diff=DistanceRank(a)-DistanceRank(d);return diff!=0?diff:a.id-d.id;});
            Head(x,181,electric?"Зарядные станции":"Заправки",b,stations.Count+" точек");
            if(pump<0 || pump>=sim.sites.Count || !Sim.Serves(sim.sites[pump],energy))pump=stations[0].id;
            Text(x+10,230,"СТАНЦИЯ",14,dim);
            Text(x+b*.56f,230,"ПУТЬ",14,dim,RightAlign);
            Text(x+b*.78f,230,"ДОСТУПНО",14,dim,RightAlign);
            Text(x+b-12,230,"ЦЕНА",14,dim,RightAlign);
            ListArea(0,x,250,b,End-320,57,stations.Count,(i,y)=>
            {
                var place=stations[i];
                int stock=sim.PowerStock(place,v);
                int price=place.owner==Atlas.Player?0:sim.Ask(place,energy);
                int cost=ship.FuelFor(Destination.For(place));
                Row(x,y,b,57,pump==place.id,()=>pump=place.id,stock==0?bad:cyan);
                Text(x+10,y+17,place.name,16,white,Left,b*.43f-12);
                Text(x+10,y+39,Names[place.sector]+"   /   "+Atlas.States[place.owner],14,Colors[place.sector],Left,b*.44f-12);
                Text(x+b*.56f,y+28,place.id==sim.dock?"В доке":cost+" ед.",15,cost>v.fuel?amber:white,RightAlign,b*.14f);
                Text(x+b*.78f,y+28,stock>0?stock+" ед.":"Нет",16,stock>0?mint:dim,RightAlign,b*.19f);
                Text(x+b-12,y+28,stock==0?"—":price==0?"Своя":Money(price),16,white,RightAlign,b*.18f);
            });
            var current=sim.sites[pump];
            bool here=current.id==sim.dock;
            Btn(x,End-56,b*.49f,"Склад и рынок",()=>SelectGood(pump,energy));
            Btn(x+b*.51f,End-56,b*.49f,here?"В доке":electric?"Курс к зарядке":"Курс к заправке",here?null:()=>Navigate(current),!here);

            Head(r,181,Goods.Name[energy],317,Atlas.States[current.owner]);
            Text(r,237,current.name,17,white,Left,315);
            PairLine(r,277,317,"На складе",current.stock[energy]+" ед.");
            PairLine(r,310,317,"Подвоз","+"+current.incoming[energy]+" ед.",mint);
            int slots=v.Plan.tank-v.fuel;
            PairLine(r,343,317,"Вместится",slots==0 && v.spentRange>0?"< 1 ед.":slots+" ед.");
            int amount=sim.FuelQuote(current,v,int.MaxValue,out int quote);
            int single=sim.FuelQuote(current,v,1,out int charge);
            Btn(r,375,317,here && amount>0?fill+amount+" ед.    −"+Money(quote):
                !here?"Сначала состыкуйся":slots==0?v.spentRange>0?"Минимальный объём — 1 ед.":electric?"Батарея полна":"Бак полон":sim.PowerStock(current,v)==0?
                (electric?"Нет доступных ячеек":"Нет топлива"):"Мало средств",
                here && amount>0?()=>Check(sim.Refuel(amount)):null,true);
            if(here && amount>1)Btn(r,421,317,fill+single+" ед.    −"+Money(charge),()=>Check(sim.Refuel(single)));
            else Text(r,440,"Отпуск целыми единицами",15,dim,Left,317);
            if(electric)
            {
                Head(r,499,"Электропривод",317,sim.EffectiveLight(current.sector)+"% света");
                Btn(r,538,151,"Ячейки",()=>GoodPage(Goods.Cell),false,36,cyan,15);
                Btn(r+157,538,160,"Аккумуляторы",()=>GoodPage(Goods.Battery),false,36,mint,15);
                Btn(r,581,317,"Моторный завод",()=>{Go(Page.Build);sector=ship.sector;plan=Site.Engines;scroll[0]=(int)plan;scroll[3]=sector/6*6;},false,36,amber,15);
                Btn(r,End-106,317,"На верфь",()=>{Go(Page.Yards);order=v.hull;scroll[0]=0;});
                Btn(r,End-56,317,"Построить солнечную ферму",()=>{Go(Page.Build);sector=ship.sector;plan=Site.Solar;scroll[3]=sector/6*6;});
                return;
            }
            Head(r,500,"Производство",317);
            Btn(r,538,151,"01   Нефть",()=>GoodPage(Goods.Oil,4),false,36,amber,15);
            Btn(r+157,538,160,"02   Дистиллят",()=>GoodPage(Goods.Distillate),false,36,amber,15);
            Btn(r,581,317,"03   Топливо",()=>GoodPage(Goods.Fuel),false,36,mint,15);
            Btn(r,End-106,317,"Заказать нефтяной шахтёр",()=>{Go(Page.Yards);order=Hull.Prospector;scroll[0]=Plans.Ships.Length-1;});
            Btn(r,End-56,317,"Построить заправку",()=>{Go(Page.Build);sector=ship.sector;plan=Site.Depot;scroll[0]=Plans.Sites.Length-1;scroll[3]=sector/6*6;});
        }
    }
}
