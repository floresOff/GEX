using System;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        public Vessel Leader(Vessel v)=>v.escorted>0?ships[v.escorted-1]:v;
        public static float LaneEntry(int district,Place point,int sign)=>RoutePlanner.BoardingPoint(district,point,sign);
        public string RouteName(Vessel v)
        {
            if(v.escorted!=0)return "Охрана рейса";
            if(v.wing!=0 && !v.formed)return "Сбор конвоя";
            if(v.campaign>0 || v.task==Activity.Service || v.task==Activity.Decommission)return Tasks[(int)v.task];
            if(v.formed)return "В конвое";
            if(!v.route.Active)return Tasks[(int)v.task];
            return v.route.style switch
            {
                TravelStyle.Risk=>"Рискованный путь",TravelStyle.Careful=>"Безопасный обход",
                TravelStyle.Economy=>"Экономия энергии",TravelStyle.Express=>"По кольцу",_=>"Прямой маршрут"
            };
        }
        public string RouteLine(Vessel v)
        {
            var leader=Leader(v);
            var leg=leader.route;
            string line=Atlas.Names[leader.sector];
            if(!leg.Active)return line;
            for(int i=leg.cursor+1;i<leg.path.Length;i++)
                line+=((leg.lanes&(1<<(i-1)))!=0?" ⇒ ":" → ")+Atlas.Names[leg.path[i]];
            return line;
        }
        // Explanations use the route the ship actually accepted, including the comparison
        // leg recorded at dispatch. No second route search and no random narrative.
        public string Decision(Vessel v)
        {
            if(!v.Active)return "Корабль выведен из состава флота.";
            if(v.id==personalShip)return "Курс задаёт пилот.";
            if(v.captain<0)return "В ожидании капитана.";
            if(v.owner==Player && v.task==Activity.Idle && !string.IsNullOrEmpty(v.rationale))return v.rationale;
            if(v.task==Activity.Decommission)return "Ресурс корпуса исчерпан. Действующих судов этой роли достаточно. Пригодные модули пополнят склад.";
            if(v.task==Activity.Service)
            {
                int g=ServicePart(v);
                return (g<0?"Повреждён корпус":"Нужна замена · "+Name[g])+". Экипаж проверит наличие деталей и цену в доке.";
            }
            if(v.escorted>0)return "Прикрывает "+Leader(v).CallSign+". При смене сектора проверяет, свободен ли выход для обоих кораблей.";
            if(v.wing!=0)
            {
                var guard=ships[v.wing-1];
                return (v.formed?"Идёт с прикрытием ":"Ждёт охрану ")+guard.CallSign+
                    (guard.owner!=v.owner?" по союзному договору.":".")+
                    " Патруль снижает риск нападения. От магнитной бури он не защищает.";
            }
            if(v.raid>0)return OperationName(v);
            if(v.campaign>0)
            {
                var w=wars[v.campaign-1];
                return (v.owner==w.attacker?w.Name:"Оборона сектора")+" · "+Atlas.Names[w.sector]+". База снабжения · "+
                    Atlas.Names[sites[w.Depot(v.owner)].sector]+".";
            }
            if(v.task==Activity.Refuel)return v.Plan.Electric?"Ищет зарядную станцию с запасом энергоячеек.":"Пополняет бак на ближайшей доступной заправке.";
            if(v.task==Activity.Returning)return v.rendezvous>0?"Выполняет приказ о возврате в док.":"Возвращается в порт.";
            var route=v.route;
            if(!route.Active)
            {
                if(v.task==Activity.Scout)return "Обследует пояс для своей компании.";
                if(v.task==Activity.Patrol)return "Проверяет переходы сектора. После обхода снижается риск нападения.";
                if(v.task==Activity.Extract)return "Извлекает сырьё для "+sites[v.goal].name+". Объём уже зарезервирован.";
                if(v.task==Activity.Deliver)return "Везёт груз по согласованной цене. Станция уже ждёт поставку.";
                if(v.task==Activity.Ferry)return "Доставляет пассажира в новый город.";
                if(v.task==Activity.Standby || v.hold)return "Ожидает приказа.";
                return "Текущая задача · "+Tasks[(int)v.task].ToLowerInvariant()+".";
            }
            int extra=Math.Max(0,route.seconds-route.fastest);
            var p=people[v.captain];
            string why=route.style switch
            {
                TravelStyle.Careful=>"Снизил суммарный риск. На быстром пути самый опасный участок — "+Atlas.Names[route.bypassed]+
                    (extra>0?". Обход дольше на "+extra+" с.":"."),
                TravelStyle.Risk=>"Выбрал путь через "+Atlas.Names[route.hotSpot]+". Смелость "+p.courage+
                    "/100, усталость "+p.fatigue+"/100.",
                TravelStyle.Economy=>"Предпочёл меньший расход. Время в пути увеличилось, запас хода важнее.",
                TravelStyle.Express=>"Использует Великое кольцо. Маршрут учитывает время подхода к полосе и выход к цели.",
                _=>"Прямой рейс через врата с учётом риска, расхода энергии и скорости."
            };
            return why;
        }
    }
}
