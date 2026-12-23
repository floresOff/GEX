using System.Collections.Generic;
using Gex.Universe;
using UnityEngine;
using static Gex.Universe.Goods;

namespace Gex
{
    // Replaceable flight stand-ins, in local +Z coordinates. Sokol still comes from its own prefab.
    // The geometry below is baked by material once per manufacturer and fitting combination.
    public sealed partial class SectorView
    {
        Mesh bevel, taper, drum, barrel;
        Material graphite, alloy, porcelain, thermal, jet;
        readonly Dictionary<int,int> fitted=new();

        void PrepareKits(Material baseMat)
        {
            graphite=Paint(baseMat,new Color32(23,33,48,255));
            alloy=Paint(baseMat,new Color32(110,125,143,255));
            porcelain=Paint(baseMat,new Color32(172,183,190,255));
            thermal=Paint(baseMat,new Color32(204,97,47,255));
            jet=Paint(route,new Color(1.7f,2.1f,2.5f));
            bevel=Ribbed("Frame",8,.83f,1);
            taper=Ribbed("Cowling",8,.92f,.45f);
            drum=Ribbed("Drum",16,.82f,1);
            barrel=Ribbed("Throat",16,1,.69f);
        }

        // Two chamfered ends and a planar belt. Each face has its own normals.
        Mesh Ribbed(string label,int sides,float rear,float nose)
        {
            var vertices=new List<Vector3>(sides*18);
            var triangles=new List<int>(sides*24);
            var uv=new List<Vector2>(sides*18);
            Vector3 Point(int index,int ring)
            {
                float angle=(index+.5f)*2*Mathf.PI/sides;
                float r=.5f/Mathf.Cos(Mathf.PI/sides);
                if(ring<2)r*=ring==0?rear:1;
                else r*=ring==2?Mathf.Lerp(1,nose,.68f):nose*.85f;
                return new Vector3(Mathf.Cos(angle)*r,Mathf.Sin(angle)*r,
                    ring switch { 0=>-.5f,1=>-.422f,2=>.412f,_=>.5f });
            }
            void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                int i=vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                triangles.Add(i);triangles.Add(i+1);triangles.Add(i+2);
                triangles.Add(i);triangles.Add(i+2);triangles.Add(i+3);
                uv.Add(Vector2.zero);uv.Add(Vector2.right);uv.Add(Vector2.one);uv.Add(Vector2.up);
            }
            for(int j=0;j<sides;j++)
            {
                for(int n=0;n<3;n++) Face(Point(j,n),Point(j+1,n),Point(j+1,n+1),Point(j,n+1));
                for(int n=0;n<4;n+=3)
                {
                    int i=vertices.Count;
                    vertices.Add(Vector3.forward*(n==0?-.5f:.5f));
                    vertices.Add(Point(n==0?j+1:j,n));vertices.Add(Point(n==0?j:j+1,n));
                    triangles.Add(i);triangles.Add(i+1);triangles.Add(i+2);
                    uv.Add(Vector2.one*.5f);uv.Add(vertices[i+1]);uv.Add(vertices[i+2]);
                }
            }
            var mesh=new Mesh {name=label};
            mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.SetUVs(0,uv);
            mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
            owned.Add(mesh);
            return mesh;
        }

        void Panel(Material mat,Vector3 p,Vector3 size,Mesh profile=null,Quaternion q=default)
        {
            if(!batches.TryGetValue(mat,out var list)) batches.Add(mat,list=new());
            list.Add(new CombineInstance { mesh=profile?profile:bevel,
                transform=Matrix4x4.TRS(p,Quaternion.Dot(q,q)<.5f?Quaternion.identity:q,size) });
        }

        int Manufacturer(Vessel v)=>game.world.sites[v.home].owner;
        int Variant(Vessel v)
        {
            int id=(int)v.hull*10+Manufacturer(v);
            foreach(int i in visibleParts)id=(id<<3)|v.fittings[i];
            return ~id;
        }

        static readonly int[] visibleParts={Engine,Shield,Gun,Turret,Launcher,Intake,Drill,Probe};

