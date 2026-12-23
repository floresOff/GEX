Shader "GEX/DriftGas"
{
    Properties { _Tint ("Scattered light", Color) = (0.25,0.84,0.7,0.24) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha One
        ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #include "UnityCG.cginc"
            #pragma vertex vert
            #pragma fragment frag
            float4 _Tint;
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float2 seed:TEXCOORD1; };
            V vert(appdata_base input)
            {
                V o;
                float3 center=UnityObjectToViewPos(float3(0,0,0));
                float3 world=unity_ObjectToWorld._m03_m13_m23;
                float size=length(unity_ObjectToWorld._m00_m10_m20);
                o.pos=mul(UNITY_MATRIX_P,float4(center.xy+input.vertex.xy*size,center.z,1));
                o.uv=input.texcoord.xy*2-1;
                o.seed=world.xz*.034;
                return o;
            }
            float hash(float2 p)
            {
                float3 h=frac(float3(p.xyx)*float3(.1031,.11369,.13787));
                h+=dot(h,h.yzx+19.19);
                return frac((h.x+h.y)*h.z);
            }
            float noise(float2 p)
            {
                float2 i=floor(p),u=frac(p);
                u=u*u*(3-2*u);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),u.x),
                    lerp(hash(i+float2(0,1)),hash(i+1),u.x),u.y);
            }
            float4 frag(V i):SV_Target
            {
                float2 p=i.uv*2.7+i.seed+_Time.y*float2(.008,-.013);
                float n=noise(p)*.54+noise(p*2.7)*.29+noise(p*6.8)*.17;
                float fog=pow(saturate(1-dot(i.uv,i.uv)),3)*smoothstep(.2,.82,n);
                return float4(_Tint.rgb*lerp(.5,1.3,n),fog*_Tint.a*saturate(i.pos.w/100));
            }
            ENDCG
        }
    }
}
