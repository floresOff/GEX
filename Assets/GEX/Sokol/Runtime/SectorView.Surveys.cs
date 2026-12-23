using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Gex.Universe;
using static Gex.SectorNetwork;

namespace Gex
{
    public sealed partial class SectorView
    {
        // Only the active sector has live pockets. The station and gate meshes stay cached.
        sealed class Pocket
        {
            public Deposit field;
            public Transform root;
            public GameObject[] groups;
            public int count=-1,cycle=-1;
        }
        readonly List<Pocket> pockets=new();
        readonly Dictionary<int,GameObject> instruments=new();
        readonly List<Mesh> sceneryMeshes=new();
        GameObject scenery;
        World geology;
        int scenerySector=-1,lastSurvey=-1,beaconVersion=-1;
        Light keyLight,rimLight;
        float keyIntensity,rimIntensity;
        Color keyTone;
        int brightness=-1;

        void CacheSuns()
        {
            // Only the two artist-authored lights belonging to the actual flight scene.
            foreach(var root in game.gameObject.scene.GetRootGameObjects())
            {
                if(!root.TryGetComponent<Light>(out var star))continue;
                if(root.name=="Key"){keyLight=star;keyIntensity=star.intensity;keyTone=star.color;}
                if(root.name=="Rim"){rimLight=star;rimIntensity=star.intensity;}
            }
        }
        void UpdateSun()
        {
            if(game.world==null || active<0)return;
            int value=game.world.EffectiveLight(active);
            if(value==brightness)return;
            brightness=value;
            float fraction=value*.01f;
            skyMat.SetFloat("_Solar",fraction);
            if(keyLight)
            {
                keyLight.intensity=keyIntensity*(.39f+.61f*Mathf.Sqrt(fraction));
                keyLight.color=Color.Lerp(keyTone,fraction>1?new Color(.74f,.85f,1):new Color(1,.72f,.45f),
                    Mathf.Min(.82f,Mathf.Abs(fraction-1)*.84f));
            }
            if(rimLight)rimLight.intensity=rimIntensity*(.77f+.23f*fraction);
        }

        void Mist(Transform parent,Vector3 position,float size)
        {
            var puff=new GameObject("Газ");
            puff.transform.SetParent(parent,false);
            puff.transform.localPosition=position;
            puff.transform.localScale=Vector3.one*size;
            puff.AddComponent<MeshFilter>().sharedMesh=Shape(PrimitiveType.Quad);
            var mr=puff.AddComponent<MeshRenderer>();
            mr.sharedMaterial=mist;
            mr.shadowCastingMode=ShadowCastingMode.Off;
        }
        void ScatterBelt(ResourceBand band)
        {
            var rng=new System.Random(unchecked(geology.seed+band.id*13007));
            float F()=>(float)rng.NextDouble();
            if(band.kind==BandType.Nebula)
            {
                for(int i=0;i<18;i++)
                    Mist(scenery.transform,band.At(F()*2-1,F()*2-1,F()*2-1).Vector(),445+F()*490);
                return;
            }
            for(int i=0;i<174;i++)
            {
                var point=band.At(F()*2-1,F()*2-1,F()*2-1);
                var p=point.Vector();
                if(Atlas.OnRing(active) && (Lane(active,Nearest(active,p))-p).sqrMagnitude<195*195)continue;
                bool clear=true;
                foreach(var site in geology.LocalStations(active))
                    if((p-site.pos.Vector()).sqrMagnitude<240*240){clear=false;break;}
                if(!clear)continue;
                float scale=5+F()*F()*34;
                var material=band.kind==BandType.Shale?pitch:rock;
                Part(material,p,new Vector3(scale*1.53f,scale,scale*.79f),Quaternion.Euler(F()*270,F()*270,F()*270));
            }
        }