        void Nozzle(Vector3 p,float radius,bool installed,Material stripe)
        {
            void Band(Material m,float z,float width,float depth,Mesh profile=null)
                =>Panel(m,p+Vector3.forward*z*radius,new Vector3(width,width,depth)*radius,profile?profile:drum);
            Band(graphite,.44f,2.49f,2.1f,bevel);
            Band(stripe,.79f,2.61f,.48f,bevel);
            Band(alloy,-.51f,2.31f,.42f);
            Band(graphite,-.72f,2.06f,.092f);
            if(!installed)
            {
                Band(thermal,-.77f,1.58f,.05f);
                Band(graphite,-.8f,1.44f,.05f);
                return;
            }
            Band(steel,-1.03f,1.99f,.69f,barrel);
            Band(thermal,-.94f,1.96f,.115f);
            Band(alloy,-1.33f,2.12f,.18f);
            Band(graphite,-1.43f,1.77f,.18f);
            Band(route,-1.51f,1.5f,.14f);
            Band(glass,-1.59f,1.14f,.08f);
            Band(jet,-1.66f,.96f,.14f);
            for(int j=0;j<8;j++)
            {
                var q=Quaternion.AngleAxis(j*45+22.5f,Vector3.forward);
                Part(steel,p+q*new Vector3(0,1.01f,-1.2f)*radius,new Vector3(.21f,.17f,.56f)*radius,q);
            }
        }

        void ThrusterBank(Vessel v,Material paint)
        {
            int slots=0;
            foreach(var part in v.Plan.parts) if(part.good==Engine)slots=part.count;
            int fittedCount=v.fittings[Engine];
            if(slots==1 || slots==3)
                Nozzle(new Vector3(0,-.25f,-6.02f),slots==1?1.09f:.89f,fittedCount-->0,paint);
            if(slots<2)return;
            for(int j=0;j<slots/2;j++)
            for(int side=-1;side<=1;side+=2)
            {
                float x=slots==6 ? j==0?1.33f:3.72f : 2.92f;
                float height=slots<4?-.07f:(j==1?-.97f:.97f);
                if(slots==6 && j==0)height=0;
                float scale=slots<4?1:.74f;
                var pos=new Vector3(x*side,height,-5.95f);
                Nozzle(pos,scale,fittedCount-->0,paint);
                Panel(alloy,pos+Vector3.forward*1.67f,new Vector3(2.35f,2.22f,3.8f)*scale,taper);
                if(j==0)
                {
                    var vent=pos+new Vector3(0,1.255f,.36f)*scale;
                    Panel(graphite,vent,new Vector3(.91f,.135f,1.65f)*scale);
                    for(int i=0;i<5;i++)
                        Part(alloy,vent+new Vector3(0,.086f,-.58f+.23f*i)*scale,new Vector3(.84f,.07f,.093f)*scale);
                }
            }
        }

