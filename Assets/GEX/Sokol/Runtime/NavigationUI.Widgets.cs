using Gex.Universe;
using UnityEngine;
using static Gex.SectorNetwork;
using Sim = Gex.Universe.World;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        void PaintScreen(Rect area,ScreenSetup entry,PanelSlot slot,bool hot)
        {
            if(entry.widget==Readout.Blank){glass.Fill(area,midnight);return;}
            if(entry.widget==Readout.Radar){RadarContact(area,entry,panelPointer,true,out _);return;}
            var id=entry.widget;
            Color color=phosphors[entry.tint];
            float b=area.width, height=area.height;
            bool narrow=slot.shape==PaneShape.Tall;
            int volume=sim.Capacity-sim.Room;
            float boost=ship.boost;
            float speed=Vector3.Dot(ship.Forward,ship.velocity);
            float max=Mathf.Max(1f,ship.CruiseLimit(game.Count(game.engine)));
            float range=(ship.Waypoint-ship.position).magnitude;
            int danger=Mathf.Max(0,sim.danger[ship.sector]-sim.protection[ship.sector]);
            var fraction=id switch
            {
                Readout.Hold=>volume/(float)sim.Capacity, Readout.Reserve=>boost,
                Readout.Health=>sim.Flagship.health*.01f,Readout.Navigation=>range/(Radius*2),
                Readout.Fuel=>sim.Flagship.Fill*.01f,Readout.Danger=>danger*.01f,_=>Mathf.Abs(speed)/max
            };
            bool urgent=(id==Readout.Fuel && sim.Flagship.Fill<=15) || (id==Readout.Health && sim.Flagship.health<40) || (id==Readout.Reserve && boost<.17f) ||
                (id==Readout.Danger && danger>70) || (id==Readout.Hold && sim.Room<2);
            if(urgent)color=bad;
            string display=id switch
            {
                Readout.Hold=>volume+" / "+sim.Capacity,
                Readout.Navigation=>Distance(range),Readout.Flight=>speed.ToString("+0;−0;0"),
                _=>Mathf.RoundToInt(fraction*100)+"%"
            };
            if(slot.Slim)
            {
                SlimGauge(area,entry,slot,color,fraction,display);return;
            }
            float X(float n)=>area.x+b*n;
            float Y(float n)=>area.y+height*n;
            void Bar(float y,float t,Color c)
            {
                glass.Box(area.x+8,Y(y),b-16,5,rim);
                glass.Box(area.x+8,Y(y),Mathf.Clamp01(t)*(b-16),5,c);
            }
            void Large(float y,string text,float size=28)
                =>glass.Label(X(.5f),Y(y),b-14,text,size,white,.5f);
            void Small(float y,string text,Color tone,float sz=16)
                =>glass.Label(X(.5f),Y(y),b-12,text,sz,tone,.5f);
            void Pair(float y,string tag,string text,Color c)
            {
                glass.Label(area.x+8,Y(y),b*.45f-7,tag,narrow?14:15,dim);
                glass.Label(area.xMax-8,Y(y),b*.55f-7,text,16,c,1);
            }
            void ButtonRow(int j,string name,string text,bool on)
            {
                float y=Y(.24f+j*.25f);
                var rect=new Rect(area.x+4,y,b-8,height*.234f);
                bool hit=hot && rect.Contains(panelPointer);
                glass.Fill(rect,Fade(color,hit?.3f:(j%2==0?.085f:.04f)));
                glass.Box(rect.x,y+.12f*rect.height,2,rect.height*.76f,on?color:rim);
                if(narrow)
                    glass.Label(X(.5f),y+.5f*rect.height,b-13,name+" "+text,15,on?white:dim,.5f);
                else
                {
                    glass.Label(rect.x+9,y+.5f*rect.height,b*.52f-8,name,15,white);
                    glass.Label(rect.xMax-6,y+.5f*rect.height,b*.44f-4,text,15,on?color:dim,1);
                }
            }

            string heading=id==Readout.Flight?(ship.mode!=Guidance.Manual?"АВТО":ship.assist?"СТАБ":"ДРЕЙФ"):
                id==Readout.Fuel && sim.Flagship.Plan.Electric?"ЗАРЯД":id==Readout.Market?"РЫНОК":id==Readout.Deposit?"ЖИЛА":Dashboard.Widgets[(int)id].ToUpperInvariant();
            string unit=id switch
            {
                Readout.Flight or Readout.Drift=>"м/с",Readout.Hold=>"м³",Readout.Market=>"кр.",
                Readout.Clock=>"Д"+sim.Date,Readout.Traffic=>Code(ship.sector),
                Readout.Modules or Readout.Power=>sim.Flagship.Plan.size,_=>""
            };
            if(narrow && heading.Length>5)unit="";
            glass.Box(area.x,area.y+2,b,height*.20f,Fade(color,.1f));
            glass.Label(area.x+7,Y(.107f),unit.Length==0?b-14:b*.67f-5,heading,15,color);
            glass.Label(area.xMax-7,Y(.107f),b*.33f-6,unit,14,dim,1);
            switch(id)
            {
                case Readout.Fuel:
                    Large(.385f,display,28);Bar(.54f,fraction,color);
                    Small(.69f,(sim.Flagship.Range*.001f).ToString("0.#")+" км",white);
                    Small(.87f,sim.Flagship.Plan.Electric?"ЗАРЯДКА":"ЗАПРАВКИ",color,14);break;
                case Readout.Flight:
                    Large(.412f,display,31);Bar(.582f,fraction,speed<0?amber:color);
                    Pair(.755f,sim.Flagship.Plan.Electric?"ЗАРЯД":"БАК",sim.Flagship.Fill+"%",sim.Flagship.Fill<=15?bad:white);
                    Bar(.89f,boost,mint);break;
                case Readout.Hold:
                    Large(.413f,display,24);Bar(.57f,fraction,color);
                    int largest=-1;
                    for(int i=0;i<Goods.Count;i++)
                        if(sim.cargo[i]>0 && (largest<0 || sim.cargo[i]>sim.cargo[largest]))largest=i;
                    if(largest>=0)
                    {
                        Small(.74f,Goods.Name[largest]+" ×"+sim.cargo[largest],white);
                        Small(.906f,"Свободно "+sim.Room,dim,14);
                    }
                    else {Pair(.757f,"КОРПУС",sim.Flagship.health+"%",white);Bar(.89f,sim.Flagship.health*.01f,mint);}
                    break;
                case Readout.Navigation:
                    Small(.34f,ship.target.sector==ship.sector?ship.target.Title:"Врата · "+Names[Step(ship.sector,ship.target.sector)],color);
                    Large(.542f,display,24);
                    Bar(.69f,fraction,amber);
                    Small(.859f,ship.mode==Guidance.Pilot?"СТОП":"АВТОПИЛОТ",white,14);break;
                case Readout.Traffic:
                    Neighbours();
                    for(int j=0;j<3;j++)
                    {
                        var v=nearby[j];
                        ButtonRow(j,v==null?"—":v.Serial,v==null?"":Distance(proximity[j]),v!=null);
                    }
                    break;
                case Readout.Modules:
                    ButtonRow(0,"Пушки",game.Count(game.gun).ToString(),game.Count(game.gun)>0);
                    ButtonRow(1,"Тяга",game.Count(game.engine).ToString(),game.Count(game.engine)>0);
                    ButtonRow(2,"Щиты",game.Count(game.shield).ToString(),game.Count(game.shield)>0);break;
                case Readout.Job:
                    if(sim.charter>0)
                    {
                        var who=sim.people[sim.charter-1];
                        Small(.35f,who.name,white,18);
                        Small(.543f,(who.ship>=0?"Высадка":"Посадка")+" · "+Names[sim.sites[who.ship>=0?who.preferred:who.station].sector],color);
                        Small(.786f,"+"+Money(sim.fareHeld+sim.grantHeld),mint,21);
                    }
                    else
                    {
                        var job=sim.jobs.Count>0?sim.jobs[0]:null;
                        if(job==null)
                        {
                            Large(.46f,"Рынок");Small(.708f,"Спрос и цены",color);
                            Small(.886f,"ОТКРЫТЬ",white,13);
                        }
                        else
                        {
                            Small(.34f,Goods.Name[job.good],white,19);
                            Large(.542f,sim.cargo[job.good]+" / "+job.remaining,20);
                            Small(.759f,Names[sim.sites[job.site].sector],color);
                            Bar(.88f,sim.cargo[job.good]/(float)job.remaining,mint);
                        }
                    }
                    break;
                case Readout.Market:
                    int g=entry.product;
                    Small(.34f,Goods.Name[g],color,17);
                    Large(.54f,sim.ticker[g].ToString("N0"),25);
                    Sparkline(area,g,color);break;
                case Readout.Clock:
                    Large(.443f,sim.TimeOfDay,30);
                    Small(.69f,Names[ship.sector],color);Small(.874f,Money(sim.Cash),mint);break;
                case Readout.Drift:
                    var drift=Quaternion.Inverse(ship.attitude)*ship.velocity;
                    float radius=Mathf.Min(b*.35f,height*.264f);
                    var center=new Vector2(X(.5f),Y(.52f));
                    glass.Circle(center,radius,rim,28);
                    glass.Line(center+Vector2.right*radius,center-Vector2.right*radius,rim);
                    glass.Line(center+Vector2.up*radius,center-Vector2.up*radius,rim);
                    var side=new Vector2(drift.x,-drift.y);
                    var dot=center+Vector2.ClampMagnitude(side/75,1)*radius;
                    glass.Line(center,dot,color,2);glass.Circle(dot,4.2f,mint,8,2.4f);
                    Small(.895f,side.magnitude.ToString("0.0"),white,18);break;
                case Readout.Deposit:
                    var seam=LocalDeposit(entry.product);
                    if(seam==null){Small(.48f,"Нет жилы",dim);break;}
                    Small(.335f,Goods.Name[seam.good],color,18);
                    Large(.535f,Distance((seam.pos.Vector()-ship.position).magnitude),24);
                    Bar(.68f,(seam.reserve-seam.claimed)/(float)seam.capacity,color);
                    Small(.85f,game.nearestField==seam.id?"ДОБЫТЬ":"К ЖИЛЕ",white,14);break;
                case Readout.Power:
                    Pair(.345f,"ЩИТ",game.Count(game.shield)+" / "+sim.locker[Goods.Shield],color);
                    Pair(.562f,"ТЯГА",game.Count(game.engine)+" / "+sim.locker[Goods.Engine],white);
                    Pair(.78f,"БУР",sim.locker[Goods.Drill].ToString(),white);
                    Bar(.91f,game.Count(game.shield)/(float)Mathf.Max(1,sim.locker[Goods.Shield]),color);break;
                default:
                    Large(.468f,display,32);Bar(.651f,fraction,color);
                    Small(.85f,id==Readout.Danger?Names[ship.sector]:id==Readout.Reserve?"ФОРСАЖ":sim.Flagship.Serial,color,16);break;
            }
        }

        void Sparkline(Rect area,int item,Color tone)
        {
            int n=sim.sampleCount;
            int Price(int i)=>sim.prices[item*Sim.Samples+(sim.sampleIndex-n+i+Sim.Samples)%Sim.Samples];
            int hi=Goods.Price[item],lo=hi;
            for(int j=0;j<n;j++){int price=Price(j);hi=Mathf.Max(hi,price);lo=Mathf.Min(lo,price);}
            float Y(int p)=>area.yMax-11-area.height*.205f*(p-lo+1)/(hi-lo+2);
            float baseline=Y(Goods.Price[item]);
            glass.Box(area.x+8,baseline,area.width-16,1.5f,rim);
            Vector2 Point(int j)=>new Vector2(area.x+8+j*(area.width-16)/Mathf.Max(1,n-1),Y(Price(j)));
            for(int i=1;i<n;i++)glass.Line(Point(i-1),Point(i),tone,2.1f);
        }

        void SlimGauge(Rect area,ScreenSetup entry,PanelSlot slot,Color32 color,float fraction,string display)
        {
            fraction=Mathf.Clamp01(fraction);
            string label=entry.widget==Readout.Fuel && sim.Flagship.Plan.Electric?"Заряд":Dashboard.Widgets[(int)entry.widget];
            if(slot.shape==PaneShape.Strip)
            {
                glass.Label(area.x+7,area.center.y,64,label,15,color);
                glass.Box(area.x+78,area.center.y-3,area.width-147,6,rim);
                glass.Box(area.x+78,area.center.y-3,(area.width-147)*fraction,6,color);
                glass.Label(area.xMax-6,area.center.y,57,display,16,white,1);
            }
            else
            {
                string key=entry.widget switch
                {
                    Readout.Reserve=>"Ф",Readout.Health=>"К",Readout.Hold=>"Т",Readout.Navigation=>"М",
                    Readout.Fuel=>sim.Flagship.Plan.Electric?"Э":"Б",Readout.Danger=>"!",_=>"V"
                };
                glass.Label(area.center.x,area.y+13,area.width-4,key,16,color,.5f);
                for(int i=0;i<12;i++)
                {
                    float height=(area.height-46)/12;
                    glass.Box(area.x+6,area.yMax-22-height*(i+1),area.width-12,height-2,
                        fraction*12>i?color:rim);
                }
                glass.Label(area.center.x,area.yMax-11,area.width-2,Mathf.RoundToInt(fraction*100).ToString(),14,white,.5f);
            }
        }
    }
}
