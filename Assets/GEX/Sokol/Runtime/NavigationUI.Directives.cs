using Gex.Universe;
using UnityEngine;
using static Gex.SectorNetwork;
using Sim=Gex.Universe.World;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        static readonly int[] repeatOptions={0,1,2,3,5,10,20,50};
        static readonly int[] marginOptions={0,10,30,50,100,250,500,1000};
        static readonly int[] floorOptions={0,500,1000,2500,5000,10000,25000,50000,100000};
        static int NextSetting(int v,int[] options)=>options[(System.Array.IndexOf(options,v)+1)%options.Length];

        void OrdersPanel(TaskForce f,float x,float b,float r)
        {
            var d=draft;
            for(int i=0;i<missionTags.Length;i++)
            {
                int mode=i;
                Btn(x+(i%4)*b/4,269+(i/4)*39,b/4-5,missionTags[i],()=>
                {
                    d.mode=(Mandate)mode;pickScreen=d.Source?1:d.Buyer?2:0;
                    if(d.Source || d.Buyer)d.sector=-1;
                    if(d.mode==Mandate.Patrol)d.sector=ship.sector;
                    if(d.mode==Mandate.Patrol || d.mode==Mandate.Transit){d.good=-1;d.minMargin=0;}
                    focusSite=0;scroll[2]=0;
                },(int)d.mode==mode,34,white,15);
            }
            if(d.Source || d.Buyer)
            {
                string a=d.origin>=0?sim.sites[d.origin].name:"Выбрать отправителя";
                string z=d.target>=0?sim.sites[d.target].name:"Выбрать получателя";
                if(d.Source)Btn(x,356,d.Buyer?b*.49f:b,"А   ·   "+a,()=>{pickScreen=1;scroll[2]=0;},pickScreen==1,37,cyan,15);
                if(d.Buyer)Btn(x+(d.Source?b*.51f:0),356,d.Source?b*.49f:b,"Б   ·   "+z,()=>{pickScreen=2;scroll[2]=0;},pickScreen==2,37,cyan,15);
            }
            else Btn(x,356,b,d.sector<0?"Работа во всех секторах":Names[d.sector]+"   /   Радиус "+d.radius+" пер.",
                ()=>pickScreen=0,pickScreen==0,37,cyan,15);
            bool allowGoods=d.mode!=Mandate.Patrol && d.mode!=Mandate.Transit;
            Btn(x,405,b*.49f,d.good<0?"Любой груз":Goods.Name[d.good],allowGoods?()=>{pickScreen=3;scroll[2]=0;}:null,pickScreen==3,36,cyan,15);
            Btn(x+b*.51f,405,b*.49f,d.trips==0?"Повторять бессрочно   ›":"Рейсов   "+d.trips+"   ›",
                ()=>d.trips=NextSetting(d.trips,repeatOptions),false,36,white,15);
            for(int i=0;i<Sim.Policies.Length;i++)
            {
                int at=i;
                Btn(x+i*b/4,456,b/4-5,Sim.Policies[i],()=>d.policy=(Conduct)at,(int)d.policy==i,35,cyan,15);
            }
            bool trading=allowGoods && d.mode!=Mandate.Survey;
            Btn(x,503,b*.49f,"Мин. доход   "+Money(d.minMargin)+"  ›",trading?()=>d.minMargin=NextSetting(d.minMargin,marginOptions):null,false,36,dim,15);
            Btn(x+b*.51f,503,b*.49f,"Остаток   "+Money(d.cashFloor)+"   ›",trading?()=>d.cashFloor=NextSetting(d.cashFloor,floorOptions):null,false,36,dim,15);
            int work=0,guards=0;
            foreach(var v in sim.ActiveShips)if(v.group==f.id && v.captain>=0 && sim.Capable(v,d))
            {
                if(v.Plan.duty==Duty.Escort && d.mode!=Mandate.Patrol && d.mode!=Mandate.Survey)guards++;
                else work++;
            }
            string hint=work+" исполн.   /   "+guards+" охр.";
            bool queued=f.orders.Count>0 && f.orders[f.orders.Count-1].trips==0;
            Text(x,573,hint,15,work==0?amber:mint);
            Text(x+b,573,"В очереди   "+f.orders.Count+" / 8",15,dim,RightAlign);
            string explanation=d.policy==Conduct.Guarded?"Охрана выдвинется к погрузке. При недоступном эскорте капитан выберет осторожный маршрут.":
                d.mode==Mandate.Shuttle?"Линия работает при реальном спросе. Чужие грузы должны покрывать закупку и расходы.":
                d.mode==Mandate.Supply?"Грузовые корабли доставляют материалы, шахтёры добывают нужное сырьё. Строитель займётся сборкой.":
                "Командир координирует маршруты. При смене приказа капитаны закончат взятые обязательства.";
            Copy(x,611,b,queued?explanation+" Для очереди укажи число рейсов.":explanation,15,3);
            bool valid=sim.ValidDirective(d);
            void Send(bool append)
            {
                bool ok=sim.Command(f.id,d,append);Check(ok);
                if(ok)Team(f.id,2);
            }
            Btn(x,End-57,b*.49f,f.orders.Count>0?"Заменить очередь":"Начать работу",valid?()=>Send(false):null,true);
            Btn(x+b*.51f,End-57,b*.49f,queued?"Последний приказ бессрочный":"Добавить в очередь",valid && !queued && f.orders.Count<8?()=>Send(true):null,false,39,cyan,15);
            OrdersSelection(d,r);
        }

        void OrdersSelection(Directive d,float r)
        {
            if(pickScreen==3)
            {
                Head(r,181,"Выбор груза",317);
                Btn(r,218,317,"Любой груз",()=>d.good=-1,d.good<0,34);
                products.Clear();
                for(int g=0;g<Goods.Count;g++)
                {
                    if(d.mode==Mandate.Survey && !Goods.Raw(g))continue;
                    if(d.Buyer && d.target>=0 && sim.sites[d.target].target[g]<=0)continue;
                    products.Add(g);
                }
                ListArea(2,r,264,317,End-279,39,products.Count,(i,y)=>
                {
                    int g=products[i];
                    Row(r,y,317,39,d.good==g,()=>d.good=g);
                    Text(r+10,y+19,Goods.Name[g],16,white,Left,222);
                    Text(r+308,y+19,sim.ticker[g]+" кр.",15,dim,RightAlign,76);
                });
                return;
            }
            if(pickScreen==1 || pickScreen==2)
            {
                bool source=pickScreen==1;
                Head(r,181,source?"А   ·   Отправитель":"Б   ·   Получатель",317);
                Btn(r,218,154,"Мои",()=>{focusSite=0;scroll[2]=0;},focusSite==0,35);
                Btn(r+159,218,158,"Все станции",()=>{focusSite=1;scroll[2]=0;},focusSite!=0,35);
                stations.Clear();
                foreach(var s in sim.sites)
                {
                    if(focusSite==0 && s.owner!=Atlas.Player || source && s.Project)continue;
                    if(d.good>=0 && s.target[d.good]<=0)continue;
                    stations.Add(s);
                }
                if(stations.Count==0)
                    Copy(r,348,317,"Выбери «Все станции» или измени фильтр груза. Строящийся объект может принимать материалы.",16,5);
                ListArea(2,r,265,317,End-282,54,stations.Count,(i,y)=>
                {
                    var s=stations[i];
                    Row(r,y,317,54,s.id==(source?d.origin:d.target),()=>
                    {
                        if(source)d.origin=s.id;else d.target=s.id;
                    });
                    Text(r+8,y+16,s.name,16,white,Left,302);
                    int n=d.good<0?0:source?sim.Supply(s,d.good):sim.MarketDemand(s,d.good);
                    string suffix=d.good<0?sim.Status(s):(source?"Запас   ":"Спрос   ")+n;
                    Text(r+8,y+38,Names[s.sector]+"   /   "+suffix,14,n>0?mint:dim,Left,302);
                });
                return;
            }
            Head(r,181,"Район работы",317);
            Sectors(r,222,317,i=>d.sector=i,d.sector);
            if(d.mode!=Mandate.Patrol)Btn(r,385,317,"Все секторы",()=>d.sector=-1,d.sector<0,36);
            Text(r,457,"РАДИУС   /   ПЕРЕХОДЫ",14,dim);
            for(int i=0;i<=4;i++)
            {
                int radius=i;
                Btn(r+64*i,481,60,i.ToString(),d.sector<0?null:()=>d.radius=radius,d.radius==i,36);
            }
            Copy(r,566,317,"Район ограничивает пункт назначения, патруль и разведку. За сырьём и товаром капитан может выйти дальше.",16,5,white);
        }
    }
}