        void FrameKit(Vessel v,Material livery,Material lamp)
        {
            bool liner=v.hull==Hull.Liner;
            if(v.Plan.Electric)
            {
                for(int side=-1;side<=1;side+=2)
                for(int i=0;i<v.Plan.packs;i++)
                {
                    float z=-4.53f+2.35f*i;
                    Panel(steel,new Vector3(1.46f*side,1.83f,z),new Vector3(.73f,.52f,2.1f));
                    for(int cell=0;cell<5;cell++)
                        Part(route,new Vector3(1.46f*side,2.115f,z-.72f+.36f*cell),new Vector3(.54f,.05f,.14f));
                }
            }
            Panel(graphite,Vector3.zero,new Vector3(3.76f,2.38f,13.2f));
            Panel(alloy,new Vector3(0,-.52f,.25f),new Vector3(4.3f,1.63f,12.25f));
            Panel(steel,new Vector3(0,-.66f,-3.15f),new Vector3(7.85f,1.1f,4.14f));
            Panel(livery,new Vector3(0,0,3.8f),new Vector3(3.78f,2.56f,9.74f),taper);
            Panel(porcelain,new Vector3(0,1.22f,2.26f),new Vector3(3.59f,1.37f,6.83f),taper,Quaternion.Euler(7,0,0));
            Panel(graphite,new Vector3(0,1.78f,2.56f),new Vector3(3.2f,1.3f,4.89f),taper,Quaternion.Euler(8,0,0));
            Panel(glass,new Vector3(0,1.97f,3.27f),new Vector3(2.98f,1.09f,3.9f),taper,Quaternion.Euler(11,0,0));
            Part(lamp,new Vector3(0,1.68f,5.17f),new Vector3(1.13f,.095f,.1f));
            Panel(porcelain,new Vector3(0,2.43f,1.8f),new Vector3(2.88f,.38f,2.38f),taper);
            Part(livery,new Vector3(0,2.64f,1.45f),new Vector3(.86f,.08f,1.2f));
            Panel(liner?porcelain:steel,new Vector3(0,1.22f,-2.46f),new Vector3(3.22f,1.24f,6.28f));
            Panel(graphite,new Vector3(0,1.87f,-2.39f),new Vector3(1.46f,.19f,4.96f));
            for(int j=0;j<9;j++)
                Panel(j%4==0?lamp:alloy,new Vector3(0,1.99f,-4.42f+.48f*j),new Vector3(1.13f,.13f,.26f));
            Panel(graphite,new Vector3(0,-.14f,-6.53f),new Vector3(3.47f,2.3f,.59f));
            Panel(alloy,new Vector3(0,.05f,-6.81f),new Vector3(2.82f,1.76f,.31f));
            Panel(steel,new Vector3(0,.02f,-7f),new Vector3(2.34f,1.49f,.12f));
            for(int j=-1;j<2;j++)
                Part(graphite,new Vector3(0,.17f+j*.27f,-7.08f),new Vector3(1.73f,.12f,.09f));
            Part(lamp,new Vector3(0,.93f,-6.8f),new Vector3(1.76f,.12f,.17f));
            for(int d=-1;d<=1;d+=2)
            {
                var outboard=Vector3.right*d;
                Panel(livery,new Vector3(d*1.52f,.24f,-5.7f),new Vector3(.67f,1.92f,2.84f));
                Part(hazard,new Vector3(d*1.54f,.66f,-7.15f),new Vector3(.19f,.19f,.08f));
                Panel(steel,new Vector3(1.24f*d,1.32f,-3.05f),new Vector3(.66f,.66f,4.91f));
                Panel(livery,new Vector3(1.23f*d,1.81f,-2.99f),new Vector3(.33f,.1f,3.84f));
                var tip=new Vector3(d*1.02f,3.07f,-1.08f);
                Rod(alloy,tip-Vector3.up*1.67f,tip,.075f);
                Part(d<0?hazard:lamp,tip,Vector3.one*.145f);
                Rod(graphite,outboard*1.67f+new Vector3(0,1.08f,3.8f),outboard*.72f+new Vector3(0,1.4f,6.8f),.2f);
                if(liner)Promenade(d,livery,lamp);
                else switch(v.Plan.duty)
                {
                    case Duty.Trade: ContainerDeck(d,v,livery);break;
                    case Duty.Build: Derrick(d,livery);break;
                    case Duty.Gas: case Duty.Ore: case Duty.Oil: RefineryPods(d,v,livery);break;
                    default: DorsalWing(d,v,livery,lamp); break;
                }
            }
            MakerKit(Manufacturer(v),livery,lamp);
            ThrusterBank(v,livery);
            FittingKit(v,lamp);
        }

