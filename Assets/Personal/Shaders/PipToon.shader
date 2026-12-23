// Pip's cartoon look (URP): lit like a normal matte model (ambient + sun + lamps, casts and receives shadows), with the
// light on each side snapped into soft cel steps instead of a smooth falloff. No highlight or rim (nothing shiny).
// Marks the stencil so the outline material (SkiSafe/Pip Outline) draws only outside Pip. WebGL 2 / GLES 3 safe.
Shader "SkiSafe/Pip Toon"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [Header(Cel steps)]
        _ShadowStep ("Shadow Step", Range(-1, 1)) = 0.02
        _MidStep ("Mid Step", Range(-1, 1)) = 0.45
        _MidLevel ("Mid Level", Range(0, 1)) = 0.5
        _BandSoftness ("Band Softness", Range(0.001, 0.3)) = 0.1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _ShadowStep, _MidStep, _MidLevel, _BandSoftness;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        ENDHLSL

        Pass
        {
            Name "ToonLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            Stencil { Ref 5 ReadMask 15 WriteMask 15 Comp Always Pass Replace }   // "Pip is here"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // one light on this surface: unlit, mid or full (where a normal model would fade smoothly)
            half3 Cel(Light light, float3 n)
            {
                half ndl = dot(n, light.direction);
                half mid = smoothstep(_ShadowStep - _BandSoftness, _ShadowStep + _BandSoftness, ndl);
                half full = smoothstep(_MidStep - _BandSoftness, _MidStep + _BandSoftness, ndl);
                return light.color * (light.distanceAttenuation * light.shadowAttenuation) * lerp(_MidLevel * mid, 1, full);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                float3 n = normalize(i.normalWS);
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                half4 bakedShadow = SAMPLE_SHADOWMASK(0);   // shade of the baked scenery, from the light probes
                half3 light = SampleSH(n) + Cel(GetMainLight(shadowCoord, i.positionWS, bakedShadow), n);

                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;   // the clustered (Forward+) light loop reads these two
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    light += Cel(GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1)), n);
                LIGHT_LOOP_END
                #endif

                half3 col = MixFog(albedo.rgb * light, i.fog);
                return half4(col, 1);
            }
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
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            float4 Vert(float4 positionOS : POSITION, float3 normalOS : NORMAL) : SV_POSITION
            {
                float3 ws = TransformObjectToWorld(positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(normalOS);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, n, _LightDirection)));
            }

            half Frag() : SV_Target { return 0; }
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
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
