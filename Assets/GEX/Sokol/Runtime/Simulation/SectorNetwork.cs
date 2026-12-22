using UnityEngine;

namespace Gex
{
    // One active local space. The overview and the scene use the same positions and links.
    public static class SectorNetwork
    {
        public const int Size=4;
        public const float Radius=3200, GateDistance=2400, Aperture=98;
        public static readonly string[] Names={"Рубеж","Веретено","Маяк","Каскад"};
        public static readonly string[] Ports={"Терминал «Восход»","Верфь «Контур»","Обсерватория «Око»","Док «Дельта»"};
        public static readonly string[] Belts={"Каменный пояс","Отвалы верфи","Пылевое кольцо","Ледяное поле"};
        public static readonly Color[] Colors={new Color32(62,213,235,255),new Color32(249,173,85,255),
            new Color32(160,139,255,255),new Color32(83,228,175,255)};
        public static readonly Vector2[] Hex={new(-1.5f,0),new(0,.8660254f),new(1.5f,0),new(0,-.8660254f)};
        public static readonly Vector3[] Port={new(-350,48,575),new(680,-60,300),new(-615,105,-570),new(590,100,-410)};
        public static readonly Vector3[] Belt={new(1200,-130,-1050),new(-1500,125,800),new(1470,-90,720),new(-1120,85,-1220)};
        public static int Next(int s)=>(s+1)%Size;
        public static int Prev(int s)=>(s+Size-1)%Size;
        public static int Step(int s,int destination)=>destination==Prev(s)?Prev(s):Next(s);
        public static Vector3 Gate(int s,int to)
        {
            var d=(Hex[to]-Hex[s]).normalized;
            return new Vector3(d.x,0,d.y)*GateDistance;
        }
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

    public enum Landmark { Port, Belt, ForwardGate, ReturnGate, Point }
    public struct Destination
    {
        public int sector;
        public Landmark kind;
        public Vector3 point;
        public Destination(int s,Landmark k,Vector3 p=default){sector=s;kind=k;point=p;}
        public int Other => kind==Landmark.ReturnGate?SectorNetwork.Prev(sector):SectorNetwork.Next(sector);
        public bool IsGate => kind==Landmark.ForwardGate || kind==Landmark.ReturnGate;
        public Vector3 Position => kind switch
        {
            Landmark.Port=>SectorNetwork.Port[sector], Landmark.Belt=>SectorNetwork.Belt[sector],
            Landmark.Point=>point, _=>SectorNetwork.Gate(sector,Other)
        };
        public string Title => kind switch
        {
            Landmark.Port=>SectorNetwork.Ports[sector], Landmark.Belt=>SectorNetwork.Belts[sector],
            Landmark.Point=>"Путевая точка", _=>"Врата • "+SectorNetwork.Names[Other]
        };
        public Vector3 Aim(int current)=>current==sector ? Position : SectorNetwork.Gate(current,SectorNetwork.Step(current,sector));
    }
}
