using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Gex
{
    // One world-space mesh for the whole tray, including glyphs. Vertices are specified
    // in 2 mm units. The picking ray is intersected with exactly the same plane.
    public sealed class CockpitGlass
    {
        public const float Units=500f;
        public static readonly Vector3 Centre=new Vector3(0,.976f,3.588f);
        public static readonly Rect Plate=new Rect(-336,-88,672,176);
        static readonly Vector2 Flat=new(-1,-1);
        const int PointSize=40;
        const string Glyphs=" АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя"+
            "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-+/.:,×·%()[]!?#—−…<>«»↑↓→←³";
        readonly List<Vector3> vertices=new(4096);
        readonly List<Vector2> uv=new(4096);
        readonly List<Color32> colors=new(4096);
        readonly List<int> indices=new(6144);
        readonly Mesh mesh;
        readonly GameObject board;
        readonly Material mat;
        readonly Font font;
        readonly Dictionary<char,CharacterInfo> type=new();
        bool stale=true;

        public CockpitGlass(Transform root)
        {
            board=new GameObject("Бортовые приборы",typeof(MeshFilter),typeof(MeshRenderer));
            board.transform.SetParent(root,false);
            board.transform.localPosition=Centre;
            board.transform.localScale=Vector3.one/Units;
            mesh=new Mesh {name="Панель приборов"};
            mesh.MarkDynamic();
            board.GetComponent<MeshFilter>().sharedMesh=mesh;
            mat=new Material(Resources.Load<Shader>("CockpitGlass"));
            var renderer=board.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=mat;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Font.textureRebuilt+=AtlasChanged;
            board.SetActive(false);
        }
        void AtlasChanged(Font f){if(f==font)stale=true;}
        public void Dispose()
        {
            Font.textureRebuilt-=AtlasChanged;
            Object.Destroy(mesh);Object.Destroy(mat);Object.Destroy(board);
        }
        public void Hide(){if(board.activeSelf)board.SetActive(false);}
        public void Begin()
        {
            if(!board.activeSelf)board.SetActive(true);
            font.RequestCharactersInTexture(Glyphs,PointSize,FontStyle.Normal);
            if(stale)
            {
                stale=false;
                mat.mainTexture=font.material.mainTexture;
                type.Clear();
                foreach(char ch in Glyphs)
                    if(font.GetCharacterInfo(ch,out var info,PointSize,FontStyle.Normal))type[ch]=info;
            }
            vertices.Clear();uv.Clear();colors.Clear();indices.Clear();
        }
        public void Finish()
        {
            mesh.Clear();
            mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0,false);
            mesh.bounds=new Bounds(Vector3.zero,new Vector3(676,180,4));
        }

        public static Rect Area(PanelSlot slot)
        {
            var r=slot.face;return new Rect(r.x*Units,r.y*Units,r.width*Units,r.height*Units);
        }
        public static bool Intersect(Transform root,Ray ray,out Vector2 hit)
        {
            var pos=root.InverseTransformPoint(ray.origin);
            var d=root.InverseTransformVector(ray.direction);
            hit=default;
            if(d.z<.0001f || pos.z>=Centre.z)return false;
            var local=(pos+d*((Centre.z-pos.z)/d.z)-Centre)*Units;
            hit=new Vector2(local.x,-local.y);
            return Plate.Contains(hit);
        }

        void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color32 color)
        {
            int v=vertices.Count;
            vertices.Add(new Vector3(a.x,-a.y));vertices.Add(new Vector3(b.x,-b.y));
            vertices.Add(new Vector3(c.x,-c.y));vertices.Add(new Vector3(d.x,-d.y));
            colors.Add(color);colors.Add(color);colors.Add(color);colors.Add(color);
            indices.Add(v);indices.Add(v+1);indices.Add(v+2);indices.Add(v);indices.Add(v+2);indices.Add(v+3);
        }
        void Solid(){uv.Add(Flat);uv.Add(Flat);uv.Add(Flat);uv.Add(Flat);}

        public void Box(float x,float y,float width,float height,Color32 color)
        {
            if(width<=0 || height<=0)return;
            Quad(new Vector2(x,y),new Vector2(x+width,y),new Vector2(x+width,y+height),new Vector2(x,y+height),color);
            Solid();
        }
        public void Fill(Rect area,Color32 color,float border=0)
            =>Box(area.x-border,area.y-border,area.width+2*border,area.height+2*border,color);

        public void Line(Vector2 a,Vector2 b,Color32 color,float width=1.5f)
        {
            var delta=b-a;
            var n=new Vector2(-delta.y,delta.x).normalized*width*.5f;
            Quad(a-n,b-n,b+n,a+n,color);Solid();
        }
        public void Circle(Vector2 center,float radius,Color32 color,int count=32,float line=1.5f)
        {
            var a=center+Vector2.right*radius;
            for(int j=1;j<=count;j++)
            {
                float t=j*(2*Mathf.PI/count);
                var b=center+new Vector2(Mathf.Cos(t),Mathf.Sin(t))*radius;
                Line(a,b,color,line);a=b;
            }
        }

        public void Label(float x,float y,float maxWidth,string value,float size,Color32 color,float align=0)
        {
            if(string.IsNullOrEmpty(value) || maxWidth<3)return;
            float length=0;
            foreach(char ch in value)if(type.TryGetValue(ch,out var data))length+=data.advance;
            float factor=Mathf.Min(size/PointSize,maxWidth/Mathf.Max(1,length));
            float start=x-align*length*factor;
            float baseline=y+(type.TryGetValue('Н',out var cap)?(cap.maxY+cap.minY)*.5f:14)*factor;
            foreach(char ch in value)
            {
                if(!type.TryGetValue(ch,out var info))continue;
                if(ch!=' ')
                {
                    float x0=start+info.minX*factor,x1=start+info.maxX*factor;
                    float y0=baseline-info.maxY*factor,y1=baseline-info.minY*factor;
                    Quad(new Vector2(x0,y0),new Vector2(x1,y0),new Vector2(x1,y1),new Vector2(x0,y1),color);
                    uv.Add(info.uvTopLeft);uv.Add(info.uvTopRight);
                    uv.Add(info.uvBottomRight);uv.Add(info.uvBottomLeft);
                }
                start+=info.advance*factor;
            }
        }
    }
}
