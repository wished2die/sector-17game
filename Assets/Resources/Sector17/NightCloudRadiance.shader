Shader "Hidden/Sector17/NightCloudRadiance"
{
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" }
        Pass
        {
            Name "Existing volumetric cloud celestial-only night scatter"
            Cull Off ZTest LEqual ZWrite Off Blend One One ColorMask RGB
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            TEXTURE2D_X(_S17CloudHistory);
            float4 _S17CloudHistorySize; // valid history viewport xy, actual camera viewport zw
            float _S17NightCloudFill;
            struct Vary { float4 positionCS:SV_Position; };
            Vary Vert(uint vid:SV_VertexID)
            {
                Vary o;
                // A hardware depth gate immediately in front of the entire custom
                // lunar celestial interval (2..9e-9 reverse, 3..10e-7 before far
                // forward). Native cloud history also excludes scene-solid samples.
                // Thus real cloud scattering is above the Moon and stars, not ground.
                #if defined(UNITY_REVERSED_Z)
                    const float celestialNear=1.2e-8;
                #else
                    const float celestialNear=1.-1.3e-6;
                #endif
                o.positionCS=float4(vid==1?3.:-1.,vid==2?3.:-1.,celestialNear,1.);
                return o;
            }
            float ValidOpacity(int2 p)
            {
                p=clamp(p,int2(0,0),int2(_S17CloudHistorySize.xy)-1);
                // VolumetricClouds.compute writes exactly:
                // x sample count, y current scene depth, z cloud depth, a optical transmittance.
                float4 h=LOAD_TEXTURE2D_X(_S17CloudHistory,p);
                if(h.x<.5||h.x>16.01||h.y!=UNITY_RAW_FAR_CLIP_VALUE||h.z==UNITY_RAW_FAR_CLIP_VALUE||
                   h.a<0.||h.a>=1.)return 0.;
                return saturate(1.-h.a);
            }
            float4 Frag(Vary i):SV_Target
            {
                float2 p=i.positionCS.xy*_S17CloudHistorySize.xy/_S17CloudHistorySize.zw-.5;
                int2 b=(int2)floor(p);float2 f=frac(p);
                // Bilinear reconstruction at the current native viewport scale;
                // never mix in a geometry/invalid sample near tree/terrain boundaries.
                float a=lerp(lerp(ValidOpacity(b),ValidOpacity(b+int2(1,0)),f.x),
                             lerp(ValidOpacity(b+int2(0,1)),ValidOpacity(b+int2(1,1)),f.x),f.y);
                // Native optical thickness determines the entire shape, including zero
                // for a clear pixel; subdued pre-exposed steel-blue radiance only.
                float coverage=smoothstep(.008,.04,a);
                float soft=(.56*a+.44*sqrt(a))*coverage;
                return float4(float3(.024,.034,.052)*(soft*_S17NightCloudFill),0.);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
