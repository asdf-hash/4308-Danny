// Cartoony sky (skybox): horizon to zenith gradient in two soft steps, a pale band at the horizon, a sun glow where
// the main light is. Colours are globals (SkiSafe.ToonLook sets them per look), so one material serves every scene.
Shader "SkiSafe/Sky Gradient"
{
    Properties { }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "Sky"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            half4 _ToonSkyHorizon;
            half4 _ToonSkyZenith;
            half4 _ToonSkyGround;
            half4 _ToonSun;      // rgb glow colour, a strength

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half up = saturate(d.y);
                half t = smoothstep(0.0h, 0.75h, up);
                t = lerp(t, floor(t * 5.0h + 0.5h) / 5.0h, 0.35h);   // faint steps: reads as painted
                half3 col = lerp(_ToonSkyHorizon.rgb, _ToonSkyZenith.rgb, t);
                col = lerp(col, _ToonSkyGround.rgb, smoothstep(0.0h, -0.15h, d.y));
                half haze = smoothstep(0.18h, 0.0h, abs(d.y));
                col = lerp(col, _ToonSkyHorizon.rgb + 0.06h, haze * 0.5h);
                half sun = saturate(dot(d, _MainLightPosition.xyz));
                col += _ToonSun.rgb * _ToonSun.a * (pow(sun, 24.0h) * 0.35h + smoothstep(0.9965h, 0.9975h, sun));
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
