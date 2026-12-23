using UnityEngine;
using Gex.Universe;
using static Gex.SectorNetwork;
using Sim=Gex.Universe.World;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        void Academy()
        {
            clicks.Clear(); wheels.Clear();
            var d=game.draftPilot;
            int home=Atlas.Capitals[d.academy];
            var accent=Color.Lerp(Factions[d.academy],white,.19f);
            float left=42, panel=550;
            Box(0,0,panel,h,new Color32(6,15,27,251));
            Box(panel,0,2,h,Fade(accent,.65f));
            Emblem(68,49,accent);
            Text(112,40,"ПЕРЕСЕЧЕНИЕ",21,white);
            Text(112,65,"ЛЁТНАЯ АКАДЕМИЯ    /    "+Atlas.States[d.academy],14,accent);
            if(game.enrolling && game.canCancel)Btn(366,31,144,"Esc   Отмена",game.CancelEnrollment,false,39,dim);
            else Text(506,51,"GEX",18,dim,RightAlign);
            Box(left,90,panel-left*2,1,faint);
            if(game.enrolling)Registration(d,left,accent);
            else Graduation(d,left,accent);

            float x=panel+28;
            Box(x,24,Mathf.Min(519,w-x-94),81,Fade(ink,.92f));
            Box(x,24,3,81,accent);
            Text(x+19,48,"СТОЛИЦА   /   "+Names[home].ToUpperInvariant()+"    •    АНГАР  07",15,accent);
            Text(x+18,79,"Город «"+Atlas.Harbors[home]+"»",23,white);
            Btn(w-155,h-179,51,"‹",()=>game.TurnShip(-1),false,44,white,25);
            Btn(w-99,h-179,51,"›",()=>game.TurnShip(1),false,44,white,25);
            Box(x,h-121,w-x-32,92,Fade(ink,.94f));Box(x,h-121,4,92,amber);
            Text(x+20,h-91,"Сокол    /    S",23,white);
            Text(x+20,h-56,"Подарок отца",16,amber);
            float stripe=(w-x-252)/4;
            void Fact(int i,string title,string value,Color color)
            {
                float fx=x+199+stripe*i;
                Box(fx-13,h-105,1,63,faint);
                Text(fx,h-92,title,14,dim,Left,stripe-14);
                Text(fx,h-59,value,19,color,Left,stripe-12);
            }
            Fact(0,"ДВИГАТЕЛИ","1 / 2",white);
            Fact(1,"ПУШКИ","1 / 2",white);
            Fact(2,"ЩИТ","Нет",amber);
            Fact(3,"ТРЮМ","32 м³",white);
            if(game.feedbackUntil>Time.unscaledTime && !game.capturing && !string.IsNullOrEmpty(game.feedback))
            {
                Box(x,h-175,w-x-176,38,ink);
                Text(x+12,h-156,game.feedback,15,amber,Left,w-x-210);
            }
        }

        void Registration(Pilot d,float x,Color accent)
        {
            Text(x,127,"Личное дело",31,white);
            Text(x+466,128,"01   /   ВЫПУСК",14,dim,RightAlign);
            for(int i=0;i<Atlas.Species.Length;i++)
            {
                int id=i;
                Btn(x+i*118,161,112,Atlas.Species[i],()=>game.Species(id),d.race==i,40,accent);
            }
            Headshot(d.portrait,x,224,142,accent);
            Btn(x,371,68,"‹",()=>game.TurnPortrait(-1),false,33,white,22);
            Btn(x+73,371,69,"›",()=>game.TurnPortrait(1),false,33,white,22);
            void Input(int field,float y,string title,string value)
            {
                float start=x+166;
                bool active=field==game.entryField;
                Text(start,y,title,15,active?accent:dim);
                Text(start+300,y,value.Length+" / "+Pilot.Limit,13,dim,RightAlign);
                bool hot=Hit(start,y+21,245,48,()=>game.BeginIdentity(field));
                Box(start,y+21,245,48,hot || active?faint:tint);
                Box(start,y+67,245,2,active?accent:Pilot.ValidName(value)?faint:bad);
                string display=value;
                if(active)
                {
                    while(display.Length>1 && Measure(display,17)>201)display=display.Substring(1);
                    display+=Mathf.Repeat(Time.unscaledTime,1)<.58f?"|":"";
                }
                Text(start+11,y+45,display.Length==0?(field==1?"Введи имя":"Введи название"):display,17,white,Left,222);
                Btn(start+249,y+21,51,"Ещё",()=>game.Suggest(field),false,48,accent,14);
            }
            Input(1,234,"Имя пилота",d.name);
            Input(2,326,"Своя компания",d.company);
            Text(x,438,"Где ты учился?",21,white);
            Text(x+466,438,"СТАРТОВЫЙ ГОРОД",14,dim,RightAlign);
            for(int i=0;i<Atlas.Nations;i++)
            {
                int id=i;
                float px=x+(i%2)*236,py=466+i/2*46;
                bool on=i==d.academy;
                bool hot=Hit(px,py,230,41,()=>game.Origin(id));
                Box(px,py,230,41,Color.Lerp(tint,Factions[i],on?.25f:hot?.14f:0));
                Box(px,py,on?4:2,41,Factions[i]);
                Text(px+14,py+20,Atlas.States[i],15,Color.Lerp(Factions[i],white,.33f),Left,55);
                Text(px+69,py+20,Atlas.Harbors[Atlas.Capitals[i]],16,white,Left,157);
            }
            Text(x,626,Atlas.NationsLong[d.academy],18,accent,Left,468);
            Copy(x,657,467,"Академия определит место старта. Твоя компания независима. Отношения со всеми странами нейтральные.",16,3,dim);
            Btn(x,h-87,466,"Получить лицензию   /   Enter",d.Valid?game.Graduate:null,true,55,accent,19);
        }

        void Graduation(Pilot d,float x,Color accent)
        {
            Text(x,129,d.departed?"Домашний ангар":"Лицензия получена",29,white);
            Headshot(d.portrait,x,169,112,accent);
            Text(x+131,183,d.name,22,white,Left,333);
            Text(x+131,217,"«"+d.company+"»",18,accent,Left,335);
            Text(x+131,252,Atlas.Species[d.race]+"    /    Независимый пилот",15,dim,Left,334);
            PairLine(x,313,466,"Баланс компании",Money(sim.Cash),mint);
            Box(x,339,466,1,faint);
            var parent=sim.people[d.father];
            Headshot(parent.portrait,x,363,66,amber);
            Text(x+81,378,"ОТЕЦ    /    ЛИЧНОЕ СООБЩЕНИЕ",13,amber);
            Text(x+81,406,parent.name,18,white,Left,238);
            Btn(x+326,376,140,"Профиль",()=>{game.CityDesk();Profile(d.father);},false,39,amber);
            Copy(x,465,457,"«Помнишь свой первый полёт со мной? Теперь „Сокол“ твой. Один движок я перебрал, второй придётся купить. И щит поставь, как заработаешь. С выпуском!»",18,6,white);
            var first=sim.jobs.Find(c=>sim.sites[c.site].sector==ship.sector && c.quantity==8 && Goods.Raw(c.good));
            if(!d.departed && first!=null)
            {
                Text(x,619,"Первый заработок   /   по желанию",15,dim);
                Btn(x,643,466,"Заявка   ·   "+Goods.Name[first.good]+" × 8     +"+Money(first.bonus),()=>
                {
                    game.CityDesk();Go(Page.Freight);passengerBoard=false;
                    jobIndex=sim.jobs.IndexOf(first);
                },false,43,amber,17);
            }
            else Btn(x,643,466,"Моя компания",()=>{game.CityDesk();Go(Page.Overview);});
            Btn(x,h-87,176,"B   В город",game.CityDesk,false,55,white,17);
            Btn(x+183,h-87,283,"E    Вылететь",game.LeaveCity,true,55,accent,19);
        }

        void PilotFile(float x,float width)
        {
            var d=sim.pilot;
            var father=sim.people[d.father];
            var city=sim.sites[d.graduationCity];
            Head(x,181,"Лицензия",width,"Частная",mint);
            Headshot(d.portrait,x,222,89,cyan);
            Text(x+106,240,d.name,18,white,Left,width-109);
            Text(x+106,273,Atlas.Species[d.race],16,dim,Left,width-109);
            Text(x,345,"«"+d.company+"»",18,mint,Left,width);
            Text(x,377,"Независимая компания",15,dim);
            Head(x,421,"Академия",width,Atlas.States[d.academy]);
            Text(x,476,city.name,18,white,Left,width);
            Text(x,503,Names[city.sector],16,Colors[city.sector]);
            Btn(x,530,width,"Отец   ·   "+father.name,()=>Profile(father.id),false,38,amber,15);
            Btn(x,575,width,sim.dock==city.id && game.IsSokol?"В ангар академии":"К месту выпуска",()=>
            {
                if(sim.dock==city.id && game.IsSokol)game.ShowBay();
                else Navigate(city);
            },false,38);
            Btn(x,End-106,width,"Мировая сводка",()=>pilotFile=false);
            Btn(x,End-56,width,"Моя компания",()=>VesselPage(sim.personalShip),true);
        }
        bool pilotFile;
    }
}
