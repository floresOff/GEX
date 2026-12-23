using UnityEngine;
using Gex.Universe;
using static Gex.SectorNetwork;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        static readonly string[] Layers={"Границы","Риск","Рынок","Сырьё","Свет","Фронты"};
        readonly int[] distressed=new int[Size], countSites=new int[Size];
        Color Shade(int s)
        {
            if(layer==5)return sim.Front(s)!=null?bad:sim.rulers[s]!=Atlas.Rulers[s]?amber:sim.protectedUntil[s]>sim.tick?mint:Color.Lerp(Civic(s),dim,.42f);
            if(layer==3)return ZoneColor(distribution[s]);
            if(layer==4)return Color.Lerp(new Color32(106,122,211,255),new Color32(255,195,75,255),sim.EffectiveLight(s)/213f);
            if(layer==1)return Color.Lerp(mint,bad,Mathf.Clamp01((sim.danger[s]-sim.protection[s]*.5f)/65f));
            if(layer==2)return Color.Lerp(mint,amber,Mathf.Clamp01(2f*distressed[s]/Mathf.Max(1,countSites[s])));
            return Civic(s);
        }
        bool Offscreen(Vector2 p,float margin)=>p.x<Side-margin || p.x>w+margin || p.y<70-margin || p.y>h-50+margin;

        void ChartSurface(int hover)
        {
            PrepareGrid();
            Box(0,0,w,h,new Color32(5,12,24,254));
            float step=unit;
            while(step>99)step*=.5f;
            for(float x=(origin.x+pan.x)%step;x<w;x+=step)Box(x,0,1,h,Fade(dim,.062f));
            for(float y=(origin.y+pan.y)%step;y<h;y+=step)Box(0,y,w,1,Fade(dim,.062f));
            System.Array.Clear(countSites,0,Size);
            System.Array.Clear(distressed,0,Size);
            foreach(var site in sim.sites)
            {
                countSites[site.sector]++;
                if(site.shortage>=0 || site.Building)distressed[site.sector]++;
            }
            for(int s=0;s<Size;s++)
            {
                var center=Project(Hex[s]);
                if(Offscreen(center,unit))continue;
                var color=Shade(s);
                bool selected=s==ship.target.sector;
                float r=unit-2.2f;
                GUI.color=Fade(color,s==hover?.43f:s==ship.sector?.33f:.2f);
                GUI.DrawTexture(new Rect(center.x-r,center.y-r,r*2,r*2),tile);
                if(!OverviewChart && (layer==3 || zoom>=3.3f && layer==0))ResourceGrid(s);
                for(int i=0;i<6;i++) Line(center+Vertex(i)*r,center+Vertex(i+1)*r,
                    selected?amber:s==hover?white:Fade(color,.73f),selected?2.4f:1.55f);
            }
            for(int s=0;s<Size;s++)
            {
                foreach(int next in Atlas.Links[s])
                {
                    if(next<s || Atlas.RingEdge(s,next))continue;
                    var a=World(s,Gate(s,next));var b=World(next,Gate(next,s));
                    if(Offscreen(a,unit*3) && Offscreen(b,unit*3))continue;
                    Line(a,b,ink,4.6f); Line(a,b,Fade(dim,.96f),2);
                    if(!OverviewChart)continue;
                    Circle(a,3.3f,dim,6);Circle(b,3.3f,dim,6);
                }
            }
            foreach(int s in Atlas.Ring)
            {
                if(Offscreen(Project(Hex[s]),unit*2.5f))continue;
                int samples=OverviewChart?17:36;
                float gauge=OverviewChart?1.83f:Mathf.Max(2.5f,unit*GreatRing.Offset*.83f/Radius);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var color=sign>0?cyan:mint;
                    void RailLine(Vector2 a,Vector2 b)
                    {
                        var join=(b-a).normalized*.8f;
                        Line(a-join,b+join,Fade(color,.16f),OverviewChart?4:6f);
                        Line(a-join,b+join,color,OverviewChart?1.95f:2.7f);
                    }
                    Vector2 RailPoint(int id,float t)
                    {
                        var tangent=Tangent(id,t);
                        return World(id,Lane(id,t))+new Vector2(tangent.z,tangent.x)*gauge*sign;
                    }
                    int next=GreatRing.Exit(s,sign);
                    float start=sign>0?0:1;
                    var point=RailPoint(s,start);
                    for(int i=1;i<=samples;i++)
                    {
                        var end=RailPoint(s,start+sign*i/(float)samples);
                        RailLine(point,end);
                        point=end;
                    }
                    var incoming=RailPoint(next,start);
                    RailLine(point,incoming);
                    var dir=(incoming-point).normalized;
                    var side=new Vector2(-dir.y,dir.x);
                    var tip=Vector2.Lerp(point,incoming,.70f)+dir*2.2f;
                    var wing=tip-dir*(OverviewChart?6:9);
                    Line(tip,wing+side*4,ink,4);Line(tip,wing-side*4,ink,4);
                    Line(tip,wing+side*4,color,2);Line(tip,wing-side*4,color,2);
                }
            }
        }

        string SectorCaption(int s)
        {
            if(layer==5)
            {
                var front=sim.Front(s);
                if(front!=null)return Atlas.States[front.attacker]+" → "+Atlas.States[front.defender];
                if(sim.rulers[s]!=Atlas.Rulers[s])return "◆ "+Atlas.States[sim.rulers[s]];
                if(sim.protectedUntil[s]>sim.tick)return "Патруль";
            }
            if(layer==3)return distribution[s] switch {1=>"Твёрдые",2=>"Газ",3=>"Смеш.",_=>"—"};
            if(layer==4)return (sim.storm==s?"БУРЯ ":"☼ ")+sim.EffectiveLight(s)+"%";
            if(layer==1)return (sim.storm==s?"БУРЯ · ":"РИСК ")+Mathf.Max(0,sim.danger[s]-sim.protection[s]/2);
            if(layer==2)return "Спрос "+distressed[s]+"/"+countSites[s];
            return sim.Front(s)!=null?"!  "+Atlas.States[sim.rulers[s]]:Atlas.States[sim.rulers[s]];
        }
        void NamesAndStates()
        {
            for(int s=0;s<Size;s++)
            {
                var c=Project(Hex[s]);
                if(Offscreen(c,unit))continue;
                var color=Shade(s);
                bool capital=Gex.Universe.World.IsCapital(s);
                int font=unit<60?13:unit<82?15:17;
                if(Measure(Names[s],font)>unit*1.47f)font=13;
                float width=Measure(Names[s],font)+8;
                // Keep names on the outside of curves, leaving the two central rails visible.
                float y=c.y+unit*(s switch { 5 or 7 or 9=>.555f,4=>.58f,13=>.53f,_=>.405f });
                float tx=c.x+unit*(s switch { 0=>.345f,10=>-.32f,6=>-.31f,4=>-.10f,_=>0 });
                Box(tx-width*.5f,y-10,width,20,Fade(ink,.88f));
                Text(tx,y,Names[s],font,s==ship.target.sector?amber:white,Center,width);
                string label=SectorCaption(s);
                int captionSize=layer==4 && unit>55?15:13;
                float span=Measure(label,captionSize);
                float by=c.y-unit*.46f;
                if(layer==0 || layer==5)c.x+=unit*(s switch { 13=>.348f,6 or 10=>-.33f,0=>.26f,8=>.32f,_=>0 });
                color=Color.Lerp(color,white,layer==4?.59f:.32f);
                bool badge=capital && (layer==0 || layer==5);
                Box(c.x-span*.5f-(badge?16:5),by-10,span+(badge?21:10),20,Fade(ink,.93f));
                if(badge)
                {
                    var p=new Vector2(c.x-span*.5f-8,by);
                    Circle(p,5.2f,color,6,1.4f);Box(p.x-1.6f,p.y-1.6f,3.2f,3.2f,color);
                }
                Text(c.x,by,label,captionSize,color,Center,unit*1.45f);
            }
        }

        void DetailLayer()
        {
            ResetChartLabels();
            foreach(var v in sim.ActiveShips)
            {
                if(!v.Active || v.id==sim.personalShip || (zoom<3.3f && v.owner!=Atlas.Player))continue;
                var p=World(v.sector,v.Sample(game.fraction).Vector());
                if(Offscreen(p,10))continue;
                var color=v.owner==Atlas.Player?mint:Fade(Factions[v.owner],.89f);
                if(zoom<4.2f)Box(p.x-1.6f,p.y-1.6f,3.2f,3.2f,color);
                else Arrow(p,new Vector2(v.facing.x,-v.facing.z),4,color);
            }
            for(int s=0;s<Size;s++)
            {
                var center=Project(Hex[s]);
                if(Offscreen(center,unit))continue;
                labelSpace.Add(new Rect(center.x-unit*.69f,center.y+unit*.72f-32,unit*1.38f,46));
                Text(center.x,center.y+unit*.72f,Names[s].ToUpperInvariant(),20,white,Center,unit*1.38f);
                Text(center.x,center.y+unit*.72f-22,SectorCaption(s),14,Shade(s),Center);
                foreach(var d in Local(s))
                {
                    var p=World(s,d.Position);
                    if(Offscreen(p,15))continue;
                    bool selected=Same(d,ship.target);
                    if(d.kind==Landmark.Facility && zoom<2.1f && !selected) continue;
                    ReserveSymbol(p,11);
                    if(d.IsGate)Circle(p,6,Atlas.RingEdge(s,d.Other)?cyan:dim,8,2);
                    else if(d.IsStation)
                    {
                        var site=sim.sites[d.id];
                        var col=selected?amber:site.owner==Atlas.Player?mint:site.Building?amber:white;
                        Circle(p,d.kind==Landmark.Port?7:5,col,6,1.6f);
                        Box(p.x-1.6f,p.y-1.6f,3.2f,3.2f,col);
                    }
                    else BodyIcon(d,p,selected);
                    if((zoom>7.5f || selected) && (d.IsStation || d.IsGate))
                        chartTags.Add((p,d.Title,selected?amber:white,selected?0:layer==3?2:1));
                }
            }
            DrawChartLabels();
        }

        void ChartNavigation(int hover)
        {
            void Key(float x,float width,string label,bool active)
            {
                bool over=new Rect(x,81,width,37).Contains(mouse);
                Box(x,81,width,37,active?cyan:over?faint:paper);
                Text(x+width/2,99,label,16,active?ink:white,Center,width-5);
            }
            for(int i=0;i<Layers.Length;i++)Key(Side+16+106*i,103,Layers[i],layer==i);
            Key(w-167,46,"−",false);Key(w-118,54,"Все",false);Key(w-61,46,"+",false);
            if(mouse.x<Side || mouse.y<120 || mouse.y>=h-50)return;
            if(NearestMarker(out var item))
            {
                float x=Mathf.Clamp(mouse.x+14,Side+7,w-292),y=Mathf.Clamp(mouse.y-41,124,h-86);
                Box(x,y,282,32,ink); Text(x+9,y+16,item.Title,16,amber,Left,268);
                if(item.kind==Landmark.Resource || item.kind==Landmark.Beacon || item.kind==Landmark.SurveyArea)ResourceInfo(item);
            }
            else if(hover>=0 && OverviewChart)
            {
                int i=hover;
                float x=mouse.x<w-339?mouse.x+20:mouse.x-327;
                float y=Mathf.Clamp(mouse.y-50,124,h-155);
                Box(x,y,307,98,paper);Box(x,y,3,98,Civic(i));
                Text(x+14,y+20,Names[i]+"   /   "+Atlas.States[sim.rulers[i]],17,white,Left,280);
                string location=Gex.Universe.World.IsCapital(i)?"Столица · "+Atlas.Harbors[i]:Atlas.Ports[i];
                if(layer==4)location="Звезда "+sim.sunlight[i]+"%  ·  Сейчас "+sim.EffectiveLight(i)+"%";
                if(layer==3)location=distribution[i]==0?"Нет поясов":"Приблизь карту для разведки";
                if(layer==5 && sim.rulers[i]!=Atlas.Rulers[i])location="Ранее под контролем "+Atlas.States[Atlas.Rulers[i]];
                if(layer==5 && sim.protectedUntil[i]>sim.tick)location="Охрана до "+Gex.Universe.World.Calendar(sim.protectedUntil[i],false);
                if(sim.Front(i)!=null)location=sim.Front(i).Sides+" · "+sim.Front(i).Name;
                Text(x+14,y+48,location,15,Civic(i),Left,275);
                Text(x+14,y+76,$"Врата {Atlas.Links[i].Length}    •    Станции {countSites[i]}    •    Путь {Atlas.Distance(ship.sector,i)}",14,dim,Left,279);
            }
        }
    }
}
