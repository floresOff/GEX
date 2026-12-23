Shader "GEX/DeepSpace"
{
    Properties { _Tint("Sector",Color)=(0.2,0.7,1,1) _Index("Seed",Float)=0 _PortView("Hangar",Float)=0 _Solar("Starlight",Float)=1 }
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
            float _Index, _PortView, _Solar;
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
                float intensity=clamp(_Solar,.18,2.4);
                float disc=.019*sqrt(intensity);
                float3 stellar=lerp(float3(1,.55,.24),float3(.78,.89,1),saturate((intensity-.5)*.64));
                c+=stellar*(.024*intensity/(.008+sun*sun)+7*smoothstep(disc+.002,disc-.002,sun));
                // The same orbits are visible from the city windows and on departure.
                float seed=_Index*2.399963;
                float3 planet=normalize(float3(sin(seed+.57),.22+.25*sin(seed*1.74),cos(seed+.57)));
                if(_Index==0)planet=normalize(float3(.72,.32,1));
                if(_PortView>.5)planet=normalize(float3(-.44,.125,-1));
                bool gas=fmod(_Index,4)==2 || _Index==5;
                bool sunWorld=_Index==15;
                float radius=_PortView>.5?.34:(_Index==0?.37:.16+.12*(1+sin(seed+.11)));
                float front=dot(d,planet);
                float3 offset=(d*front-planet)/radius;
                float r=length(offset);
                float3 axis=normalize(float3(.52*cos(seed),1,.43*sin(seed+.43)));
                float3 litSide=_PortView>.5?normalize(float3(-.7,.45,.56)):light;
                // Thin annulus with the far half occluded by the planet.
                if((gas || _Index==7) && front>.45 && abs(dot(d,axis))>.002)
                {
                    float t=dot(planet,axis)/dot(d,axis);
                    float3 plane=d*t-planet;
                    float a=length(plane)/radius;
                    if(a>1.18 && a<1.78 && (r>1 || t<front))
                    {
                        float shade=smoothstep(.86,1.02,length(plane-litSide*min(0,dot(plane,litSide)))/radius);
                        float bits=noise(float3(a*140,0,_Index));
                        float bands=.52+.35*sin(a*40)+.18*bits;
                        bands*=smoothstep(.007,.032,abs(a-1.42));
                        c=lerp(c,(.09+tint*.43)*shade,saturate(bands)*.84);
                    }
                }
                if(front>.75)
                {
                    float3 atmo=sunWorld?float3(.15,.55,1):tint;
                    c+=exp(-abs(r-1)*32)*(.05+atmo*.23);
                    if(r<1)
                    {
                        float3 n=offset-d*sqrt(saturate(1-r*r));
                        float diffuse=saturate(dot(n,litSide));
                        float u=dot(n,axis);
                        float land=cloud(n*5+seed);
                        float clouds=smoothstep(.47,.72,cloud(n*17+2*land+seed));
                        float3 ocean=lerp(tint*.16,tint*.58,smoothstep(.43,.58,land));
                        if(sunWorld)ocean=lerp(float3(.012,.065,.22),float3(.21,.32,.16),smoothstep(.474,.493,land));
                        float3 ground=lerp(ocean,float3(.63,.65,.76),clouds*.82);
                        if(gas)
                        {
                            float bands=noise(float3(u*26+2*land,_Index,u*8));
                            ground=lerp(tint*.19,.28+.56*tint,bands+.14*sin(120*u+land*8));
                        }
                        c=float3(.003,.007,.018)+ground*(.027+diffuse*.81*sqrt(intensity));
                        if(!gas && land>.495)
                        {
                            float towns=smoothstep(.58,.68,noise(n*27))*stars(n*180,.68);
                            c+=float3(1,.64,.27)*towns*saturate(1-diffuse*7);
                        }
                        c+=(.14+atmo)*pow(r,12)*(.24+diffuse);
                    }
                }
                return float4(c,1);
            }
            ENDCG
        }
    }
}
