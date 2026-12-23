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
            else Head(r,436,"Первая поставка",317);
            Copy(r,489,312,"Выбери заявку и нажми «Принять». На экране заявки проложи курс к источнику. В доке купи товар, затем доставь его заказчику. Для руды держи J возле жилы.",16,6,white);
            Btn(r,End-106,317,"Открыть заявки",()=>Go(Page.Freight),true);
            Btn(r,End-56,317,"Станции поблизости",()=>OpenSector(ship.sector));
        }
        readonly System.Collections.Generic.List<Chronicle> story=new();

        void District()
        {
            Head(40,181,"Секторы",278,Size.ToString());
            ListArea(2,30,215,299,End-279,46,Size,(i,y)=>
            {
                Row(30,y,299,46,sector==i,()=>{sector=selected=i;scroll[0]=0;},Colors[i]);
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
            Head(r,445,"Месторождения",317);
            int row=0;
            foreach(var f in sim.fields)
            {
                if(f.sector!=sector)continue;
                float y=472+row++*45;
                Text(r,y+14,f.good==Goods.Oil?"Нефть":Goods.Name[f.good],16,white,Left,112);
                Text(r+179,y+14,(f.reserve-f.claimed).ToString("N0"),15,dim,RightAlign);
                Gauge(r,y+31,181,(float)f.reserve/f.capacity,Colors[sector]);
                Btn(r+195,y,122,"Лететь",()=>game.SetCourse(Destination.For(f)),false,38);
            }
            Btn(r,End-55,317,"Выбрать участок",()=>Go(Page.Build));
        }

        void JobsBoard()
        {
            Head(40,181,"Заявки",278,passengerBoard?"Рейсы":sim.jobs.Count+" груз.");
            Btn(34,215,140,"Грузы",()=>{passengerBoard=false;scroll[0]=0;},!passengerBoard,35);
            Btn(180,215,143,"Пассажиры",()=>OpenCharters(sim.charter-1),passengerBoard,35);
            if(passengerBoard){Passages();return;}
            ListArea(0,30,260,299,End-275,64,sim.jobs.Count,(i,y)=>
            {
                var job=sim.jobs[i]; var dest=sim.sites[job.site];
                Row(30,y,299,64,i==jobIndex,()=>jobIndex=i,job.taken?mint:cyan);
                Text(43,y+19,Goods.Name[job.good],16,white,Left,191);
                Text(313,y+19,"× "+job.remaining,16,job.taken?mint:amber,RightAlign);
                Text(43,y+43,Names[dest.sector],14,dim);
                Text(313,y+43,job.taken?"Взято":Money(job.bonus),14,mint,RightAlign);
            });
            float x=X+22,b=Mid-44,r=Right+20;
            Head(x,181,"Условия поставки",b);
            Head(r,181,"Где получить груз",317);
            if(sim.jobs.Count==0)
            {
                Copy(x,251,b,"Сейчас нет открытых заявок. Они появляются при нехватке материалов на производстве и в городах.");
                Btn(r,231,317,"Перейти на рынок",()=>Go(Page.Market));return;
            }
            jobIndex=Mathf.Clamp(jobIndex,0,sim.jobs.Count-1);
            var c=sim.jobs[jobIndex]; var receiver=sim.sites[c.site];
            Text(x,257,Goods.Name[c.good]+"   × "+c.remaining,27,white,Left,b);
            PairLine(x,313,b,"Заказчик",receiver.name);
            PairLine(x,351,b,"Сектор назначения",Names[receiver.sector],Colors[receiver.sector]);
            PairLine(x,389,b,"Цена за единицу сейчас",Money(sim.Bid(receiver,c.good)));
            PairLine(x,427,b,"Бонус при закрытии",Money(c.bonus),mint);
            PairLine(x,465,b,"Срок",DayTime(c.until),amber);
            PairLine(x,503,b,"В трюме",sim.cargo[c.good]+" / "+c.remaining);
            Gauge(x,533,b,sim.cargo[c.good]/(float)c.remaining,mint);
            Copy(x,572,b,"Сдай товар через «Продать» в доке заказчика. Оплата по местной цене, премия за всю партию. За срыв срока снижается репутация.",16,3);
            Btn(x,End-102,b,c.taken?"Заявка принята":"Принять заявку",c.taken?null:()=>Check(sim.Accept(c)),!c.taken);
            Btn(x,End-55,b,sim.dock==c.site?"Разгрузить в доке":"Лететь к заказчику",()=>
            {
                if(sim.dock==c.site){Inspect(c.site);good=c.good;qty=c.remaining;}else Navigate(receiver);
            },c.taken);
            int row=0;
            ship.NearbyDeposits(c.good,seams);
            foreach(var f in seams)
            {
                if(row>=3)break;
                float y=219+row++*54;
                int legs=Atlas.Distance(ship.sector,f.sector);
                Btn(r,y,317,Names[f.sector]+(legs==0?"   /   добыть здесь":"   /   добыть · "+legs+" пер."),()=>game.SetCourse(Destination.For(f)),legs==0);
            }
            Sources(c.good,true);
            foreach(var s in stations)
            {
                if(s.id==receiver.id || row>=7)continue;
                float y=219+row++*54;
                bool here=sim.dock==s.id;
                Row(r,y,317,52,here,()=>
                {
                    if(here){Inspect(s.id);good=c.good;qty=c.remaining;}else Navigate(s);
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
