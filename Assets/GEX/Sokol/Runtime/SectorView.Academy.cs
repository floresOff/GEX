using UnityEngine;
using Gex.Universe;
using static Gex.SectorNetwork;

namespace Gex
{
    // A separate local interior in the capital. The ship is the scene's Sokol with its real mounts.
    public sealed partial class SectorView
    {
        GameObject concourse;
        Transform hullShadow;
        Material paintAcademy,lightsAcademy;
        int school=-1;

        void CreateConcourse()
        {
            concourse=new GameObject("Город · выпускной ангар");
            concourse.transform.SetParent(transform,false);
            var carbon=Paint(steel,new Color32(27,39,55,255));
            var deck=Paint(steel,new Color32(69,83,98,255));
            var edge=Paint(steel,new Color32(127,149,164,255));
            var gold=Paint(steel,new Color32(245,174,49,255));
            var blue=Paint(route,new Color(.22f,.54f,1.08f));
            var lamp=Paint(route,new Color(1.3f,1.35f,1.38f));
            paintAcademy=Paint(steel,Color.white);
            lightsAcademy=Paint(route,Color.white);
            void Box(Material m,float x,float y,float z,float w,float h,float d)
                =>Part(m,new Vector3(x,y,z),new Vector3(w,h,d));

            // Flush landing pad with a lighted servicing trench and retractable clamps.
            const float floor=-3.25f;
            Box(carbon,0,floor-.42f,0,66,.7f,44);
            for(int i=-7;i<=7;i++)for(int j=-5;j<=5;j++)
            {
                float x=i*4,z=j*4;
                Box((i+j)%3==0?deck:steel,x,floor,z,3.966f,.16f,3.955f);
                for(int t=-1;t<=1;t+=2)
                    Box(carbon,x+t*1.72f,floor+.086f,z-1.6f,.24f,.02f,.06f);
            }
            Part(carbon,new Vector3(0,floor+.08f,0),new Vector3(23,.14f,23),default,PrimitiveType.Cylinder);
            Part(deck,new Vector3(0,floor+.2f,0),new Vector3(22.5f,.088f,22.5f),default,PrimitiveType.Cylinder);
            for(int j=0;j<68;j++)
            {
                var q=Quaternion.Euler(0,360f*j/68,0);
                if(j%17==0)continue;
                Part(j%17<4?lamp:gold,Vector3.up*(floor+.30f)+q*Vector3.forward*10.4f,new Vector3(.9f,.025f,.14f),q);
                Part(carbon,Vector3.up*(floor+.295f)+q*Vector3.forward*9.85f,new Vector3(.036f,.012f,1.03f),q);
            }
            for(int side=-1;side<=1;side+=2)
            {
                Box(carbon,side*3.1f,floor+.32f,0,1.24f,.08f,16.3f);
                Box(lightsAcademy,side*3.1f,floor+.368f,0,.08f,.025f,15.95f);
                for(int i=0;i<22;i++) Box(steel,side*3.1f,floor+.384f,i*.74f-7.63f,1.1f,.04f,.08f);
                for(int i=-1;i<=1;i+=2)
                {
                    float x=side*3.9f,z=i*3.35f;
                    Box(carbon,x,-2.62f,z,1.65f,.7f,2.4f);
                    Box(gold,x,-2.27f,z,1.46f,.16f,2.1f);
                    Box(steel,x,-1.98f,z,1.14f,.5f,1.42f);
                    Box(lightsAcademy,x+side*.84f,-2.51f,z,.075f,.095f,1.7f);
                }
                for(int j=-12;j<=12;j++)
                {
                    Box(lamp,side*12.7f,floor+.101f,1.43f*j,.15f,.03f,1.09f);
                    Part(gold,new Vector3(side*13.4f,floor+.12f,1.43f*j),new Vector3(.62f,.04f,.2f),
                        Quaternion.Euler(0,side*42,0));
                }
                // Maintenance galleries and the overhead crane.
                for(int j=-2;j<=2;j++)
                {
                    float z=j*8.15f;
                    Box(carbon,side*23.5f,6.85f,z,1.7f,21,2.3f);
                    Box(paintAcademy,side*22.48f,1.65f,z,.43f,9.3f,2.1f);
                    Box(lamp,side*22.19f,3.9f,z,.13f,3.2f,.17f);
                    Rod(steel,new Vector3(23*side,7,z),new Vector3(17*side,14,z),1.25f);
                    Box(deck,0,14.4f,z,47,1.5f,2.25f);
                    Box(lamp,0,13.58f,z,34,.16f,.48f);
                }
                Box(carbon,side*21,2,-1,5.3f,.6f,37);
                Box(steel,side*18.4f,2,-1,.16f,.37f,37);
                for(int j=-9;j<=8;j++)Box(edge,side*18.4f,2.94f,j*2,.09f,1.44f,.09f);
                Box(gold,side*18.4f,3.58f,-1,.1f,.085f,35);
                for(int j=-1;j<5;j++)
                {
                    Box(steel,side*17.4f,-1.83f,j*3,3.5f,2.57f,2.96f);
                    Box(j%2==0?gold:carbon,side*15.51f,-1.76f,j*3,.3f,2.2f,2.7f);
                    Box(blue,side*15.33f,-1.13f,j*3,.04f,.08f,1.3f);
                }
            }

            // Curved pressure hull overlooking an inhabited orbital district.
            Box(carbon,0,-1.7f,-19.4f,61,3,1.65f);
            Box(lightsAcademy,0,-.17f,-18.54f,52,.09f,.13f);
            Box(edge,0,.04f,-19.24f,55,.16f,1.86f);
            for(int i=-3;i<=3;i++)
            {
                float x=7.65f*i;
                Rod(carbon,new Vector3(x,-.25f,-19),new Vector3(x+1.6f,13.7f,-18),.46f);
                Rod(edge,new Vector3(x,-.25f,-18.7f),new Vector3(x+1.6f,13.7f,-17.7f),.19f);
                Box(paintAcademy,x+3.85f,-1.01f,-18.45f,6,.83f,.13f);
                Box(lamp,x+3.85f,-.89f,-18.356f,3.2f,.073f,.09f);
                Box(carbon,x,.26f,-18.75f,1.2f,1.6f,1.7f);
            }
            Box(carbon,0,11.46f,-18,62,1.7f,3.6f);
            Box(lamp,0,10.55f,-18,52,.085f,.21f);

            var rng=new System.Random(61121);
            for(int i=0;i<72;i++)
            {
                float x=rng.Next(-225,184),z=-rng.Next(44,238),w=rng.Next(6,16);
                float y=rng.Next(-21,32);
                if(i%11==0)y+=18;
                Box(i%2==0?steel:carbon,x,y-54,z,w,108,w);
                Box(deck,x,y-.8f,z,w+1,1.9f,w+1);
                Box(paintAcademy,x,y-2.85f,z,w+.45f,2.3f,w+.45f);
                Box(steel,x,y+.31f,z,w*.6f,1.3f,w*.65f);
                Box(edge,x,y+3,z,.29f,6,.29f);Box(lit,x,y+6,z,.6f,.6f,.6f);
                for(int row=0;row<12;row++)
                {
                    var color=(row+i)%5==0?lit:i%2==0?blue:lightsAcademy;
                    float line=y-4.6f-2.1f*row;
                    if(rng.Next(4)>0)Box(color,x,line,z+w*.51f,w*.77f,.25f,.2f);
                    Box(i%3==0?blue:lit,x+w*.51f,line,z,.23f,.23f,w*.74f);
                }
            }
            Bake(concourse);
            var obj=new GameObject("Тень на посадочной платформе");
            hullShadow=obj.transform;
            hullShadow.SetParent(concourse.transform,false);
            hullShadow.localScale=new Vector3(22,22,1);
            hullShadow.localPosition=new Vector3(0,floor+.425f,0);
            obj.AddComponent<MeshFilter>().sharedMesh=Shape(PrimitiveType.Quad);
            var shade=new Material(Resources.Load<Shader>("BayShadow"));
            owned.Add(shade);
            obj.AddComponent<MeshRenderer>().sharedMaterial=shade;
        }

        public void PresentAcademy(int academy)
        {
            if(!concourse)CreateConcourse();
            concourse.SetActive(true);
            regions[active].SetActive(false);
            foreach(var pair in craft)pair.Value.SetActive(false);
            if(school==academy)return;
            school=academy;
            var accent=Factions[academy];
            paintAcademy.SetColor("_BaseColor",accent);
            lightsAcademy.SetColor("_BaseColor",accent*1.34f);
            skyMat.SetFloat("_PortView",1);
            skyMat.SetFloat("_Index",Atlas.Capitals[academy]);
            skyMat.SetColor("_Tint",accent);
        }

        public void BayEye(Vector3 eye,Quaternion pose)
        {
            sky.position=eye;
            hullShadow.localRotation=pose*Quaternion.Euler(90,0,0);
        }

        public void LeaveAcademy()
        {
            if(concourse)concourse.SetActive(false);
            school=-1;
            regions[active].SetActive(true);
            skyMat.SetFloat("_PortView",0);
            skyMat.SetFloat("_Index",active);
            skyMat.SetColor("_Tint",Colors[active]);
            seenTick=-1;
        }
    }
}
