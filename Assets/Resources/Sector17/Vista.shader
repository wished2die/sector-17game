Shader "Sector17/Vista"
{
    Properties { _Earth ("Ground", 2D) = "gray" {}
        _Slope ("Stone", 2D) = "gray" {}
        _Herbage ("Underbrush",2D) = "gray" {}
        [HideInInspector] _NaturalTerrain ("Natural terrain",Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+75" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "NaturalTerrain.cginc"
            #include "RiverWaves.cginc"
            struct App { float4 vertex:POSITION; float3 normal:NORMAL; fixed4 color:COLOR; };
            sampler2D _Earth,_Slope,_Herbage;
            struct Vary {
                float4 pos:SV_POSITION; fixed3 tint:COLOR0;
                UNITY_FOG_COORDS(0)
                float3 soil:TEXCOORD1;float4 terrainInfo:TEXCOORD2;float2 blend:TEXCOORD3;
            };
            Vary vert(App v)
            {
                Vary o;
                o.pos=UnityObjectToClipPos(v.vertex);
                float3 n=UnityObjectToWorldNormal(v.normal);
                half light=saturate(dot(n,_WorldSpaceLightPos0.xyz));
                float3 p=mul(unity_ObjectToWorld,v.vertex).xyz;
                float range=distance(p,_WorldSpaceCameraPos);
                float far=smoothstep(150,2100,range);
                o.terrainInfo=float4(p,1-v.color.a);
                o.blend=float2(smoothstep(.04,.31,1-n.y+smoothstep(68,225,p.y)*.14),range);
                float2 uv=mul(float2x2(.48,.88,-.88,.48),p.xz);
                o.soil=float3(uv*.036+p.y*.013,(1-far)*saturate(n.y));
                o.tint=NaturalSlopeColor(v.color.rgb,n,p.y)*(UNITY_LIGHTMODEL_AMBIENT.rgb+_LightColor0.rgb*(.074+.89*light));
                o.tint=lerp(o.tint,o.tint*half3(.68,.81,.99)+unity_FogColor.rgb*.14,far);
                // Layer aerial perspective without erasing the intermediate ridges.
                o.tint=lerp(o.tint,unity_FogColor.rgb,.37*smoothstep(900,14000,range));
                o.tint=lerp(o.tint,unity_FogColor.rgb,smoothstep(.72,.975,range/_ProjectionParams.z));
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }
            fixed4 frag(Vary i):SV_Target
            {
                fixed4 c=fixed4(i.tint,1);
                float3 p=i.terrainInfo.xyz;
                half patch=tex2D(_Earth,i.soil.xy*.37).r;
                float2 uv=p.xz*float2(.021,.017)+p.y*float2(.012,-.016);
                float2 strata=mul(float2x2(.44,-.91,.91,.44),p.xz)*.0063+p.y*.009;
                half rockA=tex2D(_Slope,uv+patch*.252).r;
                half rockB=tex2D(_Slope,strata+rockA*.12).r;
                half stone=lerp(rockA,rockB,.27+.47*smoothstep(245,1150,i.blend.y))*1.95;
                half moss=tex2D(_Herbage,p.xz*.028+patch*.14).g*2.83;
                half soil=tex2D(_Herbage,p.xz*.131).r*2.41;
                half detail=lerp(moss*.69+soil*.31,stone,i.blend.x);
                half falloff=(1-smoothstep(930,3500,i.blend.y))*smoothstep(56,112,i.blend.y);
                half stratum=sin(6.283*(p.y*.074+patch*.82+dot(p.xz,float2(.004,.002))));
                c.rgb*=1+(tex2D(_Earth,i.soil.xy).b-.5)*.22*i.soil.z;
                c.rgb*=1+clamp((detail-1)*.92+(patch-.51)*.35+.061*stratum*i.blend.x,-.45,.42)*falloff;
                half air=smoothstep(140,1260,i.blend.y)*.20+smoothstep(1100,4400,i.blend.y)*.15;
                c.rgb=lerp(c.rgb,unity_FogColor.rgb,air);
                if(i.terrainInfo.w>.01){
                    float2 wave=RiverSlope(p.xz,_Time.y)*(1-smoothstep(140,340,i.blend.y));
                    half3 water=OpenWater(_WorldSpaceCameraPos-p,wave,unity_FogColor.rgb,_WorldSpaceLightPos0.xyz,_LightColor0.rgb);
                    water=lerp(water,unity_FogColor.rgb,air);
                    c.rgb=lerp(c.rgb,water,smoothstep(.41,.96,i.terrainInfo.w));
                }
                UNITY_APPLY_FOG(i.fogCoord,c);
                return c;
            }
            ENDCG
        }
    }
    FallBack "Diffuse"
}
