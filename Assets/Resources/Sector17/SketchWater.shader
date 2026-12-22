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
            float3 sky=lerp(haze*.56,haze*float3(.88,.96,1.05),smoothstep(.02,.31,reflected.y));
            float3 bed=lerp(float3(.28,.34,.29),float3(.075,.167,.184),i.tint.r);
            float glint=pow(saturate(dot(reflected,_WorldSpaceLightPos0.xyz)),78);
            float choppy=smoothstep(.058,.096,length(slope));
            float foam=(1-smoothstep(.01,.21,i.tint.r))*choppy;
            o.Albedo=bed*(.83+.18*choppy)+foam*.13;
            o.Emission=sky*(.16+.42*fresnel)+glint*float3(.55,.45,.35)+.018*choppy;
            o.Specular=.32;o.Gloss=.056;o.Alpha=1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
