Shader "Sector17/Vista"
{
    Properties { _Earth ("Ground", 2D) = "gray" {}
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
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "NaturalTerrain.cginc"
            struct App { float4 vertex:POSITION; float3 normal:NORMAL; fixed4 color:COLOR; };
            sampler2D _Earth;
            struct Vary { float4 pos:SV_POSITION; fixed3 tint:COLOR0; UNITY_FOG_COORDS(0) float3 soil:TEXCOORD1; };
            Vary vert(App v)
            {
                Vary o;
                o.pos=UnityObjectToClipPos(v.vertex);
                float3 n=UnityObjectToWorldNormal(v.normal);
                half light=saturate(dot(n,_WorldSpaceLightPos0.xyz));
                float3 p=mul(unity_ObjectToWorld,v.vertex).xyz;
                float range=distance(p,_WorldSpaceCameraPos);
                float far=smoothstep(150,2100,range);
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
                c.rgb*=1+(tex2D(_Earth,i.soil.xy).b-.5)*.23*i.soil.z;
                UNITY_APPLY_FOG(i.fogCoord,c);
                return c;
            }
            ENDCG
        }
    }
    FallBack "Diffuse"
}
