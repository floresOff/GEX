using UnityEngine;
using Gex.Universe;
using static Gex.SectorNetwork;
using Sim = Gex.Universe.World;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        void Overview()
        {
            int yards=0, works=0, estate=0, owned=0, count=0;
            foreach(var s in sim.sites)
            {
                if(s.kind==Site.Yard && !s.Building)yards++;
                if(s.Building)works++;
                if(s.owner==Atlas.Player) estate++;
            }
            foreach(var v in sim.ships) if(v.Active){count++;if(v.owner==Atlas.Player)owned++;}
            Head(40,181,sim.pilot?.company??"Ваш рейс",278,sim.Flagship.Plan.size,cyan);
            Text(40,235,game.CraftName,26,white,Left,284);
            PairLine(40,279,278,"Корабли",owned.ToString());
            PairLine(40,312,278,"Объекты",estate.ToString());
            PairLine(40,345,278,"Репутация",Sign(sim.standing[Atlas.Rulers[ship.sector]]),mint);
            int room=sim.Room;
            PairLine(40,388,278,"Трюм",(sim.Capacity-room)+" / "+sim.Capacity+" м³");
            Gauge(40,412,278,1-room/(float)sim.Capacity,cyan,7);
            int row=0;
            for(int g=0;g<Goods.Count && row<4;g++)
                if(sim.cargo[g]>0)PairLine(40,447+row++*29,278,Goods.Name[g],"× "+sim.cargo[g]);
            if(row==0)Text(40,455,"Трюм пуст",16,dim);
            Btn(39,End-152,279,"Мой флот и оснащение",()=>VesselPage(sim.personalShip));
            Btn(39,End-104,279,"Сохранить",()=>game.Store());
            Btn(39,End-56,134,"Загрузить",game.Restore);
            Btn(178,End-56,140,confirmNew==1?"Подтвердить":"Новый мир",()=>
            {
                if(confirmNew==1)game.NewSession();
                else {confirmNew=1; game.Report("Начать заново? F5 сохранит текущий мир перед сменой.");}
            },false,39,confirmNew==1?bad:dim);

            float x=X+20,b=Mid-40;
            Head(x,181,"Хроника системы",b,sim.events.Count+" событий");
            string[] filter={"Все","Торги","Верфи","Жители","Совет"};
            for(int i=0;i<filter.Length;i++)
            {
                int mode=i;
                Btn(x+b/5*i,220,b/5-4,filter[i],()=>{eventsMode=mode;scroll[0]=0;},eventsMode==i,32,cyan,15);
            }
            var entries=sim.events;
            story.Clear();
            for(int i=entries.Count-1;i>=0;i--)
                if(eventsMode==0 || entries[i].kind==eventsMode)story.Add(entries[i]);
            ListArea(0,x,268,b,End-282,67,story.Count,(i,y)=>
            {
                var e=story[i]; var color=Colors[e.sector];
                Row(x,y,b,67,false,()=>
                {
                    if(e.kind==3 && e.person>=0)Profile(e.person);
                    else if(e.kind==4)Go(Page.Council);
                    else if(e.station>=0)Inspect(e.station);else OpenSector(e.sector);
                });
                Box(x+2,y+12,3,42,color);
                Text(x+17,y+18,DayTime(e.tick)+"   /   "+Names[e.sector],14,color);
                Text(x+17,y+43,e.text,16,white,Left,b-29);
            });
            float r=Right+20;
            if(pilotFile && sim.pilot!=null){PilotFile(r,317);return;}
            Head(r,181,"Мир",317,Size+" секторов");
            PairLine(r,231,317,"Жители",sim.people.Count.ToString());
            PairLine(r,262,317,"Корабли",count.ToString());
            PairLine(r,293,317,"Станции",(sim.sites.Count-works)+"   /   строится "+works);
            PairLine(r,324,317,"Верфи",yards.ToString());
            PairLine(r,355,317,"Доставки",sim.ledger.voyages.ToString("N0"),mint);
            PairLine(r,386,317,"Спущено судов",sim.ledger.launches.ToString("N0"),mint);
            if(sim.pilot!=null)Btn(r,413,317,"Пилот   ·   "+sim.pilot.name,()=>pilotFile=true,false,42,cyan);
            else Head(r,436,"Торговля",317);
            Copy(r,489,312,"Сверяй закупочные цены с ценами продавцов. На вкладке «Контракты» можно закрепить цену и объём поставки. Пока контракт не подписан, этот спрос могут закрыть другие перевозчики.",16,6,white);
            Btn(r,End-106,317,"Спрос и контракты",()=>FocusOrder(),true);
            Btn(r,End-56,317,"Станции поблизости",()=>OpenSector(ship.sector));
        }
        readonly System.Collections.Generic.List<Chronicle> story=new();

        void District()
        {
            Head(40,181,"Секторы",278,Size.ToString());
            ListArea(2,30,215,299,End-279,46,Size,(i,y)=>
            {
                Row(30,y,299,46,sector==i,()=>{sector=selected=i;scroll[0]=scroll[3]=0;},Colors[i]);
                Text(45,y+22,Code(i),14,Colors[i]);
                Text(79,y+22,Names[i],17,white,Left,164);
                if(Atlas.OnRing(i))Circle(new Vector2(253,y+22),5,cyan,10,1.8f);
                Text(314,y+22,Atlas.States[Atlas.Rulers[i]],14,dim,RightAlign);
            });
            Btn(39,End-55,278,"На карте",()=>
            {
                ship.target=Destination.For(sim.sites[sector]);
                Home();game.Map(true);
            });
            float x=X+18,b=Mid-36;
            stations.Clear();
            foreach(var s in sim.sites)if(s.sector==sector)stations.Add(s);
            Head(x,181,Names[sector],b,stations.Count+" объектов",Colors[sector]);
            Text(x+8,231,"СТАНЦИЯ",14,dim);
            Text(x+b*.5f,231,"СОСТОЯНИЕ",14,dim);
            Text(x+b-12,231,"ВЛАДЕЛЕЦ",14,dim,RightAlign);
            ListArea(0,x,249,b,End-313,48,stations.Count,(i,y)=>
            {
                var s=stations[i];
                Row(x,y,b,48,s.id==selected,()=>selected=s.id,Colors[sector]);
                Text(x+11,y+23,s.name,16,white,Left,b*.49f-11);
                Text(x+b*.5f,y+23,sim.Status(s),15,s.shortage>=0?amber:dim,Left,b*.4f-4);
                Text(x+b-11,y+23,Atlas.States[s.owner],15,s.owner==Atlas.Player?mint:white,RightAlign,59);
            });
            var current=sim.sites[selected];
            if(current.sector!=sector) current=sim.sites[sector];
            Btn(x,End-55,b*.49f,"Курс к доку",()=>Navigate(current),true);
            Btn(x+b*.51f,End-55,b*.49f,"Открыть станцию",()=>Inspect(current.id));
            float r=Right+19;
            Head(r,181,"Местные условия",317,sim.storm==sector?"Буря":sim.surge==sector?"Наплыв":"Штатно",sim.storm==sector?bad:mint);
            Copy(r,239,319,Atlas.History[sector],16,5,white);
            PairLine(r,365,317,"Риск на пути",sim.danger[sector]+" / 100",amber);
            PairLine(r,395,317,"Патруль",sim.protection[sector].ToString(),mint);
            DistrictResources(r);
            Btn(r,End-55,317,"Выбрать участок",()=>Go(Page.Build));
        }

        // Unsigned offers are a disposable view. Keep the selection by site and product while ships trade.
        readonly System.Collections.Generic.List<(int site,int good,int remaining,int rank)> book=new();
        static readonly string[] tradeFilters={"Все","Сырьё","Трюм","Мои"};
        int bookMode,bookTime=-1,bookQty,bookPosition,bookCancel=-1;
        static int OrderKey(int site,int item)=>1+site*Goods.Count+item;
        void FocusOrder(int id=-1,int item=-1,int desired=0)
        {
            Go(Page.Freight);passengerBoard=false;
            bookMode=0;bookTime=-1;bookQty=desired;bookCancel=-1;
            jobIndex=id<0?0:OrderKey(id,item);
            bookPosition=1;
        }
        void RebuildBook()
        {
            book.Clear();
            foreach(var job in sim.jobs)book.Add((job.site,job.good,job.remaining,job.until-int.MaxValue));
            if(bookMode!=3)
            foreach(var s in sim.sites)
            {
                if(s.owner==Atlas.Player || s.paused)continue;
                int distance=Atlas.Distance(ship.sector,s.sector);
                for(int g=0;g<Goods.Count;g++)
                {
                    if(s.target[g]<=0 || bookMode==1 && !Goods.Raw(g) || bookMode==2 && sim.cargo[g]<=0)continue;
                    int n=sim.MarketDemand(s,g);
                    if(n<=0 || sim.DeliveryFor(s,g)!=null)continue;
                    int rank=distance*10000+(s.shortage==g || s.Building?0:3000)+(s.kind==Site.Port?1000:0)-
                        Sim.Percent(n,s.target[g])-sim.Bid(s,g)*100/Goods.Price[g];
                    book.Add((s.id,g,n,rank));
                }
            }
            book.Sort((a,b)=>a.rank!=b.rank?a.rank.CompareTo(b.rank):OrderKey(a.site,a.good).CompareTo(OrderKey(b.site,b.good)));
            bookTime=sim.tick;
        }
        void JobsBoard()
        {
            Head(40,181,"Контракты",278,passengerBoard?"Рейсы":sim.jobs.Count+" подписано");
            Btn(34,215,140,"Поставки",()=>{passengerBoard=false;scroll[0]=0;bookTime=-1;},!passengerBoard,35);
            Btn(180,215,143,"Пассажиры",()=>OpenCharters(sim.charter-1),passengerBoard,35);
            if(passengerBoard){Passages();return;}
            for(int i=0;i<tradeFilters.Length;i++)
            {
                int mode=i;
                Btn(31+i*75,259,72,tradeFilters[i],()=>{bookMode=mode;scroll[0]=jobIndex=bookQty=0;bookTime=bookCancel=-1;},bookMode==i,32,cyan,14);
            }
            if(bookTime!=sim.tick)RebuildBook();
            int focus=-1;
            for(int i=0;i<book.Count;i++)if(OrderKey(book[i].site,book[i].good)==jobIndex){focus=i;break;}
            if(focus<0 && book.Count>0 && jobIndex==0)
            {
                focus=0;
                jobIndex=OrderKey(book[0].site,book[0].good);
                bookQty=0;
            }
            if(bookPosition!=0){scroll[0]=Mathf.Max(0,focus-1);bookPosition=0;}
            ListArea(0,30,302,299,End-315,61,book.Count,(i,y)=>
            {
                var job=book[i];var dest=sim.sites[job.site];
                int key=OrderKey(job.site,job.good);
                bool signed=sim.DeliveryFor(dest,job.good)!=null;
                Row(30,y,299,61,key==jobIndex,()=>{jobIndex=key;bookQty=0;bookCancel=-1;},signed?mint:cyan);
                Text(43,y+18,Goods.Name[job.good],16,white,Left,198);
                Text(311,y+18,"× "+job.remaining,16,signed?mint:amber,RightAlign);
                Text(43,y+42,Names[dest.sector],14,dim,Left,160);
                Text(311,y+42,signed?"Подписан":Money(sim.Bid(dest,job.good))+" / ед.",14,mint,RightAlign,126);
            });
            float x=X+22,b=Mid-44,r=Right+20;
            Head(x,181,"Условия поставки",b);
            Head(r,181,"Где получить груз",317);
            if(focus<0)
            {
                Copy(x,251,b,book.Count==0?"По этому фильтру нет открытых закупок. Станции выставляют только оплачиваемый спрос.":"Спрос закрыт или истёк срок поставки. Выбери другую строку на рынке.");
                Btn(r,231,317,"Перейти на рынок",()=>Go(Page.Market));return;
            }
            var c=book[focus];var receiver=sim.sites[c.site];
            var contract=sim.DeliveryFor(receiver,c.good);
            int maximum=contract!=null?c.remaining:Mathf.Min(c.remaining,sim.Capacity/Goods.Size[c.good]);
            int aboard=sim.cargo[c.good];
            int amount=contract!=null?c.remaining:Mathf.Clamp(bookQty>0?bookQty:aboard>0?aboard:maximum,1,maximum);
            int payment=contract?.Outstanding??sim.Total(receiver,c.good,amount,false);
            int keyNow=OrderKey(c.site,c.good);
            Text(x,244,Goods.Name[c.good],25,white,Left,b-180);
            Text(x+b,244,contract!=null?"Подписан":"Свободный спрос",16,contract!=null?mint:cyan,RightAlign,179);
            PairLine(x,289,b,"Покупатель",receiver.name);
            PairLine(x,323,b,Names[receiver.sector],sim.Status(receiver),Colors[receiver.sector]);
            PairLine(x,357,b,"На складе  /  ожидается  /  цель",receiver.Store[c.good]+"  +  "+receiver.incoming[c.good]+"  /  "+receiver.target[c.good]);
            PairLine(x,391,b,contract!=null?"К оплате за остаток":"Партия по рынку",Money(payment),mint);
            PairLine(x,425,b,contract!=null?"Сдать до":"Срок после подписания",contract!=null?DayTime(contract.until):"1 игровой день",amber);
            PairLine(x,459,b,"В трюме",aboard+" / "+amount);
            Gauge(x,480,b,aboard/(float)amount,mint);
            if(contract==null)
            {
                Text(x,523,"Партия",16,dim);
                Btn(x+b-322,503,48,"−",amount>1?()=>bookQty=amount-1:null,false,38);
                Text(x+b-220,523,amount.ToString(),20,white,Center,88);
                Btn(x+b-170,503,48,"+",amount<maximum?()=>bookQty=amount+1:null,false,38);
                Btn(x+b-115,503,115,"Макс.",()=>bookQty=maximum,false,38);
                Copy(x,564,b,"До подписания товар могут привезти другие. Контракт закрепляет цену партии и место на складе. Затраты на закупку и полёт оплачиваешь ты.",15,3);
                Btn(x,End-102,b,"Подписать    ·    × "+amount+"    /    "+Money(payment),()=>
                {
                    bool ok=sim.Sign(c.site,c.good,amount,payment);
                    Check(ok);bookTime=-1;if(ok)bookPosition=1;
                },true);
            }
            else
            {
                Copy(x,518,b,"Продай груз в доке заказчика. Оплата по согласованной цене за фактически сданные единицы. Просрочка или отказ от начатой поставки снизят репутацию.",16,4);
                Btn(x,End-102,b,bookCancel==keyNow?"Подтвердить отказ":"Отказаться от остатка",()=>
                {
                    if(bookCancel!=keyNow){bookCancel=keyNow;return;}
                    sim.ReturnOrder(contract);bookTime=bookCancel=-1;jobIndex=0;
                },false,39,bookCancel==keyNow?bad:dim);
            }
            Btn(x,End-55,b,sim.dock==c.site?"Разгрузить в доке":"Лететь к покупателю",()=>
            {
                if(sim.dock==c.site)SelectGood(c.site,c.good,amount);else Navigate(receiver);
            },contract!=null);
            int row=0;
            ship.NearbyDeposits(c.good,seams);
            foreach(var f in seams)
            {
                if(row>=3)break;
                float y=219+row++*54;
                int legs=Atlas.Distance(ship.sector,f.sector);
                Btn(r,y,317,Names[f.sector]+(legs==0?"   /   добыть здесь":"   /   добыть · "+legs+" пер."),()=>game.SetCourse(Destination.For(f)),legs==0);
            }
            if(row==0 && Goods.Raw(c.good))
            {
                ExplorationTargets(c.good);
                if(exploration.Count>0)
                {
                    var band=exploration[0];
                    Btn(r,219+row++*54,317,Names[band.sector]+"   /   разведать · N",()=>game.SetCourse(Destination.For(band)));
                }
            }
            Sources(c.good,true);
            foreach(var s in stations)
            {
                if(s.id==receiver.id || row>=7)continue;
                float y=219+row++*54;
                bool here=sim.dock==s.id;
                Row(r,y,317,52,here,()=>
                {
                    if(here)SelectGood(s.id,c.good,Mathf.Max(1,amount-aboard));else Navigate(s);
                });
                Text(r+9,y+15,s.name,15,white,Left,241);
                Text(r+9,y+36,Names[s.sector]+"   ·   "+Money(sim.Ask(s,c.good)),14,dim,Left,236);
                Text(r+309,y+24,here?"Купить":"Лететь",14,cyan,RightAlign,68);
            }
            Copy(r,End-108,316,seams.Count==0?"Нажми на поставщика для перелёта. В доке выбери товар и количество. Проверь итог за партию.":
                "Удерживай J в пределах 360 м при скорости до 50 м/с. "+EquipmentFor(c.good),15,4);
        }
    }
}
