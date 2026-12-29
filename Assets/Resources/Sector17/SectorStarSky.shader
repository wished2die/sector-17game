Shader "Hidden/Sector17/ProceduralStarSky"
{
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" }
        Pass
        {
            Name "Far field galactic dust and scintillating stars"
            // Only untouched far-plane sky. Never write scene depth, alter its alpha, or affect probes.
            Cull Off ZTest Equal ZWrite Off Blend One One ColorMask RGB
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex StarVertex
            #pragma fragment StarFragment
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            float4 _S17StarState; // night throughput, wave phase [0,2pi), sin/cos sidereal angle
            static const uint FIELD_COUNT=11264u;
            static const float TauStar=6.28318530718;
            static const float3 GalNormal=float3(.32010,-.53017,.78448);
            static const float3 GalX=float3(.85607,.51686,0.);
            static const float3 GalY=float3(-.40546,.67157,.62004);
            static const float3 Pole=float3(0.,.78801,.61566);
            uint Scramble(uint x)
            {
                x^=x>>16; x*=0x7feb352du; x^=x>>15; x*=0x846ca68bu; return x^(x>>16);
            }
            float RandomStar(uint seed,uint salt)
            {
                return float(Scramble(seed+salt*0x9e3779b9u)>>8)*(1./16777216.);
            }
            float3 RotateSky(float3 v,float s)
            {
                float c=_S17StarState.w;
                return c*v+s*cross(Pole,v)+(1.-c)*Pole*dot(Pole,v);
            }
            float Track(float c,float s)
            {
                // Very low-amplitude natural bends, shared by local star clusters and diffuse light.
                return .028*s+.022*(2.*s*c)+.011*(3.*s-4.*s*s*s);
            }
            float3 Catalogue(uint id,out float longitudeWeight)
            {
                float l=TauStar*RandomStar(id,1u);float s,c;sincos(l,s,c);
                longitudeWeight=1.;
                if(id<FIELD_COUNT)
                {
                    float y=RandomStar(id,2u)*2.-1.,r=sqrt(saturate(1.-y*y));
                    return float3(r*c,y,r*s);
                }
                // Independent catalogue on a galactic great circle; skewed latitude distribution,
                // wide shoulders, high/low density longitudes, and a slight split central lane.
                float width=.075+.13*RandomStar(id,3u);
                float y=Track(c,s)+(RandomStar(id,4u)+RandomStar(id,5u)+RandomStar(id,6u)-1.5)*width;
                y+=(RandomStar(id,7u)<.43?-.028:.016);
                longitudeWeight=.48+.52*saturate(.49+.28*c+.29*(2.*c*c-1.)+.2*s*c);
                return normalize(GalX*c+GalY*s+GalNormal*y);
            }
            struct StarVary
            {
                float4 p:SV_Position;
                float2 local:TEXCOORD0;
                float3 ray:TEXCOORD1;
                nointerpolation float3 flux:TEXCOORD2;
                nointerpolation float dust:TEXCOORD3;
            };
            StarVary StarVertex(uint vid:SV_VertexID)
            {
                StarVary o=(StarVary)0;
                uint q=vid%3u;
                float2 tri=float2(q==1u?3.:-1.,q==2u?3.:-1.);
                if(vid<3u)
                {
                    o.p=float4(tri,UNITY_RAW_FAR_CLIP_VALUE,1.);
                    // Inverse P includes platform projection flip and camera jitter.
                    float3 v=mul(UNITY_MATRIX_I_P,float4(tri,.5,1.)).xyz;
                    o.ray=mul((float3x3)UNITY_MATRIX_I_V,v);o.dust=1.;
                    return o;
                }
                uint id=vid/3u-1u;float groupWeight;
                float3 world=RotateSky(Catalogue(id,groupWeight),_S17StarState.z);
                float4 h=mul(UNITY_MATRIX_VP,float4(world,0.)); // direction at infinity: no translation/parallax
                if(world.y<.012||h.w<=.006||any(abs(h.xy)>1.03*h.w))
                {o.p=float4(-2.,-2.,UNITY_RAW_FAR_CLIP_VALUE,1.);return o;}
                float k=RandomStar(id,8u),lum=k*k;lum*=lum;lum*=lum;
                float res=clamp(_ScreenSize.y/1080.,.65,2.4);
                float sigma=max(.55,(.55+.48*lum)*res);
                // Fix peak loss for the smaller stars on low-resolution/DRS displays.
                float widthPx=3.*sigma;
                o.p=float4(h.xy+tri*(widthPx*2.)*_ScreenSize.zw*h.w,UNITY_RAW_FAR_CLIP_VALUE*h.w,h.w);
                o.local=tri;
                float hue=RandomStar(id,9u);
                float3 color=lerp(float3(1.,.75,.54),float3(1.,.96,.89),smoothstep(.01,.20,hue));
                color=lerp(color,float3(.65,.79,1.),smoothstep(.51,1.,hue));
                float a=RandomStar(id,10u),b=RandomStar(id,11u);
                float phase=_S17StarState.y;
                float w1=sin(phase*(16.+floor(a*33.))+TauStar*b);
                float w2=sin(phase*(37.+floor(b*29.))+TauStar*a);
                float scin=1.+(.68*w1+.32*w2)*lerp(.17,.075,saturate(world.y));
                float gain=(id<FIELD_COUNT?.045+1.15*lum:.028+.34*lum*lum);
                o.flux=color*(gain*scin*groupWeight*_S17StarState.x*smoothstep(.012,.19,world.y));
                return o;
            }
            float HashDust(float3 p)
            {
                p=frac(p*float3(.1031,.11369,.0973));p+=dot(p,p.yzx+19.19);
                return frac((p.x+p.y)*p.z);
            }
            float DustNoise(float3 v)
            {
                float3 i=floor(v),f=frac(v);f=f*f*(3.-2.*f);
                return lerp(lerp(lerp(HashDust(i),HashDust(i+float3(1,0,0)),f.x),
                                 lerp(HashDust(i+float3(0,1,0)),HashDust(i+float3(1,1,0)),f.x),f.y),
                            lerp(lerp(HashDust(i+float3(0,0,1)),HashDust(i+float3(1,0,1)),f.x),
                                 lerp(HashDust(i+float3(0,1,1)),HashDust(i+1.),f.x),f.y),f.z);
            }
            float3 MilkyWay(float3 world)
            {
                if(world.y<=.012)return 0.;
                float3 g=RotateSky(world,-_S17StarState.z);
                float u=dot(g,GalX),v=dot(g,GalY),lat=dot(g,GalNormal)-Track(u,v);
                if(abs(lat)>.34)return 0.;
                // Smooth large clouds, dark segmented dust lanes and a pale core. This is emitted sky
                // radiance BEFORE atmospheric/cloud compositing, never a texture pasted onto the screen.
                float n=DustNoise(g*12.+float3(1,7,3));
                float detail=.57*DustNoise(g*36.+float3(9,3,7))+.28*DustNoise(g*81.+14.)+.15*DustNoise(g*177.+.37);
                float broad=exp2(-100.*lat*lat);
                float spine=exp2(-650.*(lat-.018)*(lat-.018));
                float darkLane=exp2(-2200.*(lat+.009+(n-.5)*.064)*(lat+.009+(n-.5)*.064));
                float sector=.42+.58*saturate(.50+.29*u+.25*(2.*u*u-1.)+.25*u*v);
                float mask=(1.-smoothstep(.24,.34,abs(lat)))*smoothstep(.012,.20,world.y);
                float cloud=saturate((.54*n+.46*detail-.29)*2.1);
                float3 blueDust=float3(.018,.021,.036)*broad*(.16+.84*cloud);
                float3 coreDust=float3(.038,.032,.029)*spine*cloud*cloud;
                return (blueDust+coreDust)*(1.-.72*darkLane*detail)*sector*mask*_S17StarState.x;
            }
            float4 StarFragment(StarVary i):SV_Target
            {
                if(i.dust>.5)return float4(MilkyWay(normalize(i.ray)),0.);
                // Gaussian PSF smoothly approaches zero; no single-pixel blinking or noisy time hashes.
                float r2=dot(i.local,i.local);
                float psf=saturate((exp2(-6.492*r2)-.0111)/.9889);
                return float4(i.flux*psf,0.);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
