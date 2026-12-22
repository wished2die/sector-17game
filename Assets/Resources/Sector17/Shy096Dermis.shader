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
            half3 mottled=pigment*(.72+(mottleValue-.50)*.29+(pores-.5)*.11);
            mottled*=lerp(half3(.90,.92,.99),half3(.97,.98,.92),mottleValue);
            mottled-=veinMask*half3(.064,.046,.026);
            o.Albedo=lerp(pigment*.70,max(.012,mottled),flesh);
            o.Emission=0;o.Alpha=1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
