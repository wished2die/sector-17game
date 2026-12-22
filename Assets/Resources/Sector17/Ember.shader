Shader "Sector17/Ember"
{
    SubShader
    {
        Tags { "Queue"="Transparent-5" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            Offset -1, -1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Pixel { float4 pos : SV_POSITION; fixed4 tint : COLOR; };
            Pixel vert(appdata_full v) {
                Pixel o; o.pos=UnityObjectToClipPos(v.vertex); o.tint=v.color; return o;
            }
            fixed4 frag(Pixel i) : SV_Target { return i.tint; }
            ENDCG
        }
    }
}
