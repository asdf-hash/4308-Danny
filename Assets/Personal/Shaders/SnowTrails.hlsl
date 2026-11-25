// Deformable snow for Slope Smart.
// The ground mesh is displaced downward by a trail map (R = groove depth 0..1) that SnowTrails.cs
// paints every frame under each skier. With SNOW_TESS defined, the mesh is tessellated near the
// camera (distance-based) so grooves get real geometry; without it, only the base mesh is displaced
// and the fragment normal from the trail map carries the detail.
#ifndef SLOPESMART_SNOW_TRAILS_INCLUDED
#define SLOPESMART_SNOW_TRAILS_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

CBUFFER_START(UnityPerMaterial)
    half4 _SnowColor;
    half4 _TrackColor;
    float _DeformDepth;
    float _RimHeight;
    float _TessMax;
    float _TessNear;
    float _TessFar;
    half _Sparkle;
CBUFFER_END

// Set globally by SnowTrails.cs
TEXTURE2D(_SnowTrailMap);
SAMPLER(sampler_SnowTrailMap);
float4 _SnowTrailRect;      // xy = world xz origin, zw = world size
float4 _SnowTrailTexel;     // xy = 1/texture size, zw = texture size

struct Attributes
{
    float4 positionOS : POSITION;
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    half fogFactor : TEXCOORD1;
};

// ───────────────────────────── trail map ─────────────────────────────

float2 TrailUV(float3 positionWS)
{
    return (positionWS.xz - _SnowTrailRect.xy) / _SnowTrailRect.zw;
}

// Groove depth 0..1 at a world position (0 outside the painted area, fading at its border).
float TrailDepth(float2 uv)
{
    float2 edge = saturate(min(uv, 1.0 - uv) * 20.0);
    float mask = edge.x * edge.y;
    return SAMPLE_TEXTURE2D_LOD(_SnowTrailMap, sampler_SnowTrailMap, saturate(uv), 0).r * mask;
}

// Height offset: grooves go down, a soft lip of pushed-aside snow rises next to them.
float SnowHeight(float2 uv)
{
    float d = TrailDepth(uv);
    // a blurred neighbourhood sample approximates the snow pushed out of the groove
    float2 t = _SnowTrailTexel.xy * 3.0;
    float around = 0.25 * (TrailDepth(uv + float2(t.x, 0)) + TrailDepth(uv - float2(t.x, 0))
                         + TrailDepth(uv + float2(0, t.y)) + TrailDepth(uv - float2(0, t.y)));
    float rim = saturate(around - d) * _RimHeight;
    return -d * _DeformDepth + rim;
}

Varyings DisplaceAndProject(float4 positionOS)
{
    Varyings o;
    float3 ws = TransformObjectToWorld(positionOS.xyz);
    ws.y += SnowHeight(TrailUV(ws));
    o.positionWS = ws;
    o.positionCS = TransformWorldToHClip(ws);
    o.fogFactor = ComputeFogFactor(o.positionCS.z);
    return o;
}

// ───────────────────────────── tessellation ─────────────────────────────
#if defined(SNOW_TESS)

struct ControlPoint
{
    float4 positionOS : INTERNALTESSPOS;
};

struct TessFactors
{
    float edge[3] : SV_TessFactor;
    float inside  : SV_InsideTessFactor;
};

ControlPoint TessVert(Attributes v)
{
    ControlPoint o;
    o.positionOS = v.positionOS;
    return o;
}

float EdgeFactor(float3 a, float3 b)
{
    float3 mid = (a + b) * 0.5;
    float d = distance(mid, _WorldSpaceCameraPos.xyz);
    float t = saturate((d - _TessNear) / max(0.001, _TessFar - _TessNear));
    return max(1.0, lerp(_TessMax, 1.0, t));
}

TessFactors PatchConstant(InputPatch<ControlPoint, 3> p)
{
    float3 w0 = TransformObjectToWorld(p[0].positionOS.xyz);
    float3 w1 = TransformObjectToWorld(p[1].positionOS.xyz);
    float3 w2 = TransformObjectToWorld(p[2].positionOS.xyz);
    TessFactors f;
    f.edge[0] = EdgeFactor(w1, w2);   // edge opposite vertex 0
    f.edge[1] = EdgeFactor(w2, w0);
    f.edge[2] = EdgeFactor(w0, w1);
    f.inside = (f.edge[0] + f.edge[1] + f.edge[2]) / 3.0;
    return f;
}

[domain("tri")]
[outputcontrolpoints(3)]
[outputtopology("triangle_cw")]
[partitioning("fractional_odd")]
[patchconstantfunc("PatchConstant")]
ControlPoint TessHull(InputPatch<ControlPoint, 3> p, uint id : SV_OutputControlPointID)
{
    return p[id];
}

[domain("tri")]
Varyings TessDomain(TessFactors f, OutputPatch<ControlPoint, 3> p, float3 bary : SV_DomainLocation)
{
    float4 pos = p[0].positionOS * bary.x + p[1].positionOS * bary.y + p[2].positionOS * bary.z;
    return DisplaceAndProject(pos);
}

#endif

// ───────────────────────────── plain vertex (fallback) ─────────────────────────────

Varyings SnowVert(Attributes v)
{
    return DisplaceAndProject(v.positionOS);
}

// ───────────────────────────── shading ─────────────────────────────

float Hash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

half4 SnowFrag(Varyings i) : SV_Target
{
    float2 uv = TrailUV(i.positionWS);

    // normal from the height field (works with or without tessellation)
    float2 tx = _SnowTrailTexel.xy;
    float2 worldStep = tx * _SnowTrailRect.zw;
    float hL = SnowHeight(uv - float2(tx.x, 0));
    float hR = SnowHeight(uv + float2(tx.x, 0));
    float hD = SnowHeight(uv - float2(0, tx.y));
    float hU = SnowHeight(uv + float2(0, tx.y));
    float3 n = normalize(float3((hL - hR) / (2.0 * worldStep.x), 1.0, (hD - hU) / (2.0 * worldStep.y)));

    float depth = TrailDepth(uv);
    half3 albedo = lerp(_SnowColor.rgb, _TrackColor.rgb, saturate(depth * 1.4));

    Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
    half ndl = saturate(dot(n, light.direction) * 0.8 + 0.2);   // soft wrap: snow scatters light
    half3 diffuse = light.color * ndl * light.shadowAttenuation;
    half3 ambient = SampleSH(n);

    // tiny glitter in untouched snow
    float3 viewDir = normalize(_WorldSpaceCameraPos.xyz - i.positionWS);
    half3 h = normalize(light.direction + viewDir);
    float glint = step(0.985, Hash21(floor(i.positionWS.xz * 18.0))) * pow(saturate(dot(n, h)), 40.0);
    half3 spec = light.color * glint * _Sparkle * light.shadowAttenuation * (1.0 - depth);

    half3 color = albedo * (diffuse + ambient) + spec;
    color = MixFog(color, i.fogFactor);
    return half4(color, 1.0);
}

half4 SnowDepthFrag(Varyings i) : SV_Target
{
    return 0;
}

#endif
