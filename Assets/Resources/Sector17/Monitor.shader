Shader "Sector17/Monitor"
{
    Properties { _MainTex ("Image", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragmentMain
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4 _MainTex_TexelSize;
            float2 _Cell;
            float _Blink, _Stress, _Grain, _Helmet, _Traced;
            sampler2D _Visibility;
            float noise(float2 p)
            {
                float3 n = frac(p.xyx * float3(.1031,.1030,.0973));
                n += dot(n,n.yzx + 33.33);
                return frac((n.x+n.y)*n.z);
            }
            float distanceAt(float2 uv)
            {
                return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,uv));
            }
            // Paired depth slopes reject flat walls and unrelated silhouettes.
            float contactPair(float2 uv,float2 delta,float z)
            {
                float2 d=(z-float2(distanceAt(uv+delta),distanceAt(uv-delta)))/max(.2,z);
                float2 slope=d*(1-smoothstep(.058,.17,abs(d)));
                return smoothstep(.003,.051,slope.x+slope.y);
            }
            fixed4 fragmentMain(v2f_img i) : SV_Target
            {
                float2 uv=i.uv;
                float2 dx=float2(_Cell.x,0),dy=float2(0,_Cell.y);
                half3 col=tex2D(_MainTex,uv).rgb;
                half3 around=(tex2D(_MainTex,uv+dx).rgb+tex2D(_MainTex,uv-dx).rgb+
                              tex2D(_MainTex,uv+dy).rgb+tex2D(_MainTex,uv-dy).rgb)*.25;
                float2 zUV=uv;
                #if UNITY_UV_STARTS_AT_TOP
                if(_MainTex_TexelSize.y<0) zUV.y=1-zUV.y;
                #endif
                float z=distanceAt(zUV);
                float4 dz=(float4(distanceAt(zUV+dx),distanceAt(zUV-dx),
                                  distanceAt(zUV+dy),distanceAt(zUV-dy))-z)/max(.35,z);
                // Opposite samples cancel on flat, steeply foreshortened surfaces.
                float2 change=dz.xz+dz.yw;
                float edge=max(change.x,change.y);
                float crease=max(-change.x,-change.y);
                // Roll off bright flashlight reflections without washing out painted surfaces.
                half peak=max(max(col.r,col.g),col.b);
                half hot=max(0,peak-.55);
                col*= (peak-hot+hot/(1+hot*2.08))/max(peak,.0001);
                half l=dot(col,half3(.28,.58,.14));
                half shadow=1-smoothstep(14,48,z);
                float seed=noise(floor(uv/_Cell));
                float fuzz=noise(floor(uv/_Cell)+floor(_Time.y*17)*float2(23,47))-.5;
                float contrast=length(col-around);
                half contour=max(.83*smoothstep(.023,.16,edge),.54*smoothstep(.095,.38,contrast));
                half contact=smoothstep(.024,.20,crease)*.22;
                float r=clamp(7.5-z*.19,2.4,7.5);
                half cavity=contactPair(zUV,r*dx,z)+contactPair(zUV,r*dy,z)+
                    contactPair(zUV,(dx+dy)*r*.42,z)+contactPair(zUV,(dx-dy)*r*.42,z);
                col*=1-cavity*lerp(.084,.035,_Traced)*shadow;
                if(_Traced>.5)
                {
                    float4 taps=float4(tex2D(_Visibility,zUV+dx).r,tex2D(_Visibility,zUV-dx).r,
                                       tex2D(_Visibility,zUV+dy).r,tex2D(_Visibility,zUV-dy).r);
                    float4 weight=1-smoothstep(.004,.048,abs(dz));
                    float4 result=tex2D(_Visibility,zUV);
                    float vis=(result.r*2+dot(taps,weight))/(2+dot(weight,float4(1,1,1,1)));
                    if(result.a>0)
                    {
                        float2 hit=result.gb;
                        bool valid=hit.x>0;
                        #if UNITY_UV_STARTS_AT_TOP
                        if(_MainTex_TexelSize.y<0) hit.y=1-hit.y;
                        #endif
                        half3 reflected=valid?tex2Dlod(_MainTex,float4(hit,0,0)).rgb:col*.46;
                        col=lerp(col,reflected*half3(.76,.85,.88),result.a);
                    }
                    col*=lerp(vis,1,smoothstep(.48,.83,l));
                }
                half3 spill=tex2D(_MainTex,uv+3*dx+dy).rgb+tex2D(_MainTex,uv-3*dx-dy).rgb+
                    tex2D(_MainTex,uv+3*dy-dx).rgb+tex2D(_MainTex,uv-3*dy+dx).rgb;
                // Two-tone ink edges with a little broken-up pencil grain.
                col*=1-saturate(contour+contact)*(.64+.15*seed)*shadow*(1-smoothstep(.44,.9,l));
                col+=saturate(around-.54)*.13+saturate(spill*.25-.51)*.12;
                col=lerp(col,half3(l,l,l),.055);
                col=col*half3(1.035,1.005,.973)+half3(.019,.024,.036)*(1-l);
                col=lerp(col,floor(col*32 + .49 + (seed-.5)*.51)/32,.53);
                float2 p=(uv-.5)*2;
                float vignette=saturate(dot(p,p)*.59);
                col*=1-.29*vignette*vignette;
                col+=fuzz*_Grain*.088;
                col=lerp(col,float3(.26,.024,.014),_Stress*vignette*.47);
                // Rubber brow, chin seal and two narrow steel rims inside the field helmet.
                float yc=abs(p.y);
                float lip=max(.069-abs(p.x*p.x)*.21,0);
                float glass=min(1-yc-lip,1-abs(p.x)-.017-.034*yc*yc);
                half glint=(1-smoothstep(.001,.006,abs(glass-.009)))*.12;
                half3 seal=half3(.009,.011,.014)+glint+max(0,glass+.03)*.35;
                col=lerp(col,seal,_Helmet*(1-smoothstep(-.006,.013,glass)));
                return fixed4(saturate(col)*(1-_Blink),1);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment inventorySoft
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float2 _BlurAxis;
            fixed4 inventorySoft(v2f_img i) : SV_Target
            {
                half3 col=tex2D(_MainTex,i.uv).rgb*.270682;
                col+=(tex2D(_MainTex,i.uv+_BlurAxis*1.34).rgb+tex2D(_MainTex,i.uv-_BlurAxis*1.34).rgb)*.286349;
                col+=(tex2D(_MainTex,i.uv+_BlurAxis*3.22).rgb+tex2D(_MainTex,i.uv-_BlurAxis*3.22).rgb)*.078310;
                return fixed4(col,1);
            }
            ENDCG
        }
    }
}
