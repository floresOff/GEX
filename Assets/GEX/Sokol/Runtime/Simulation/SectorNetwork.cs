using UnityEngine;
using Gex.Universe;

namespace Gex
{
    // One active local space. The overview and the scene use the same positions and links.
    public static class SectorNetwork
    {
        public const int Size=Atlas.Count;
        public const float Radius=3200, GateDistance=Atlas.GateDistance, Aperture=98;
        public static readonly string[] Names=Atlas.Names, Ports=Atlas.Ports, Belts=Atlas.Belts;
        public static readonly Color[] Factions={new Color32(94,187,255,255),new Color32(69,224,198,255),
            new Color32(175,144,255,255),new Color32(175,214,99,255),new Color32(255,182,68,255),
            new Color32(253,120,99,255),new Color32(105,245,191,255)};
        public static readonly Color[] Colors=System.Array.ConvertAll(Atlas.Rulers,n=>Factions[n]);
        public static Vector3 Vector(this Place p)=>new Vector3(p.x,p.y,p.z);
        public static Place Coordinates(this Vector3 p)=>new Place(p.x,p.y,p.z);
        public static readonly Vector2[] Hex=System.Array.ConvertAll(Atlas.Hex,p=>new Vector2(p.x,p.z));
        public static readonly Vector3[] Port=System.Array.ConvertAll(Atlas.Port,Vector);
        public static readonly Vector3[] Belt=System.Array.ConvertAll(Atlas.Belt,Vector);
        public static int Next(int s)=>Atlas.Links[s][0];
        public static int Prev(int s)=>Atlas.Links[s].Length>1?Atlas.Links[s][1]:Next(s);
        public static int Step(int s,int destination)=>Atlas.Step(s,destination);
        public static Vector3 Gate(int s,int to)=>Atlas.Gate(s,to).Vector();
        // Quadratic guideway through the sector centre, shared by simulation, rendering and map.
        public static Vector3 Lane(int s,float t)
        {
            var a=Gate(s,Prev(s)); var b=Gate(s,Next(s));
            return (1-2*t)*((1-t)*a-t*b);
        }
        public static Vector3 Tangent(int s,float t)=>
            (4*t-3)*Gate(s,Prev(s))+(4*t-1)*Gate(s,Next(s));
        public static float Nearest(int s,Vector3 position)
        {
            float best=float.MaxValue, t=0;
            for(int i=1;i<100;i++)
            {
                float sq=(Lane(s,i*.01f)-position).sqrMagnitude;
                if(sq<best){best=sq;t=i*.01f;}
            }
            return t;
        }
        public static bool Crossed(Vector3 a,Vector3 b,Vector3 gate)
        {
            var normal=gate.normalized;
            float start=Vector3.Dot(a-gate,normal), end=Vector3.Dot(b-gate,normal);
            if(start*end>0 || Mathf.Abs(start-end)<.00001f) return false;
            return (Vector3.Lerp(a,b,start/(start-end))-gate).sqrMagnitude<Aperture*Aperture;
        }
    }

    public enum Landmark { Port, Belt, ForwardGate, ReturnGate, Point, BranchGate, Facility, Resource, Ship }
    [System.Serializable]
    public struct Destination
    {
        public int sector;
        public Landmark kind;
        public Vector3 point;
        public int id;
        public string label;
        public Destination(int s,Landmark k,Vector3 p=default,int id=-1,string label=null)
        {sector=s;kind=k;point=p;this.id=id;this.label=label;}
        public static Destination For(Station s)=>new(s.sector,s.id<Atlas.Count?Landmark.Port:Landmark.Facility,s.pos.Vector(),s.id,s.name);
        public static Destination For(Deposit d)=>new(d.sector,Landmark.Resource,d.pos.Vector(),d.id,Goods.Name[d.good]);
        public static Destination For(Vessel v)=>new(v.sector,Landmark.Ship,v.pos.Vector(),v.id,v.CallSign);
        public static Destination GateAt(int sector,int index)=>
            new(sector,index==0 ? Landmark.ForwardGate : index==1 ? Landmark.ReturnGate : Landmark.BranchGate,
                default,index<2 ? -1 : Atlas.Links[sector][index]);
        public int Other => kind==Landmark.BranchGate && id>=0 ? id :
            kind==Landmark.ReturnGate?SectorNetwork.Prev(sector):SectorNetwork.Next(sector);
        public bool IsGate => kind==Landmark.ForwardGate || kind==Landmark.ReturnGate || kind==Landmark.BranchGate;
        public bool IsStation => kind==Landmark.Port || kind==Landmark.Facility;
        public Vector3 Position => kind switch
        {
            Landmark.Port=>SectorNetwork.Port[sector], Landmark.Belt=>SectorNetwork.Belt[sector],
            Landmark.Point or Landmark.Facility or Landmark.Resource or Landmark.Ship=>point, _=>SectorNetwork.Gate(sector,Other)
        };
        public string Title => kind switch
        {
            Landmark.Port=>SectorNetwork.Ports[sector], Landmark.Belt=>SectorNetwork.Belts[sector],
            Landmark.Point=>"Путевая точка", Landmark.Facility or Landmark.Resource or Landmark.Ship=>label, _=>((Atlas.OnRing(sector) && kind==Landmark.ForwardGate)?"Кольцо · ":"Врата · ")+SectorNetwork.Names[Other]
        };
        public Vector3 Aim(int current)=>current==sector ? Position : SectorNetwork.Gate(current,SectorNetwork.Step(current,sector));
    }
}
