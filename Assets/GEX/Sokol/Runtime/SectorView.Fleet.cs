using Gex.Universe;
using UnityEngine;
using static Gex.SectorNetwork;

namespace Gex
{
    public sealed partial class SectorView
    {
        GameObject ShipType(Vessel v)
        {
            int key=(int)v.hull*10+v.owner;
            if(prototypes.TryGetValue(key,out var found)) return found;
            var panel=paint[v.owner]; var light=lights[v.owner];
            var role=v.Plan.duty;
            bool civilian=role==Duty.Trade || role==Duty.Transport;
            Part(steel,Vector3.zero,new Vector3(3.2f,2.4f,14));
            Part(white,new Vector3(0,1.3f,3.8f),new Vector3(3.4f,1.4f,5),Quaternion.Euler(12,0,0));
            Part(glass,new Vector3(0,1.95f,4.7f),new Vector3(2.6f,1,2.8f),Quaternion.Euler(13,0,0));
            Part(light,new Vector3(0,1.82f,6.1f),new Vector3(2,.17f,.22f));
            switch(v.owner)
            {
                case 2:
                    Ring(Vector3.back*2,Quaternion.identity,5.1f,.65f,paint[4],light,18);
                    Ring(Vector3.forward*3,Quaternion.identity,4.4f,.55f,glass,light,18);
                    break;
                case 3:
                    Part(panel,Vector3.back,new Vector3(2,11,5));
                    for(int i=0;i<6;i++) Rod(steel,Vector3.zero,Quaternion.AngleAxis(i*60,Vector3.forward)*Vector3.up*5,1.1f);
                    break;
                case 4:
                    for(int i=0;i<5;i++)
                        Part(i%2==0?panel:steel,new Vector3(.9f*i-3,i%2,-4+i*2),new Vector3(4,4,2.8f),
                            Quaternion.Euler(i*8,0,i*30),PrimitiveType.Sphere);
                    break;
                case 5:
                    for(int i=-2;i<=2;i++)
                        Part(i%2==0?panel:white,Vector3.forward*(i*2.7f),new Vector3(3.8f,3.45f,2.1f));
                    break;
                default:
                    Part(panel,Vector3.down*.5f,new Vector3(5,1.3f,10));
                    break;
            }
            for(int side=-1;side<=1;side+=2)
            {
                var outboard=Vector3.right*side;
                Part(steel,outboard*2.9f+Vector3.back*4,new Vector3(1.9f,2.2f,6.5f));
                Part(panel,outboard*2.9f+Vector3.back*3.6f,new Vector3(2.1f,2.3f,3));
                Part(route,outboard*2.9f+Vector3.back*7.4f,new Vector3(1.2f,1.1f,.45f));
                Part(light,outboard*2.9f+Vector3.back*7.9f,new Vector3(.38f,.36f,1.4f));
                if(civilian)
                {
                    for(int i=-1;i<=1;i++)
                    {
                        var z=outboard*3+Vector3.forward*(1+i*3.4f);
                        Part(i==0?panel:white,z,new Vector3(2.8f,3.85f,3.2f));
                        Part(role==Duty.Transport?light:steel,z+outboard*1.41f,new Vector3(.13f,.64f,2.6f));
                    }
                }
                else if(role==Duty.Build)
                {
                    Part(orange,outboard*4+Vector3.forward,new Vector3(1.4f,2.4f,16));
                    for(int i=-2;i<=2;i++)
                        Rod(steel,Vector3.forward*i*3,outboard*4+Vector3.forward*(i*3+1),.6f);
                    Part(lit,outboard*4+Vector3.forward*9,Vector3.one);
                }
                else if(role==Duty.Ore || role==Duty.Gas)
                {
                    Part(panel,outboard*3+Vector3.forward*2,new Vector3(2.6f,3.1f,6));
                    Part(white,outboard*3+Vector3.forward*6,new Vector3(.8f,1,5));
                    Part(role==Duty.Ore?orange:route,outboard*3+Vector3.forward*8,new Vector3(1.55f,1.4f,1.8f),
                        Quaternion.Euler(90,0,0),PrimitiveType.Cylinder);
                }
                else
                {
                    bool deck=v.hull==Hull.Carrier;
                    Part(panel,outboard*4,new Vector3(deck?5:6,.7f,deck?14:4),Quaternion.Euler(0,side*(deck?0:22),0));
                    Part(steel,outboard*4.4f+Vector3.forward*3,new Vector3(.55f,.5f,6));
                    Part(light,outboard*4.4f+Vector3.forward*6,new Vector3(.35f,.35f,.5f));
                    if(deck) Part(lit,outboard*5+Vector3.up*.39f,new Vector3(.14f,.12f,12));
                }
            }
            return Template(key,v.Plan.name);
        }

