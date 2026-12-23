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
        [Enum(Mesh UV, 0, Box, 1, Box along longest side, 2, Box turned, 3, Picture per face, 4)] _MapMode ("Texture mapping", Float) = 0
        _MapScale ("Box mapping: tiles per metre", Float) = 1
        [Toggle] _EmitMap ("Texture colours the emission", Float) = 0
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
            #pragma multi_compile _ LIGHTMAP_ON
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

        // what the lightmapper sees: colour only (glow and lamp panels must not light the bake)
        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex ToonMetaVert
            #pragma fragment ToonMetaFrag
            #include "ToonCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
            struct MetaAttributes { float4 positionOS : POSITION; float2 uv0 : TEXCOORD0; float2 uv1 : TEXCOORD1; float2 uv2 : TEXCOORD2; };
            struct MetaVaryings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            MetaVaryings ToonMetaVert(MetaAttributes v)
            {
                MetaVaryings o;
                o.positionCS = UnityMetaVertexPosition(v.positionOS.xyz, v.uv1, v.uv2);
                o.uv = TRANSFORM_TEX(v.uv0, _BaseMap);
                return o;
            }
            half4 ToonMetaFrag(MetaVaryings i) : SV_Target
            {
                // box-mapped materials: the texture's average colour is enough for bounce light
                half3 map = _MapMode < 0.5h ? SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb
                                            : SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, float2(0.5, 0.5), 12).rgb;
                MetaInput m = (MetaInput)0;
                m.Albedo = map * _BaseColor.rgb;
                return MetaFragment(m);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
