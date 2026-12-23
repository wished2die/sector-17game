Shader "Sector17/DistrictVista"
{
    Properties { _Earth ("Grain", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+72" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Off
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            sampler2D _Earth;
            float _Rows[5];
            float4 _Origin;
            struct App {
                float4 vertex:POSITION; float3 normal:NORMAL; fixed4 color:COLOR;
                float4 pattern:TEXCOORD0; float2 lot:TEXCOORD1;
            };
            struct Var {
                float4 pos:SV_POSITION; fixed3 tint:COLOR0;
                float4 pattern:TEXCOORD0; float3 world:TEXCOORD1;
                float range:TEXCOORD2; UNITY_FOG_COORDS(3)
            };
            bool loaded(float2 tile){
                int2 p=(int2)round(tile-_Origin.xy);
                if(any(p<0)||any(p>4))return false;
                return ((int)_Rows[clamp(p.y,0,4)] & (1<<clamp(p.x,0,4)))!=0;
            }
            Var vert(App v){
                Var o;
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.range=distance(o.world,_WorldSpaceCameraPos);
                o.pattern=v.pattern;
                if(v.pattern.z<3.5 && loaded(v.lot))o.pos=float4(0,0,-1,-1);
                float3 n=UnityObjectToWorldNormal(v.normal);
                half sun=saturate(dot(n,_WorldSpaceLightPos0.xyz));
                o.tint=v.color.rgb*(UNITY_LIGHTMODEL_AMBIENT.rgb+_LightColor0.rgb*(.079+.86*sun));
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }
            fixed4 frag(Var i):SV_Target {
                clip(_Origin.w+28-i.range);
                float2 uv=i.pattern.xy;
                float kind=i.pattern.z;
                float2 grain=(i.world.xz+i.world.y*float2(.33,.96))*.087;
                float dirt=tex2D(_Earth,grain).b-.5;
                half3 col=i.tint*(1+dirt*.38);
                if(kind>3.5){
                    if(loaded(floor(i.world.xz/_Origin.z)))discard;
                    if(kind<4.5 && i.pattern.w>.5 && abs(uv.x-.5)<.013 && frac(uv.y*.094)<.47)
                        col*=2.02;
                }else if(kind>.5 && i.range<1200){
                    float2 bay=frac(uv);
                    float2 id=floor(uv);
                    float fate=frac(dot(id,float2(.381,.727))+i.pattern.w);
                    float glaze=.29+fate*.26;
                    float2 w=abs(bay-float2(.5,.56));
                    bool side=kind>1.5 && kind<2.5;
                    if(w.x<.307 && w.y<.23 && (!side||fate<.35)){
                        col*=half3(.87,.98,1.10)*(w.x<.019||abs(bay.y-.63)<.014?.64:glaze);
                    }
                    if(kind>2.5 && id.y>=1 && frac(id.x*.5)<.1 && w.x<.43){
                        if(bay.y<.30)col*=half3(.65,.77,.71);
                        if(bay.y>.87)col*=.44;
                    }
                    if(bay.y<.049 || bay.x<.028)col*=.72;
                    if(uv.y<.322)col*=.67;
                }
                col=lerp(col,unity_FogColor.rgb,.37*smoothstep(900,14000,i.range));
                col=lerp(col,unity_FogColor.rgb,smoothstep(.72,.975,i.range/_ProjectionParams.z));
                fixed4 c=fixed4(col,1);
                UNITY_APPLY_FOG(i.fogCoord,c);
                return c;
            }
            ENDCG
        }
    }
    FallBack "Diffuse"
}
