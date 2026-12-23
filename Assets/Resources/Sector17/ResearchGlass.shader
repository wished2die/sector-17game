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
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile __ VERTEXLIGHT_ON
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            float4 _Color;float _Liquid;
            struct interp { float4 clip:SV_POSITION;float3 world:TEXCOORD0;half3 normal:TEXCOORD1;
                float2 local:TEXCOORD2;half3 environment:TEXCOORD3;UNITY_FOG_COORDS(4) };
            interp vert(appdata_base v) {
                interp o;o.clip=UnityObjectToClipPos(v.vertex);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;o.normal=UnityObjectToWorldNormal(v.normal);
                o.local=v.vertex.xz;
                half3 view=normalize(_WorldSpaceCameraPos-o.world);
                o.environment=max(0,ShadeSH9(half4(reflect(-view,o.normal),1)));
                #ifdef VERTEXLIGHT_ON
                o.environment+=.45h*Shade4PointLights(unity_4LightPosX0,unity_4LightPosY0,unity_4LightPosZ0,
                    unity_LightColor[0].rgb,unity_LightColor[1].rgb,unity_LightColor[2].rgb,unity_LightColor[3].rgb,
                    unity_4LightAtten0,o.world,o.normal);
                #endif
                UNITY_TRANSFER_FOG(o,o.clip);return o;
            }
            fixed4 frag(interp i):SV_Target {
                half3 n=normalize(i.normal),view=normalize(_WorldSpaceCameraPos-i.world);
                half f=1-saturate(abs(dot(view,n)));half fresnel=.04h+.80h*f*f*f*f*f;
                half3 l=_WorldSpaceLightPos0.xyz-i.world*_WorldSpaceLightPos0.w;
                l*=rsqrt(max(dot(l,l),.0001));
                half glint=pow(saturate(dot(reflect(-view,n),l)),24);
                half3 env=max(i.environment,UNITY_LIGHTMODEL_AMBIENT.rgb*.55h);
                // Quiet container ripples, extinguished when smaller than one screen pixel.
                float radius=length(i.local);float phase=radius*35-_Time.y*1.8;
                half resolved=1-smoothstep(.8,2.4,fwidth(phase));
                half wave=.5h+.5h*cos(phase);
                half ripple=_Liquid*wave*wave*resolved*saturate(1-radius*2)*.14h;
                half3 pane=_Color.rgb*(.28h+.86h*env);
                half3 rgb=lerp(pane,env,fresnel*.68h)+_LightColor0.rgb*(glint*.27h)+env*ripple;
                // Opacity is material-owned, not raised by a specular flash across the subject.
                fixed4 c=fixed4(rgb,saturate(_Color.a+.27h*fresnel));
                UNITY_APPLY_FOG(i.fogCoord,c);return c;
            }
            ENDCG
        }
    }
}
