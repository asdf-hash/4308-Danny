// SkiSafe/World Toon Outlined: World Toon plus an ink outline (inverted hull, outer edge only via stencil) for characters and things the kid taps.
// Cartoony world look (URP): see ToonCommon.hlsl. WebGL 2 / GLES 3 safe; Forward and Forward+.
Shader "SkiSafe/World Toon Outlined"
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
        [Enum(Mesh UV, 0, Box, 1, Box along longest side, 2, Box turned, 3, Picture per face, 4)] _MapMode ("Texture mapping", Float) = 0
        _MapScale ("Box mapping: tiles per metre", Float) = 1
        [Toggle] _EmitMap ("Texture colours the emission", Float) = 0
        [HideInInspector] _StencilRef ("Outline group (stencil)", Float) = 6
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
            Stencil { Ref [_StencilRef] ReadMask 255 WriteMask 255 Comp Always Pass Replace }   // "a character is here": the outline never draws on it

            HLSLPROGRAM
            #pragma vertex ToonVert
            #pragma fragment ToonFrag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "ToonCommon.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ToonOutline"
            // drawn by the "Toon Outline" renderer feature (Render Objects, after all opaques), so every body part has
            // already marked the stencil: the line shows only round the character's silhouette, never between its parts
            Tags { "LightMode" = "ToonOutline" }
            Cull Front
            ZWrite On
            Stencil { Ref [_StencilRef] ReadMask 255 Comp NotEqual }

            HLSLPROGRAM
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #pragma multi_compile_fog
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
