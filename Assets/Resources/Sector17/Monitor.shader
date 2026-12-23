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
            float _Blink, _Stress, _Helmet, _Traced;
            sampler2D _Visibility;
            float _EdgeAA;
            half luminance(half3 c){return dot(c,half3(.2126,.7152,.0722));}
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
            half4 fragmentMain(v2f_img i) : SV_Target
            {
                float2 uv=i.uv;
                float2 dx=float2(_Cell.x,0),dy=float2(0,_Cell.y);
                half3 col=tex2D(_MainTex,uv).rgb;
                half3 n=tex2D(_MainTex,uv+dy).rgb, s=tex2D(_MainTex,uv-dy).rgb;
                half3 e=tex2D(_MainTex,uv+dx).rgb, w=tex2D(_MainTex,uv-dx).rgb;
                // Resolve only high-contrast oblique steps. Axis-aligned lettering, low contrast
                // surface detail and flat colours bypass the blend altogether.
                half ny=luminance(n),sy=luminance(s),ey=luminance(e),wy=luminance(w);
                half span=max(max(ny,sy),max(ey,wy))-min(min(ny,sy),min(ey,wy));
                half gx=ey-wy,gy=ny-sy;
                half oblique=min(abs(gx),abs(gy))/max(max(abs(gx),abs(gy)),.001);
                half amount=_EdgeAA*smoothstep(.055,.20,span)*oblique*.58;
                if(amount>.004){
                    float2 along=float2(-gy,gx)/max(max(abs(gx),abs(gy)),.001);
                    half3 edgePair=(tex2D(_MainTex,uv+along*_Cell*.55).rgb+tex2D(_MainTex,uv-along*_Cell*.55).rgb)*.5;
                    col=lerp(col,edgePair,amount);
                }
                float2 zUV=uv;
                #if UNITY_UV_STARTS_AT_TOP
                if(_MainTex_TexelSize.y<0) zUV.y=1-zUV.y;
                #endif
                float z=distanceAt(zUV);
                float4 dz=(float4(distanceAt(zUV+dx),distanceAt(zUV-dx),
                                  distanceAt(zUV+dy),distanceAt(zUV-dy))-z)/max(.35,z);
                float2 change=dz.xz+dz.yw;
                float crease=max(-change.x,-change.y);
                // Smooth shoulder for bright lamps; no temporal exposure pumping or stepped palette.
                half peak=max(max(col.r,col.g),col.b);
                half above=max(0,peak-.78);
                col*= (peak-above+above/(1+above*1.65))/max(peak,.0001);
                half l=luminance(col);
                half shadow=1-smoothstep(14,48,z);
                half contact=smoothstep(.024,.20,crease)*.035;
                float r=clamp(7.5-z*.19,2.4,7.5)*clamp(.0012/_Cell.x,1,1.7);
                half cavity=contactPair(zUV,r*dx,z)+contactPair(zUV,r*dy,z)+
                    contactPair(zUV,(dx+dy)*r*.42,z)+contactPair(zUV,(dx-dy)*r*.42,z);
                col*=1-cavity*lerp(.11,.04,_Traced)*shadow;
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
                // Contact darkening is geometric. No black ink outlines, screen-space paper,
                // ordered dither or posterisation. Leave material wear in world-space textures.
                col*=1-contact*shadow;
                half tone=luminance(col);
                half3 split=lerp(half3(.987,.998,1.012),half3(1.015,1.004,.988),smoothstep(.10,.70,tone));
                col=col*split+half3(.003,.004,.006)*(1-smoothstep(.035,.22,tone));
                float2 p=(uv-.5)*2;
                float vignette=saturate(dot(p,p)*.59);
                col*=1-.045*vignette*vignette;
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
