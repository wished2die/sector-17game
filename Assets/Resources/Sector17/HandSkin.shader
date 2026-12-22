Shader "Sector17/HumanSkin"
{
    Properties { _Color("Skin tone",Color)=(1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf BlinnPhong vertex:vert fullforwardshadows nolightmap
        fixed4 _Color;
        struct Input { fixed4 tint; float3 worldPos; half3 worldNormal; };
        void vert(inout appdata_full v,out Input o)
        { UNITY_INITIALIZE_OUTPUT(Input,o);o.tint=v.color; }
        void surf(Input i,inout SurfaceOutput o)
        {
            fixed3 pigment=_Color.rgb*i.tint.rgb;
            half facing=saturate(dot(normalize(_WorldSpaceCameraPos-i.worldPos),normalize(i.worldNormal)));
            half scatter=(1-facing)*(1-facing);
            o.Albedo=pigment*.84;
            o.Emission=pigment*(.078+scatter*half3(.116,.065,.044));
            o.Gloss=.092; o.Specular=.12; o.Alpha=1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
