using System.Collections.Generic;
using Gex.Universe;
using UnityEngine;
using UnityEngine.Rendering;
using static Gex.SectorNetwork;

namespace Gex
{
    public sealed partial class SectorView
    {
        readonly Dictionary<int,GameObject> prototypes=new();
        readonly Dictionary<int,GameObject> craft=new(), facilities=new();
        readonly List<int> remove=new();
        Material frost, quartz, pitch, mist, hazard;
        readonly Material[] paint=new Material[Atlas.Nations+1], lights=new Material[Atlas.Nations+1];
        Mesh mineral;
        int seenTick=-1, player=-1, stationCount;
        int[] stages=new int[Atlas.Count*20];

        void Palette(Material baseMat)
        {
            var hues=new Color[] { new Color32(255,176,68,255),new Color32(179,233,238,255),
                new Color32(106,141,255,255),new Color32(140,184,99,255),new Color32(240,197,135,255),
                new Color32(255,94,59,255),new Color32(74,244,197,255) };
            for(int i=0;i<paint.Length;i++)
            {
                paint[i]=Paint(baseMat,hues[i]); lights[i]=Paint(route,hues[i]*1.7f);
            }
            mist=new Material(Resources.Load<Shader>("DriftGas"));
            owned.Add(mist);
            frost=Paint(baseMat,new Color32(151,213,236,255));
            pitch=Paint(baseMat,new Color32(42,38,47,255));
            quartz=Paint(baseMat,new Color32(181,124,224,255));
            hazard=Paint(route,new Color(2,.36f,.04f));
            mineral=RockMesh();
            PrepareKits(baseMat);
        }

        Mesh RockMesh()
        {
            const int count=8;
            var points=new Vector3[2*count+2];
            var rng=new System.Random(611);
            for(int i=0;i<count*2;i++)
            {
                float a=(i+(i<count ? 0f : .45f))*2*Mathf.PI/count;
                float r=.36f+.2f*(float)rng.NextDouble();
                points[i]=new Vector3(Mathf.Cos(a)*r,(i<count ? 1 : -1)*(.13f+.21f*(float)rng.NextDouble()),Mathf.Sin(a)*r);
            }
            points[2*count]=new Vector3(.07f,.57f,0);points[2*count+1]=new Vector3(.11f,-.5f,.06f);
            var vertices=new List<Vector3>(); var indices=new List<int>();
            void Triangle(int a,int b,int c)
            {
                int k=vertices.Count;
                vertices.Add(points[a]);vertices.Add(points[b]);vertices.Add(points[c]);
                bool back=Vector3.Dot(Vector3.Cross(points[b]-points[a],points[c]-points[a]),points[a])<0;
                indices.Add(k);indices.Add(k+(back?2:1));indices.Add(k+(back?1:2));
            }
            for(int i=0;i<count;i++)
            {
                int j=(i+1)%count;
                Triangle(i,j,2*count); Triangle(i+count,j+count,2*count+1);
                Triangle(i,j,i+count); Triangle(j,j+count,i+count);
            }
            var mesh=new Mesh {name="Порода"};
            mesh.SetVertices(vertices); mesh.SetTriangles(indices,0); mesh.RecalculateNormals();
            owned.Add(mesh);
            return mesh;
        }

        void Deposits(int sector)
        {
            var rng=new System.Random(43+sector);
            float F()=> (float)rng.NextDouble();
            foreach(var d in game.world.fields)
            {
                if(d.sector!=sector)continue;
                var c=d.pos.Vector();
                if(d.good==Goods.Gas)
                {
                    for(int i=0;i<22;i++)
                    {
                        var puff=new GameObject("Газ");
                        puff.transform.SetParent(regions[sector].transform,false);
                        puff.transform.localPosition=c+new Vector3(F()-.5f,(F()-.5f)*.65f,F()-.5f)*520;
                        puff.transform.localScale=Vector3.one*(310+F()*490);
                        puff.AddComponent<MeshFilter>().sharedMesh=Shape(PrimitiveType.Quad);
                        var mr=puff.AddComponent<MeshRenderer>(); mr.sharedMaterial=mist; mr.shadowCastingMode=ShadowCastingMode.Off;
                    }
                    continue;
                }
                var mat=d.good==Goods.Crystal ? quartz : d.good==Goods.Ice ? frost : d.good==Goods.Oil ? pitch : rock;
                for(int i=0;i<51;i++)
                {
                    var p=c+new Vector3(F()-.5f,(F()-.5f)*.6f,F()-.5f)*570;
                    float a=8+F()*41;
                    var q=Quaternion.Euler(F()*270,F()*270,F()*270);
                    Part(mat,p,new Vector3(a*1.3f,a,.85f*a),q);
                    if(d.good==Goods.Oil)
                    {
                        // Amber mineral veins break up the black shale on the sunlit face.
                        for(int j=0;j<3;j++)
                        {
                            var seam=q*Quaternion.Euler(0,0,23+j*39);
                            var tip=p+seam*Vector3.right*a*.43f;
                            Part(orange,tip,new Vector3(a*.38f,a*.109f,a*.15f),seam);
                            if(i%5==1)Part(hazard,tip+seam*Vector3.right*a*.18f,Vector3.one*a*.063f,seam);
                        }
                    }
                    if(d.good==Goods.Crystal)
                        for(int j=0;j<3;j++)
                            Part(j==1?lights[2]:quartz,p+q*new Vector3(j-1,2,0)*a*.18f,new Vector3(a*.12f,a*.78f,a*.15f),
                                q*Quaternion.Euler(0,0,(1-j)*22));
                }
            }
        }

