Shader "Sector17/096 Chalk Dermis"
{
    Properties { _Color("Skin balance", Color)=(1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Lambert vertex:vert addshadow fullforwardshadows nolightmap
        fixed4 _Color;
        struct Input { float3 samplePoint; fixed4 tint; };
        void vert(inout appdata_full v,out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input,o);
            o.tint=v.color; o.samplePoint=v.texcoord1.xyz;
        }
        // Low-cost continuous 3D value noise in bind-pose coordinates: the mottling
        // bends with the cheek, jaw and shoulders rather than swimming as the figure moves.
        float hash3(float3 p){
            p=frac(p*float3(.1031,.11369,.13787)); p+=dot(p,p.yzx+19.19);
            return frac((p.x+p.y)*p.z);
        }
        float grain(float3 p){
            float3 cell=floor(p),f=frac(p);f=f*f*(3-2*f);
            float a=lerp(hash3(cell),hash3(cell+float3(1,0,0)),f.x);
            float b=lerp(hash3(cell+float3(0,1,0)),hash3(cell+float3(1,1,0)),f.x);
            float c=lerp(hash3(cell+float3(0,0,1)),hash3(cell+float3(1,0,1)),f.x);
            float d=lerp(hash3(cell+float3(0,1,1)),hash3(cell+1),f.x);
            return lerp(lerp(a,b,f.y),lerp(c,d,f.y),f.z);
        }
        void surf(Input i,inout SurfaceOutput o)
        {
            float3 p=i.samplePoint;
            half mottleValue=grain(p*float3(17,11,15)+3.27);
            half threads=grain(p*float3(54,24,44)+2.9*mottleValue);
            half pores=grain(p*190);
            half veinMask=(1-smoothstep(.008,.066,abs(threads-.46)))*smoothstep(.40,.74,mottleValue);
            half3 pigment=i.tint.rgb*_Color.rgb;
            // Pupil-less eyes stay milky; mouth/teeth have a quieter pattern than the outer skin.
            half flesh=smoothstep(.30,.66,pigment.r)*(1-smoothstep(.80,.91,pigment.b));
            half3 mottled=pigment*(.92+(mottleValue-.50)*.35+(pores-.5)*.145);
            mottled*=lerp(half3(.85,.89,.98),half3(1,.97,.88),mottleValue);
            mottled-=veinMask*half3(.095,.071,.036);
            // Staining around the orbits tracks the bind-space cheek, even during a scream.
            float2 orbit=(float2(abs(p.x),p.y)-float2(.044,2.246))*float2(23,29);
            half bruise=saturate(1-dot(orbit,orbit)*.52)*smoothstep(.049,.084,p.z);
            half tear=saturate(1-abs(abs(p.x)-.048+.009*(threads-.5))*155)
                       *saturate((p.y-2.147)*16)*saturate((2.25-p.y)*55)*smoothstep(.051,.094,p.z);
            mottled*=1-half3(.24,.41,.38)*bruise-half3(.25,.32,.27)*tear;
            half moist=1-i.tint.a;
            o.Albedo=lerp(lerp(pigment*.80,max(.012,mottled),flesh),pigment,moist);
            o.Emission=moist*pow(saturate(pigment.g),5)*half3(.22,.24,.25);
            o.Alpha=1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