        void Promenade(int d,Material livery,Material lamp)
        {
            Panel(steel,new Vector3(3.18f*d,.12f,.62f),new Vector3(3.14f,3.31f,10.43f));
            Panel(porcelain,new Vector3(3.03f*d,.2f,4.73f),new Vector3(3.18f,3.1f,5.65f),taper);
            Panel(livery,new Vector3(3.19f*d,.65f,-2.73f),new Vector3(3.24f,2.93f,2.93f));
            for(int j=0;j<4;j++)
            {
                float z=-2.84f+j*2.15f;
                Panel(j==1?livery:porcelain,new Vector3(d*3.23f,1.76f,z),new Vector3(2.65f,.91f,2.06f));
                Panel(glass,new Vector3(d*3.36f,2.16f,z),new Vector3(1.4f,.37f,1.88f));
                Part(j==2?jet:lamp,new Vector3(d*3.34f,2.35f,z),new Vector3(.69f,.04f,1.44f));
                Panel(alloy,new Vector3(4.53f*d,.41f,z),new Vector3(.67f,2.04f,2.09f));
                for(int k=0;k<4;k++)
                for(int y=0;y<2;y++)
                    Part((j+k+y)%5>0?lit:glass,new Vector3(4.88f*d,y*.56f+.21f,z-.72f+.47f*k),
                        new Vector3(.07f,.27f,.32f));
            }
            Panel(livery,new Vector3(4.65f*d,-.59f,.51f),new Vector3(.62f,.35f,8.48f));
            var wing=Quaternion.Euler(0,24*d,-10*d);
            Panel(porcelain,new Vector3(5.15f*d,-.51f,-2.95f),new Vector3(3.96f,.32f,2.27f),bevel,wing);
            Panel(livery,new Vector3(6.78f*d,-.42f,-3.64f),new Vector3(.34f,1.69f,2.09f),taper,Quaternion.Euler(22,0,-13*d));
            Part(lamp,new Vector3(6.81f*d,.37f,-4.28f),new Vector3(.18f,.18f,.38f));
            Panel(graphite,new Vector3(d*3.21f,1.53f,-4.18f),new Vector3(2.31f,.8f,.25f));
            for(int k=-2;k<3;k++)
                Part(k==0?lamp:lit,new Vector3(d*3.21f+.36f*k,1.62f,-4.32f),new Vector3(.2f,.19f,.08f));
        }

        void ContainerDeck(int d,Vessel v,Material livery)
        {
            int rows=v.hull==Hull.Heavy?2:1, sections=v.hull==Hull.Courier?3:4;
            Panel(graphite,new Vector3(2.52f*d,-.48f,.68f),new Vector3(2.7f,1.74f,10.64f));
            for(int j=0;j<sections;j++)
            for(int n=0;n<rows;n++)
            {
                float length=9.7f/sections;
                var p=new Vector3((3.13f+2.42f*n)*d,0,-4.2f+length*(j+.5f));
                var mat=(n+j)%3==0?livery:(n+j)%3==1?porcelain:thermal;
                Panel(graphite,p,new Vector3(2.35f,3.47f,length-.11f));
                Panel(mat,p+Vector3.up*.03f,new Vector3(2.38f,3.66f,length-.29f));
                for(int i=-1;i<=1;i+=2)
                {
                    Part(alloy,p+Vector3.forward*i*(length*.5f-.25f),new Vector3(2.46f,3.68f,.12f));
                    Part(steel,p+new Vector3(1.2f*d,0,i*.26f*length),new Vector3(.08f,2.25f,.19f));
                }
                Panel(steel,p+Vector3.up*1.79f,new Vector3(1.48f,.22f,.52f));
                Part(lit,p+new Vector3(.66f*d,1.36f,-length*.5f),new Vector3(.34f,.15f,.14f));
            }
        }

        void Derrick(int d,Material livery)
        {
            for(int j=0;j<2;j++)
            {
                Part(j==0?livery:alloy,new Vector3(4.31f*d,.6f-j*2.22f,1),new Vector3(.62f,.57f,16.9f));
                Part(thermal,new Vector3(4.31f*d,.6f-j*2.22f,6.74f),new Vector3(.9f,.81f,2.81f));
            }
            for(int j=0;j<7;j++)
            {
                float z=-6.66f+j*2.32f;
                var p=new Vector3(4.32f*d,0,z);
                Rod(steel,p+Vector3.up*.64f,p+Vector3.down*1.74f,.25f);
                Rod(alloy,p+Vector3.up*.64f,p+new Vector3(0,-1.64f,2.28f),.25f);
                if(j%2==0)Rod(steel,new Vector3(d*1.2f,0,z+1),p,.66f);
            }
            Panel(graphite,new Vector3(4.32f*d,0,8.44f),new Vector3(.91f,3.64f,1.45f));
            Part(lit,new Vector3(d*4.32f,.44f,9.21f),new Vector3(.58f,1.15f,.19f));
            Panel(livery,new Vector3(3.3f*d,1.6f,-.79f),new Vector3(1.32f,1.95f,3.1f));
        }

