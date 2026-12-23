Shader "Sector17/Lettering"
{
    Properties { [MainTexture] _MainTex("Dynamic font atlas",2D)="white"{} }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode"="ForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Back
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex S17TextVert
            #pragma fragment S17TextFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/SpaceTransforms.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct A {float3 p:POSITION;float2 uv:TEXCOORD0;float4 ink:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct O {float4 p:SV_POSITION;float2 uv:TEXCOORD0;float4 ink:COLOR;UNITY_VERTEX_OUTPUT_STEREO};
            O S17TextVert(A i){UNITY_SETUP_INSTANCE_ID(i);O o;UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.p=TransformObjectToHClip(i.p);o.uv=i.uv;o.ink=i.ink;return o;}
            float4 S17TextFrag(O i):SV_Target{
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float coverage=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).a;
                return float4(i.ink.rgb,i.ink.a*coverage);
            }
            ENDHLSL
        }
    }
    Fallback Off
}