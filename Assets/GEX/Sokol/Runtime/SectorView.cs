using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static Gex.SectorNetwork;

namespace Gex
{
    // Bake static kits by material once, keep only the current sector visible.
    public sealed class SectorView : MonoBehaviour
    {
        readonly Dictionary<PrimitiveType,Mesh> shapes=new();
        readonly Dictionary<Material,List<CombineInstance>> batches=new();
        readonly List<Object> owned=new();
        readonly GameObject[] regions=new GameObject[Size];
        readonly Transform[] traffic=new Transform[8];
        Material steel,white,orange,lit,glass,rock,skyMat,route,signal;
        Transform sky;
        int active=-1;
        Material Paint(Material source,Color color)
        {
            var m=new Material(source);
            m.SetColor("_BaseColor",color);
            owned.Add(m);
            return m;
        }
        public void Setup(SokolDemo game)
        {
            var baseMat=game.ship.glazing.transform.parent.Find("Armor").GetComponent<Renderer>().sharedMaterials[1];
            steel=Paint(baseMat,new Color32(47,64,86,255));
            white=Paint(baseMat,new Color32(204,207,207,255));
            orange=Paint(baseMat,new Color32(240,136,37,255));
            glass=Paint(baseMat,new Color32(34,68,124,255));
            rock=Paint(baseMat,new Color32(116,109,108,255));
            lit=Paint(game.starlight,new Color(1.7f,1.36f,.81f));
            route=Paint(game.starlight,new Color(.15f,.89f,1.3f));
            var dome=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(dome.GetComponent<Collider>());
            sky=dome.transform;
            sky.name="Пересечение";
            sky.SetParent(transform,false);
            sky.localScale=Vector3.one*18000;
            skyMat=new Material(Resources.Load<Shader>("DeepSpace"));
            owned.Add(skyMat);
            dome.GetComponent<Renderer>().sharedMaterial=skyMat;
            for(int i=0;i<traffic.Length;i++)
            {
                var craft=GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(craft.GetComponent<Collider>());
                craft.GetComponent<Renderer>().sharedMaterial=i%2==0?lit:route;
                traffic[i]=craft.transform;
                traffic[i].SetParent(transform,false);
                traffic[i].localScale=new Vector3(1.7f,1.7f,12);
            }
            Show(0);
        }
        Mesh Shape(PrimitiveType type)
        {
            if(shapes.TryGetValue(type,out var mesh))return mesh;
            var temp=GameObject.CreatePrimitive(type);
            mesh=temp.GetComponent<MeshFilter>().sharedMesh;
            temp.SetActive(false); Destroy(temp);
            shapes[type]=mesh;
            return mesh;
        }
        void Part(Material mat,Vector3 pos,Vector3 scale,Quaternion rot=default,PrimitiveType type=PrimitiveType.Cube)
        {
            if(rot.Equals(default(Quaternion)))rot=Quaternion.identity;
            if(!batches.TryGetValue(mat,out var list)) batches.Add(mat,list=new());
            list.Add(new CombineInstance { mesh=Shape(type),transform=Matrix4x4.TRS(pos,rot,scale) });
        }
        void Rod(Material mat,Vector3 a,Vector3 b,float w)
        {
            Part(mat,(a+b)*.5f,new Vector3(w,w,(b-a).magnitude+.05f),Quaternion.LookRotation(b-a));
        }
        void Ring(Vector3 center,Quaternion facing,float r,float width,Material main,Material accent,int pieces)
        {
            for(int i=0;i<pieces;i++)
            {
                var q=facing*Quaternion.AngleAxis(360f*i/pieces,Vector3.forward);
                var radial=q*Vector3.up;
                float length=2*r*Mathf.Tan(Mathf.PI/pieces);
                Part(i%6==0?orange:main,center+radial*r,new Vector3(length*.984f,width,width*1.55f),q);
                Part(accent,center+radial*(r-width*.54f),new Vector3(length*.84f,width*.15f,width*1.58f),q);
            }
        }
        void Station(int s)
        {
            var c=Port[s];
            var q=Quaternion.Euler(12+15*s,24+38*s,10+s*13);
            Part(steel,c,new Vector3(41,76,41),q,PrimitiveType.Cylinder);
            for(int k=-2;k<=2;k++)
            {
                var hub=c+q*Vector3.up*(k*31);
                float r=k==0?105:68;
                if(k==0 || (s==1 && Mathf.Abs(k)==1) || (s==3 && Mathf.Abs(k)==2))
                {
                    Ring(hub,q*Quaternion.Euler(90,0,0),r,15,white,signal,36);
                    for(int i=0;i<6;i++)Rod(steel,hub,hub+q*Quaternion.Euler(0,60*i,0)*Vector3.forward*r,8);
                }
                Part(k==0?orange:white,hub,new Vector3(50,9,50),q,PrimitiveType.Cylinder);
                Part(signal,hub+q*Vector3.up*10,new Vector3(51,1.4f,51),q,PrimitiveType.Cylinder);
            }
            for(int sign=-1;sign<=1;sign+=2)
            {
                var p=c+q*new Vector3(0,43*sign,0);
                Rod(steel,p,p+q*Vector3.right*sign*163,6);
                for(int i=0;i<4;i++)
                {
                    var panel=p+q*new Vector3(sign*(81+i*24),0,0);
                    Part(white,panel,new Vector3(23,2,68),q);
                    for(int k=-3;k<=3;k++)
                        Part(glass,panel+q*new Vector3(0,0,k*9.5f),new Vector3(21,2.4f,9),q);
                }
            }
            if(s==2) Ring(c,q,135,9,steel,signal,48);
            for(int i=0;i<5;i++)
            {
                var antenna=c+q*new Vector3(i*5-10,81,3);
                var tip=antenna+q*Vector3.up*(24+8*(i%3));
                Rod(white,antenna,tip,1.8f); Part(lit,tip,Vector3.one*3);
            }
        }
        void Build(int s)
        {
            var root=regions[s]=new GameObject(Names[s]);
            root.transform.SetParent(transform,false);
            signal=Paint(route,Colors[s]*1.3f);
            Station(s);
            foreach(int to in new[]{Next(s),Prev(s)})
            {
                var gate=Gate(s,to);
                var face=Quaternion.LookRotation(gate);
                Ring(gate,face,116,24,steel,route,36);
                Ring(gate+gate.normalized*18,face,115,8,white,signal,36);
                for(int i=0;i<8;i++)
                {
                    var q=face*Quaternion.Euler(0,0,i*45);
                    Part(white,gate+q*Vector3.up*134,new Vector3(14,32,55),q);
                    Part(orange,gate+q*Vector3.up*149,new Vector3(15,9,57),q);
                    Part(route,gate+q*Vector3.up*152,new Vector3(5,5,61),q);
                }
            }
            for(int j=1;j<80;j++)
            {
                float t=j/80f;
                var pos=Lane(s,t);
                var f=Quaternion.LookRotation(Tangent(s,t));
                if(j%5==0) Ring(pos,f,46,2,steel,route,18);
                foreach(int sign in new[]{-1,1})
                {
                    var p=pos+f*new Vector3(36*sign,-21,0);
                    Part(route,p,new Vector3(.65f,.7f,21),f);
                    Part(steel,p+Vector3.down*1.2f,new Vector3(2,1.5f,28),f);
                }
            }
            var rng=new System.Random(137*s+83);
            float Range(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
            for(int i=0;i<110;i++)
            {
                var p=Belt[s]+new Vector3(Range(-720,720),Range(-245,245),Range(-670,670));
                float a=Range(7,51);
                if((Lane(s,Nearest(s,p))-p).magnitude<160)continue;
                for(int j=0;j<3;j++)
                    Part(rock,p+Vector3.up*j*a*.2f,new Vector3(a*1.4f,a*.82f,a),Quaternion.Euler(Range(0,180),Range(0,180),Range(0,180)));
            }
            for(int i=0;i<630;i++)
            {
                var pos=new Vector3(Range(-1650,1650),Range(-555,555),Range(-1650,1650));
                Part(i%5==0?lit:rock,pos,Vector3.one*Range(.6f,3.8f));
            }
            foreach(var pair in batches)
            {
                Mesh mesh=new Mesh {name=Names[s], indexFormat=IndexFormat.UInt32};
                mesh.CombineMeshes(pair.Value.ToArray(),true,true);
                mesh.RecalculateBounds(); owned.Add(mesh);
                var obj=new GameObject("Structure");
                obj.transform.SetParent(root.transform,false);
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                obj.AddComponent<MeshRenderer>().sharedMaterial=pair.Key;
            }
            batches.Clear();
        }
        public void Show(int s)
        {
            if(active==s)return;
            if(active>=0) regions[active].SetActive(false);
            if(!regions[s])Build(s);
            active=s; regions[s].SetActive(true);
            skyMat.SetColor("_Tint",Colors[s]);skyMat.SetFloat("_Index",s);
        }
        public void Follow(Vector3 eye,float clock)
        {
            sky.position=eye;
            for(int i=0;i<traffic.Length;i++)
            {
                float t=Mathf.Repeat(clock*.064f+i*.133f,1);
                var q=Quaternion.LookRotation(Tangent(active,t));
                traffic[i].SetPositionAndRotation(Lane(active,t)+q*new Vector3(i%2==0?23:-23,12,0),q);
            }
        }
        void OnDestroy(){foreach(var o in owned)if(o)Destroy(o);}
    }
}
