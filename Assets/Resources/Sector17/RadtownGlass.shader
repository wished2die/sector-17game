Shader "Sector17/RadtownGlass"
{
    Properties
    {
        [MainTexture] _BaseColorMap("Pigment (sRGB)",2D)="white" {}
        _NormalMap("Tangent normal (linear RG)",2D)="bump" {}
        _MaskMap("Metal / AO / deposit / smoothness",2D)="white" {}
        _TexWorldScale("Tiles per world metre",Float)=.38
        _NormalScale("Height relief",Range(0,2))=.6
        [HideInInspector] _Stock("Finish index",Float)=0
        [HideInInspector] _BlendMode("Blend",Float)=0
        [HideInInspector] _EnableBlendModePreserveSpecularLighting("Preserve specular",Float)=1
        [HideInInspector] _EnableFogOnTransparent("Fog",Float)=1
        [HideInInspector] _EmissionColor("GI",Color)=(0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "RenderType"="HDLitShader" "Queue"="Transparent" }
        Cull Off
        Pass
        {
            Name "Forward" Tags { "LightMode"="Forward" }
            Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11 vulkan
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma multi_compile_fragment _ PROBE_VOLUMES_L1 PROBE_VOLUMES_L2
            #pragma multi_compile_fragment SCREEN_SPACE_SHADOWS_OFF SCREEN_SPACE_SHADOWS_ON
            #pragma multi_compile_fragment PUNCTUAL_SHADOW_LOW PUNCTUAL_SHADOW_MEDIUM PUNCTUAL_SHADOW_HIGH
            #pragma multi_compile_fragment DIRECTIONAL_SHADOW_LOW DIRECTIONAL_SHADOW_MEDIUM DIRECTIONAL_SHADOW_HIGH
            #pragma multi_compile_fragment AREA_SHADOW_MEDIUM AREA_SHADOW_HIGH
            #pragma multi_compile_fragment USE_FPTL_LIGHTLIST USE_CLUSTERED_LIGHTLIST
            #define SHADERPASS SHADERPASS_FORWARD
            #define RADTOWN_GLASS
            #include_with_pragmas "Assets/Resources/Sector17/RadtownPass.hlsl"
            ENDHLSL
        }
    }
    Fallback Off
}