        void Bake(GameObject root)
        {
            foreach(var pair in batches)
            {
                var mesh=new Mesh {name=root.name,indexFormat=IndexFormat.UInt32};
                mesh.CombineMeshes(pair.Value.ToArray(),true,true);
                mesh.RecalculateBounds(); owned.Add(mesh);
                var part=new GameObject("Structure");
                part.transform.SetParent(root.transform,false);
                part.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=part.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=pair.Key;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
            }
            batches.Clear();
        }
        GameObject Template(int key,string label)
        {
            var prototype=new GameObject(label);
            prototype.SetActive(false);
            prototype.transform.SetParent(transform,false);
            Bake(prototype);
            prototypes.Add(key,prototype);
            return prototype;
        }

        GameObject StationType(Gex.Universe.Station s,int stage)
        {
            int key=10000+(int)s.kind*100+s.owner*10+stage;
            if(prototypes.TryGetValue(key,out var prototype)) return prototype;
            var plate=paint[s.owner];var line=lights[s.owner];
            var c=Vector3.zero;
            if(stage<3)
            {
                // Temporary gantries remain lit while materials arrive.
                for(int i=0;i<4;i++)
                {
                    var q=Quaternion.AngleAxis(90*i,Vector3.up);
                    var p=q*new Vector3(44,0,44);
                    Part(orange,p,new Vector3(2,118,2));Part(hazard,p+Vector3.up*59,Vector3.one*4);
                    for(int j=-1;j<=1;j++)
                    {
                        var y=Vector3.up*(j*48);
                        Rod(steel,p+y,q*new Vector3(-44,0,44)+y,2);
                        if(j<1)Rod(white,p+y,q*new Vector3(-44,48,44)+y,1.3f);
                    }
                }
                if(stage==0)return Template(key,"Стапель");
            }
            Part(steel,c,new Vector3(23,39,23),default,PrimitiveType.Cylinder);
            for(int i=-1;i<=1;i++)
            {
                Part(i==0?plate:white,Vector3.up*i*21,new Vector3(30,6,30),default,PrimitiveType.Cylinder);
                Part(line,Vector3.up*(i*21+6),new Vector3(31,.8f,31),default,PrimitiveType.Cylinder);
            }
            if(stage==1)return Template(key,"Каркас");
            switch(s.kind)
            {
                case Site.City:
                    for(int floor=0;floor<2;floor++)
                    {
                        var middle=Vector3.up*(floor==0?-23:14);
                        Ring(middle,Quaternion.Euler(90,0,0),67,9,white,line,30);
                        for(int i=0;i<30;i++)
                        {
                            var q=Quaternion.Euler(0,i*12,0);
                            float height=9+(i*19+floor*7)%27;
                            var pos=middle+q*new Vector3(0,6+height*.5f,67);
                            Part(i%5==0?plate:steel,pos,new Vector3(10,height,12),q);
                            Part(white,pos+Vector3.up*height*.5f,new Vector3(10.3f,1.5f,12.3f),q);
                            for(int j=0;j<height-4;j+=5)
                                Part(j%2==0?lit:line,pos+q*new Vector3(0,2-height*.5f+j,6.1f),new Vector3(7,1,.6f),q);
                            if(i%5==0) Rod(steel,middle,middle+q*Vector3.forward*66,5);
                        }
                    }
                    break;
                case Site.Yard:
                case Site.Hulls:
                case Site.Fabricator:
                    for(int side=-1;side<=1;side+=2)
                    {
                        Part(white,new Vector3(side*39,0,0),new Vector3(12,13,157));
                        Part(line,new Vector3(side*32,7,0),new Vector3(2,2,143));
                        for(int i=-2;i<=2;i++)
                        {
                            var anchor=new Vector3(side*39,0,i*32);
                            Rod(plate,anchor,anchor+new Vector3(-side*8,34,0),6);
                            Rod(steel,anchor,anchor+new Vector3(-side*23,-17,0),8);
                            Part(lit,anchor+new Vector3(-side*8,34,0),Vector3.one*3);
                        }
                    }
                    Part(steel,Vector3.down*21,new Vector3(51,9,144));
                    break;
                case Site.Solar:
                case Site.Farm:
                    for(int side=-1;side<=1;side+=2)
                    {
                        Rod(steel,c,Vector3.right*side*99,4);
                        for(int i=0;i<4;i++)
                        {
                            var panel=new Vector3(side*(26+i*20),0,0);
                            Part(white,panel,new Vector3(19,1,99));
                            for(int j=-4;j<=4;j++)
                                Part(s.kind==Site.Solar ? glass : paint[3],panel+Vector3.forward*j*10.8f,
                                    new Vector3(17,1.55f,10));
                            Part(line,panel+Vector3.forward*50,new Vector3(17,1.9f,1.6f));
                        }
                    }
                    break;
                case Site.Refinery:
                case Site.FuelWorks:
                case Site.Depot:
                    bool tower=s.kind==Site.Refinery;
                    bool pump=s.kind==Site.Depot;
                    int count=tower?4:pump?3:6;
                    Ring(c,Quaternion.Euler(90,0,0),43,4,steel,orange,24);
                    for(int i=0;i<count;i++)
                    {
                        var q=Quaternion.Euler(0,i*360f/count,0);
                        var p=q*Vector3.forward*43;
                        int h=tower?43+i*7:pump?18:32;
                        int width=tower?14:pump?31:24;
                        Rod(plate,c,p,9);
                        Part(i%2==0?white:plate,p,new Vector3(width,h,width),q,PrimitiveType.Cylinder);
                        for(int j=-1;j<=1;j+=2)
                        {
                            var end=p+Vector3.up*(j*h);
                            Part(steel,end,new Vector3(width,width*.62f,width),q,PrimitiveType.Sphere);
                            Part(orange,end-Vector3.up*(j*6),new Vector3(width+1,3,width+1),q,PrimitiveType.Cylinder);
                            Part(hazard,end-Vector3.up*(j*10),new Vector3(width+1,.65f,width+1),q,PrimitiveType.Cylinder);
                            Rod(steel,end,Vector3.up*(j*36),3.7f);
                        }
                        if(tower)
                        {
                            Part(steel,p+Vector3.up*(h+9),new Vector3(5,8,5),q,PrimitiveType.Cylinder);
                            Part(hazard,p+Vector3.up*(h+17),new Vector3(4,1,4),q,PrimitiveType.Cylinder);
                        }
                        if(pump)
                        {
                            var arm=q*Quaternion.Euler(0,60,0);
                            var end=arm*Vector3.forward*84;
                            Rod(white,c,end,6);
                            Rod(line,Vector3.up*4,end+Vector3.up*4,2);
                            Part(plate,end,new Vector3(22,9,16),arm);
                            Part(hazard,end+Vector3.up*5,new Vector3(22,1,16),arm);
                        }
                    }
                    break;
                case Site.Port:
                    Ring(c,Quaternion.Euler(90,0,0),59,14,white,line,24);
                    for(int i=0;i<6;i++)Rod(plate,c,Quaternion.Euler(0,60*i,0)*Vector3.forward*83,6);
                    break;
                default:
                    int pods=4+(int)s.kind%4;
                    bool round=s.kind==Site.Water || s.kind==Site.Polymer || s.kind==Site.Clinic;
                    for(int i=0;i<pods;i++)
                    {
                        var q=Quaternion.Euler(0,i*360f/pods,0);
                        var p=q*Vector3.forward*46;
                        Rod(steel,c,p,10);
                        Part(i%2==0 ? white : plate,p,new Vector3(23,round ? 26 : 57,23),q,
                            round ? PrimitiveType.Cylinder : PrimitiveType.Cube);
                        for(int j=-1;j<=1;j++)
                            Part(j==0 ? steel : line,p+Vector3.up*(j*21),new Vector3(25,2,25),q,
                                round ? PrimitiveType.Cylinder : PrimitiveType.Cube);
                        Part(steel,p+Vector3.up*30,new Vector3(14,9,14),q,PrimitiveType.Cylinder);
                        Part(s.kind==Site.Metals?hazard:line,p+Vector3.up*39,new Vector3(12,1,12),q,PrimitiveType.Cylinder);
                    }
                    break;
            }
            return Template(key,s.Plan.name);
        }
    }
}
