Shader "Sector17/Overcast"
{
    Properties
    {
        _Haze ("Horizon", Color) = (.35,.4,.4,1)
        _SunDir ("Light", Vector) = (.5,.25,.82,0)
        _Day ("Day", Float) = 1
        _Clear ("Clear sky", Range(0,1)) = 0
        _Afterglow ("Dusk", Float) = .5
        _SeedOffset ("Origin", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct v2f { float4 position : SV_POSITION; float3 dir : TEXCOORD0; };
            float3 _Haze, _SunDir;
            float2 _SeedOffset;
            half _Day, _Afterglow, _Clear;

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.position = UnityObjectToClipPos(vertex);
                o.dir = vertex.xyz;
                return o;
            }

            float random2(float2 x)
            {
                float3 p3 = frac(x.xyx * float3(.1031, .1030, .0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }
            float noise2(float2 x)
            {
                float2 p = floor(x), f = frac(x);
                f = f*f*(3-2*f);
                return lerp(lerp(random2(p), random2(p+float2(1,0)), f.x),
                    lerp(random2(p+float2(0,1)),random2(p+1),f.x), f.y);
            }
            float fbm(float2 uv)
            {
                return .56 * noise2(uv) + .27 * noise2(uv * 2.19 + 16) +
                    .12 * noise2(uv * 4.77 + 3) + .05 * noise2(uv * 9.16 - 40);
            }
            fixed4 frag(v2f input) : SV_Target
            {
                float3 dir = normalize(input.dir);
                float y = max(dir.y,0);
                float2 uv = dir.xz / (y + .12) + _SeedOffset + _Time.y * float2(.004,.0013);
                float density = fbm(uv * float2(1.2,2.1));
                float glow = saturate(dot(dir, _SunDir));
                float3 blue=lerp(float3(.266,.351,.414),float3(.118,.364,.606),_Clear);
                float3 high=lerp(float3(.026,.037,.079),blue,_Day);
                float3 tint=lerp(float3(1,.934,.744),float3(1,.605,.298),_Afterglow);
                float3 mid=lerp(_Haze,high,smoothstep(.03,.81,y));
                mid+=(.04+_Day*.18)*tint*pow(glow,12);
                float curl=noise2(uv*6.6+density*.77);
                float2 drift=uv*float2(11.7,18.3)+curl*.88+_Time.y*.007;
                float rag=noise2(drift)*.57+noise2(drift*2.28+3.8)*.29+noise2(drift*5.15)*.14;
                float field=density+.125*(curl-.5)+.113*(rag-.5);
                float cover=smoothstep(.292+.315*_Clear,.64+.098*_Clear,field);
                cover*=1-_Clear*smoothstep(.92,.998,glow);
                float3 clouds=lerp(float3(.105,.128,.155),float3(.49,.54,.60),_Day);
                clouds*=1.74-density*1.41;
                clouds+=(_Day*.11+.04)*curl+tint*(_Day*.21+.025)*pow(glow,8);
                float silver=smoothstep(.56,.82,field+.08*(rag-.5));
                float3 fairCloud=lerp(float3(.995,.967,.877),float3(.61,.716,.808),silver);
                clouds=lerp(clouds,fairCloud+curl*.08,_Clear);
                float rim=smoothstep(.08,.51,cover)*(1-smoothstep(.51,.89,cover));
                float sunward=noise2(drift+_SunDir.xz*.6);
                clouds*=.864+.22*rag+.10*(sunward-.5);
                clouds+=tint*_Day*rim*(.10+.28*pow(glow,6));
                float3 sky=lerp(mid,clouds,cover);
                float highCloud=smoothstep(.54,.89,noise2(uv*float2(4,27)+curl)+.18*(rag-.5));
                sky=lerp(sky,tint*.86,_Day*highCloud*.087*(1-cover));
                sky+=tint*_Day*(.27*pow(glow,86)+.31*pow(glow,502)+(.10+1.45*_Clear)*smoothstep(.99908,.99932,glow))*(1-.91*cover);
                sky=lerp(_Haze,sky,smoothstep(.00,.154,y));
                return fixed4(sky,1);
            }
            ENDCG
        }
    }
}
