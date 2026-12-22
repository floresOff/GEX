Shader "GEX/DeepSpace"
{
    Properties { _Tint("Sector",Color)=(0.2,0.7,1,1) _Index("Seed",Float)=0 }
    SubShader
    {
        Tags {"Queue"="Background" "RenderType"="Background"}
        Cull Front ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Tint;
            float _Index;
            struct V { float4 pos:SV_POSITION; float3 ray:TEXCOORD0; };
            V vert(float4 p:POSITION)
            {
                V o; o.pos=UnityObjectToClipPos(p);
                o.ray=mul(unity_ObjectToWorld,p).xyz-_WorldSpaceCameraPos;
                return o;
            }
            float hash(float3 p)
            {
                p=frac(p*0.1031); p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            float noise(float3 p)
            {
                float3 i=floor(p),f=frac(p); f=f*f*(3-2*f);
                return lerp(lerp(lerp(hash(i),hash(i+float3(1,0,0)),f.x),
                    lerp(hash(i+float3(0,1,0)),hash(i+float3(1,1,0)),f.x),f.y),
                    lerp(lerp(hash(i+float3(0,0,1)),hash(i+float3(1,0,1)),f.x),
                    lerp(hash(i+float3(0,1,1)),hash(i+1),f.x),f.y),f.z);
            }
            float cloud(float3 p)
            {
                return .5*noise(p)+.25*noise(p*2.15)+.15*noise(p*4.4)+.07*noise(p*9)+.03*noise(p*20);
            }
            float stars(float3 p,float cutoff)
            {
                float h=hash(floor(p));
                float a=saturate(1-length(frac(p)-.5)*2.6);
                return step(cutoff,h)*a*a;
            }
            float4 frag(V i):SV_Target
            {
                float3 d=normalize(i.ray),p=d*3+float3(3.1,_Index*7,4.7);
                float3 tint=_Tint.rgb;
                float dust=cloud(p), fog=cloud(p*3+dust*2);
                float h=abs(d.y-.31*d.x+.15+.52*(dust-.5));
                float band=exp(-h*6)*pow(saturate(fog*1.7),3);
                float3 c=float3(.002,.004,.014)+float3(.013,.014,.038)*dust;
                c+=(.024+tint*.16)*band + float3(.065,.022,.08)*dust*dust;
                c+=(stars(d*260,.958)*2.4+stars(d*87,.983)*1.3+stars(d*480,.97))*
                    lerp(float3(.55,.74,1),float3(1,.8,.55),fog);
                float3 light=normalize(float3(-.72,.34,.8));
                float sun=length(d-light);
                c+=float3(1,.71,.39)*(.025/(.008+sun*sun)+7*smoothstep(.021,.017,sun));
                float3 planet=normalize(float3(.72-.44*_Index,.32+.1*sin(_Index*8),1));
                float3 offset=(d*dot(d,planet)-planet)/.37;
                float r=length(offset);
                if(dot(d,planet)>.7)
                {
                    c+=exp(-abs(r-1)*34)*(.08+tint*.24);
                    if(r<1)
                    {
                        float3 n=offset-d*sqrt(saturate(1-r*r));
                        float diffuse=saturate(dot(n,light));
                        float land=cloud(n*5+3);
                        float clouds=smoothstep(.48,.74,cloud(n*17+2*land));
                        float3 ocean=lerp(tint*.16,tint*.58,smoothstep(.43,.58,land));
                        float3 ground=lerp(ocean,float3(.63,.65,.76),clouds*.82);
                        c=float3(.003,.007,.018)+ground*(.025+diffuse*.64);
                        c+=(.14+tint)*pow(r,12)*(.24+diffuse);
                    }
                }
                return float4(c,1);
            }
            ENDCG
        }
    }
}
