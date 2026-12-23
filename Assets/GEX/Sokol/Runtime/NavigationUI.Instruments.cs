using Gex.Universe;
using UnityEngine;
using static Gex.SectorNetwork;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        // Instrument faces in the temporary Cockpit mesh. Only draw them when viewed
        // through PilotEye. No mesh, prefab, socket or pilot transform is modified.
        Rect Display(int index)
        {
            var root=game.ship.transform;
            var center=new Vector3(index*.46f,.94f,3.644f);
            var p=game.View.WorldToViewportPoint(root.TransformPoint(center+new Vector3(-.18f,.122f,0)));
            var q=game.View.WorldToViewportPoint(root.TransformPoint(center+new Vector3(.18f,-.122f,0)));
            return Rect.MinMaxRect(p.x*w,(1-p.y)*h,q.x*w,(1-q.y)*h);
        }

        void Cockpit()
        {
            if(!game.cockpit || !game.ship.pilotEye)return;
            var left=Display(-1);
            var radar=Display(0);
            var right=Display(1);
            if(left.width<112 || radar.yMax>h || right.xMax>w || left.x<0)return;
            void Backplate(Rect area)
            {
                Box(area.x,area.y,area.width,area.height,new Color32(6,23,37,255));
                Box(area.x,area.y,area.width,2,Fade(cyan,.63f));
                Box(area.x,area.yMax-2,area.width,2,Fade(faint,.84f));
                Box(area.x,area.y,area.width,area.height*.28f,Fade(cyan,.055f));
            }
            Backplate(left);Backplate(radar);Backplate(right);
            int size=left.width<141?13:15;
            string reading=ship.mode!=Guidance.Manual?"АВТО":ship.assist?"СТАБ":"ДРЕЙФ";
            float speed=Vector3.Dot(ship.Forward,ship.velocity);
            Text(left.x+9,left.y+left.height*.15f,reading,size,cyan,Left,left.width*.55f);
            Text(left.xMax-8,left.y+left.height*.15f,"м/с",size,dim,RightAlign,left.width*.38f);
            Text(left.center.x,left.y+left.height*.43f,speed.ToString("+0;−0;0"),size+9,white,Center,left.width-4);
            var max=Mathf.Max(1,ship.CruiseLimit(game.Count(game.engine)));
            Gauge(left.x+9,left.y+left.height*.59f,left.width-18,Mathf.Abs(speed)/max,speed<0?amber:cyan,4);
            Text(left.x+9,left.y+left.height*.79f,"ФОРСАЖ",size-1,dim,Left,left.width*.61f);
            Text(left.xMax-8,left.y+left.height*.79f,$"{ship.boost*100:0}%",size,white,RightAlign,left.width*.39f);
            Gauge(left.x+9,left.y+left.height*.9f,left.width-18,ship.boost,ship.boost<.25f?amber:mint,3);

            int used=sim.Capacity-sim.Room;
            Text(right.x+9,right.y+right.height*.15f,"ТРЮМ",size,cyan,Left,right.width*.56f);
            Text(right.xMax-8,right.y+right.height*.15f,"м³",size,dim,RightAlign,right.width*.4f);
            Text(right.center.x,right.y+right.height*.43f,used+" / "+sim.Capacity,size+4,white,Center,right.width-4);
            Gauge(right.x+9,right.y+right.height*.59f,right.width-18,used/(float)sim.Capacity,sim.Room<4?amber:mint,4);
            Text(right.x+9,right.y+right.height*.79f,"КОРПУС",size-1,dim,Left,right.width*.61f);
            Text(right.xMax-8,right.y+right.height*.79f,sim.Flagship.health+"%",size,white,RightAlign,right.width*.4f);
            Gauge(right.x+9,right.y+right.height*.9f,right.width-18,sim.Flagship.health*.01f,mint,3);
            Scanner(radar);
        }

        void Scanner(Rect area)
        {
            float radius=area.height*.435f;
            Vector2 origin=area.center;
            var inverse=Quaternion.Inverse(ship.attitude);
            const float reach=1450f;
            Circle(origin,radius,Fade(cyan,.55f),36,1.3f);
            Circle(origin,radius*.5f,Fade(cyan,.3f),24,1.2f);
            Line(origin-Vector2.up*radius,origin+Vector2.up*radius,Fade(dim,.3f),1);
            Line(origin-Vector2.right*radius,origin+Vector2.right*radius,Fade(dim,.3f),1);
            void Echo(Vector3 world,Color color,bool chosen,bool site)
            {
                Vector3 p=inverse*(world-ship.position);
                if(!chosen && p.sqrMagnitude>reach*reach)return;
                Vector2 pos=origin+Vector2.ClampMagnitude(new Vector2(p.x,-p.z)/reach,1)*radius;
                if(chosen)
                {
                    Circle(pos,4.6f,amber,4,1.9f);
                    if(Mathf.Abs(p.y)>80)
                        Line(pos,pos+Vector2.down*Mathf.Clamp(p.y/55,-9,9),amber,1.7f);
                }
                else if(site)Circle(pos,3,color,6,1.35f);
                else Box(pos.x-1.6f,pos.y-1.6f,3.2f,3.2f,color);
            }
            foreach(var s in sim.LocalStations(ship.sector))
                Echo(s.pos.Vector(),s.owner==Atlas.Player?mint:dim,false,true);
            foreach(var v in sim.ships)
                if(v.Active && v.id!=sim.personalShip && v.sector==ship.sector && v.dock<0)
                    Echo(Vector3.Lerp(v.last.Vector(),v.pos.Vector(),game.fraction),v.owner==Atlas.Player?mint:cyan,false,false);
            Echo(ship.mode==Guidance.Highway?Gate(ship.sector,Next(ship.sector)):ship.Waypoint,amber,true,false);
            Arrow(origin,Vector2.down,4,white);
            float a=(sim.tick+game.fraction)*1.3f;
            Line(origin,origin+new Vector2(Mathf.Sin(a),-Mathf.Cos(a))*radius,Fade(cyan,.58f),1.6f);
            Box(area.x+6,area.yMax-9,15,2,mint);
            Box(area.xMax-21,area.yMax-9,15,2,amber);
        }
    }
}
