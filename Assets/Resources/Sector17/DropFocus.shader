Shader "Hidden/Sector17/DropFocus"
{
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" }
        Pass
        {
            Name "Visible pickup"
            ZWrite Off ZTest LEqual Cull Back Blend Off ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex MaskVertex
            #pragma fragment MaskPixel
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/SpaceTransforms.hlsl"
            struct MeshInput { float3 pos:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct MaskOutput { float4 positionCS:SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };
            MaskOutput MaskVertex(MeshInput input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                MaskOutput o;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS=TransformObjectToHClip(input.pos);
                return o;
            }
            float4 MaskPixel(MaskOutput input):SV_Target { return float4(1,0,0,1); }
            ENDHLSL
        }
        Pass
        {
            Name "Inner contour"
            Cull Off ZTest Always ZWrite Off Blend SrcAlpha OneMinusSrcAlpha ColorMask RGB
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment EdgePixel
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipeline/RenderPass/CustomPass/CustomPassCommon.hlsl"
            TEXTURE2D_X(_S17PickupMask);
            float4 _S17PickupInk, _S17PickupSize;
            float Coverage(int2 p)
            {
                p=clamp(p,int2(0,0),int2(_S17PickupSize.xy)-1);
                return LOAD_TEXTURE2D_X(_S17PickupMask,p).r;
            }
            float4 EdgePixel(Varyings input):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                int2 p=int2(input.positionCS.xy);
                clip(Coverage(p)-.5);
                int2 dx=int2((int)_S17PickupSize.z,0);
                int2 dy=dx.yx;
                float inner=min(min(Coverage(p+dx),Coverage(p-dx)),min(Coverage(p+dy),Coverage(p-dy)));
                return float4(_S17PickupInk.rgb,(1-inner)*_S17PickupInk.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
