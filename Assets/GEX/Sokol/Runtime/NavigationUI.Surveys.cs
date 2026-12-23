using System.Collections.Generic;
using UnityEngine;
using Gex.Universe;
using static Gex.SectorNetwork;
using Sim=Gex.Universe.World;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        static readonly Color solidColor=new Color32(255,117,87,255),gasColor=new Color32(77,186,255,255),
            overlapColor=new Color32(204,147,255,255),oilColor=new Color32(255,187,78,255);
        static Color ResourceColor(int good)=>good switch {
            Goods.Gas=>gasColor,Goods.Oil=>oilColor,Goods.Crystal=>overlapColor,Goods.Ice=>Color.white,_=>solidColor };
        static Color ZoneColor(int mask)=>mask switch {1=>solidColor,2=>gasColor,3=>overlapColor,_=>new Color32(83,103,127,255)};
        static string ResourceName(int good)=>good==Goods.Oil?"Нефть":Goods.Name[good];
        static string Rank(Deposit d)=>new string('●',d.grade)+new string('·',5-d.grade);
        readonly List<Destination> localSurvey=new();
        readonly List<ResourceBand> exploration=new();
        readonly int[] distribution=new int[Size];
        readonly List<(Vector3 center,int kind)>[] cells=new List<(Vector3,int)>[Size];
        Sim gridSource;
        const float GridRadius=147f;

        public bool QuickSurvey(bool probe)
        {
            if(game.help || game.InPort || game.focused)return false;
            Dimensions();
            return new Rect(probe?173:25,158,142,38).Contains(mouse);
        }

        void SurveyHud()
        {
            var next=Mathf.Max(0,sim.nextScan-sim.tick);
            bool retrieve=sim.Recoverable()!=null;
            int n=sim.surveyRack+sim.cargo[Goods.Survey];
            var tone=retrieve?mint:n>0?cyan:dim;
            Box(25,158,142,38,QuickSurvey(false)?Fade(cyan,.25f):Fade(ink,.91f));
            Box(173,158,142,38,QuickSurvey(true)?Fade(tone,.25f):Fade(ink,.91f));
            Text(96,177,next>0?"N    "+next+" с":"N    СКАНЕР",15,next>0?dim:cyan,Center);
            Text(244,177,retrieve?"P    ПОДОБРАТЬ":"P    ЗОНД · "+n,15,tone,Center);
            float pulse=(Time.unscaledTime-game.scanStarted)*.54f;
            if(pulse>=0 && pulse<1)
            {
                var center=new Vector2(w*.5f,h*.5f);
                Circle(center,pulse*h*.69f,Fade(cyan,.48f*(1-pulse)),52,2.4f);
                Circle(center,Mathf.Max(2,pulse*h*.69f-21),Fade(mint,.2f*(1-pulse)),52,1);
            }
            bool scanning=pulse>=0 && pulse<4;
            foreach(var d in sim.Deposits(ship.sector))
            {
                if(!d.Known(Atlas.Player))continue;
                bool selected=ship.target.kind==Landmark.Resource && ship.target.id==d.id;
                var point=game.View.WorldToViewportPoint(d.pos.Vector());
                if(point.z<1 || point.x<.08f || point.x>.92f || point.y<.2f || point.y>.79f)continue;
                var screen=new Vector2(point.x*w,(1-point.y)*h);
                var color=Color.Lerp(ResourceColor(d.good),Color.white,.25f);
                Circle(screen,scanning?14:7,Fade(color,.9f),4,2);
                if(scanning || selected || point.z<410)
                {
                    float y=screen.y-(selected?42:25);
                    Box(screen.x-122,y-13,244,26,Fade(ink,.85f));
                    Text(screen.x,y,ResourceName(d.good)+"  "+Rank(d)+"   "+d.Free.ToString("N0"),14,color,Center,237);
                }
            }
            foreach(var b in sim.beacons)
            {
                if(b.sector!=ship.sector)continue;
                var point=game.View.WorldToViewportPoint(b.pos.Vector());
                if(point.z<1 || point.x<.05f || point.x>.95f || point.y<.21f || point.y>.78f)continue;
                var at=new Vector2(point.x*w,(1-point.y)*h);
                Circle(at,6,mint,8);
                Circle(at,12,Fade(mint,.55f),10,1);
            }
        }

        void ExplorationTargets(int good)
        {
            exploration.Clear();
            if(!Goods.Raw(good))return;
            var kind=good==Goods.Gas?BandType.Nebula:good==Goods.Oil?BandType.Shale:BandType.Asteroids;
            foreach(var band in sim.bands)
            {
                if(band.kind!=kind)continue;
                bool listed=false;
                foreach(var field in seams)if(field.band==band.id){listed=true;break;}
                if(!listed)exploration.Add(band);
            }
            exploration.Sort((a,b)=>
            {
                int distance=Atlas.Distance(ship.sector,a.sector)-Atlas.Distance(ship.sector,b.sector);
                return distance==0?a.id-b.id:distance;
            });
        }
        void DistrictResources(float r)
        {
            var star=sim.sunlight[sector];
            PairLine(r,425,317,"Свет звезды",sim.storm==sector?star+"%  →  "+sim.EffectiveLight(sector)+"%":star+"%",star<80?amber:mint);
            localSurvey.Clear();
            foreach(var item in Local(sector))
                if(item.kind==Landmark.Resource || item.kind==Landmark.SurveyArea || item.kind==Landmark.Beacon)localSurvey.Add(item);
            Head(r,464,"Разведка",317,"N   сканер");
            if(localSurvey.Count==0)
            {
                Copy(r,511,306,"В этом секторе нет известных поясов. Здесь можно торговать и перевозить грузы.",16,4,dim);
                return;
            }
            ListArea(3,r,490,317,End-556,39,localSurvey.Count,(i,y)=>
            {
                var item=localSurvey[i];
                bool ore=item.kind==Landmark.Resource;
                var d=ore?sim.fields[item.id]:null;
                var color=ore?ResourceColor(d.good):item.kind==Landmark.Beacon?mint:cyan;
                string title=ore?ResourceName(d.good)+"  ·  "+d.Free.ToString("N0"):item.Title;
                Text(r+2,y+(ore?12:18),title,15,color,Left,211);
                if(ore)Gauge(r+2,y+26,195,(float)d.reserve/d.capacity,color,4);
                Btn(r+218,y+1,91,"Лететь",()=>game.SetCourse(item),false,33,cyan,14);
            });
        }

        void PrepareGrid()
        {
            if(gridSource==sim)return;
            gridSource=sim;
            System.Array.Clear(cells,0,Size);
            System.Array.Clear(distribution,0,Size);
            foreach(var b in sim.bands)distribution[b.sector]|=b.kind==BandType.Nebula?2:1;
        }
        void ResourceGrid(int s)
        {
            if(cells[s]==null)
            {
                var list=cells[s]=new List<(Vector3,int)>();
                for(int x=-12;x<=12;x++)
                for(int j=-10;j<=10;j++)
                {
                    var p=new Vector3(x*1.5f,0,(j+(x&1)*.5f)*1.73205f)*GridRadius;
                    if(p.sqrMagnitude>2800*2800)continue;
                    int mask=0;
                    foreach(var b in sim.bands)
                    {
                        if(b.sector!=s)continue;
                        var offset=p-b.center.Vector();
                        var dir=b.axis.Vector();
                        dir.y=0;
                        float t=Mathf.Clamp(Vector3.Dot(offset,dir)/(b.span*dir.sqrMagnitude),-1,1);
                        var v=b.At(t).Vector()-p;v.y=0;
                        if(v.sqrMagnitude<(b.width+120)*(b.width+120))mask|=b.kind==BandType.Nebula?2:1;
                    }
                    if(mask!=0)list.Add((p,mask));
                }
            }
            float radius=GridRadius*unit*.83f/Radius;
            foreach(var cell in cells[s])
            {
                var pos=World(s,cell.center);
                if(Offscreen(pos,radius))continue;
                var color=ZoneColor(cell.kind);
                GUI.color=Fade(color,layer==3?.47f:.145f);
                float r=radius*.935f;
                GUI.DrawTexture(new Rect(pos.x-r,pos.y-r,2*r,2*r),tile);
            }
            GUI.color=Color.white;
            foreach(var b in sim.beacons)
            {
                if(b.sector!=s)continue;
                var center=World(s,b.pos.Vector());
                Circle(center,Sim.ProbeRange*unit*.83f/Radius,Fade(mint,.74f),32,1.3f);
            }
        }
        readonly List<Rect> labelSpace=new();
        readonly List<(Vector2 point,string name,Color tone,int priority)> chartTags=new();
        void ReserveSymbol(Vector2 p,float r)=>labelSpace.Add(new Rect(p.x-r,p.y-r,2*r,2*r));
        void ResetChartLabels()
        {
            labelSpace.Clear();chartTags.Clear();
            if(layer==3)labelSpace.Add(new Rect(w-338,h-214,320,142));
            ReserveSymbol(World(ship.sector,ship.position),17);
        }
        // Keep icons clickable. In a crowded area leave the least important names for hover.
        void DrawChartLabels()
        {
            for(int priority=0;priority<=2;priority++)
            foreach(var tag in chartTags)
            {
                if(tag.priority!=priority)continue;
                float width=Mathf.Min(226,Measure(tag.name,14)+14);
                var p=tag.point;
                for(int pass=0;pass<10;pass++)
                {
                    bool right=(pass&1)==0;
                    float dy=(pass/2) switch {1=>-25,2=>25,3=>-50,4=>50,_=>0};
                    var bounds=new Rect(right?p.x+16:p.x-16-width,p.y+dy-11,width,22);
                    if(bounds.xMin<Side+6 || bounds.xMax>w-6 || bounds.yMin<122 || bounds.yMax>h-57)continue;
                    bool available=true;
                    foreach(var blocked in labelSpace)if(blocked.Overlaps(bounds)){available=false;break;}
                    if(!available)continue;
                    if(dy!=0)Line(p+new Vector2(right?6:-6,0),new Vector2(right?bounds.xMin:bounds.xMax,bounds.center.y),Fade(tag.tone,.7f),1);
                    Box(bounds.x,bounds.y,width,22,Fade(ink,.94f));
                    Text(bounds.x+7,bounds.center.y,tag.name,14,tag.tone,Left,width-11);
                    labelSpace.Add(new Rect(bounds.x-2,bounds.y-2,width+4,26));
                    break;
                }
            }
        }
        void BodyIcon(Destination d,Vector2 p,bool selected)
        {
            if(d.kind==Landmark.Resource)
            {
                var f=sim.fields[d.id];
                var tone=Color.Lerp(ResourceColor(f.good),Color.white,.19f);
                Circle(p,8.5f,ink,4,4);
                Circle(p,8,selected?amber:tone,4,2.2f);
                if(sim.Covered(f))Circle(p,11,mint,10,1.25f);
                if(zoom>4.5f || selected)
                {
                    string label=ResourceName(f.good)+"  "+Rank(f);
                    chartTags.Add((p,label,tone,selected?0:layer==3?1:2));
                }
            }
            else if(d.kind==Landmark.Beacon)
            {
                Circle(p,8,mint,12);Circle(p,3,mint,6);
            }
            else
            {
                Circle(p,6,selected?amber:dim,4,1.4f);
                if(layer==3 && zoom>4)chartTags.Add((p,"N",dim,2));
            }
        }
        void ResourceInfo(Destination item)
        {
            float x=w-334,y=h-210;
            Box(x,y,312,134,Fade(ink,.96f));
            Box(x,y,3,134,cyan);
            x+=15;
            if(item.kind==Landmark.Resource)
            {
                var d=sim.fields[item.id];
                var color=ResourceColor(d.good);
                Text(x,y+21,ResourceName(d.good)+"   "+Rank(d),17,color);
                Text(x,y+50,"Свободно   "+d.Free.ToString("N0")+" / "+d.capacity.ToString("N0"),15,white);
                Gauge(x,y+68,278,(float)d.reserve/d.capacity,color,5);
                Text(x,y+88,"Занято шахтёрами   "+d.claimed,14,dim);
                Text(x,y+113,sim.Covered(d)?"Зонд · приоритет твоих шахтёров":"P    Поставить зонд при подлёте",15,mint,Left,286);
            }
            else
            {
                bool buoy=item.kind==Landmark.Beacon;
                Text(x,y+24,item.Title,17,mint,Left,282);
                Copy(x,y+48,277,buoy?"Радиус 1,06 км. Направляет твоих шахтёров. Подлети на 190 м и нажми P для возврата.":"Подлети и нажми N. Сканер покажет доступные участки в радиусе 1,92 км. У жилы удерживай J.",15,4,white);
            }
        }
    }
}
