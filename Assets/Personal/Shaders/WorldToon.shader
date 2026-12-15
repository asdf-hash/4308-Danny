// SkiSafe/World Toon: the cartoony look for snow, trees, props, lodge (no outline).
// Cartoony world look (URP): see ToonCommon.hlsl. WebGL 2 / GLES 3 safe; Forward and Forward+.
Shader "SkiSafe/World Toon"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [HDR] _EmissionColor ("Emission (Glow)", Color) = (0, 0, 0, 1)
        _Gradient ("Height gradient (0 off)", Range(0, 1)) = 0
        _GradientHeight ("Gradient height (m)", Float) = 3
        _Noise ("Soft patches (snow)", Range(0, 1)) = 0
        _NoiseScale ("Patch scale (1/m)", Float) = 0.35
        _ShadowTintMul ("Shadow tint strength", Range(0, 1)) = 1
        [Toggle] _SmoothTangent ("Outline uses tangent as smooth normal", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ToonLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex ToonVert
            #pragma fragment ToonFrag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "ToonCommon.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ToonShadowVert
            #pragma fragment ToonShadowFrag
            #include "ToonCommon.hlsl"
            half ToonShadowFrag() : SV_Target { return 0; }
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
            #pragma vertex ToonDepthVert
            #pragma fragment ToonDepthFrag
            #include "ToonCommon.hlsl"
            float4 ToonDepthVert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half ToonDepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
