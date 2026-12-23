Shader "Sector17/VhsScreen"
{
    Properties { _MainTex ("Texture", 2D) = "white" {} _Intensity ("Intensity", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Intensity;
            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 vertex : SV_POSITION; };
            v2f vert(appdata v) { v2f o; o.vertex=UnityObjectToClipPos(v.vertex); return o; }
            float4 frag(v2f i) : SV_Target
            {
                float frame=floor(_Time.y*18);
                float2 pixel=floor(i.vertex.xy/2);
                float noise=frac(sin(dot(pixel+frame,float2(12.9898,78.233)))*43758.5453);
                float scan=.5+.5*sin(i.vertex.y*1.5708+frame*.15);
                float tracking=pow(saturate(1-abs(frac(i.vertex.y/_ScreenParams.y+_Time.y*.035)-.5)*45),2);
                float light=step(.5,noise);
                float alpha=(abs(noise-.5)*.11+scan*.045+tracking*.035)*_Intensity;
                return float4(light,light,light,alpha);
            }
            ENDHLSL
        }
    }
}
