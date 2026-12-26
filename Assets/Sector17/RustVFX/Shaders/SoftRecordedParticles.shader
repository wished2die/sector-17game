Shader "Sector17/HDRP/SoftRecordedParticles"
{
    Properties
    {
        [MainTexture] _MainTex("Recorded RGBA texture",2D)="white"{}
        [MainColor] _Tint("Tint",Color)=(1,1,1,1)
        _SoftDistance("Intersection fade (metres)",Range(0,2))=.45
        _Emissive("Emissive radiance (pre-exposed)",Range(0,8))=0
        _AmbientTint("Night ambient fraction",Range(0,1))=.16
        _Opacity("Opacity",Range(0,1))=1
        [HideInInspector] _S17FireShoulder("Fire highlight shoulder",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode"="ForwardOnly" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Tint;
                float _SoftDistance;
                float _Emissive;
                float _AmbientTint;
                float _Opacity;
                float _S17FireShoulder;
            CBUFFER_END
            float _S17VfxDaylight;
            struct Attributes { float3 positionOS:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; float eye:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes a)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(a);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w=TransformObjectToWorld(a.positionOS);
                o.positionCS=TransformWorldToHClip(w);
                o.eye=-TransformWorldToView(w).z;
                o.uv=a.uv*_MainTex_ST.xy+_MainTex_ST.zw;
                o.color=a.color;
                return o;
            }
            float4 Frag(Varyings i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float4 tex=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
                float fade=1;
                if(_SoftDistance>.001)
                {
                    float sceneDepth=LoadCameraDepth(uint2(i.positionCS.xy));
                    float sceneEye=LinearEyeDepth(sceneDepth,_ZBufferParams);
                    fade=saturate((sceneEye-i.eye)/_SoftDistance);
                }
                float lit=lerp(_AmbientTint,1.0,saturate(_S17VfxDaylight));
                float a=tex.a * i.color.a * _Tint.a * _Opacity * fade;
                a*=1.0-smoothstep(42.0,87.0,i.eye);
                float3 rgb=tex.rgb*i.color.rgb*_Tint.rgb*(lit+_Emissive);
                // Compress highlights in the source hue before bloom. Smoke,
                // exhaust and other users of this shader retain the original path.
                float peak=max(rgb.r,max(rgb.g,rgb.b));
                float shoulder=max(0.0,peak-.62);
                float limited=min(peak,.62)+shoulder/(1.0+1.55*shoulder);
                rgb*=lerp(1.0,limited/max(peak,1e-5),saturate(_S17FireShoulder));
                return float4(rgb,saturate(a));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
