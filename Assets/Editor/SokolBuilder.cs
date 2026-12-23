using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.AssetPackage;
using Gex;
using Object=UnityEngine.Object;

public static class SokolBuilder
{
    const string Dir="Assets/GEX/Sokol/";
    const string ScenePath=Dir+"SokolFlight.unity";
    static string Source => Path.GetFullPath(Application.dataPath+"/../../Concepts/Ships/OTZ/Sokol-Hull/Production/Final/");
    [Serializable] public class Part {public string name; public string[] materials;}
    [Serializable] public class Paint {public string name; public float[] rgba;}
    [Serializable] public class Slot {public string name,standard,part; public float[] position,point;}
    [Serializable] public class Layout {public Part[] parts; public Paint[] materials; public Slot[] slots; public float[] eye;}
    static Vector3 FromBlender(float[] v) => new Vector3(v[0],v[2],v[1]);
    static void Check(bool ok,string msg) {if(!ok) throw new InvalidDataException(msg);}
    static GameObject Node(string name,Transform parent,Vector3 position=default)
    {
        var node=new GameObject(name);
        node.transform.SetParent(parent,false);
        node.transform.localPosition=position;
        return node;
    }
    static Mesh ReadMesh(Part part)
    {
        var vertices=new List<Vector3>();
        var normals=new List<Vector3>();
        var uv=new List<Vector2>();
        var ids=new Dictionary<(Vector3,Vector3,Vector2),int>();
        var tris=part.materials.Select(_=>new List<int>()).ToArray();
        using var br=new BinaryReader(File.OpenRead(Path.Combine(Source,part.name+".meshbin")));
        Vector3 V()=>new Vector3(br.ReadSingle(),br.ReadSingle(),br.ReadSingle());
        while(br.BaseStream.Position<br.BaseStream.Length)
        {
            var list=tris[br.ReadInt32()];
            for(int i=0;i<3;i++)
            {
                var p=V(); var n=V(); var t=new Vector2(br.ReadSingle(),br.ReadSingle());
                if(!ids.TryGetValue((p,n,t),out int id))
                {
                    id=vertices.Count;
                    ids.Add((p,n,t),id);
                    vertices.Add(p); normals.Add(n); uv.Add(t);
                }
                list.Add(id);
            }
        }
        var mesh=new Mesh {name=part.name,indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
        mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0,uv);
        mesh.subMeshCount=tris.Length;
        for(int i=0;i<tris.Length;i++) mesh.SetTriangles(tris[i],i);
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh,Dir+"Meshes/"+part.name+".asset");
        return mesh;
    }
    static Material Make(string name, Color c,bool unlit=false)
    {
        var mat=new Material(Shader.Find("Universal Render Pipeline/"+(unlit?"Unlit":"Lit"))){name=name};
        mat.SetColor("_BaseColor",c);
        if(!unlit)
        {
            mat.SetFloat("_Metallic",name=="Metal"?.6f:.22f);
            mat.SetFloat("_Smoothness",.43f);
        }
        if(name=="Hull")
        {
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(Dir+"Paint/Hull.jpg");
            Check(tex && tex.width==2048,"Hull texture");
            mat.SetTexture("_BaseMap",tex);
            mat.SetColor("_BaseColor",Color.white);
        }
        if(name=="Smoked glass")
        {
            mat.SetFloat("_Surface",1);
            mat.SetOverrideTag("RenderType","Transparent");
            mat.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite",0);
            mat.SetShaderPassEnabled("ShadowCaster",false);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue=(int)RenderQueue.Transparent;
        }
        if(name=="Blue" || name=="Amber lamp" || name=="Markers")
        {
            mat.SetColor("_EmissionColor",c.linear*1.6f);
            mat.EnableKeyword("_EMISSION");
        }
        AssetDatabase.CreateAsset(mat,Dir+"Paint/"+name+".mat");
        return mat;
    }
    static void Sun(string name, Vector3 angles, Color color, float intensity)
    {
        var sun=new GameObject(name).AddComponent<Light>();
        sun.type=LightType.Directional; sun.color=color; sun.intensity=intensity;
        sun.transform.eulerAngles=angles;
    }
    public static void Build()
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        foreach(var folder in new[]{"Paint","Meshes","Modules"}) Directory.CreateDirectory(Dir+folder);
        File.Copy(Source+"Hull.jpg",Dir+"Paint/Hull.jpg",true);
        AssetDatabase.Refresh();
        var layout=JsonUtility.FromJson<Layout>(File.ReadAllText(Source+"layout.json"));
        var paints=layout.materials.ToDictionary(p=>p.name,p=>Make(p.name,new Color(p.rgba[0],p.rgba[1],p.rgba[2],p.rgba[3]).gamma));
        var meshes=layout.parts.ToDictionary(p=>p.name,ReadMesh);
        var modules=new Dictionary<string,SokolModule>();
        var ship=new GameObject("Sokol").AddComponent<SokolRig>();
        foreach(var p in layout.parts)
        {
            var slot=layout.slots.FirstOrDefault(x=>x.part==p.name);
            var obj=Node(p.name,slot==null?ship.transform:null);
            obj.AddComponent<MeshFilter>().sharedMesh=meshes[p.name];
            var renderer=obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterials=p.materials.Select(m=>paints[m]).ToArray();
            if(p.name=="Canopy") ship.glazing=renderer;
            if(slot==null) continue;
            var module=obj.AddComponent<SokolModule>();
            obj.name=module.standard=slot.standard;
            if(slot.point.Any(x=>x!=0))
            {
                bool rear=slot.point[1]<0;
                module.outlet=Node(rear?"Exhaust":"Muzzle",obj.transform,FromBlender(slot.point)).transform;
                if(rear) module.outlet.localEulerAngles=new Vector3(0,180,0);
            }
            modules[p.name]=PrefabUtility.SaveAsPrefabAsset(obj,Dir+"Modules/"+slot.standard+".prefab").GetComponent<SokolModule>();
            Object.DestroyImmediate(obj);
        }
        ship.pilotEye=Node("PilotEye",ship.transform,FromBlender(layout.eye)).transform;
        ship.mounts=layout.slots.Select(slot=>{
            var mount=Node(slot.name,ship.transform,FromBlender(slot.position)).AddComponent<SokolMount>();
            mount.standard=slot.standard;
            return mount;
        }).ToArray();
        void Box(Vector3 center,Vector3 size)
        {
            var box=ship.gameObject.AddComponent<BoxCollider>(); box.center=center; box.size=size;
        }
        Box(new Vector3(0,.35f,0),new Vector3(2.7f,1.9f,17.8f));
        Box(new Vector3(0,.4f,-2),new Vector3(9.4f,1.8f,10.8f));
        Box(new Vector3(0,0,-1),new Vector3(15.8f,.55f,4.7f));
        foreach(int sign in new[]{-1,1}) Box(new Vector3(sign*4.4f,1.6f,-5.7f),new Vector3(1.1f,3,5));
        PrefabUtility.SaveAsPrefabAsset(ship.gameObject,Dir+"Sokol-Bare.prefab");
        for(int i=0;i<ship.mounts.Length;i++)
        {
            var slot=ship.mounts[i];
            var installed=(GameObject)PrefabUtility.InstantiatePrefab(modules[layout.slots[i].part].gameObject,slot.transform);
            slot.installed=installed.GetComponent<SokolModule>();
        }
        var shipAsset=PrefabUtility.SaveAsPrefabAsset(ship.gameObject,Dir+"Sokol.prefab");
        Object.DestroyImmediate(ship.gameObject);
        ship=((GameObject)PrefabUtility.InstantiatePrefab(shipAsset)).GetComponent<SokolRig>();
        RenderSettings.skybox=null;
        RenderSettings.ambientMode=AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.49f,.55f,.65f);
        Sun("Key",new Vector3(52,-137,0),new Color(1,.93f,.83f),2.1f);
        Sun("Rim",new Vector3(26,38,0),new Color(.6f,.79f,1),1.6f);
        var cam=new GameObject("Flight Camera").AddComponent<Camera>();
        cam.tag="MainCamera";
        cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=new Color(.018f,.033f,.078f);
        cam.gameObject.AddComponent<AudioListener>();
        var demo=cam.gameObject.AddComponent<SokolDemo>();
        demo.ship=ship;
        demo.gun=modules["Model_GUN_S_L"]; demo.engine=modules["Model_ENG_S_L"]; demo.shield=modules["Model_SHD_S_01"];
        demo.starlight=Make("Stars",new Color(.73f,.85f,1),true);
        demo.beam=Make("Beam",new Color(1,.55f,.12f),true);
        demo.SetView(false);
        Check(EditorSceneManager.SaveScene(scene,ScenePath),"Scene save");
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
        AssetDatabase.SaveAssets();
        Verify();
        var packagePath = Path.GetFullPath(Application.dataPath + "/../../GEX-Sokol.unitypackage");
        Package.Export(new ExportPackageParameters(new[] { "Assets/GEX/Sokol", "Assets/GEX/Universe" }, packagePath,
            CloudProjectSettings.organizationKey, ExportPackageOptions.Recurse));
        Debug.Log("SOKOL PACKAGE OK");
    }

    public static void Verify()
    {
        EditorSceneManager.OpenScene(ScenePath);
        var demo=Object.FindAnyObjectByType<SokolDemo>();
        var ship=demo.ship;
        var bare=AssetDatabase.LoadAssetAtPath<GameObject>(Dir+"Sokol-Bare.prefab").GetComponent<SokolRig>();
        Check(bare.mounts.Length==5 && bare.mounts.All(m=>!m.installed),"Bare slots");
        Check(ship.mounts.Length==5 && ship.GetComponents<BoxCollider>().Length==5,"Rig setup");
        var bounds=new Bounds(Vector3.zero,Vector3.zero);
        int faces=0;
        foreach(var f in ship.GetComponentsInChildren<MeshFilter>())
        {
            bounds.Encapsulate(f.GetComponent<Renderer>().bounds);
            faces+=f.sharedMesh.triangles.Length/3;
            Check(f.GetComponent<Renderer>().sharedMaterials.All(m=>m && m.shader.isSupported),"Material "+f.name);
        }
        Debug.Log($"SOKOL size {bounds.size:F3} triangles {faces}");
        Check(Mathf.Abs(bounds.size.z-18)<.01f,"Scale");
        foreach(var s in ship.mounts)
        {
            Check(s.Accepts(s.installed) && s.installed.transform.localPosition.sqrMagnitude<1e-8f,s.name);
            if(s.Accepts(demo.gun)) Check(s.installed.outlet.forward.z>.999f && s.installed.outlet.position.z>5,"Muzzle");
            if(s.Accepts(demo.engine)) Check(s.installed.outlet.forward.z<-.999f && s.installed.outlet.position.z<-8,"Engine");
        }
        Check(ship.glazing.sharedMaterial.renderQueue==3000,"Glass queue");
        demo.SetView(true);
        Check(!ship.glazing.enabled && demo.transform.position==ship.pilotEye.position,"Pilot");
        demo.SetView(false);
        Check(ship.glazing.enabled && demo.transform.position.z<-9,"Chase");
        // Exercise replacement on a disposable, disconnected copy.
        demo.ship=Object.Instantiate(ship);
        if(PrefabUtility.IsPartOfPrefabInstance(demo.ship))
            PrefabUtility.UnpackPrefabInstance(demo.ship.gameObject,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
        foreach(var item in new[]{demo.gun,demo.engine,demo.shield})
        {
            int n=item==demo.shield?1:2;
            Check(demo.Count(item)==n,"Equipped");
            demo.Toggle(item);
            Check(demo.Count(item)==0,"Remove");
            demo.Toggle(item);
            Check(demo.Count(item)==n,"Refit");
        }
        Check(!demo.ship.mounts[0].Install(demo.engine) && demo.Count(demo.gun)==2,"Incompatible module");
        demo.Fly(.2f,1,Vector3.zero);
        Check(demo.ship.transform.position.z>0,"Thrust");
        demo.Toggle(demo.engine); demo.Fly(.2f,1,Vector3.zero);
        Check(demo.speed==0,"Thrust without engines");
        Object.DestroyImmediate(demo.ship.gameObject);
        EditorSceneManager.OpenScene(ScenePath);
        Debug.Log("SOKOL VERIFIED");
    }
}
