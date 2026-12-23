Shader "Sector17/Monitor"
{
 HLSLINCLUDE
 #pragma target 4.5
 #pragma vertex Vert
 #include "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipeline/RenderPass/CustomPass/CustomPassCommon.hlsl"
 float4 _S17Visor, _S17Viewport, _S17SourceSize;
 float _S17Focus, _S17Vhs;
 TEXTURE2D_X(_S17Source);
 // RGB is premultiplied; no camera copy, grain or temporal operator for ocular state alone.
 float4 Seal(float2 uv) {
     float2 p=uv*2-1;
     float stress=saturate(dot(p,p)*.59)*_S17Visor.y*.47;
     float lip=max(.069-p.x*p.x*.21,0);
     float glass=min(1-abs(p.y)-lip,1-abs(p.x)-.017-.034*p.y*p.y);
     float mask=_S17Visor.z*(1-smoothstep(-.006,.013,glass));
     float glint=(1-smoothstep(.001,.006,abs(glass-.009)))*.12;
     float3 rubber=float3(.009,.011,.014)+glint+max(0,glass+.03)*.35;
     float3 rgb=lerp(float3(.26,.024,.014)*stress,rubber,mask)*(1-_S17Visor.x);
     return float4(rgb,1-(1-stress)*(1-mask)*(1-_S17Visor.x));
 }
 float4 Overlay(Varyings input):SV_Target {
     UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
     return Seal(saturate(input.positionCS.xy*_S17Viewport.zw));
 }
 float3 ReadVisor(float2 uv){
     uv=clamp(uv,.5*_S17SourceSize.zw,1-.5*_S17SourceSize.zw);
     return SAMPLE_TEXTURE2D_X_LOD(_S17Source,s_linear_clamp_sampler,uv,0).rgb;
 }
 float4 Optical(Varyings input):SV_Target {
     UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
     float2 uv=saturate(input.positionCS.xy*_S17Viewport.zw);
     float3 c=ReadVisor(uv);
     if(_S17Focus>.5){
         float2 d=_S17SourceSize.zw*1.35;
         c=c*.28+(ReadVisor(uv+d)+ReadVisor(uv-d)+ReadVisor(uv+float2(d.x,-d.y))+ReadVisor(uv+float2(-d.x,d.y)))*.18;
     }
     if(_S17Visor.w>.5){
         float lum=dot(max(0,c),float3(.2126,.7152,.0722));
         c=(1-exp2(-4.4*sqrt(lum+.0008)))*float3(.36,.88,.57);
     }
     if(_S17Vhs>0){
         float frame=floor(_Time.y*18);
         float2 pixel=floor(input.positionCS.xy/2);
         float noise=frac(sin(dot(pixel+frame,float2(12.9898,78.233)))*43758.5453)-.5;
         float scan=sin(input.positionCS.y*1.5708+frame*.15);
         float shift=_S17Vhs*.0012;
         float3 fringe=float3(ReadVisor(uv+float2(shift,0)).r,c.g,ReadVisor(uv-float2(shift,0)).b);
         c=lerp(c,fringe,_S17Vhs*.45);
         c+=noise*.065*_S17Vhs;
         c*=1-scan*.035*_S17Vhs;
     }
     float4 seal=Seal(uv);
     return float4(c*(1-seal.a)+seal.rgb,1);
 }
 ENDHLSL
 SubShader{
    Tags{"RenderPipeline"="HDRenderPipeline"}
    Pass{ Name "Eye overlay" Cull Off ZTest Always ZWrite Off Blend One OneMinusSrcAlpha ColorMask RGB
      HLSLPROGRAM
      #pragma fragment Overlay
      ENDHLSL
    }
    Pass{ Name "Optical mode" Cull Off ZTest Always ZWrite Off Blend Off ColorMask RGB
      HLSLPROGRAM
      #pragma fragment Optical
      ENDHLSL
    }
 }
 Fallback Off
}