        void Reconcile()
        {
            var w=game.world;
            remove.Clear();
            foreach(var pair in craft)
            {
                var v=w.ships[pair.Key];
                if(v.Active && v.sector==active)continue;
                Destroy(pair.Value);remove.Add(pair.Key);
            }
            foreach(int i in remove)craft.Remove(i);
            foreach(var v in w.ships)
            {
                if(!v.Active || v.sector!=active || craft.ContainsKey(v.id))continue;
                var obj=Instantiate(ShipType(v),transform);
                obj.name=v.CallSign+" · "+v.Plan.name;
                obj.transform.localScale=Vector3.one*(v.Plan.size switch { "M"=>2.1f,"L"=>3.6f,"XL"=>5.1f,_=>1.15f });
                obj.SetActive(true);
                craft.Add(v.id,obj);
            }
            foreach(var s in w.sites)
            {
                if(s.sector!=active || s.id<Size) continue;
                int stage=!s.Building ? 3 : s.buildLeft==s.Plan.seconds ? 0 : s.buildLeft>s.Plan.seconds/2 ? 1 : 2;
                if(facilities.TryGetValue(s.id,out var obj))
                {
                    if(stages[s.id]==stage)continue;
                    Destroy(obj);
                }
                obj=Instantiate(StationType(s,stage),regions[active].transform);
                obj.transform.SetPositionAndRotation(s.pos.Vector(),Quaternion.Euler(s.id%17-8,s.id*37,s.id%19-9));
                obj.name=s.name; obj.SetActive(true);
                facilities[s.id]=obj; stages[s.id]=stage;
            }
            seenTick=w.tick; stationCount=w.sites.Count; player=w.personalShip;
        }

        void Synchronize()
        {
            var w=game.world;
            if(active<0 || w==null)return;
            if(seenTick!=w.tick || stationCount!=w.sites.Count || player!=w.personalShip) Reconcile();
            foreach(var pair in craft)
            {
                var obj=pair.Value;
                var v=w.ships[pair.Key];
                if(v.id==w.personalShip)
                {
                    bool visible=!game.cockpit && !game.IsSokol;
                    if(obj.activeSelf!=visible)obj.SetActive(visible);
                    if(visible)obj.transform.SetPositionAndRotation(game.flight.position,game.flight.attitude);
                    continue;
                }
                if(!obj.activeSelf)obj.SetActive(true);
                var p=Vector3.Lerp(v.last.Vector(),v.pos.Vector(),game.fraction);
                var forward=v.facing.Vector();
                if(forward.sqrMagnitude<.01f) forward=Vector3.forward;
                var q=Quaternion.LookRotation(forward,Mathf.Abs(forward.y)>.99f?Vector3.right:Vector3.up);
                obj.transform.SetPositionAndRotation(p,Quaternion.Slerp(obj.transform.rotation,q,1-Mathf.Exp(-Time.deltaTime*6)));
            }
        }

        public void Rewind()
        {
            foreach(var obj in craft.Values) if(obj)Destroy(obj);
            foreach(var obj in facilities.Values) if(obj)Destroy(obj);
            craft.Clear(); facilities.Clear(); seenTick=-1;
            Show(game.flight.sector);
        }

        public void Harvest(Deposit d,Vector3 origin)
        {
            var beam=new GameObject("Добыча").AddComponent<LineRenderer>();
            beam.transform.SetParent(transform,false);
            beam.sharedMaterial=d.good==Goods.Gas ? route : lit;
            beam.startWidth=.45f;beam.endWidth=1.6f;
            beam.SetPosition(0,origin+game.flight.attitude*new Vector3(3,-1,5));
            beam.SetPosition(1,d.pos.Vector());
            Destroy(beam.gameObject,.32f);
        }
    }
}
