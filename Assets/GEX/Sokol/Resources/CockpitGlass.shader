Shader "GEX/CockpitGlass"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Dynamic font", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent+50" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            struct Attributes { float4 vertex : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.clip=TransformObjectToHClip(v.vertex.xyz);
                o.uv=v.uv;
                o.color=v.color;
                #ifndef UNITY_COLORSPACE_GAMMA
                o.color.rgb=SRGBToLinear(o.color.rgb);
                #endif
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half4 c=i.color;
                if(i.uv.x>=0)c.a*=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).a;
                return c;
            }
            ENDHLSL
        }
    }
}