        GameObject RockGroup(int good,int group)
        {
            int key=40000+good*10+group;
            if(prototypes.TryGetValue(key,out var result))return result;
            var rng=new System.Random(key);
            float F()=>(float)rng.NextDouble();
            var mat=good switch {Goods.Ice=>frost,Goods.Oil=>pitch,_=>rock};
            for(int i=0;i<11;i++)
            {
                bool center=group==0 && i==0;
                var p=center?Vector3.zero:new Vector3(F()-.5f,(F()-.5f)*.7f,F()-.5f)*397;
                var q=Quaternion.Euler(F()*270,F()*270,F()*270);
                float size=center?77:10+F()*46;
                Part(mat,p,new Vector3(1.38f,1,.87f)*size,q);
                Part(good==Goods.Crystal && (i%4==0 || center)?quartz:mat,p+q*Vector3.up*size*.24f,new Vector3(.92f,.65f,.92f)*size,q*Quaternion.Euler(30,0,45));
                if(good==Goods.Crystal)
                {
                    for(int j=0;j<3;j++)
                        Part(quartz,p+q*new Vector3(j-1,2,0)*size*.23f,
                            new Vector3(.22f,.72f,.24f)*size,q*Quaternion.Euler(0,0,(1-j)*22));
                    Part(lights[2],p+q*Vector3.up*size*.75f,new Vector3(.05f,.077f,.06f)*size,q);
                }
                else for(int j=0;j<(center?8:3);j++)
                {
                    var cut=q*Quaternion.Euler(0,j*45,23+j*39);
                    var tip=p+cut*Vector3.right*size*.49f;
                    var vein=good==Goods.Ice?white:good==Goods.Oil?orange:steel;
                    Part(vein,tip,new Vector3(.33f,.075f,.125f)*size,cut);
                    if(center || (i+j)%6==0)
                        Part(good==Goods.Oil?hazard:good==Goods.Ice?route:lit,tip+cut*Vector3.right*size*.16f,
                            Vector3.one*size*.056f,cut);
                }
            }
            return Template(key,"Порода · "+Goods.Name[good]);
        }
        GameObject BuoyType()
        {
            const int key=44999;
            if(prototypes.TryGetValue(key,out var result))return result;
            Part(steel,Vector3.zero,new Vector3(1.6f,1.31f,1.6f),default,PrimitiveType.Cylinder);
            Part(white,Vector3.zero,new Vector3(1.81f,.75f,1.81f),default,PrimitiveType.Cylinder);
            Ring(Vector3.up*.71f,Quaternion.Euler(90,0,0),1.6f,.22f,orange,counterflow,18);
            Rod(steel,Vector3.up,Vector3.up*3,.11f);
            Part(counterflow,Vector3.up*3,Vector3.one*.36f);
            for(int j=0;j<3;j++)
            {
                var rot=Quaternion.AngleAxis(120*j,Vector3.up);
                var end=rot*new Vector3(0,-.8f,3.8f);
                Rod(steel,Vector3.zero,end,.25f);
                Part(glass,end,new Vector3(1.8f,.15f,3.91f),rot);
                Part(lit,end+rot*Vector3.forward*1.96f,new Vector3(1.78f,.21f,.1f),rot);
            }
            return Template(key,"Ресурсный зонд");
        }

        Pocket CreatePocket(Deposit field)
        {
            var root=new GameObject(Goods.Name[field.good]).transform;
            root.SetParent(scenery.transform,false);
            var groups=new GameObject[6];
            for(int i=0;i<groups.Length;i++)
            {
                if(field.good==Goods.Gas)
                {
                    var group=groups[i]=new GameObject("Облако");
                    group.transform.SetParent(root,false);
                    for(int j=0;j<3;j++)Mist(group.transform,Quaternion.Euler(0,i*71+j*97,0)*
                        new Vector3(0,(j-1)*48,86+i*16),365+i*45);
                }
                else groups[i]=Instantiate(RockGroup(field.good,i),root);
            }
            return new Pocket {root=root,groups=groups,field=field};
        }

        void RefreshTerrain()
        {
            if(active<0 || game.world==null)return;
            if(geology!=game.world || scenerySector!=active)
            {
                if(scenery){scenery.SetActive(false);Destroy(scenery);}
                foreach(var mesh in sceneryMeshes){owned.Remove(mesh);Destroy(mesh);}
                sceneryMeshes.Clear();pockets.Clear();instruments.Clear();
                scenerySector=active;geology=game.world;
                scenery=new GameObject("Разведка · "+Names[active]);
                scenery.transform.SetParent(transform,false);
                foreach(var b in geology.bands)if(b.sector==active)ScatterBelt(b);
                int start=owned.Count;
                Bake(scenery);
                for(int i=start;i<owned.Count;i++)if(owned[i] is Mesh mesh)sceneryMeshes.Add(mesh);
                foreach(var d in geology.Deposits(active))pockets.Add(CreatePocket(d));
                lastSurvey=beaconVersion=-1;
            }
            if(lastSurvey==geology.tick && beaconVersion==geology.chartRevision)return;
            lastSurvey=geology.tick;
            foreach(var pocket in pockets)
            {
                var f=pocket.field;
                if(pocket.cycle!=f.cycle)
                {
                    pocket.root.localPosition=f.pos.Vector();
                    pocket.root.localRotation=Quaternion.Euler(15*((f.id+f.cycle)%5),f.id*137+f.cycle*43,15);
                    pocket.root.localScale=Vector3.one*(f.radius/255f);
                    pocket.cycle=f.cycle;
                }
                int visible=Mathf.CeilToInt((float)pocket.groups.Length*f.reserve/f.capacity);
                if(visible==pocket.count)continue;
                pocket.count=visible;
                for(int i=0;i<pocket.groups.Length;i++)pocket.groups[i].SetActive(i<visible);
            }
            if(beaconVersion==geology.chartRevision)return;
            beaconVersion=geology.chartRevision;
            remove.Clear();
            foreach(var pair in instruments)
                if(!geology.beacons.Exists(b=>b.id==pair.Key)){Destroy(pair.Value);remove.Add(pair.Key);}
            foreach(int id in remove)instruments.Remove(id);
            foreach(var b in geology.beacons)
            {
                if(b.sector!=active || instruments.ContainsKey(b.id))continue;
                var obj=Instantiate(BuoyType(),scenery.transform);
                obj.transform.localPosition=b.pos.Vector();obj.SetActive(true);instruments.Add(b.id,obj);
            }
        }
    }
}
