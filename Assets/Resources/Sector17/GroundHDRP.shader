Shader "Sector17/GroundHDRP"
{
    Properties
    {
        // Approximate distant ray hits on legacy mesh terrain by its authored vertex pigments.
        // Modern streamed heightmaps use HDRP/TerrainLit's own ray passes and terrain layers.
        [HideInInspector] _BaseColor("Ray hit base",Color)=(1,1,1,1)
        [HideInInspector] _BaseColorMap("Ray hit base map",2D)="white" {}
        [HideInInspector] _Smoothness("Ray hit smoothness",Range(0,1))=.08
        [HideInInspector] _TintByVertex("Ray hit terrain pigments",Float)=1
        [HideInInspector] _PortGain("Ray hit diffuse gain",Float)=.7
        [HideInInspector] _Stock("Ray hit material family",Float)=7
        _NaturalTerrain("Terrain colour profile",Float)=0
        _S17Waterline("Gameplay water level",Float)=-10000
        _Earth("Soil macro",2D)="gray" {}
        _Slope("Slope",2D)="gray" {}
        _Herbage("Herbage",2D)="gray" {}
        _Finish("Field",2D)="gray" {}
        _FinishN("Field relief",2D)="bump" {}
        _Forest("Litter",2D)="gray" {}
        _ForestN("Litter relief",2D)="bump" {}
        _Gravel("Gravel",2D)="gray" {}
        _GravelN("Gravel relief",2D)="bump" {}
        _Cliff("Cliff",2D)="gray" {}
        _CliffN("Cliff relief",2D)="bump" {}
        [HideInInspector] _Balance("Balance",Vector)=(1,1,1,1)
        [HideInInspector] _Character("Character",Vector)=(1,1,0,0)
        [HideInInspector] _Origin("Stream origin and extent",Vector)=(0,0,48,1400)
        [HideInInspector] _BlendMode("Blend",Float)=0
        [HideInInspector] _EnableBlendModePreserveSpecularLighting("Preserve specular",Float)=1
        [HideInInspector] _EnableFogOnTransparent("Fog",Float)=1
        [HideInInspector] _EmissionColor("GI",Color)=(0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "RenderType"="HDLitShader" "Queue"="Geometry" }
        Cull Back
        Pass
        {
            Name "GBuffer" Tags { "LightMode"="GBuffer" }
            ZWrite On ZTest LEqual
            Stencil { Ref 2 WriteMask 3 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11 vulkan
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma multi_compile_fragment _ PROBE_VOLUMES_L1 PROBE_VOLUMES_L2
            #pragma multi_compile_fragment _ RENDERING_LAYERS
            #define SHADERPASS SHADERPASS_GBUFFER
            #define S17_GROUND
            #include_with_pragmas "Assets/Resources/Sector17/S17LandscapePass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" }
            ZWrite On ZTest LEqual
            Stencil { Ref 8 WriteMask 8 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11 vulkan
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma multi_compile _ WRITE_NORMAL_BUFFER
            #pragma multi_compile_fragment _ WRITE_MSAA_DEPTH
            #define SHADERPASS SHADERPASS_DEPTH_ONLY
            #define S17_GROUND
            #include_with_pragmas "Assets/Resources/Sector17/S17LandscapePass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11 vulkan
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

            #define SHADERPASS SHADERPASS_SHADOWS
            #define S17_GROUND
            #include_with_pragmas "Assets/Resources/Sector17/S17LandscapePass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "Forward" Tags { "LightMode"="Forward" }
            ZWrite On ZTest LEqual
            Stencil { Ref 0 WriteMask 3 Comp Always Pass Replace }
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
            #define S17_GROUND
            #include_with_pragmas "Assets/Resources/Sector17/S17LandscapePass.hlsl"
            ENDHLSL
        }
    }
    // Off-screen ray hits use the same HDRP material passes as nearby world structures.
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" }
        UsePass "Sector17/Industrial/INDIRECTDXR"
        UsePass "Sector17/Industrial/FORWARDDXR"
        UsePass "Sector17/Industrial/GBUFFERDXR"
        UsePass "Sector17/Industrial/VISIBILITYDXR"
    }
    Fallback Off
}
