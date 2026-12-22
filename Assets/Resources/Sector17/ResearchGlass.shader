Shader "Sector17/ResearchGlass"
{
    Properties { _Color ("Tint",Color)=(.18,1,.54,.35) _Liquid ("Liquid",Float)=0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            float4 _Color;
            float _Liquid;
            struct interp { float4 clip:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; float3 local:TEXCOORD2; UNITY_FOG_COORDS(3) };
            interp vert(appdata_base v) {
                interp o;
                o.clip=UnityObjectToClipPos(v.vertex);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.normal=UnityObjectToWorldNormal(v.normal);
                o.local=v.vertex.xyz;
                UNITY_TRANSFER_FOG(o,o.clip);
                return o;
            }
            fixed4 frag(interp i):SV_Target {
                float3 n=normalize(i.normal);
                float3 view=normalize(_WorldSpaceCameraPos-i.world);
                float rim=pow(1-saturate(dot(view,n)),3);
                float glint=pow(saturate(dot(reflect(-view,n),normalize(float3(.3,1,.28)))),16);
                float wave=sin(length(i.local.xz)*126-_Time.y*6)*.5+.5;
                float fade=saturate(1-length(i.local.xz)*2);
                float highlight=_Liquid*pow(wave,6)*fade*.46+glint*.5;
                fixed4 c=fixed4(_Color.rgb*(.82+rim*.58)+highlight,saturate(_Color.a+rim*.46+highlight));
                UNITY_APPLY_FOG(i.fogCoord,c);
                return c;
            }
            ENDCG
        }
    }
}
