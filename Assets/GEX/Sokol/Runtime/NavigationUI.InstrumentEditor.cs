using UnityEngine;
using Gex.Universe;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        readonly CockpitProfile[] drafts=new CockpitProfile[Dashboard.Layouts.Length];
        static readonly string[] ContactFilter={"Все объекты","Только станции","Только корабли"};
        static readonly string[] Instructions={
            "Скорость, бак и шкала форсажа. Нажми на дисплей для переключения стабилизации.",
            "Нажми на метку для выбора цели или на пустую область для карты. Колесо меняет дальность.",
            "Объём груза и главный товар в трюме. Нажми, чтобы открыть инвентарь и оснащение.",
            "Расстояние до следующей точки. Нажми для включения или отключения автопилота.",
            "Ближайшие корабли в полёте. Нажми на строку для выбора корабля в качестве цели.",
            "Нажми на строку, чтобы отдельно включить или отключить пушки, двигатели либо щиты.",
            "Пассажир или текущая поставка. Нажми, чтобы открыть условия и проложить маршрут.",
            "Текущая цена и график по сети. Колесо меняет товар. Нажми для поиска предложений.",
            "Запас форсажа. Удерживай левую кнопку на индикаторе, чтобы ускориться.",
            "Целостность корпуса. Нажми, чтобы проверить состояние своего корабля.",
            "Риск в секторе с учётом патрулей. Нажми, чтобы открыть сводку сектора.",
            "Местное время, сектор и доступные деньги. Нажми, чтобы открыть обзор.",
            "Боковая и вертикальная скорость относительно носа корабля. Нажми для смены режима стабилизации.",
            "Колесо выбирает местную жилу. Нажми для перелёта, повтори у месторождения для добычи.",
            "Состояние оборудования. Нажми для включения или отключения генераторов щита.",
            "Топливо или заряд батареи и расчётная дальность. Нажми для поиска подходящей станции.",
            "Экран погашен. Нажми на него в кабине, чтобы вернуть прибор."
        };

        public void ResetInstruments()
        {
            clicks.Clear();wheels.Clear();
            System.Array.Clear(drafts,0,drafts.Length);
        }
        void PickLayout(int layout)
        {
            var profile=game.draft;
            if(profile.layout==layout)return;
            drafts[profile.layout]=profile.Copy();
            var active=drafts[layout];
            if(active!=null)
            {
                profile.layout=layout;
                profile.screens=(ScreenSetup[])active.screens.Clone();
            }
            else profile.SetLayout(layout);
            game.screenIndex=Mathf.Min(game.screenIndex,profile.screens.Length-1);
        }

        void PanelEditor()
        {
            clicks.Clear();wheels.Clear();
            var profile=game.draft;
            var rack=profile.Rack;
            int k=game.screenIndex;
            var selection=rack.slots[k];
            var instrument=profile.screens[k];
            var hue=phosphors[instrument.tint];
            float x=(w-1380)/2,y=93+Mathf.Min(28,(h-810)*.1f);
            float center=x+452,right=x+941;
            Box(0,0,w,78,paper);
            Text(88,39,"ПРИБОРЫ",24,white,Left,165);
            Text(259,39,sim.Flagship.Serial+"   /   "+game.CraftName,18,cyan,Left,w-954);
            Text(w-635,39,"ПАУЗА",14,dim,Center,82);
            Btn(w-578,18,177,"Заводские",()=>
            {
                var defaults=CockpitProfile.Default(sim.Flagship);
                ResetInstruments();
                profile.layout=defaults.layout;profile.screens=defaults.screens;
                profile.hideRepeaters=false;game.screenIndex=0;
            },false,42,amber);
            Btn(w-392,18,172,"Esc   Отмена",()=>game.FinishPanel(false),false,42,white);
            Btn(w-211,18,186,"Применить",()=>game.FinishPanel(true),true,42);
            Box(0,78,w,y+344,Fade(ink,.52f));
            Box(x,y,435,418,paper);
            Box(center,y,472,418,paper);
            Box(right,y,439,418,paper);
            Head(x+19,y+30,"Раскладка",397,Dashboard.Layouts.Length+" схем");
            for(int i=0;i<Dashboard.Layouts.Length;i++)
            {
                int n=i;
                var scheme=Dashboard.Layouts[n];
                float left=x+16+i%2*204,top=y+67+(i/2)*85;
                bool chosen=n==profile.layout;
                bool over=Hit(left,top,197,78,()=>PickLayout(n));
                Box(left,top,197,78,chosen?Color.Lerp(tint,cyan,.14f):over?faint:tint);
                if(chosen)Box(left,top,3,78,cyan);
                foreach(var pane in scheme.slots)
                {
                    var r=pane.face;
                    float a=left+99+r.x*108,b=top+26+r.y*108;
                    Box(a,b,r.width*108,r.height*108,chosen?cyan:dim);
                    Box(a+1.7f,b+1.7f,r.width*108-3.4f,r.height*108-3.4f,chosen?new Color32(15,86,111,255):paper);
                }
                Text(left+98,top+59,scheme.name,16,chosen?cyan:white,Center,190);
            }

            float cx=center+18;
            Head(cx,y+30,"Экран "+(k+1),436,selection.Format,hue);
            float unit=442f/rack.slots.Length;
            for(int j=0;j<rack.slots.Length;j++)
            {
                int id=j;
                Btn(cx+unit*j,y+66,unit-6,(j+1).ToString(),()=>game.screenIndex=id,j==k,38,phosphors[profile.screens[j].tint]);
            }
            Text(cx,y+139,instrument.widget==Readout.Fuel && sim.Flagship.Plan.Electric?"Заряд":Dashboard.Widgets[(int)instrument.widget],23,hue,Left,427);
            Copy(cx,y+175,434,selection.Slim && instrument.widget!=Readout.Blank?
                "Шкала в процентах. "+Hint(instrument):Instructions[(int)instrument.widget],16,3,white);

            void Cycle(float top,string label,string value,System.Action<int> shift)
            {
                Text(cx,top+18,label,15,dim,Left,126);
                Btn(cx+127,top,37,"‹",()=>shift(-1),false,35,hue,20);
                Text(cx+280,top+18,value,16,white,Center,211);
                Btn(cx+397,top,39,"›",()=>shift(1),false,35,hue,20);
            }
            if(instrument.widget==Readout.Radar)
            {
                Cycle(y+237,"Радиус",Distance(Dashboard.Ranges[instrument.range]),d=>
                    profile.screens[k].range=(instrument.range+d+Dashboard.Ranges.Length)%Dashboard.Ranges.Length);
                Cycle(y+279,"Контакты",ContactFilter[instrument.contacts],d=>
                    profile.screens[k].contacts=(instrument.contacts+d+3)%3);
                Btn(cx,y+321,436,instrument.north?"Ориентация   /   север вверху":"Ориентация   /   нос вверху",
                    ()=>profile.screens[k].north=!instrument.north,false,33,hue,15);
            }
            else
            {
                if(instrument.widget==Readout.Market)
                    Cycle(y+245,"Товар",Goods.Name[instrument.product],d=>
                        profile.screens[k].product=(instrument.product+d+Goods.Count)%Goods.Count);
                else if(instrument.widget==Readout.Deposit)
                {
                    var local=LocalDeposit(instrument.product);
                    Cycle(y+245,"В секторе",local==null?"—":Goods.Name[local.good],d=>
                        profile.screens[k].product=NextSeam(instrument.product,d));
                }
                else
                {
                    Text(cx,y+265,"ПОДСКАЗКА",14,dim);
                    Text(cx+434,y+265,"ПКМ на экране в кресле",16,white,RightAlign,275);
                }
                Btn(cx,y+304,436,profile.hideRepeaters?"Угловые индикаторы   /   скрыты":"Угловые индикаторы   /   видны",
                    ()=>profile.hideRepeaters=!profile.hideRepeaters,false,44,hue,15);
            }

            Text(cx,y+384,"Подсветка",16,dim,Left,120);
            for(int i=0;i<phosphors.Length;i++)
            {
                int id=i;
                float px=cx+127+i*63;
                bool over=Hit(px,y+365,56,37,()=>profile.screens[k].tint=id);
                Box(px,y+365,56,37,id==instrument.tint?white:over?dim:tint);
                Box(px+3,y+368,50,31,paper);
                Box(px+7,y+372,42,23,phosphors[i]);
            }
            Head(right+18,y+30,"Виджет",402,selection.Slim?"Шкалы":"Все");
            for(int i=0;i<Dashboard.Widgets.Length;i++)
            {
                Readout widget=(Readout)i;
                bool ok=selection.Accepts(widget);
                Btn(right+17+(i%2)*206,y+64+i/2*38,198,widget==Readout.Fuel && sim.Flagship.Plan.Electric?"Заряд":Dashboard.Widgets[i],
                    !ok?null:()=>profile.screens[k].widget=widget,widget==instrument.widget,34,hue,16);
            }

            var slots=rack.slots;
            for(int i=0;i<slots.Length;i++)
            {
                int id=i;
                var r=slots[id].face;
                Vector2 ProjectDisplay(float a,float b)
                {
                    var local=CockpitGlass.Centre+new Vector3(a,-b,0);
                    var vp=game.View.WorldToViewportPoint(game.ship.transform.TransformPoint(local));
                    return new Vector2(vp.x*w,(1-vp.y)*h);
                }
                var min=ProjectDisplay(r.xMin,r.yMin);var max=ProjectDisplay(r.xMax,r.yMax);
                Hit(min.x-3,min.y-3,max.x-min.x+6,max.y-min.y+6,()=>game.screenIndex=id);
            }
            float guide=Mathf.Lerp(y+418,h,.16f);
            Box(w/2-312,guide-17,624,34,Fade(ink,.94f));
            Text(w/2,guide,"Нажми на дисплей в кабине    /    Tab   Далее    /    1–"+rack.slots.Length+"   Выбор экрана",15,white,Center,614);
        }
    }
}
