Shader "Sector17/VehicleGlass"
{
    Properties { _Tint ("Tint", Color) = (.35,.49,.48,.13) }
    SubShader
    {
        Tags { "Queue"="Transparent+15" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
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
            fixed4 _Tint;
            struct varying { float4 position:SV_POSITION;float2 uv:TEXCOORD0;float3 world:TEXCOORD1;
                half3 normal:TEXCOORD2;half3 environment:TEXCOORD3;UNITY_FOG_COORDS(4) };
            varying vert(appdata_base input)
            {
                varying o;o.position=UnityObjectToClipPos(input.vertex);o.uv=input.texcoord.xy;
                o.world=mul(unity_ObjectToWorld,input.vertex).xyz;o.normal=UnityObjectToWorldNormal(input.normal);
                half3 v=normalize(_WorldSpaceCameraPos-o.world);
                o.environment=max(0,ShadeSH9(half4(reflect(-v,o.normal),1)));
                #ifdef VERTEXLIGHT_ON
                o.environment+=.28h*Shade4PointLights(unity_4LightPosX0,unity_4LightPosY0,unity_4LightPosZ0,
                    unity_LightColor[0].rgb,unity_LightColor[1].rgb,unity_LightColor[2].rgb,unity_LightColor[3].rgb,
                    unity_4LightAtten0,o.world,o.normal);
                #endif
                UNITY_TRANSFER_FOG(o,o.position);return o;
            }
            fixed4 frag(varying i):SV_Target
            {
                half3 n=normalize(i.normal),v=normalize(_WorldSpaceCameraPos-i.world);
                half rim=1-saturate(abs(dot(v,n)));half fresnel=.035h+.72h*rim*rim*rim*rim*rim;
                half3 l=_WorldSpaceLightPos0.xyz-i.world*_WorldSpaceLightPos0.w;
                l*=rsqrt(max(dot(l,l),.0001));
                half glint=pow(saturate(dot(reflect(-v,n),l)),28);
                float2 edgeDist=min(i.uv,1-i.uv);
                half gasket=1-smoothstep(.014,.075,min(edgeDist.x,edgeDist.y));
                // No random UV pixels. The edge collects a little dust; the middle stays clear.
                half3 env=max(i.environment,UNITY_LIGHTMODEL_AMBIENT.rgb*.55h);
                half3 pane=_Tint.rgb*(.24h+.85h*env);
                half3 rgb=lerp(pane,env,fresnel)+_LightColor0.rgb*(glint*.30h);
                fixed4 c=fixed4(rgb,saturate(_Tint.a+.22h*fresnel+.052h*gasket));
                UNITY_APPLY_FOG(i.fogCoord,c);return c;
            }
            ENDCG
        }
    }
}
