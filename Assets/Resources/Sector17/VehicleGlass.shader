Shader "Sector17/VehicleGlass"
{
    Properties
    {
        _Tint ("Tint", Color) = (.35,.49,.48,.13)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+15" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            fixed4 _Tint;
            struct varying { float4 position:SV_POSITION;float2 uv:TEXCOORD0;float3 world:TEXCOORD1;float3 n:TEXCOORD2;UNITY_FOG_COORDS(3) };
            varying vert(appdata_base input)
            {
                varying o;
                o.position=UnityObjectToClipPos(input.vertex);
                o.uv=input.texcoord.xy;
                o.world=mul(unity_ObjectToWorld,input.vertex).xyz;
                o.n=UnityObjectToWorldNormal(input.normal);
                UNITY_TRANSFER_FOG(o,o.position);
                return o;
            }
            fixed4 frag(varying i):SV_Target
            {
                float f=1-abs(dot(normalize(_WorldSpaceCameraPos-i.world),normalize(i.n)));
                float edge=min(min(i.uv.x,1-i.uv.x),min(i.uv.y,1-i.uv.y));
                float edgeFade=1-smoothstep(.014,.075,edge);
                float fleck=step(.994,frac(sin(dot(floor(i.uv*245),float2(12.9898,78.233)))*43758.5453));
                fixed4 c=_Tint;
                c.rgb+=.14*f*f;
                c.a+=.22*f*f+.078*edgeFade+.06*fleck;
                UNITY_APPLY_FOG(i.fogCoord,c);
                return c;
            }
            ENDCG
        }
    }
}