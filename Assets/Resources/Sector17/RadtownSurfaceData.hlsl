// Radtown HDRP 17 surface. BaseColorMap stores sRGB albedo; raw normal and mask maps are linear.
// Mask = metallic, ambient occlusion, deposit coverage, smoothness. No time, noise in screen
// coordinates, or camera-relative material origin. All projections are in absolute metres.
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/MaterialUtilities.hlsl"
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/BuiltinUtilities.hlsl"

AttributesMesh ApplyMeshModification(AttributesMesh a, float3 timeParameters)
{
    float3 n = dot(a.normalOS,a.normalOS)>.0001 ? normalize(a.normalOS) : float3(0,1,0);
    float3 axis = abs(n.y)<.9 ? float3(0,1,0) : float3(0,0,1);
    a.normalOS = n;
    a.tangentOS = float4(normalize(cross(axis,n)),1);
    return a;
}

void GetSurfaceAndBuiltinData(FragInputs f, float3 V, inout PositionInputs pi, out SurfaceData sd, out BuiltinData bd)
{
    ZERO_INITIALIZE(SurfaceData,sd);
    float3 g = normalize(f.tangentToWorld[2]), n = g;
    float3 albedo = .3;
    float metal = 0, ao = 1, smoothness = .24, opacity = 1;
#if SHADERPASS != SHADERPASS_SHADOWS
    float3 p = GetAbsolutePositionWS(f.positionRWS);
    float3 w = pow(abs(g),4); w /= max(dot(w,float3(1,1,1)),.0001);
    float3 s = step(0,g)*2-1;
    float scale = max(_TexWorldScale,.01);
    float2 uvX = float2(-s.x*p.z,p.y)*scale;
    float2 uvY = float2(p.x,-s.y*p.z)*scale;
    float2 uvZ = float2(s.z*p.x,p.y)*scale;
    float3 cx=SAMPLE_TEXTURE2D(_BaseColorMap,sampler_BaseColorMap,uvX).rgb;
    float3 cy=SAMPLE_TEXTURE2D(_BaseColorMap,sampler_BaseColorMap,uvY).rgb;
    float3 cz=SAMPLE_TEXTURE2D(_BaseColorMap,sampler_BaseColorMap,uvZ).rgb;
    float4 mask=SAMPLE_TEXTURE2D(_MaskMap,sampler_MaskMap,uvX)*w.x
               +SAMPLE_TEXTURE2D(_MaskMap,sampler_MaskMap,uvY)*w.y
               +SAMPLE_TEXTURE2D(_MaskMap,sampler_MaskMap,uvZ)*w.z;
    float2 nx=SAMPLE_TEXTURE2D(_NormalMap,sampler_NormalMap,uvX).rg*2-1;
    float2 ny=SAMPLE_TEXTURE2D(_NormalMap,sampler_NormalMap,uvY).rg*2-1;
    float2 nz=SAMPLE_TEXTURE2D(_NormalMap,sampler_NormalMap,uvZ).rg*2-1;
    float3 grad=float3(0,nx.y,-s.x*nx.x)*w.x
               +float3(ny.x,0,-s.y*ny.y)*w.y
               +float3(s.z*nz.x,nz.y,0)*w.z;
    n=normalize(g+_NormalScale*(grad-g*dot(grad,g)));
    // Surface masks are fixed to the world, not to the camera. Transported dust and
    // oxidized deposits collect near the building's base and on downward runoff lanes.
    float2 wallUV = float2(abs(g.x)>abs(g.z)?p.z:p.x,p.y);
    float flow = SAMPLE_TEXTURE2D(_MaskMap,sampler_MaskMap,wallUV*float2(.73,.081)+float2(.23,.48)).b;
    float3 origin=GetAbsolutePositionWS(TransformObjectToWorld(float3(0,0,0)));
    float atFoot=(1-smoothstep(.15,2.1,p.y-origin.y))*(1-saturate(abs(g.y)));
    float run=smoothstep(.44,.67,flow)*(1-saturate(abs(g.y)));
    float soil=saturate(f.color.a*(.37+.49*mask.b+.30*run)+.15*atFoot*(.36+.64*run));
    float vertexAO=saturate(dot(f.color.rgb,float3(.2126,.7152,.0722)));
    float3 baseTone=cx*w.x+cy*w.y+cz*w.z;
    float3 dust=float3(.094,.074,.050);
    albedo=lerp(baseTone,dust,.38*soil)*lerp(1,.70,soil)*lerp(.46,1,vertexAO);
    metal=mask.r*(1-.83*soil);
    ao=saturate(mask.g*lerp(.60,1,vertexAO)*(1-.11*soil));
    smoothness=lerp(mask.a,.16,.58*soil);
#if defined(RADTOWN_GLASS)
    // True two-sided HDRP forward alpha. Actual shard geometry, not alpha dithering.
    // Clouding raises opacity and softens reflections; no fake scene-colour refraction.
    opacity=saturate(.23+.29*mask.b+.22*soil);
    smoothness=clamp(mask.a-.19*soil,.43,.89);
    metal=0;
    n=dot(n,V)<0?-n:n;
#endif
#endif
    sd.materialFeatures=MATERIALFEATUREFLAGS_LIT_STANDARD;
    sd.baseColor=clamp(albedo,.001,.95); sd.normalWS=n; sd.geomNormalWS=g;
    sd.tangentWS=normalize(f.tangentToWorld[0]); sd.ambientOcclusion=ao;
    sd.perceptualSmoothness=smoothness; sd.specularOcclusion=ao; sd.metallic=metal;
    sd.ior=1.5; sd.atDistance=1; sd.transmittanceColor=1; sd.thickness=.008;
    InitBuiltinData(pi,opacity,n,-g,f.texCoord1,f.texCoord2,bd);
    bd.depthOffset=0; bd.emissiveColor=0;
    PostInitBuiltinData(V,pi,sd,bd);
}
