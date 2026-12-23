Shader "GEX/BayShadow"
{
    SubShader
    {
        Tags {"Queue"="Transparent-5" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 position:SV_POSITION; float2 p:TEXCOORD0; };
            V Vert(float4 vertex:POSITION)
            {
                V v;
                v.position=TransformObjectToHClip(vertex.xyz);
                v.p=vertex.xy*2;
                return v;
            }
            half4 Frag(V v):SV_Target
            {
                float2 p=v.p;
                float2 fuselage=p*float2(2.9,1.24);
                float2 wing=float2(p.x*1.32,(p.y+.04+abs(p.x)*.47)*3.1);
                float2 nacelle=float2((abs(p.x)-.36)*6.3,(p.y+.47)*2.65);
                float d=min(min(length(fuselage),length(wing)),length(nacelle));
                float a=.58*(1-smoothstep(.22,1.44,d))*(1-smoothstep(.83,1,length(p)));
                return half4(.001,.006,.013,a);
            }
            ENDHLSL
        }
    }
}
