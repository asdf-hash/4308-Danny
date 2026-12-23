// Cartoony sky (skybox) with a painted mountain range standing round the horizon. Sky colours are the same globals as
// SkiSafe/Sky Gradient (SkiSafe.ToonLook sets them per look). The range is a strip of 180 degrees x -10..35 degrees
// (Tools/textures/make_mountain_sky.py; alpha = mountain), used twice round; its centre looks along +Z.
Shader "SkiSafe/Sky Mountains"
{
    Properties
    {
        [NoScaleOffset] _Mountains ("Mountain strip (alpha = mountain)", 2D) = "white" {}
        _Yaw ("Turn (degrees)", Range(-90, 90)) = 0
        _Lift ("Raise (degrees)", Range(-10, 10)) = 0
        _SkyRise ("Height where the zenith colour is reached", Range(0.1, 1)) = 0.5
        _LookTint ("How much the look's horizon colour tints the range", Range(0, 1)) = 0.35
    }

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

            TEXTURE2D(_Mountains); SAMPLER(sampler_Mountains);
            CBUFFER_START(UnityPerMaterial)
                float _Yaw;
                float _Lift;
                half _SkyRise;
                half _LookTint;
            CBUFFER_END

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
                half t = smoothstep(0.0h, _SkyRise, saturate(d.y));
                half3 col = lerp(_ToonSkyHorizon.rgb, _ToonSkyZenith.rgb, t);
                half sun = saturate(dot(d, _MainLightPosition.xyz));
                col += _ToonSun.rgb * _ToonSun.a * (pow(sun, 24.0h) * 0.35h + smoothstep(0.9965h, 0.9975h, sun));

                // direction -> strip; u wraps twice round, so its gradient comes from the direction, not from u (no seam)
                float flat2 = max(dot(d.xz, d.xz), 1e-4);
                float flat1 = sqrt(flat2);
                float2 uv = float2((atan2(d.x, d.z) - radians(_Yaw)) / PI + 0.5, (degrees(atan2(d.y, flat1)) - _Lift + 10.0) / 45.0);
                float3 dx = ddx(d), dy = ddy(d);
                float vPerRad = 180.0 / (PI * 45.0);
                float2 gx = float2((dx.x * d.z - dx.z * d.x) / (flat2 * PI), dx.y / flat1 * vPerRad);
                float2 gy = float2((dy.x * d.z - dy.z * d.x) / (flat2 * PI), dy.y / flat1 * vPerRad);
                half4 m = SAMPLE_TEXTURE2D_GRAD(_Mountains, sampler_Mountains, float2(uv.x, saturate(uv.y)), gx, gy);
                half3 rock = m.rgb * lerp(half3(1, 1, 1), _ToonSkyHorizon.rgb * 1.1h, _LookTint);
                col = lerp(col, rock, m.a * step(uv.y, 0.99));

                col = lerp(col, _ToonSkyGround.rgb, smoothstep(0.03h, -0.1h, d.y));
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
