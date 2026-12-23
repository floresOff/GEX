using UnityEngine;
using Gex.Universe;
using Sim = Gex.Universe.World;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        void StationPage(Station s,float x,float b)
        {
            PairLine(x,326,b,"Оборот",Money(s.turnover));
            PairLine(x,357,b,"Движение денег с открытия",(s.balance>0?"+":"")+Money(s.balance),s.balance<0?amber:mint);
            if(s.Building)
            {
                Head(x,409,"Монтаж",b,s.Plan.seconds+" с");
                Gauge(x,450,b,1-s.buildLeft/(float)s.Plan.seconds,mint);
                PairLine(x,478,b,"Резерв на закупки",Money(s.procurement));
                PairLine(x,512,b,"Строитель",s.builder<0?"Поиск свободного корабля":sim.ships[s.builder].CallSign);
                string need=s.shortage<0?"Материалы в сборе":Goods.Name[s.shortage]+" · в пути "+s.incoming[s.shortage];
                PairLine(x,546,b,"Снабжение",need,s.shortage<0?mint:amber);
                Copy(x,589,b,"Корабль начнёт монтаж после прибытия к участку и поступления всех материалов. Склад готовой станции откроется после монтажа.");
                Btn(x,End-57,b*.49f,"К строителю",s.builder<0?null:()=>VesselPage(s.builder));
                Btn(x+b*.51f,End-57,b*.49f,"Найти материалы",s.shortage<0?null:()=>GoodPage(s.shortage));
                return;
            }
            PairLine(x,388,b,"Управляющий",s.manager<0?"Вакансия":sim.people[s.manager].name);
            if(s.Plan.lines.Length>0)
            {
                int rate=sim.WorkRate(s);
                PairLine(x,421,b,"Техники   ·   "+s.workers,"Темп   "+rate+"%",rate<70?amber:cyan);
                for(int i=0;i<s.Plan.lines.Length;i++)
                {
                    var r=s.Plan.lines[i];
                    int lack=sim.Missing(s,r.inputs);
                    bool full=s.stock[r.product]+r.batch>s.target[r.product];
                    float y=445+i*54;
                    int progress=s.lines[i],max=r.seconds*100;
                    int item=lack<0?r.product:lack;
                    string status=s.paused?"Пауза":full?"Склад заполнен":lack>=0?"Нужно · "+Goods.Name[lack]:
                        "Выпуск через "+Mathf.CeilToInt((max-progress)/(float)Mathf.Max(1,rate))+" с";
                    Row(x,y,b,51,false,()=>{good=item;scroll[0]=Mathf.Max(0,item-5);qty=1;});
                    Text(x+8,y+18,Goods.Name[r.product]+"  ×"+r.batch,16,white,Left,b*.49f);
                    Text(x+b-6,y+18,status,15,lack<0?mint:amber,RightAlign,b*.49f);
                    Gauge(x+7,y+37,b-14,full?1:progress/(float)max,full?dim:mint,4);
                }
                if(s.Plan.lines.Length<=2)
                {
                    int detail=0;
                    for(int n=0;n<s.Plan.lines.Length;n++) if(s.Plan.lines[n].product==good)detail=n;
                    var line=s.Plan.lines[detail];
                    string recipe="";
                    foreach(var part in line.inputs)
                        recipe+=(recipe.Length==0?"":"    ")+Goods.Name[part.good]+" ×"+part.count;
                    PairLine(x,573,b,"Выпущено партий",s.cycles[detail].ToString("N0"));
                    Copy(x,610,b,recipe.Length>0?"На партию    "+recipe:"Свет звезды   "+sim.sunlight[s.sector]+"%    /    Сейчас   "+sim.EffectiveLight(s.sector)+"%  ·  Во время бури остаётся 23% света.",16,3,white);
                }
            }
            else if(s.kind==Site.City)
            {
                Head(x,439,"Снабжение",b,s.condition+"%",s.condition<50?amber:mint);
                Gauge(x,484,b,s.condition*.01f,mint);
                PairLine(x,515,b,"Жителей",s.homeCount.ToString());
                int need=1+s.homeCount/43+(sim.surge==s.sector ? 3 : 0)+(sim.storm==s.sector ? 1 : 0);
                PairLine(x,553,b,"На 20 с","Вода ×"+need+"   Провизия ×"+need+"   Энергия ×"+(need+1));
                Copy(x,601,b,"Жильцы платят за проживание. Нехватка воды, еды, лекарств и энергии влияет на их выбор дома.",16,3);
            }
            else if(s.kind==Site.Yard)
            {
                Head(x,434,"Стапель",b,s.Ordered?"Занят":"Свободен");
                PairLine(x,489,b,"Выпущено кораблей",s.orders.ToString());
                if(s.Ordered)
                {
                    PairLine(x,526,b,"Корабль",Plans.For(s.order).name);
                    PairLine(x,560,b,"Заказчик",Atlas.States[s.orderOwner]);
                    Gauge(x,591,b,s.orderLeft>0?1-s.orderLeft/(float)Plans.For(s.order).seconds:0,cyan);
                }
                Btn(x,615,b,"Открыть стапель",()=>{yard=s.id; Go(Page.Yards);});
            }
            else
            {
                Head(x,436,"Перевалка",b);
                int capacity=0,stock=0,coming=0;
                for(int g=0;g<Goods.Count;g++)
                {
                    capacity+=s.target[g]*Goods.Size[g];
                    stock+=s.stock[g]*Goods.Size[g];
                    coming+=s.incoming[g]*Goods.Size[g];
                }
                PairLine(x,490,b,"Запасы",stock.ToString("N0")+" / "+capacity.ToString("N0")+" м³");
                Gauge(x,520,b,stock/(float)Mathf.Max(1,capacity),mint);
                PairLine(x,554,b,"На подходе",coming.ToString("N0")+" м³");
                Copy(x,607,b,"Порт покупает недостающие товары и продаёт излишки. Восьмая часть целевого запаса остаётся на складе.");
            }
            if(s.manager>=0)Btn(x,End-57,b*.49f,"Профиль управляющего",()=>Profile(s.manager));
            else Btn(x,End-57,b*.49f,"Нанять управляющего",s.owner==Atlas.Player?()=>FillPost(Profession.Director,s.id):null);
            if(s.shortage>=0)
                Btn(x+b*.51f,End-57,b*.49f,"Искать · "+Goods.Name[s.shortage],()=>GoodPage(s.shortage));
            else Btn(x+b*.51f,End-57,b*.49f,"Открыть склад",()=>Inspect(s.id));
        }

        void Budget(int faction,float x,float b,float r)
        {
            Head(x,181,Atlas.NationsLong[faction],b,Atlas.States[faction]);
            PairLine(x,238,b,"Казна",Money(sim.bank[faction]));
            PairLine(x,273,b,"Обязательства",Money(sim.reserved[faction]),amber);
            PairLine(x,308,b,"Свободно",Money(sim.Available(faction)),mint);
            var state=sim.nations[faction];
            Head(x,359,"Торговля и переходы",b);
            PairLine(x,407,b,"Вывоз товаров",Money(state.exports));
            PairLine(x,438,b,"Ввоз товаров",Money(state.imports));
            long net=state.tollsTaken-state.tollsPaid;
            PairLine(x,469,b,"Сальдо сборов за переходы",(net>0?"+":"")+Money(net),net<0?amber:mint);
            PairLine(x,500,b,"Снабжение флота за всё время",Money(state.militarySpend));
            PairLine(x,531,b,"Приоритет совета",state.policy,cyan);
            Copy(x,577,b,"Сбор за пересечение чужой границы получает тот, кто сейчас контролирует сектор. Для союзников, гуманитарных рейсов и сторон беспошлинного договора сбор отменён.",15,4,dim);
            Btn(x,End-57,b,"К решениям совета",()=>budgetNation=-1);
            Head(r,181,"Казначейства",317);
            for(int i=0;i<Atlas.Nations;i++)
            {
                int id=i;
                float y=221+i*64;
                Row(r,y,317,64,faction==id,()=>budgetNation=id);
                Text(r+10,y+18,Atlas.States[id],17,white);
                Text(r+306,y+18,Money(sim.Available(id)),16,mint,RightAlign,213);
                Gauge(r+10,y+44,295,sim.Available(id)/(float)System.Math.Max(1,sim.ledger.money),cyan);
            }
            Copy(r,639,317,"Полоса показывает долю всех кредитов мира, доступную казначейству.",15,4);
        }
    }
}
