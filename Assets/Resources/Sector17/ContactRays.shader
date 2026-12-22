Shader "Sector17/ContactRays"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma only_renderers d3d11
            #pragma use_dxc
            #pragma require inlineraytracing
            #pragma vertex vert_img
            #pragma fragment TraceVisibility
            #include "UnityCG.cginc"
            #include "RiverWaves.cginc"
            float4 _CameraOrigin;


            RaytracingAccelerationStructure _SectorScene;
            Texture2D<float> _CameraDepthTexture;
            SamplerState sampler_CameraDepthTexture;
            float4 _RightRay, _UpRay, _EyeRay, _SolarRay, _LocalRay;
            float2 _StepUV, _SourceSize;

            // Unity presents the resolved camera depth here with UV.y = 0 at the bottom.
            float3 Position(float2 uv)
            {
                uv=(floor(uv*_SourceSize)+.5)/_SourceSize;
                float z=LinearEyeDepth(_CameraDepthTexture.SampleLevel(sampler_CameraDepthTexture,uv,0));
                return z*(_EyeRay.xyz+(uv.x*2-1)*_RightRay.xyz+(2*uv.y-1)*_UpRay.xyz);
            }

            float Blocked(float3 start,float3 direction,float reach)
            {
                RayDesc ray;
                ray.Origin=start;
                ray.Direction=direction;
                ray.TMin=.014;
                ray.TMax=reach;
                RayQuery<RAY_FLAG_FORCE_OPAQUE | RAY_FLAG_ACCEPT_FIRST_HIT_AND_END_SEARCH | RAY_FLAG_SKIP_PROCEDURAL_PRIMITIVES> query;
                query.TraceRayInline(_SectorScene,RAY_FLAG_NONE,255,ray);
                while(query.Proceed()) {}
                return query.CommittedStatus()==COMMITTED_TRIANGLE_HIT ? 1 : 0;
            }

            // The hit comes from the full acceleration structure, even outside the viewport.
            // Reuse visible colour only when the projected hit also agrees with scene depth.
            float3 Mirror(float3 p,float3 position)
            {
                float2 s=RiverSlope(position.xz,_Time.y);
                float3 n=normalize(float3(s.x,1,s.y));
                RayDesc ray;
                ray.Origin=position+float3(0,.026,0);
                ray.Direction=reflect(normalize(p),n);
                ray.TMin=.045;
                ray.TMax=48;
                if(ray.Direction.y<.01) return 0;
                RayQuery<RAY_FLAG_FORCE_OPAQUE | RAY_FLAG_SKIP_PROCEDURAL_PRIMITIVES> query;
                query.TraceRayInline(_SectorScene,RAY_FLAG_NONE,255,ray);
                while(query.Proceed()) {}
                if(query.CommittedStatus()!=COMMITTED_TRIANGLE_HIT) return 0;
                float3 hit=ray.Origin-_CameraOrigin.xyz+ray.Direction*query.CommittedRayT();
                float z=max(.01,dot(hit,_EyeRay.xyz));
                float2 uv=.5+.5*float2(dot(hit,_RightRay.xyz)/dot(_RightRay.xyz,_RightRay.xyz),
                                     dot(hit,_UpRay.xyz)/dot(_UpRay.xyz,_UpRay.xyz))/z;
                bool visible=all(uv>.002) && all(uv<.998) && distance(Position(uv),hit)<.07*z;
                float strength=.59*(1-smoothstep(24,49,query.CommittedRayT()));
                return float3(visible?uv:float2(0,0),strength);
            }

            float4 TraceVisibility(v2f_img i) : SV_Target
            {
                float2 uv=i.uv;
                float3 p=Position(uv);
                float dist=length(p);
                float3 worldPos=_CameraOrigin.xyz+p;
                float3 mirror=0;
                if(abs(worldPos.y-_CameraOrigin.w)<.018 && dist<75 && _CameraOrigin.y>_CameraOrigin.w)
                    mirror=Mirror(p,worldPos);
                if(dist<.79 || dist>46) return float4(1,mirror);
                float3 l=p-Position(uv-float2(_StepUV.x,0));
                float3 r=Position(uv+float2(_StepUV.x,0))-p;
                float3 t=p-Position(uv-float2(0,_StepUV.y));
                float3 b=Position(uv+float2(0,_StepUV.y))-p;
                float3 n=cross(dot(l,l)<dot(r,r)?l:r,dot(t,t)<dot(b,b)?t:b);
                if(dot(n,n)<1e-14) return float4(1,mirror);
                n=normalize(n);
                if(dot(n,p)>0) n=-n;
                float3 origin=worldPos+n*(.016+.0012*dist);
                float3 u=normalize(cross(n,abs(n.y)<.96?float3(0,1,0):float3(1,0,0)));
                float3 v=cross(n,u);
                // Diffuse sky visibility at two scales. Fixed sequence avoids temporal trails.
                float occ=0;
                float angle=6.283185*frac(52.982*frac(dot(floor(uv/_StepUV),float2(.06711,.005837))));
                [unroll] for(int k=0;k<6;k++)
                {
                    float sn,cs;
                    sincos(angle+2.399963*k,sn,cs);
                    float radius=(k+.5)/6;
                    float3 dir=n*sqrt(1-radius)+(cs*u+sn*v)*sqrt(radius);
                    occ+=Blocked(origin,dir,(k%2==0)?.42:1.26);
                }
                float shading=occ*.048;
                if(_SolarRay.w>0 && dot(n,_SolarRay.xyz)>.04)
                {
                    float3 spread=.019*(u+v);
                    float cover=Blocked(origin,normalize(_SolarRay.xyz+spread),28)
                               +Blocked(origin,normalize(_SolarRay.xyz-spread),28);
                    shading+=.077*cover*_SolarRay.w*saturate(dot(n,_SolarRay.xyz)*3);
                }
                float3 toLight=_LocalRay.xyz-origin;
                float d=length(toLight);
                if(d>.32 && d<_LocalRay.w)
                {
                    float3 dir=toLight/d;
                    float influence=saturate(dot(n,dir)*2)*saturate(1-d/_LocalRay.w);
                    shading+=.31*influence*Blocked(origin,dir,d-.22);
                }
                return float4(1-min(.43,shading)*(1-smoothstep(22,46,dist)),mirror);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
