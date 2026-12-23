Shader "Sector17/Heath"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+10" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"
            #include "Woodwind.cginc"
            struct App { float4 vertex:POSITION; fixed4 color:COLOR; };
            struct Vary
            {
                float4 pos:SV_POSITION;
                fixed3 base:COLOR0;
                fixed3 sun:COLOR1;
                SHADOW_COORDS(0)
                UNITY_FOG_COORDS(1)
            };
            float4 _FieldTorch, _FieldBeam;
            Vary vert(App v)
            {
                Vary o;
                float3 p=mul(unity_ObjectToWorld,v.vertex).xyz;
                float dist=distance(_WorldSpaceCameraPos,p);
                float bend=v.color.a*(1-smoothstep(25,49,dist));
                float2 offset=FieldWind(p.xz,1)*(.152*bend);
                p.xz+=offset;
                p.y-=dot(offset,offset)*.68;
                p.y-=smoothstep(42,65,dist)*1.6;
                o.pos=UnityWorldToClipPos(p);
                half3 ambient=UNITY_LIGHTMODEL_AMBIENT.rgb*1.06;
                float3 delta=p-_FieldTorch.xyz;
                float d=max(.08,length(delta));
                float light=smoothstep(.88,.965,dot(delta/d,_FieldBeam.xyz))*saturate(1-d*.082)*_FieldTorch.w;
                float3 view=normalize(p-_WorldSpaceCameraPos);
                half trans=pow(saturate(dot(view,_WorldSpaceLightPos0.xyz)),4);
                float band=sin(dot(p.xz,float2(.81,.17))+.53*sin(dot(p.xz,float2(.16,.71))));
                float strand=saturate(v.color.a*1.63);
                half3 leaf=v.color.rgb*lerp(half3(.81,.84,.83),half3(1.11,1.02,.91),strand);
                leaf*=.93+.103*band;
                o.base=leaf*(ambient+light*float3(.98,.86,.61));
                o.sun=leaf*_LightColor0.rgb*((.23+.46*saturate(_WorldSpaceLightPos0.y))+
                      strand*(.15+.52*trans)*half3(1.16,.94,.52));
                TRANSFER_SHADOW(o)
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }
            fixed4 frag(Vary i):SV_Target
            {
                fixed4 c=fixed4(i.base+i.sun*SHADOW_ATTENUATION(i),1);
                UNITY_APPLY_FOG(i.fogCoord,c);
                return c;
            }
            ENDCG
        }
    }
    FallBack "Diffuse"
}
