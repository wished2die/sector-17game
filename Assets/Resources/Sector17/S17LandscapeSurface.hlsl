// Sector 17 streamed mesh surfaces. Uses HDRP's Lit light loop/GBuffers;
// start from absolute world metres so neighbouring chunks and origin-relative
// camera rendering use the exact same texture phase.
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/MaterialUtilities.hlsl"
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/BuiltinUtilities.hlsl"
#include "Assets/Resources/Sector17/NaturalTerrain.cginc"
#include "Assets/Resources/Sector17/RiverWaves.cginc"
#include "Assets/Resources/Sector17/Woodwind.cginc"
TEXTURE2D(_Finish); SAMPLER(sampler_Finish);
TEXTURE2D(_FinishN); TEXTURE2D(_Forest); TEXTURE2D(_ForestN);
TEXTURE2D(_Cliff); TEXTURE2D(_CliffN); TEXTURE2D(_Gravel); TEXTURE2D(_GravelN);
TEXTURE2D(_Earth); SAMPLER(sampler_Earth); TEXTURE2D(_Slope); TEXTURE2D(_Herbage);
float4 _Origin; float _Rows[5]; float _S17Waterline;
#if defined(S17_HEATH)
TEXTURE2D(_BladeTuft); SAMPLER(sampler_BladeTuft);
#endif
#if defined(S17_VISTA)
TEXTURE2D(_VistaRouteMask); SAMPLER(sampler_VistaRouteMask);
float4 _VistaRouteRect;
#endif
#define S17MAP(t,uv) SAMPLE_TEXTURE2D(t,sampler_Finish,uv)
#define S17LOD(t,uv) SAMPLE_TEXTURE2D(t,sampler_Earth,uv)
bool S17Loaded(float2 tile)
{
    int2 cell=(int2)round(tile-_Origin.xy);
    if(any(cell<0)||any(cell>4))return false;
    return (((int)_Rows[clamp(cell.y,0,4)]) & (1<<clamp(cell.x,0,4)))!=0;
}
AttributesMesh ApplyMeshModification(AttributesMesh a,float3 timeParameters)
{
#if defined(S17_HEATH)
    float3 posR=TransformObjectToWorld(a.positionOS), p=GetAbsolutePositionWS(posR);
    float d=distance(posR,GetPrimaryCameraPosition());
    float2 bend=FieldWind(p.xz,1)*(.152*a.color.a*(1-smoothstep(25,49,d)));
    posR.xz+=bend; posR.y-=dot(bend,bend)*.68+smoothstep(42,65,d)*1.6;
    a.positionOS=TransformWorldToObject(posR);
    if(a.uv0.x>=1.0) a.normalOS=normalize(float3(.14*sin(p.x*3.1),1,.16*cos(p.z*2.7)));
#endif
    float3 n=dot(a.normalOS,a.normalOS)>.0001?normalize(a.normalOS):float3(0,1,0);
    float3 axis=abs(n.y)<.9?float3(0,1,0):float3(0,0,1);
    a.normalOS=n; a.tangentOS=float4(normalize(cross(axis,n)),1);
    return a;
}
void GetSurfaceAndBuiltinData(FragInputs f,float3 V,inout PositionInputs pi,out SurfaceData sd,out BuiltinData bd)
{
    ZERO_INITIALIZE(SurfaceData,sd);
    float3 p=GetAbsolutePositionWS(f.positionRWS);
    float3 n=normalize(f.tangentToWorld[2]); float3 geo=n;
    float d=distance(f.positionRWS,GetPrimaryCameraPosition());
    float3 tint=SRGBToLinear(saturate(f.color.rgb)), albedo=tint;
    float smoothness=.29, ao=1, opacity=1, metallic=0;
#if defined(S17_GROUND)
    float2 uv=p.xz*float2(.287,.317);
    float2 rot=float2(.87*p.x+.49*p.z,-.49*p.x+.87*p.z);
    float2 litter=rot*.385,grit=p.xz*.462;
    // On vertical faces follow an actual side projection, not stretched XZ.
    float2 stratum=abs(n.y)>.75?(rot*.244):(float2(abs(n.x)>abs(n.z)?p.z:p.x,p.y)*.243);
    float broad=S17MAP(_Finish,rot*.043).g;
    float patch=clamp(broad*3.5-.44,-.45,.49)+.13*sin(p.x*.095+p.z*.117);
    float litterW=smoothstep(.15,.55,f.texCoord1.x+patch*.82);
    float gravelW=smoothstep(.25,.68,f.texCoord1.y+patch*.94);
    float rockW=smoothstep(.10,.43,1-n.y+.04*patch+.10*smoothstep(70,260,p.y));
    float3 meadow=S17MAP(_Finish,uv).rgb*float3(.88,1.10,1.04);
    float3 floorC=S17MAP(_Forest,litter).rgb*float3(.84,.91,.93);
    float3 loose=S17MAP(_Gravel,grit).rgb; float3 stone=S17MAP(_Cliff,stratum).rgb;
    float3 scan=lerp(lerp(lerp(meadow,floorC,litterW),loose,gravelW),stone,rockW);
    float3 natural=NaturalSlopeColor(tint,n,p.y);
    float3 litPigment=scan*lerp(.72,1.42,saturate(Luminance(tint)*2.5))*lerp(1,clamp(tint/(Luminance(tint)+.001),.53,1.55),.47);
    // Layer a second, rotated photograph at a broader scale. Keep micro detail
    // out of the far panorama and avoid hard per-tile texture transitions.
    float2 patchUV=float2(dot(p.xz,float2(.83,.56)),dot(p.xz,float2(-.56,.83)))*.078;
    float3 coarseLeaf=S17MAP(_Forest,patchUV).rgb;
    float macroShade=clamp(.65+Luminance(coarseLeaf)*2.65,.66,1.35);
    float floorPatches=(1-rockW)*smoothstep(.16,.76,litterW+.36*sin(p.x*.095+p.z*.081)+.19*patch);
    litPigment=lerp(litPigment,litPigment*float3(.74,.83,.80)*macroShade,floorPatches*.70);
    litPigment*=lerp(.90,1.075,saturate(broad*3.4));
    float bed=smoothstep(-.40,.12,_S17Waterline+.34-p.y+.22*patch);
    float waterEdge=bed*(1-smoothstep(.14,.55,1-n.y));
    litPigment=lerp(litPigment,lerp(litPigment*.57,float3(.035,.045,.036),.22),waterEdge);
    albedo=lerp(litPigment,natural,.11+.65*smoothstep(50,130,d));
    // Legacy tiles and metro cutouts carry the same sod mask in vertex alpha.
    albedo=lerp(albedo,albedo*float3(.47,1.12,.57),saturate(1-f.color.a));
    float2 nr=lerp(lerp(lerp(S17MAP(_FinishN,uv).xy,S17MAP(_ForestN,litter).xy,litterW),
        S17MAP(_GravelN,grit).xy,gravelW),S17MAP(_CliffN,stratum).xy,rockW)*2-1;
    float3 tangent=normalize(f.tangentToWorld[0]);
    float3 bitan=normalize(cross(n,tangent));
    n=normalize(n+tangent*nr.x*.44+bitan*nr.y*.44);
    smoothness=lerp(clamp(.045+.02*litterW+.035*patch-.015*gravelW,.018,.10),.15,waterEdge);
    ao=saturate(.89+.11*saturate(Luminance(scan)*4));
#elif defined(S17_VISTA)
    float steep=smoothstep(.07,.38,1-n.y+.13*smoothstep(68,225,p.y));
    // Project cliff grain on the dominant rock faces instead of shearing
    // both UV axes with altitude. Blend continuously about the diagonals.
    float3 face=n*n; face*=face; face/=max(.001,dot(face,float3(1,1,1)));
    float cliffDetail=dot(face,float3(S17LOD(_Slope,p.zy*.036).r,
        S17LOD(_Slope,p.xz*.036).r,S17LOD(_Slope,p.xy*.036).r));
    float detail=lerp(S17LOD(_Herbage,p.xz*.052).g,cliffDetail,steep);
    float fleck=S17LOD(_Earth,p.xz*.011).g;
    albedo=NaturalSlopeColor(tint,n,p.y)*clamp(.76+detail*1.65+fleck*.16,.66,1.34);
    // Mipped world-space grain and colour patches stay visible from a summit
    // without building physical detail sectors or changing normal/smoothness.
    // Sample existing textures, fading fine grain before its projected size vanishes.
    float2 turned=float2(.83*p.x+.56*p.z,-.56*p.x+.83*p.z);
    float midGrain=S17LOD(_Herbage,turned*.187).g;
    float fineGrain=S17LOD(_Slope,(p.xz+p.y*.41)*.105).r;
    float middleFade=smoothstep(45,180,d)*(1-smoothstep(1700,4800,d));
    float highFade=middleFade*(1-smoothstep(350,1600,d));
    float vegetation=(1-steep)*smoothstep(.88,1.14,tint.g/(tint.r+.001))*
        (1-smoothstep(185,345,p.y));
    float field=saturate(.58*detail+.32*fleck+.38*midGrain);
    float3 pigment=lerp(float3(.99,.88,.73),float3(.79,1.19,.84),smoothstep(.10,.52,field));
    albedo*=lerp(1,pigment,middleFade*vegetation*.78);
    albedo*=1+middleFade*clamp((midGrain-.25)*.37,-.13,.14)+
        highFade*clamp((fineGrain-.24)*.29,-.06,.08);

    // Independent regional road coverage is rasterized from the real routes
    // onto a single world-space texture. Mip coverage keeps tracks readable
    // even when a 24-96 m panorama grid has no vertex on the road.
    if(_VistaRouteRect.z>0)
    {
        float2 routeUV=(p.xz-_VistaRouteRect.xy)*_VistaRouteRect.zw;
        float route=SAMPLE_TEXTURE2D(_VistaRouteMask,sampler_VistaRouteMask,routeUV).r;
        float roadBlend=saturate(route*1.46)*smoothstep(65,180,d)*(1-smoothstep(5500,9000,d));
        float3 roadColor=lerp(SRGBToLinear(float3(.483,.403,.311)),SRGBToLinear(float3(.32,.326,.316)),
            smoothstep(.64,.95,route));
        albedo=lerp(albedo,roadColor*clamp(.87+.53*midGrain,.81,1.13),roadBlend);
    }
    float wet=smoothstep(.40,.95,1-f.color.a)*(1-smoothstep(.04,.25,p.y-_S17Waterline));
    albedo=lerp(albedo,float3(.026,.078,.086),wet);
    float2 waves=RiverSlope(p.xz,_TimeParameters.x)*(1-smoothstep(130,345,d));
    n=normalize(lerp(n,normalize(float3(waves.x,1,waves.y)),wet));smoothness=lerp(.07,.91,wet);
#elif defined(S17_DISTRICT)
    float2 uv=f.texCoord0.xy;
    float kind=f.texCoord2.x, fate=f.texCoord2.y;
    clip(_Origin.w+28-d);
    if(kind>3.5) {if(S17Loaded(floor(p.xz/_Origin.z)))discard;}
    else if(S17Loaded(f.texCoord1.xy)) discard;
    float grain=S17LOD(_Earth,(p.xz+p.y*float2(.33,.96))*.087).g;
    albedo=tint*(.87+.28*grain);
    if(kind>3.5 && kind<4.5 && fate>.5 && abs(uv.x-.5)<.013 && frac(uv.y*.094)<.47)
        albedo=lerp(albedo,float3(.43,.45,.39),.72);
    if(kind>.5 && kind<3.5 && d<1200){
        float2 bay=frac(uv),id=floor(uv),w=abs(bay-float2(.5,.56));
        float rnd=frac(dot(id,float2(.381,.727))+fate);
        if(w.x<.307 && w.y<.23 && (kind<1.5||kind>2.5||rnd<.35)){
            albedo*=float3(.46,.59,.65)*(w.x<.019||abs(bay.y-.63)<.014?.61:.9);
            smoothness=.73;
        }
        if(bay.y<.045||bay.x<.025||uv.y<.32)albedo*=.76;
    }
#elif defined(S17_VISTA_CANOPY)
    // Vertex-painted closed canopy mesh. Air scattering and lighting remain in
    // HDRP; there are no texture lookups, plastic highlights or alpha cutouts.
    albedo=tint;
    ao=.95; smoothness=.085;
#elif defined(S17_HEATH)
    float strand=saturate(f.color.a*1.63);
    albedo=tint*lerp(float3(.78,.87,.82),float3(1.05,1.07,.91),strand);
    albedo*=.95+.07*sin(p.x*.81+p.z*.17+.53*sin(p.x*.16+p.z*.71));
    // UV.x >= 1 marks existing grass cards. Keep their authored alpha in every pass,
    // including the shadow caster; solid rocks, branches and stems use UV.zero.
    if(f.texCoord0.x>=1.0){
        float4 tuft=SAMPLE_TEXTURE2D(_BladeTuft,sampler_BladeTuft,f.texCoord0.xy-float2(1,0));
        clip(tuft.a-.32);
        albedo*=lerp(.78,1.05,saturate(tuft.g));
    }
    ao=.78+.22*strand; smoothness=.16;
#elif defined(S17_WATER)
    float depth=saturate(f.color.r),shore=1-smoothstep(.01,.29,depth);
    float2 waves=RiverSlope(p.xz,_TimeParameters.x);
    float crest=smoothstep(.057,.104,length(waves))*shore;
    n=normalize(float3(waves.x,1,waves.y));
    albedo=lerp(float3(.085,.124,.091),float3(.018,.056,.068),depth)+crest*.068;
    smoothness=lerp(.975,.67,crest); opacity=lerp(.28,.90,smoothstep(0,.93,depth));
#endif
    sd.materialFeatures=MATERIALFEATUREFLAGS_LIT_STANDARD;
    sd.baseColor=clamp(albedo,.001,.95); sd.normalWS=n; sd.geomNormalWS=geo;
    sd.tangentWS=normalize(f.tangentToWorld[0]); sd.ambientOcclusion=ao;
    sd.perceptualSmoothness=smoothness; sd.specularOcclusion=1; sd.metallic=metallic;
    sd.ior=1.333; sd.atDistance=3; sd.transmittanceColor=1; sd.thickness=1;
    InitBuiltinData(pi,opacity,n,-geo,f.texCoord1,f.texCoord2,bd);
    bd.depthOffset=0; bd.emissiveColor=0;
    PostInitBuiltinData(V,pi,sd,bd);
}