        void RefineryPods(int d,Vessel v,Material livery)
        {
            bool gas=v.Plan.duty==Duty.Gas;
            var center=new Vector3(d*3.09f,0,.49f);
            Panel(graphite,center,new Vector3(2.84f,2.88f,10.17f),gas?drum:bevel);
            Panel(livery,center,new Vector3(3.21f,3.21f,8.52f),gas?drum:bevel);
            for(int j=-1;j<3;j++)
                Panel(j==1?thermal:steel,center+Vector3.forward*(j*2.35f-1.09f),
                    new Vector3(3.3f,3.3f,.33f),gas?drum:bevel);
            Panel(alloy,center+Vector3.back*4.9f,new Vector3(2.44f,2.44f,1.02f),drum);
            Panel(graphite,center+Vector3.back*5.45f,new Vector3(2.04f,2.04f,.29f),drum);
            for(int j=-1;j<=1;j++)
                Part(gas?route:lit,center+new Vector3(0,j*.35f,-5.64f),new Vector3(1.05f,.13f,.13f));
            Panel(porcelain,center+Vector3.forward*5.01f,new Vector3(2.38f,2.38f,2.71f),barrel);
            if(gas && v.fittings[Intake]>0)
            {
                Panel(steel,center+Vector3.forward*6.37f,new Vector3(2.83f,2.83f,1.51f),barrel,Quaternion.Euler(0,180,0));
                Panel(route,center+Vector3.forward*7.14f,new Vector3(2.56f,2.56f,.2f),drum);
                Panel(graphite,center+Vector3.forward*7.26f,new Vector3(2.15f,2.15f,.14f),drum);
            }
            else if(v.Plan.duty==Duty.Oil)
            {
                for(int j=0;j<3;j++)
                    Panel(j==1?graphite:thermal,center+Vector3.forward*(1.55f+j*.52f),new Vector3(3.42f,3.43f,.52f),bevel);
                if(v.fittings[Probe]>0)
                {
                    Panel(graphite,center+Vector3.forward*6.37f,new Vector3(2.04f,2.04f,1.3f),drum);
                    Panel(thermal,center+Vector3.forward*7.12f,new Vector3(1.46f,1.46f,1.5f),barrel);
                    Panel(alloy,center+Vector3.forward*8.15f,new Vector3(.54f,.54f,1.5f),drum);
                    Panel(hazard,center+Vector3.forward*8.98f,new Vector3(.43f,.43f,.4f),taper);
                    for(int j=0;j<4;j++)
                        Panel(j%2==0?hazard:graphite,center+Vector3.forward*(6.47f+j*.31f),new Vector3(1.94f,1.94f,.13f),drum);
                }
            }
            else if(!gas && v.fittings[Drill]>0)
            {
                for(int j=0;j<4;j++)
                {
                    float diameter=1.98f-.38f*j;
                    Panel(j%2==0?thermal:alloy,center+Vector3.forward*(6.61f+j*.52f),
                        new Vector3(diameter,diameter,.72f),taper);
                }
            }
        }

        void DorsalWing(int d,Vessel v,Material livery,Material lamp)
        {
            bool carrier=v.hull==Hull.Carrier;
            float span=carrier?4.7f:v.hull==Hull.Fighter?5.43f:4.15f;
            var rotation=Quaternion.Euler(0,carrier?0:26*d,carrier?0:-6*d);
            var p=new Vector3(d*3.78f,0,-.8f);
            Panel(steel,p,new Vector3(span+.23f,1.04f,carrier?14.16f:4.61f),bevel,rotation);
            Panel(livery,p+Vector3.up*.39f,new Vector3(span, .61f,carrier?14.23f:3.74f),bevel,rotation);
            Panel(graphite,new Vector3(d*3.1f,.42f,2.75f),new Vector3(1.2f,1.43f,8.4f),taper);
            Panel(porcelain,new Vector3(d*3.04f,.86f,2.23f),new Vector3(1.25f,1.29f,6.53f),taper);
            Panel(livery,new Vector3(d*4.46f,1.09f,-3.97f),new Vector3(.38f,3.99f,3.13f),taper,Quaternion.Euler(24,0,d*-25));
            Part(lamp,new Vector3(d*5.11f,2.73f,-4.83f),Vector3.one*.27f);
            if(!carrier)return;
            Panel(graphite,p+new Vector3(.98f*d,.72f,0),new Vector3(2.34f,.13f,13.4f));
            for(int i=0;i<8;i++)
            {
                Part(lit,p+new Vector3(1.87f*d,.81f,-5.62f+i*1.52f),new Vector3(.11f,.07f,.79f));
                Part(alloy,p+new Vector3(1.08f*d,.81f,-5.62f+i*1.52f),new Vector3(.15f,.07f,.38f));
            }
        }

