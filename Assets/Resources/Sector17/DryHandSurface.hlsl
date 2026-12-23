#ifndef S17_DRY_HAND_INCLUDED
#define S17_DRY_HAND_INCLUDED
#include "Assets/Resources/Sector17/SectorSurfaceGraphFunctions.hlsl"
void S17DryHand_float(float4 Bind,float4 Pigment,float4 Tint,float Mode,float SkinSmoothness,out float3 Base,out float Gloss,out float3 Glow,out float Opacity){
  float2 uv=Bind.xz+Bind.y*float2(.54,.91);float coarse=S17G(float3(uv*94,1.4));float fine=S17G(float3(uv*442+coarse*.56,3.8));
  float soil=smoothstep(.57,.84,coarse*.56+fine*.44),fold=saturate((1-Pigment.g)*3.2);
  float3 flesh=Tint.rgb*max(.001,Pigment.rgb)*(1+.095*(fine-.5)-.12*soil-.13*fold);
  Base=flesh*lerp(float3(1,.982,.969),float3(.81,.727,.67),soil*(.53+.47*fold));Gloss=lerp(saturate(SkinSmoothness+.036*(.5-soil)),.39+.045*(1-soil),saturate(Mode));Glow=0;Opacity=1;
}
// Hand has one additional material input; do not use the four-input adapters below.
void S17DryHand_half(half4 Bind,half4 Pigment,half4 Tint,half Mode,half SkinSmoothness,out half3 Base,out half Gloss,out half3 Glow,out half Opacity){
    float3 b,e;float s,o;S17DryHand_float(Bind,Pigment,Tint,Mode,SkinSmoothness,b,s,e,o);
    Base=(half3)b;Gloss=(half)s;Glow=(half3)e;Opacity=(half)o;
}
#endif
