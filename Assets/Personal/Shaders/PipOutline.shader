// Pip's ink outline (URP): back faces pushed out along the normal (inverted hull), drawn after the body (queue) and only
// where SkiSafe/Pip Toon left no stencil mark, so it is a line round Pip's outer edge and never a strip across him
// (under the beak, round the mouth). Constant width on screen up close, thinning with Pip when far. WebGL safe.
Shader "SkiSafe/Pip Outline"
{
    Properties
    {
        _OutlineColor ("Outline Colour", Color) = (0.01, 0.01, 0.03, 1)
        _OutlineWidth ("Outline Width (screen, max)", Range(0, 0.02)) = 0.0085
        _OutlineWorld ("Outline Width (world, far)", Range(0, 0.1)) = 0.038
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite On
            Stencil { Ref 5 ReadMask 15 WriteMask 15 Comp NotEqual }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                float _OutlineWidth, _OutlineWorld;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; half fog : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float4 cs = TransformObjectToHClip(v.positionOS.xyz);
                float3 nCS = mul((float3x3)UNITY_MATRIX_VP, TransformObjectToWorldNormal(v.normalOS));
                // a fixed share of the screen up close; far away a fixed size on Pip (never under 1.5 px)
                float widest = _OutlineWidth * 2;
                float width = clamp(_OutlineWorld * abs(UNITY_MATRIX_P._m11) / cs.w, min(3 / _ScreenParams.y, widest), widest);
                float2 offset = normalize(nCS.xy + 1e-5) * width * cs.w;
                offset.x *= _ScreenParams.y / _ScreenParams.x;               // same width across and up
                cs.xy += offset;
                o.positionCS = cs;
                o.fog = ComputeFogFactor(cs.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target { return half4(MixFog(_OutlineColor.rgb, i.fog), 1); }
            ENDHLSL
        }
    }
    FallBack Off
}