        void MakerKit(int origin,Material stripe,Material lamp)
        {
            switch(origin)
            {
                case 2:
                    Ring(Vector3.back*1.25f,Quaternion.identity,5.51f,.42f,stripe,lamp,24);
                    Ring(Vector3.forward*2.42f,Quaternion.identity,5.37f,.33f,alloy,lamp,24);
                    for(int i=0;i<6;i++)
                        Rod(steel,Vector3.back,Quaternion.AngleAxis(i*60+30,Vector3.forward)*Vector3.up*5.51f+Vector3.back*1.25f,.29f);
                    break;
                case 3:
                    Panel(stripe,Vector3.down*.25f,new Vector3(.71f,9.92f,4.52f),taper,Quaternion.Euler(12,0,0));
                    for(int i=-1;i<=1;i+=2)
                        Part(lamp,new Vector3(0,i*4.39f,-1.45f),new Vector3(.75f,.14f,1.51f));
                    break;
                case 4:
                    for(int i=0;i<5;i++)
                        Panel(i%2==0?stripe:porcelain,new Vector3(.7f*i-1.8f,-1.45f,-4+i*2),new Vector3(4.29f,2.82f,3.33f),
                            drum,Quaternion.Euler(i*8,0,i*30));
                    break;
                case 5:
                    for(int i=-2;i<=2;i++)
                        Panel(i%2==0?stripe:alloy,new Vector3(0,-.21f,i*2.64f),new Vector3(4.7f,3.89f,.52f));
                    break;
                case 1:
                    for(int d=-1;d<=1;d+=2)
                        Panel(stripe,new Vector3(d*1.86f,-1.34f,.31f),new Vector3(.39f,2.27f,11.2f),taper,Quaternion.Euler(0,0,d*21));
                    break;
                default:
                    Panel(steel,Vector3.down*1.27f,new Vector3(2.31f,.88f,8.75f));
                    break;
            }
        }

        void FittingKit(Vessel v,Material lamp)
        {
            for(int i=0;i<v.fittings[Shield];i++)
            {
                var p=new Vector3((i%2==0?-1:1)*1.21f,-1.21f,-3.64f+2.01f*(i/2));
                var q=Quaternion.Euler(90,0,0);
                Panel(alloy,p,new Vector3(1.44f,1.44f,.98f),drum,q);
                Panel(lamp,p+Vector3.down*.52f,new Vector3(1.13f,1.13f,.12f),drum,q);
            }
            for(int i=0;i<v.fittings[Gun];i++)
            {
                var p=new Vector3((i%2==0?-1:1)*(i<2?2.36f:3.14f),-.45f,5.76f);
                Panel(steel,p,new Vector3(.68f,.84f,4.94f));
                Panel(graphite,p+Vector3.forward*2.41f,new Vector3(.45f,.45f,1.41f),drum);
                Panel(hazard,p+Vector3.forward*3.16f,new Vector3(.34f,.34f,.12f),drum);
            }
            for(int i=0;i<v.fittings[Turret];i++)
            {
                var p=new Vector3(i%2==0?-.69f:.69f,2.21f,-4.6f+i/2*1.53f);
                Panel(steel,p,new Vector3(1.21f,1.17f,.49f),drum,Quaternion.Euler(90,0,0));
                Panel(alloy,p+Vector3.up*.41f,new Vector3(.85f,.55f,.89f));
                for(int d=-1;d<=1;d+=2)
                    Part(graphite,p+new Vector3(d*.22f,.43f,.7f),new Vector3(.13f,.14f,1.43f),Quaternion.Euler(-9,0,0));
            }
            for(int i=0;i<v.fittings[Launcher];i++)
            {
                var p=new Vector3(i==0?-1.49f:1.49f,-1.13f,3.15f);
                Panel(graphite,p,new Vector3(1.58f,1.22f,4.86f));
                for(int j=0;j<3;j++)
                    Panel(thermal,p+new Vector3(j*.39f-.4f,0,2.49f),new Vector3(.33f,.33f,.24f),drum);
            }
        }
    }
}
