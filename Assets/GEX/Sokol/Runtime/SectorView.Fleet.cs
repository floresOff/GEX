using Gex.Universe;
using UnityEngine;
using static Gex.SectorNetwork;

namespace Gex
{
    public sealed partial class SectorView
    {
        GameObject ShipType(Vessel v,int key)
        {
            if(prototypes.TryGetValue(key,out var found)) return found;
            int yard=Manufacturer(v);
            FrameKit(v,paint[yard],lights[yard]);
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
            foreach(int i in remove){craft.Remove(i);fitted.Remove(i);}
            foreach(var v in w.ActiveShips)
            {
                if(!v.Active || v.sector!=active)continue;
                int variant=Variant(v);
                if(craft.TryGetValue(v.id,out var existing))
                {
                    if(fitted[v.id]==variant)continue;
                    existing.SetActive(false);
                    Destroy(existing);
                }
                fitted[v.id]=variant;
                var obj=Instantiate(ShipType(v,variant),transform);
                obj.name=v.CallSign+" · "+v.Plan.name;
                obj.transform.localScale=Vector3.one*(v.Plan.size switch { "M"=>2.1f,"L"=>3.6f,"XL"=>5.1f,_=>1.15f });
                obj.SetActive(true);
                craft[v.id]=obj;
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

        int salvoTick=-1;
        void Tracers(Gex.Universe.World w)
        {
            if(salvoTick==w.tick)return;
            salvoTick=w.tick;
            foreach(var pair in craft)
            {
                var v=w.ships[pair.Key];
                if(v.lastShot!=w.tick || v.shotAt<=0 || v.shotAt>w.ships.Count)continue;
                var target=w.ships[v.shotAt-1];
                if(target.sector!=active)continue;
                var beam=new GameObject("Орудия · "+v.CallSign).AddComponent<LineRenderer>();
                beam.transform.SetParent(transform,false);
                beam.sharedMaterial=lights[Manufacturer(v)];
                beam.startWidth=.66f;beam.endWidth=1.1f;
                beam.positionCount=2;
                beam.SetPosition(0,v.pos.Vector());
                beam.SetPosition(1,target.pos.Vector());
                Destroy(beam.gameObject,.37f);
            }
        }

        void Synchronize()
        {
            var w=game.world;
            if(active<0 || w==null)return;
            if(seenTick!=w.tick || stationCount!=w.sites.Count || player!=w.personalShip ||
                !fitted.TryGetValue(w.personalShip,out int current) || current!=Variant(w.Flagship))Reconcile();
            Tracers(w);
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
                var p=v.Sample(game.fraction).Vector();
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
            craft.Clear(); fitted.Clear(); facilities.Clear(); seenTick=-1;
            Show(game.flight.sector);
            RefreshTerrain();
            UpdateSun();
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
