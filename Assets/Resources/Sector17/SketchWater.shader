Shader "Sector17/SketchWater"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 130
        CGPROGRAM
        #pragma surface surf BlinnPhong vertex:vert
        #pragma target 3.0
        #include "RiverWaves.cginc"
        struct Input { float3 worldPos; fixed4 tint; };
        void vert(inout appdata_full v,out Input o){ UNITY_INITIALIZE_OUTPUT(Input,o);o.tint=v.color; }
        void surf(Input i,inout SurfaceOutput o)
        {
            float2 slope=RiverSlope(i.worldPos.xz,_Time.y);
            float3 n=normalize(float3(slope.x,1,slope.y));
            float3 v=normalize(_WorldSpaceCameraPos-i.worldPos);
            float3 reflected=reflect(-v,n);
            half fresnel=pow(1-saturate(dot(n,v)),3);
            float3 haze=unity_FogColor.rgb;
            float3 sky=lerp(haze*.72,haze*float3(.69,.91,1.14),smoothstep(.02,.41,reflected.y));
            float3 bed=lerp(float3(.28,.34,.29),float3(.075,.167,.184),i.tint.r);
            float glint=pow(saturate(dot(reflected,_WorldSpaceLightPos0.xyz)),164);
            float choppy=smoothstep(.058,.096,length(slope));
            float foam=(1-smoothstep(.01,.21,i.tint.r))*choppy;
            float3 p=i.worldPos;
            float waves=.5+.5*sin(p.z*3.1+p.x*1.15+sin(p.x*3.2+p.z)*2+_Time.y*1.04);
            half streaks=smoothstep(.70,.96,waves)*(1-smoothstep(.06,.32,i.tint.r));
            o.Albedo=bed*(.80+.19*choppy+.22*streaks)+foam*(.09+.18*waves);
            o.Emission=sky*(.13+.59*fresnel)+glint*float3(.79,.66,.47)+.019*choppy;
            o.Specular=.32;o.Gloss=.056;o.Alpha=1;
            half distant=smoothstep(29,63,distance(i.worldPos,_WorldSpaceCameraPos));
            o.Albedo*=1-distant;o.Gloss*=1-distant;
            #if defined(UNITY_PASS_FORWARDBASE)
            o.Emission=lerp(o.Emission,OpenWater(_WorldSpaceCameraPos-i.worldPos,slope,haze,_WorldSpaceLightPos0.xyz,_LightColor0.rgb),distant);
            #endif
        }
        ENDCG
    }
    FallBack "Diffuse"
}
