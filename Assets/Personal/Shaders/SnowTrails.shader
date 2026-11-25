Shader "SlopeSmart/Snow Trails"
{
    Properties
    {
        _SnowColor ("Snow Color", Color) = (0.95, 0.97, 1, 1)
        _TrackColor ("Track Color", Color) = (0.78, 0.86, 0.97, 1)
        _DeformDepth ("Groove Depth (m)", Range(0, 0.4)) = 0.12
        _RimHeight ("Rim Height (m)", Range(0, 0.1)) = 0.03
        _Sparkle ("Sparkle", Range(0, 4)) = 1.2
        [Header(Tessellation)]
        _TessMax ("Max Factor", Range(1, 32)) = 10
        _TessNear ("Full Detail Distance", Float) = 6
        _TessFar ("No Detail Distance", Float) = 28
    }

    // ── SubShader 1: hardware tessellation (DX11+, Vulkan, Metal, GLES 3.2) ──
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 4.6
            #pragma require tessellation tessHW
            #pragma vertex TessVert
            #pragma hull TessHull
            #pragma domain TessDomain
            #pragma fragment SnowFrag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #define SNOW_TESS
            #include "SnowTrails.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 4.6
            #pragma require tessellation tessHW
            #pragma vertex TessVert
            #pragma hull TessHull
            #pragma domain TessDomain
            #pragma fragment SnowDepthFrag
            #define SNOW_TESS
            #include "SnowTrails.hlsl"
            ENDHLSL
        }
    }

    // ── SubShader 2: fallback without tessellation (older mobile GPUs) ──
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex SnowVert
            #pragma fragment SnowFrag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "SnowTrails.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex SnowVert
            #pragma fragment SnowDepthFrag
            #include "SnowTrails.hlsl"
            ENDHLSL
        }
    }

    FallBack Off
}
