using System.Collections.Generic;
using UnityEngine;
using Gex.Universe;
using static Gex.SectorNetwork;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        readonly List<Destination>[] routes=new List<Destination>[Size];
        int offset, localVersion=-1;
        int Rows=>Mathf.Max(4,(int)((h-622)/32));
        const int ObjectTop=412;

        List<Destination> Local(int sector)
        {
            if(localVersion!=game.world.sites.Count)
            {
                for(int s=0;s<Size;s++)
                {
                    var items=routes[s]??=new List<Destination>();
                    items.Clear();
                    items.Add(Destination.For(game.world.sites[s]));
                    foreach(var d in game.world.fields)if(d.sector==s)items.Add(Destination.For(d));
                    items.Add(new Destination(s,Landmark.ForwardGate));
                    items.Add(new Destination(s,Landmark.ReturnGate));
                    if(Atlas.Links[s].Length>2)items.Add(new Destination(s,Landmark.BranchGate));
                    foreach(var site in game.world.sites)
                        if(site.sector==s && site.id>=Size) items.Add(Destination.For(site));
                }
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
            foreach(var v in wld.ships)
            {
                if(!v.Active || v.id==wld.personalShip || v.sector!=ship.sector || v.dock>=0)continue;
                var point=game.View.WorldToViewportPoint(Vector3.Lerp(v.last.Vector(),v.pos.Vector(),game.fraction));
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
            float radius=zoom<1.6f?11:16;
            bool found=false; target=default;
            for(int s=0;s<Size;s++)
            {
                foreach(var d in Local(s))
                {
                    if(zoom<1.6f && d.kind==Landmark.Facility)continue;
                    float dist=(mouse-World(s,d.Position)).magnitude;
                    if(dist>=radius)continue;
                    found=true; target=d; radius=dist;
                }
            }
            if(zoom>=2.4f)
                foreach(var v in game.world.ships)
                {
                    if(!v.Active || v.id==game.world.personalShip)continue;
                    float dist=(mouse-World(v.sector,v.pos.Vector())).magnitude;
                    if(dist>=radius)continue;
                    found=true;target=Destination.For(v);radius=dist;
                }
            return found;
        }

        void Choose(bool go)
        {
            if(mouse.y<70 && mouse.x>w-226){game.Map(false);return;}
            if(mouse.y<72 || mouse.y>h-50)return;
            if(mouse.x<Side)
            {
                if(mouse.y>=113 && mouse.y<361)
                {
                    int s=(int)((mouse.y-113)/31);
                    Pick(Destination.For(game.world.sites[s]),go);
                    offset=0;
                    if(zoom>1.3f){pan=Vector2.zero;pan=origin-Project(Hex[s]);}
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
                    if(ship.target.IsStation)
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
                if(zoom<1.38f && !go)Pick(Destination.For(game.world.sites[s]),false);
                else Pick(new Destination(s,Landmark.Point,Vector3.ClampMagnitude(new Vector3(off.x,0,off.y)*Radius/.83f,Radius*.93f)),go);
                return;
            }
        }

        void Map()
        {
            var sim=game.world;
            Box(0,0,w,h,new Color32(5,12,24,251));
            float step=unit/3;
            while(step>99)step*=.5f;
            for(float x=(origin.x+pan.x)%step;x<w;x+=step)Box(x,0,1,h,Fade(dim,.078f));
            for(float y=(origin.y+pan.y)%step;y<h;y+=step)Box(0,y,w,1,Fade(dim,.078f));
            for(int s=0;s<Size;s++)
            {
                var center=Project(Hex[s]);var tint=Colors[s];
                GUI.color=Fade(tint,s==ship.sector?.26f:.13f);
                GUI.DrawTexture(new Rect(center.x-unit,center.y-unit,unit*2,unit*2),tile);
                for(int i=0;i<6;i++)Line(center+Vertex(i)*unit,center+Vertex(i+1)*unit,Fade(tint,.6f),2);
                for(int i=0;i<24;i++)
                {
                    var p=World(s,Lane(s,i/24f));var b=World(s,Lane(s,(i+1)/24f));
                    Line(p,b,Fade(cyan,.7f),2f);
                }
                foreach(int next in Atlas.Links[s])
                    if(next>s) Line(World(s,Gate(s,next)),World(next,Gate(next,s)),cyan,2.4f);
                var title=center+Vector2.down*unit*.65f;
                Text(title.x,title.y,Names[s].ToUpperInvariant(),zoom>1.1f?20:16,white,TextAnchor.MiddleCenter,unit*1.65f);
                if(zoom>=1.4f)Text(title.x,title.y-21,Atlas.States[Atlas.Rulers[s]],13,tint,TextAnchor.MiddleCenter);
            }
            DrawRoute();
            foreach(var v in sim.ships)
            {
                if(!v.Active || v.id==sim.personalShip || (zoom<1.55f && v.owner!=Atlas.Player))continue;
                var p=World(v.sector,Vector3.Lerp(v.last.Vector(),v.pos.Vector(),game.fraction));
                var color=v.owner==Atlas.Player?mint:Fade(Colors[v.sector],.82f);
                if(zoom<2.8f)Box(p.x-1.6f,p.y-1.6f,3.2f,3.2f,color);
                else Arrow(p,new Vector2(v.facing.x,-v.facing.z),4,color);
            }
            for(int s=0;s<Size;s++)
                foreach(var d in Local(s))
                {
                    var p=World(s,d.Position);
                    if(p.x<Side-12 || p.x>w+15 || p.y<55 || p.y>h-40)continue;
                    bool selected=Same(d,ship.target);
                    if(d.kind==Landmark.Facility && zoom<1.6f && !selected) continue;
                    if(d.IsGate)Circle(p,zoom>1.25f?5:3.3f,cyan,8);
                    else if(d.IsStation)
                    {
                        var site=sim.sites[d.id];
                        var col=selected?amber:site.owner==Atlas.Player?mint:site.Building?amber:white;
                        Circle(p,d.kind==Landmark.Port?6:5,col,6,1.6f);
                        Box(p.x-1.6f,p.y-1.6f,3.2f,3.2f,col);
                    }
                    else Circle(p,zoom>1.6f?4:2.6f,Fade(dim,.88f),4,1.4f);
                    if(zoom>4.8f && d.IsStation) Text(p.x+12,p.y,d.Title,14,white,TextAnchor.MiddleLeft,235);
                }
            var me=World(ship.sector,ship.position);
            Circle(me,13,Fade(cyan,.73f)); Arrow(me,new Vector2(ship.Forward.x,-ship.Forward.z),8,cyan);
            if(mouse.x>Side && NearestMarker(out var item))
            {
                float x=Mathf.Clamp(mouse.x+14,Side+7,w-292),y=Mathf.Clamp(mouse.y-41,74,h-86);
                Box(x,y,282,32,ink); Text(x+9,y+16,item.Title,16,amber,TextAnchor.MiddleLeft,268);
            }
            ChartSidebar();
        }

        void ChartSidebar()
        {
            Box(0,0,Side,h,ink);Box(Side,0,1,h,Fade(cyan,.29f));
            Box(0,0,w,70,ink);Box(0,69,w,1,Fade(dim,.3f));
            Text(24,35,"GEX    /    ПЕРЕСЕЧЕНИЕ",22,white);
            Text(Side+26,35,"НАВИГАЦИЯ     /     "+Names[ship.sector].ToUpperInvariant(),17,cyan);
            Text(w-25,35,$"×{zoom:0.0}       ПАУЗА       M  /  ESC    ЗАКРЫТЬ",16,dim,TextAnchor.MiddleRight);
            Text(24,92,"СЕКТОРЫ     /     08",15,dim);
            for(int i=0;i<Size;i++)
            {
                float y=113+i*31;
                if(ship.target.sector==i || (mouse.x<Side && mouse.y>=y && mouse.y<y+31)) Box(12,y,Side-24,30,Fade(Colors[i],.16f));
                Box(12,y,3,30,Colors[i]);
                Text(26,y+15,Code(i),14,Colors[i]); Text(61,y+15,Names[i],17,white);
                Text(Side-23,y+15,i==ship.sector?"ВЫ":Atlas.States[Atlas.Rulers[i]],13,i==ship.sector?cyan:dim,TextAnchor.MiddleRight);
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
            Text(22,h-202,ship.target.Title,18,amber,TextAnchor.MiddleLeft,Side-36);
            int hops=Atlas.Distance(ship.sector,ship.target.sector);
            Text(22,h-174,hops==0?Distance((ship.position-ship.target.Position).magnitude):"Переходов до сектора   "+hops,15,white);
            Box(16,h-154,Side-32,42,cyan);
            Text(Side/2,h-133,ship.mode==Guidance.Pilot?"G    ОТКЛЮЧИТЬ":"G    АВТОПИЛОТ",17,ink,TextAnchor.MiddleCenter);
            Box(16,h-105,Side-32,42,Fade(cyan,.13f));
            if(ship.target.IsStation)
            {
                Box(146,h-105,2,42,ink);
                Text(81,h-84,"К ДОКУ",15,cyan,TextAnchor.MiddleCenter);
                Text(226,h-84,"СТАНЦИЯ",15,cyan,TextAnchor.MiddleCenter);
            }
            else Text(Side/2,h-84,"О СЕКТОРЕ",15,cyan,TextAnchor.MiddleCenter);
            Box(0,h-50,w,50,ink);
            Text(22,h-25,"ЛКМ   Выбрать / двигать       ПКМ   Лететь       Колесо   Масштаб       Home   Обзор",16,dim,TextAnchor.MiddleLeft,750);
            Box(w-429,h-26,32,3,cyan);Text(w-386,h-25,"Магистраль",15,white);
            Box(w-227,h-26,32,3,amber);Text(w-183,h-25,"Маршрут",15,white);
        }
    }
}
