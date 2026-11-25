// Updates the snow trail map each frame (used with Graphics.Blit by SnowTrails.cs):
// scrolls the old map when the painted area moves, slowly refills old tracks,
// and stamps two ski grooves along each skier's path since the last frame.
Shader "Hidden/SlopeSmart/Snow Trail Update"
{
    Properties
    {
        _MainTex ("Previous", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define MAX_STAMPS 16

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            float4 _Rect;          // xy origin (world xz), zw size
            float2 _Shift;         // uv offset from the previous frame's area
            float _Keep;           // per-frame refill multiplier (1 = tracks never fade)
            int _StampCount;
            float4 _StampSeg[MAX_STAMPS];   // xy = previous pos, zw = current pos (world xz)
            float4 _StampShape[MAX_STAMPS]; // x = ski half spacing, y = groove half width, z = depth 0..1, w = heading (radians) when still

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            float Groove(float x, float halfWidth)
            {
                float t = saturate(1.0 - abs(x) / halfWidth);
                return t * t * (3.0 - 2.0 * t);
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float2 prevUV = i.uv + _Shift;
                float inside = all(prevUV >= 0.0) && all(prevUV <= 1.0) ? 1.0 : 0.0;
                float prev = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, prevUV).r * inside * _Keep;

                float2 w = _Rect.xy + i.uv * _Rect.zw;
                float stamp = 0.0;

                [loop]
                for (int s = 0; s < _StampCount; s++)
                {
                    float2 a = _StampSeg[s].xy;
                    float2 b = _StampSeg[s].zw;
                    float2 ab = b - a;
                    float len = length(ab);
                    float2 dir = len > 1e-4 ? ab / len : float2(sin(_StampShape[s].w), cos(_StampShape[s].w));
                    float2 side = float2(dir.y, -dir.x);

                    float2 ap = w - a;
                    float along = dot(ap, dir);
                    float tClamped = clamp(along, 0.0, len);
                    float beyond = abs(along - tClamped);          // distance past either end
                    float lat = dot(ap, side);

                    float spacing = _StampShape[s].x;
                    float hw = _StampShape[s].y;
                    float g = max(Groove(lat - spacing, hw), Groove(lat + spacing, hw));
                    float endMask = saturate(1.0 - beyond / 0.25);
                    stamp = max(stamp, g * endMask * _StampShape[s].z);
                }

                return float4(max(prev, stamp), 0, 0, 1);
            }
            ENDHLSL
        }
    }
}
