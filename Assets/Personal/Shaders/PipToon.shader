// Pip's cartoon look (URP): texture colour lit in hard cel bands (lit / mid / shadow, soft edges so a low-poly mesh
// doesn't band in stripes), a tinted shadow instead of black, a small toon highlight, a bright rim on the edges facing
// away from the camera, and an ink outline (inverted hull, constant width on screen). WebGL 2 / GLES 3 safe:
// no tessellation, no shadow receiving (Pip casts none), one main light + ambient.
Shader "SkiSafe/Pip Toon"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [Header(Cel bands)]
        _ShadowColor ("Shadow Tint", Color) = (0.55, 0.6, 0.85, 1)
        _MidColor ("Mid Tint", Color) = (0.82, 0.85, 0.97, 1)
        _ShadowStep ("Shadow Step", Range(-1, 1)) = -0.05
        _MidStep ("Mid Step", Range(-1, 1)) = 0.35
        _BandSoftness ("Band Softness", Range(0.001, 0.3)) = 0.04
        _Ambient ("Ambient Strength", Range(0, 1)) = 0.35
        [Header(Highlight and rim)]
        _SpecColor ("Highlight Colour", Color) = (1, 1, 1, 1)
        _SpecSize ("Highlight Size", Range(0, 1)) = 0.08
        _RimColor ("Rim Colour", Color) = (0.75, 0.9, 1, 1)
        _RimPower ("Rim Width", Range(0, 1)) = 0.3
        [Header(Outline)]
        _OutlineColor ("Outline Colour", Color) = (0.06, 0.07, 0.16, 1)
        _OutlineWidth ("Outline Width (screen)", Range(0, 0.02)) = 0.006
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _ShadowColor, _MidColor, _SpecColor, _RimColor, _OutlineColor;
            half _ShadowStep, _MidStep, _BandSoftness, _Ambient, _SpecSize, _RimPower;
            float _OutlineWidth;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        ENDHLSL

        Pass
        {
            Name "ToonLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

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

            half4 Frag(Varyings i) : SV_Target
            {
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                float3 n = normalize(i.normalWS);
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight();
                half ndl = dot(n, light.direction);

                // three hard bands: shadow tint → mid tint → full light
                half lit = smoothstep(_MidStep - _BandSoftness, _MidStep + _BandSoftness, ndl);
                half mid = smoothstep(_ShadowStep - _BandSoftness, _ShadowStep + _BandSoftness, ndl);
                half3 band = lerp(_ShadowColor.rgb, lerp(_MidColor.rgb, half3(1, 1, 1), lit), mid);
                half3 lightCol = lerp(half3(1, 1, 1), light.color, 0.6h);     // keep the texture's own colours
                half3 ambient = SampleSH(n) * _Ambient;
                half3 col = albedo.rgb * (band * lightCol + ambient);

                // small round toon highlight
                float3 h = normalize(light.direction + viewDir);
                half spec = smoothstep(1 - _SpecSize, 1 - _SpecSize + 0.01, dot(n, h)) * lit;
                col += _SpecColor.rgb * spec * 0.35h;

                // rim on the edges (stronger on the lit side)
                half rim = 1 - saturate(dot(n, viewDir));
                rim = smoothstep(1 - _RimPower, 1 - _RimPower + 0.05, rim) * (0.4h + 0.6h * mid);
                col += _RimColor.rgb * rim * 0.45h;

                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }

        // ink outline: back faces pushed out along the normal, a constant width on screen
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; half fog : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float4 cs = TransformObjectToHClip(v.positionOS.xyz);
                float3 nCS = mul((float3x3)UNITY_MATRIX_VP, TransformObjectToWorldNormal(v.normalOS));
                float2 offset = normalize(nCS.xy + 1e-5) * _OutlineWidth * cs.w;
                offset.x *= _ScreenParams.y / _ScreenParams.x;               // same width across and up
                cs.xy += offset * 2;
                o.positionCS = cs;
                o.fog = ComputeFogFactor(cs.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target { return half4(MixFog(_OutlineColor.rgb, i.fog), 1); }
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
