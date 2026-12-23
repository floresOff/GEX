using System.Collections.Generic;
using UnityEngine;
using Gex.Universe;
using static Gex.SectorNetwork;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        readonly List<Destination>[] routes=new List<Destination>[Size];
        int offset,sectorOffset,localVersion=-1,layer,resourceVersion=-1;
        Gex.Universe.World atlasWorld;
        const int VisibleSectors=8;
        int SeenSector=-1;
        public void FocusList(int s)
        {
            SeenSector=s;
            if(s<sectorOffset || s>=sectorOffset+VisibleSectors)
                sectorOffset=Mathf.Clamp(s-VisibleSectors/2,0,Size-VisibleSectors);
        }
        void ScrollSectors(int amount)=>sectorOffset=Mathf.Clamp(sectorOffset+amount,0,Size-VisibleSectors);
        bool OverviewChart=>zoom<1.85f;
        void CenterOn(int index,float level)
        {
            pan=Vector2.zero; zoom=level;
            pan=origin-Project(Hex[index]);
        }
        int UnderCursor()
        {
            for(int i=0;i<Size;i++)
            {
                var off=Inverse(mouse)-Hex[i];
                if(Mathf.Abs(off.y)<=.866026f && Mathf.Abs(off.x)+Mathf.Abs(off.y)*.57735f<=1)return i;
            }
            return -1;
        }
        int Rows=>Mathf.Max(4,(int)((h-653)/32));
        const int ObjectTop=412;

        List<Destination> Local(int sector)
        {
            if(atlasWorld!=game.world || resourceVersion!=game.world.chartRevision || localVersion!=game.world.sites.Count)
            {
                for(int s=0;s<Size;s++)
                {
                    var items=routes[s]??=new List<Destination>();
                    items.Clear();
                    items.Add(Destination.For(game.world.sites[s]));
                    foreach(var d in game.world.Deposits(s))if(d.Known(Atlas.Player))items.Add(Destination.For(d));
                    foreach(var band in game.world.bands)if(band.sector==s)items.Add(Destination.For(band));
                    foreach(var probe in game.world.beacons)if(probe.sector==s)items.Add(Destination.For(probe));
                    for(int i=0;i<Atlas.Links[s].Length;i++)items.Add(Destination.GateAt(s,i));
                    foreach(var site in game.world.sites)
                        if(site.sector==s && site.id>=Size) items.Add(Destination.For(site));
                }
                atlasWorld=game.world;resourceVersion=game.world.chartRevision;
                localVersion=game.world.sites.Count;
            }
            return routes[sector];
        }
        static bool Same(Destination a,Destination b)=>a.sector==b.sector && a.kind==b.kind &&
            (a.kind==Landmark.Port || a.id==b.id);
        public Destination NextLocal()
        {
            var list=Local(ship.sector);
            for(int i=0;i<list.Count;i++) if(Same(list[i],ship.target))return list[(i+1)%list.Count];
            return list[0];
        }
        public bool QuickDesk(){Dimensions();return new Rect(25,106,290,45).Contains(mouse);}
        float ActionTop=>game.cockpit?(game.focused?h-93:159):h-82;
        public bool QuickAction(){Dimensions();return new Rect(w/2-170,ActionTop,340,51).Contains(mouse) && HasAction;}
        bool HasAction=>game.InPort || game.nearestStation>=0 || game.nearestField>=0;
        void WorldHud()
        {
            var wld=game.world;
            Box(25,106,290,45,QuickDesk()?Fade(cyan,.25f):Fade(ink,.93f));
            Text(42,128,"B    МИР",16,cyan);
            Text(301,128,wld.Cash.ToString("N0")+" кр.",17,white,TextAnchor.MiddleRight,171);
            if(HasAction)
            {
                bool mine=game.nearestField>=0 && game.nearestStation<0 && !game.InPort;
                string action=game.InPort?"E    ОТСТЫКОВАТЬСЯ": mine ? "J    ДОБЫЧА   /   "+Goods.Name[wld.fields[game.nearestField].good] :
                    "E    СТЫКОВКА";
                Box(w/2-170,ActionTop,340,51,QuickAction()?cyan:ink);
                Box(w/2-170,ActionTop,4,51,cyan);
                Text(w/2,ActionTop+25,action,17,QuickAction()?ink:cyan,TextAnchor.MiddleCenter,330);
            }
            if(game.help || game.InPort || game.focused) return;
            SurveyHud();
            foreach(var s in wld.sites)
            {
                if(s.sector!=ship.sector || (ship.target.IsStation && ship.target.sector==s.sector &&
                    (ship.target.kind==Landmark.Port ? s.id==s.sector : s.id==ship.target.id))) continue;
                var point=game.View.WorldToViewportPoint(s.pos.Vector());
                if(point.z<1 || point.x<.05f || point.x>.95f || point.y<.2f || point.y>.79f)continue;
                var spot=new Vector2(point.x*w,(1-point.y)*h);
                var color=s.Building?amber:s.owner==Atlas.Player?mint:dim;
                Circle(spot,5,Fade(color,.75f),6,1.5f);
                if((spot-new Vector2(w/2,h/2)).magnitude<78 || point.z<345)
                    Text(spot.x,spot.y+20,s.name,14,color,TextAnchor.MiddleCenter,290);
            }
            foreach(var v in wld.ActiveShips)
            {
                if(!v.Active || v.id==wld.personalShip || v.sector!=ship.sector || v.dock>=0)continue;
                var point=game.View.WorldToViewportPoint(v.Sample(game.fraction).Vector());
                if(point.z<=0 || point.z>1350 || point.x<.07f || point.x>.93f || point.y<.23f || point.y>.8f)continue;
                var p=new Vector2(point.x*w,(1-point.y)*h);
                var color=v.owner==Atlas.Player?mint:Fade(cyan,.68f);
                Line(p+new Vector2(-4,-6),p+Vector2.up*3,color);
                Line(p+Vector2.up*3,p+new Vector2(4,-6),color);
                if((p-new Vector2(w/2,h/2)).magnitude<103 && v.captain>=0)
                    Text(p.x,p.y-22,v.CallSign+"   "+wld.people[v.captain].name,14,white,TextAnchor.MiddleCenter,260);
            }
        }

        bool NearestMarker(out Destination target)
        {
            if(OverviewChart){target=default;return false;}
            float radius=zoom<3?10:15;
            bool found=false; target=default;
            for(int s=0;s<Size;s++)
            {
                foreach(var d in Local(s))
                {
                    if(zoom<2.1f && d.kind==Landmark.Facility && !Same(d,ship.target))continue;
                    float dist=(mouse-World(s,d.Position)).magnitude;
                    if(dist>=radius)continue;
                    found=true; target=d; radius=dist;
                }
            }
            if(zoom>=3.3f)
                foreach(var v in game.world.ActiveShips)
                {
                    if(!v.Active || v.id==game.world.personalShip)continue;
                    float dist=(mouse-World(v.sector,v.Sample(game.fraction).Vector())).magnitude;
                    if(dist>=radius)continue;
                    found=true;target=Destination.For(v);radius=dist;
                }
            return found;
        }

        void Choose(bool go)
        {
            if(mouse.y<70 && mouse.x>w-226){game.Map(false);return;}
            if(mouse.y<72 || mouse.y>h-50)return;
            if(chartPilot>=0 && mouse.y>=h-104 && mouse.x>=Side+15)
            {
                chartPilot=-1;game.Desk(true);game.rate=rateBeforePreview;return;
            }
            if(mouse.y>=81 && mouse.y<118 && mouse.x>=Side+16 && mouse.x<Side+16+Layers.Length*106)
            {
                layer=Mathf.Clamp((int)((mouse.x-Side-16)/106),0,Layers.Length-1);
                return;
            }
            if(mouse.x>=w-167 && mouse.x<=w-14 && mouse.y>=81 && mouse.y<118)
            {
                if(mouse.x<w-119)CenterOn(ship.target.sector,Mathf.Max(1,zoom/1.6f));
                else if(mouse.x<w-62)Home();
                else CenterOn(ship.target.sector,Mathf.Min(19,zoom*1.6f));
                return;
            }
            if(mouse.x<Side)
            {
                if(mouse.y>=75 && mouse.y<111)ScrollSectors(mouse.x<Side-56?-VisibleSectors:VisibleSectors);
                else if(mouse.y>=113 && mouse.y<361)
                {
                    int s=sectorOffset+(int)((mouse.y-113)/31);
                    Pick(Destination.For(game.world.sites[s]),go);
                    offset=0;
                    if(zoom>1.18f)CenterOn(s,zoom);
                }
                else if(mouse.y>=ObjectTop && mouse.y<ObjectTop+Rows*32)
                {
                    var list=Local(ship.target.sector);
                    int index=offset+(int)((mouse.y-ObjectTop)/32);
                    if(index<list.Count) Pick(list[index],go);
                }
                else if(mouse.y>=369 && mouse.y<408)
                {
                    int max=Local(ship.target.sector).Count-Rows;
                    offset=Mathf.Clamp(offset+(mouse.x<Side-49?-Rows:Rows),0,Mathf.Max(0,max));
                }
                else if(mouse.y>=h-154 && mouse.y<h-111)game.Pilot();
                else if(mouse.y>=h-107 && mouse.y<h-61)
                {
                    if(ship.target.kind==Landmark.Ship)
                    {
                        VesselPage(ship.target.id);game.Desk(true);
                    }
                    else if(layer==5 && sim.Front(ship.target.sector)!=null)
                    {
                        OpenWar(sim.Front(ship.target.sector).id);game.Desk(true);
                    }
                    else if(ship.target.IsStation)
                    {
                        if(mouse.x<Side*.46f)game.SetCourse(ship.target,true);
                        else {Inspect(ship.target.kind==Landmark.Port?ship.target.sector:ship.target.id);game.Desk(true);}
                    }
                    else { OpenSector(ship.target.sector);game.Desk(true); }
                }
                return;
            }
            if(NearestMarker(out var marker)){Pick(marker,go);return;}
            for(int s=0;s<Size;s++)
            {
                var off=Inverse(mouse)-Hex[s];
                if(Mathf.Abs(off.y)>.866f || Mathf.Abs(off.x)+Mathf.Abs(off.y)*.57735f>1)continue;
                if(OverviewChart)Pick(Destination.For(game.world.sites[s]),go);
                else Pick(new Destination(s,Landmark.Point,Vector3.ClampMagnitude(new Vector3(off.x,0,off.y)*Radius/.83f,Radius*.93f)),go);
                return;
            }
        }

        void Map()
        {
            if(SeenSector!=ship.target.sector)FocusList(ship.target.sector);
            int hover=mouse.x>Side && mouse.y>70 && mouse.y<h-50 ? UnderCursor() : -1;
            ChartSurface(hover);
            if(chartPilot>=0)PilotRoute();else DrawRoute();
            if(OverviewChart)NamesAndStates();
            else DetailLayer();
            var me=World(ship.sector,ship.position);
            Circle(me,OverviewChart?10:13,Fade(cyan,.9f));
            Arrow(me,new Vector2(ship.Forward.x,-ship.Forward.z),OverviewChart?6:8,white);
            if(!OverviewChart && layer==3 && !NearestMarker(out _) && (ship.target.kind==Landmark.Resource ||
                ship.target.kind==Landmark.SurveyArea || ship.target.kind==Landmark.Beacon))ResourceInfo(ship.target);
            ChartNavigation(hover);
            ChartSidebar();
            if(chartPilot>=0)
            {
                var v=sim.ships[chartPilot];
                var lilac=new Color32(239,211,255,255);
                Box(Side+15,h-104,w-Side-30,44,paper);
                Box(Side+15,h-104,4,44,lilac);
                Text(Side+31,h-82,v.CallSign+"    /    "+sim.RouteName(v)+"    /    "+sim.RouteLine(v),16,lilac,Left,w-Side-280);
                Text(w-30,h-82,"Вернуться к рейсу   ›",16,white,RightAlign,220);
            }
        }

        void ChartSidebar()
        {
            Box(0,0,Side,h,ink);Box(Side,0,1,h,Fade(cyan,.29f));
            Box(0,0,w,70,ink);Box(0,69,w,1,Fade(dim,.3f));
            Text(24,35,"GEX    /    ПЕРЕСЕЧЕНИЕ",22,white);
            Text(Side+26,35,"НАВИГАЦИЯ     /     "+Names[ship.sector].ToUpperInvariant(),17,cyan);
            Text(w-25,35,$"×{zoom:0.0}       ПАУЗА       M  /  ESC    ЗАКРЫТЬ",16,dim,TextAnchor.MiddleRight);
            Text(24,92,$"СЕКТОРЫ    {sectorOffset+1}–{sectorOffset+VisibleSectors} / {Size}",15,dim);
            Text(Side-21,92,"‹       ›",23,cyan,TextAnchor.MiddleRight);
            for(int i=sectorOffset;i<sectorOffset+VisibleSectors;i++)
            {
                float y=113+(i-sectorOffset)*31;
                if(ship.target.sector==i || (mouse.x<Side && mouse.y>=y && mouse.y<y+31)) Box(12,y,Side-24,30,Fade(Civic(i),.16f));
                Box(12,y,3,30,Civic(i));
                Text(26,y+15,Code(i),14,Civic(i)); Text(61,y+15,Names[i],17,white,Left,170);
                if(Atlas.OnRing(i))Circle(new Vector2(Side-83,y+15),4.6f,cyan,10,1.7f);
                Text(Side-23,y+15,i==ship.sector?"ВЫ":Atlas.States[sim.rulers[i]],13,i==ship.sector?cyan:dim,TextAnchor.MiddleRight);
            }
            var list=Local(ship.target.sector);
            offset=Mathf.Clamp(offset,0,Mathf.Max(0,list.Count-Rows));
            Text(24,389,$"ОБЪЕКТЫ   {offset+1}–{Mathf.Min(list.Count,offset+Rows)} / {list.Count}",15,dim);
            Text(Side-21,389,"‹       ›",23,cyan,TextAnchor.MiddleRight);
            for(int i=0;i<Rows && offset+i<list.Count;i++)
            {
                float y=ObjectTop+i*32;
                var d=list[offset+i];bool selected=Same(d,ship.target);
                if(selected || (mouse.x<Side && mouse.y>=y && mouse.y<y+32))Box(14,y,Side-28,31,Fade(white,.08f));
                Circle(new Vector2(32,y+16),4,selected?amber:dim,d.IsGate?12:d.IsStation?6:4);
                Text(49,y+16,d.Title,15,selected?amber:white,TextAnchor.MiddleLeft,Side-61);
            }
            Text(22,h-230,ship.target.Title,18,amber,TextAnchor.MiddleLeft,Side-36);
            int hops=Atlas.Distance(ship.sector,ship.target.sector);
            Text(22,h-204,hops==0?Distance((ship.position-ship.target.Position).magnitude):"Переходов до сектора   "+hops,15,white);
            int reserve=ship.FuelFor(ship.target);
            int tank=sim.Flagship.fuel;
            string source=sim.Flagship.Plan.Electric?"Заряд":"Топливо";
            Text(22,h-177,$"{source} · путь {reserve} / есть {tank} ед.",15,reserve>tank?bad:mint,Left,Side-30);
            Box(16,h-154,Side-32,42,cyan);
            Text(Side/2,h-133,ship.mode==Guidance.Pilot?"G    ОТКЛЮЧИТЬ":"G    АВТОПИЛОТ",17,ink,TextAnchor.MiddleCenter);
            Box(16,h-105,Side-32,42,Fade(cyan,.13f));
            if(ship.target.kind==Landmark.Ship)
                Text(Side/2,h-84,"КОРАБЛЬ И КАПИТАН",15,cyan,TextAnchor.MiddleCenter);
            else if(layer==5 && sim.Front(ship.target.sector)!=null)
                Text(Side/2,h-84,"ОТКРЫТЬ ФРОНТ",15,bad,TextAnchor.MiddleCenter);
            else if(ship.target.IsStation)
            {
                Box(146,h-105,2,42,ink);
                Text(81,h-84,"К ДОКУ",15,cyan,TextAnchor.MiddleCenter);
                Text(226,h-84,"СТАНЦИЯ",15,cyan,TextAnchor.MiddleCenter);
            }
            else Text(Side/2,h-84,"О СЕКТОРЕ",15,cyan,TextAnchor.MiddleCenter);
            Box(0,h-50,w,50,ink);
            Text(22,h-25,"ЛКМ   Выбор / сдвиг       ПКМ   Лететь       Колесо   Масштаб       Home   Обзор",16,dim,TextAnchor.MiddleLeft,735);
            if(layer==5)
            {
                Text(w-575,h-25,"Боевые действия",15,bad);
                Text(w-377,h-25,"Смена границ",15,amber);
                Text(w-175,h-25,"Охрана",15,mint);
                return;
            }
            if(layer==3)
            {
                Text(w-577,h-25,"Твёрдые",15,solidColor);
                Text(w-439,h-25,"Газ",15,gasColor);
                Text(w-357,h-25,"Смешанная зона",15,overlapColor);
                Text(w-146,h-25,"Зонд",15,mint);
                return;
            }
            if(layer==4)
            {
                Text(w-30,h-25,"Свет звезды   /   100% — базовая выработка энергоячеек",15,amber,RightAlign);
                return;
            }
            Box(w-639,h-26,29,2,dim);Text(w-598,h-25,"Переход",15,white);
            Box(w-483,h-27,32,4,cyan);Text(w-441,h-25,"Великое кольцо  /  F",15,white);
            Box(w-227,h-26,32,3,chartPilot>=0?new Color32(239,211,255,255):amber);
            Text(w-183,h-25,chartPilot>=0?"План рейса":"Маршрут",15,white);
        }
    }
}
