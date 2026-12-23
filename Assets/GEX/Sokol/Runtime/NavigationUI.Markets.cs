using System.Collections.Generic;
using UnityEngine;
using Gex.Universe;
using static Gex.SectorNetwork;
using Sim = Gex.Universe.World;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        readonly List<int> products=new();
        readonly List<Deposit> seams=new();
        static readonly string[] marketModes={"Склад","Где купить","Где продать","Станция","Где добыть"};
        static string EquipmentFor(int item)=>item switch
        {
            Goods.Oil=>"Нужен нефтяной шахтёр с термозондом.",
            Goods.Gas=>"Нужен установленный газосборник.",
            _=>"Подойдёт курсовая пушка. Бур увеличивает выход сырья."
        };

        void FieldSources(float x,float b)
        {
            ship.NearbyDeposits(good,seams);
            ExplorationTargets(good);
            Text(x+9,319,"УЧАСТКИ И РАЗВЕДКА",14,dim);
            Text(x+b*.56f,319,"ЗАПАС",14,dim,RightAlign);
            Text(x+b*.78f,319,sim.Flagship.Plan.Electric?"ЗАРЯД":"ТОПЛИВО",14,dim,RightAlign);
            ListArea(1,x,337,b,End-407,50,seams.Count+exploration.Count,(i,y)=>
            {
                if(i>=seams.Count)
                {
                    var band=exploration[i-seams.Count];
                    var area=Destination.For(band);
                    int cost=ship.FuelFor(area);
                    Row(x,y,b,50,band.sector==ship.sector,()=>game.SetCourse(area),Colors[band.sector]);
                    Text(x+8,y+15,Names[band.sector],16,white,Left,b*.4f);
                    Text(x+8,y+35,"Поиск   /   "+band.Name,14,Colors[band.sector],Left,b*.5f);
                    Text(x+b*.56f,y+24,"?",16,dim,RightAlign);
                    Text(x+b*.78f,y+24,cost+" ед.",16,cost>sim.Flagship.fuel?amber:mint,RightAlign);
                    Text(x+b-12,y+24,"Разведать",15,cyan,RightAlign);
                    return;
                }
                var field=seams[i];
                int region=field.sector;
                var route=Destination.For(field);
                int fuel=ship.FuelFor(route);
                Row(x,y,b,50,region==ship.sector,()=>game.SetCourse(route),Colors[region]);
                Text(x+8,y+15,Names[region],16,white,Left,b*.4f);
                Text(x+8,y+35,Rank(field)+"   "+(sim.Covered(field)?"Зонд":region==ship.sector?"Здесь":Atlas.Distance(ship.sector,region)+" пер."),14,Colors[region]);
                Text(x+b*.56f,y+24,(field.reserve-field.claimed).ToString("N0"),16,dim,RightAlign,112);
                Text(x+b*.78f,y+24,fuel+" ед.",16,sim.Flagship.fuel<fuel?amber:mint,RightAlign,95);
                Text(x+b-12,y+24,"Лететь",16,cyan,RightAlign,94);
            });
            Text(x+8,End-39,"N   Поиск     J   Добыча     /   "+EquipmentFor(good),16,amber,Left,b-12);
        }

        void Sources(int item,bool buy)
        {
            stations.Clear();
            foreach(var s in sim.sites)
            {
                if(!sim.Allowed(Atlas.Player,s.owner,item))continue;
                if((buy ? sim.Supply(s,item) : sim.MarketDemand(s,item))>0)stations.Add(s);
            }
            stations.Sort((a,b)=>
            {
                int comparison=buy?sim.Ask(a,item).CompareTo(sim.Ask(b,item)):sim.Bid(b,item).CompareTo(sim.Bid(a,item));
                if(comparison!=0)return comparison;
                int distance=Atlas.Distance(ship.sector,a.sector)-Atlas.Distance(ship.sector,b.sector);
                return distance==0?a.id-b.id:distance;
            });
        }
        void SelectGood(int id,int item,int count=1)
        {
            Inspect(id); good=item; qty=count;
            scroll[0]=Mathf.Max(0,good-5);
        }
        void GoodPage(int item,int mode=1)
        {
            Go(Page.Market);
            good=item;offers=mode;qty=1;
            scroll[0]=Mathf.Max(0,good-5);
        }
        void Graph(float x,float y,float a,float b)
        {
            int count=sim.sampleCount,at=sim.sampleIndex;
            int Value(int n)=>sim.prices[good*Sim.Samples+(at-count+n+Sim.Samples)%Sim.Samples];
            int hi=Goods.Price[good],lo=hi;
            for(int i=0;i<count;i++){int p=Value(i);hi=Mathf.Max(p,hi);lo=Mathf.Min(p,lo);}
            int pad=Mathf.Max(2,(hi-lo)/6);
            lo-=pad;hi+=pad;
            float Y(int p)=>y+b*(1-(p-lo)/(float)(hi-lo));
            Box(x,y,a,b,Fade(tint,.78f));
            for(int i=1;i<4;i++){Box(x,y+i*b/4,a,1,Fade(faint,.8f));Box(x+i*a/4,y,1,b,Fade(faint,.6f));}
            Box(x+47,Y(Goods.Price[good]),a-47,1,Fade(amber,.84f));
            Vector2 previous=default;
            for(int i=0;i<count;i++)
            {
                float dx=x+50+(count<=1 ? 0 : i*(a-56)/(count-1));
                var p=new Vector2(dx,Y(Value(i)));
                if(i>0)Line(previous,p,mint,2.4f);
                if(i==count-1)Circle(p,3.8f,mint,8,2);
                previous=p;
            }
            Text(x+8,y+13,hi.ToString(),13,dim);
            Text(x+8,y+b-12,lo.ToString(),13,dim);
        }
        void Market()
        {
            Head(40,181,"Грузы",278,"Цена мира");
            ListArea(0,29,216,301,End-230,38,Goods.Count,(i,y)=>
            {
                Row(29,y,301,38,i==good,()=>{good=i;qty=1;scroll[1]=0;});
                Text(43,y+18,Goods.Name[i],16,i==good?cyan:white,Left,195);
                Text(315,y+18,sim.ticker[i].ToString("N0"),15,sim.ticker[i]>Goods.Price[i]?amber:mint,RightAlign,78);
            });
            float x=X+18,b=Mid-36;
            var site=sim.sites[selected];
            Head(x,181,site.name,b,Atlas.States[site.owner]);
            bool electric=sim.Flagship.Plan.Electric;
            int pump=sim.PowerStock(site,sim.Flagship);
            Text(x,224,Names[site.sector]+"   /   "+sim.Status(site),16,site.shortage>=0?amber:dim,Left,b-(pump>0?302:147));
            if(pump>0)Btn(x+b-289,209,155,sim.dock==selected?(electric?"Y   Зарядить":"Y   Заправить"):(electric?"Заряд · ":"Топливо · ")+sim.Ask(site,sim.Flagship.Plan.energy),()=>OpenFuel(site.id),false,34,mint,15);
            Btn(x+b-124,209,124,sim.dock==selected?"В доке":"К доку",sim.dock==selected?null:()=>Navigate(site),true,34);
            int count=Goods.Raw(good)?5:4;
            if(offers>=count)offers=1;
            for(int i=0;i<count;i++)
            {
                int mode=i;
                Btn(x+b/count*i,260,b/count-4,marketModes[i],()=>{offers=mode;scroll[1]=0;},offers==mode,34,cyan,15);
            }
            if(offers==4)FieldSources(x,b);
            else if(offers==3)StationPage(site,x,b);
            else if(offers==0)
            {
                Text(x+9,320,site.Building?"СКЛАД СТРОЙКИ":"ТОВАР",14,dim);
                Text(x+b*.56f,320,"ЗАПАС",14,dim,RightAlign);
                Text(x+b*.78f,320,"В ПУТИ",14,dim,RightAlign);
                Text(x+b-10,320,"ЗАЯВКА",14,dim,RightAlign);
                products.Clear();
                for(int g=0;g<Goods.Count;g++)
                    if(site.target[g]>0 || site.Store[g]>0)products.Add(g);
                ListArea(1,x,338,b,End-415,41,products.Count,(i,y)=>
                {
                    int item=products[i];
                    int have=sim.Supply(site,item),want=sim.MarketDemand(site,item);
                    Row(x,y,b,41,item==good,()=>{good=item;qty=1;scroll[0]=Mathf.Max(0,item-5);});
                    Text(x+9,y+19,Goods.Name[item],16,item==site.shortage?amber:white,Left,b*.39f);
                    Text(x+b*.56f,y+19,site.Store[item]+" / "+site.target[item],15,dim,RightAlign,105);
                    Text(x+b*.78f,y+19,"+"+site.incoming[item]+"   −"+site.outgoing[item],15,dim,RightAlign,114);
                    Text(x+b-10,y+19,want>0?"Нужно "+want:have>0?"Есть "+have:"—",15,want>0?amber:mint,RightAlign,123);
                });
                if(site.kind==Site.Yard && !site.Building)
                    Btn(x,End-57,b*.48f,"К стапелю",()=>{yard=site.id;Go(Page.Yards);});
                else if(site.manager>=0)
                    Btn(x,End-57,b*.48f,"Управляющий",()=>Profile(site.manager));
                else if(site.owner==Atlas.Player && !site.Building)
                    Btn(x,End-57,b*.48f,"Нанять управляющего",()=>Recruit(-1,site.id));
                else Btn(x,End-57,b*.48f,"К объектам",()=>OpenSector(site.sector));
                if(site.owner==Atlas.Player && !site.Building)
                    Btn(x+b*.5f,End-57,b*.5f,site.paused?"Возобновить":"Приостановить",()=>site.paused=!site.paused);
                else Btn(x+b*.5f,End-57,b*.5f,"Весь сектор",()=>OpenSector(site.sector));
            }
            else
            {
                bool buy=offers==1;
                Sources(good,buy);
                Text(x+9,319,Goods.Name[good].ToUpperInvariant(),14,dim,Left,b*.47f);
                Text(x+b*.65f,319,"ОБЪЁМ",14,dim,RightAlign);
                Text(x+b*.82f,319,"ЦЕНА",14,dim,RightAlign);
                ListArea(1,x,337,b,End-352,50,stations.Count,(i,y)=>
                {
                    var s=stations[i];
                    int id=good;
                    Row(x,y,b,50,s.id==selected,()=>{ selected=s.id;sector=s.sector;qty=1; });
                    Text(x+8,y+15,s.name,15,white,Left,b*.5f);
                    Text(x+8,y+35,Names[s.sector]+"   ·   "+Atlas.Distance(ship.sector,s.sector)+" пер.",14,dim,Left,b*.5f);
                    Text(x+b*.65f,y+24,(buy?sim.Supply(s,id):sim.MarketDemand(s,id)).ToString(),16,dim,RightAlign,90);
                    Text(x+b*.82f,y+24,s.owner==Atlas.Player?"Свои":(buy?sim.Ask(s,id):sim.Bid(s,id)).ToString(),16,mint,RightAlign,90);
                    Btn(x+b*.84f,y+6,b*.16f-4,s.id==sim.dock?"Товар":"Лететь",
                        ()=>{if(sim.dock==s.id)SelectGood(s.id,id);else Navigate(s);},false,36,cyan,15);
                });
            }
            TradePanel(site);
        }

        void TradePanel(Station s)
        {
            float x=Right+20,b=317;
            Head(x,181,Goods.Name[good],b,Goods.Size[good]+" м³");
            PairLine(x,233,b,sim.sampleCount<2?"Рынок":$"Рынок  ·  {(sim.sampleCount-1)*.5f:0.#} мин",Money(sim.ticker[good]),mint);
            Graph(x,258,b,87);
            PairLine(x,370,b,"База",Money(Goods.Price[good]),amber);
            PairLine(x,401,b,"В трюме","× "+sim.cargo[good]+"   /   "+sim.Room+" м³ своб.");
            bool here=sim.dock==s.id, free=s.owner==Atlas.Player;
            int maxBuy=sim.Limit(s,good,true),maxSell=sim.Limit(s,good,false);
            int buy=free && !s.Building ? s.Free(good) : sim.Supply(s,good);
            int sell=sim.MarketDemand(s,good);
            bool access=sim.Allowed(Atlas.Player,s.owner,good);
            var job=sim.DeliveryFor(s,good);
            if(!access)buy=0;
            PairLine(x,434,b,"Продажа от",buy==0?"—":free?"× "+buy:buy+" по "+sim.Ask(s,good),mint);
            PairLine(x,466,b,job!=null?"По контракту":"Закупка до",job!=null?job.remaining+" за "+Money(job.Outstanding):sell==0?"—":free?"× "+sell:sell+" по "+sim.Bid(s,good),amber);
            Box(x,488,b,1,faint);
            bool canOrder=!free && (sell>0 || job!=null);
            if(!here)
            {
                int source=Plans.Source(good);
                if(source>=0)
                {
                    Text(x,519,"ПРОИЗВОДСТВО",14,dim);
                    Text(x,551,Plans.Sites[source].name,17,white,Left,b);
                    foreach(var line in Plans.Sites[source].lines)
                    {
                        if(line.product!=good)continue;
                        string recipe="";
                        foreach(var p in line.inputs) recipe+=(recipe.Length==0?"":"   ")+Goods.Name[p.good]+" ×"+p.count;
                        Copy(x,580,b,recipe.Length>0?recipe:"Энергия местной звезды",15,3);
                    }
                }
                else
                {
                    Text(x,524,"ДОБЫЧА",14,dim);
                    Copy(x,560,b,good==Goods.Oil?"На нефтяной шахтёр нужен термозонд с завода горного оборудования.":good==Goods.Gas?"Установи газосборник или закажи газовый шахтёр.":"Подлети к жиле и удерживай J. Бур увеличивает выход сырья.");
                }
                if(canOrder)Btn(x,End-111,b,job!=null?"Мой контракт":"Условия поставки",()=>FocusOrder(s.id,good),false,39,amber);
                Btn(x,End-60,b,access || job!=null?"Курс к доку":"Эмбарго",access || job!=null?()=>Navigate(s):null,true);
                return;
            }
            qty=Mathf.Clamp(qty,1,Mathf.Max(1,Mathf.Max(maxBuy,maxSell)));
            Btn(x,508,52,"−",qty>1?()=>qty--:null,false,40,white,21);
            Text(x+99,528,qty.ToString(),20,white,Center,82);
            Btn(x+147,508,52,"+",qty<Mathf.Max(maxBuy,maxSell)?()=>qty++:null,false,40,white,20);
            Btn(x+206,508,111,"Макс.",()=>qty=Mathf.Max(maxBuy,maxSell),false,40);
            string hint=job!=null ? $"Осталось ×{job.remaining}   /   до {DayTime(job.until)}" :
                !access?"Эмбарго · доступно только снабжение":free?"Перемещение между своими складами":"Цена меняется с каждой единицей";
            Text(x,570,hint,15,job!=null?amber:dim,Left,b);
            int item=good;
            if(canOrder)Btn(x,End-154,b,job!=null?"Мой контракт":"Условия поставки",()=>FocusOrder(s.id,item),false,37,amber);
            Btn(x,End-106,b,free?"Взять в трюм":maxBuy>=qty?"Купить   −"+Money(sim.Total(s,item,qty,true)):"Купить",
                qty<=maxBuy?()=>Check(sim.Trade(s.id,item,qty,true)):null,true);
            Btn(x,End-57,b,free?"Разгрузить":maxSell>=qty?"Продать   +"+Money(sim.Total(s,item,qty,false)):"Продать",
                qty<=maxSell?()=>Check(sim.Trade(s.id,item,qty,false)):null,true,39,mint);
        }
    }
}
