// Shared code of SkiSafe/World Toon and SkiSafe/World Toon Outlined (the cartoony world look).
// Same cel steps as SkiSafe/Pip Toon (so both read as one game), plus: tinted (not just darker) shade, crisp cast
// shadows, a height gradient (fake ambient occlusion), soft cel-shaded patches (snow). No highlight, no rim.
// Globals (set by SkiSafe.ToonLook): _ToonBands, _ToonShadowTint, _ToonGradient, _ToonOutline, _ToonOutlineColor.
#ifndef SKISAFE_TOON_COMMON
#define SKISAFE_TOON_COMMON

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor;
    half4 _EmissionColor;
    half _Gradient;
    float _GradientHeight;
    half _Noise;
    float _NoiseScale;
    half _ShadowTintMul;
    half _SmoothTangent;
    half _MapMode;
    float _MapScale;
    half _EmitMap;
CBUFFER_END
TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

float4 _ToonBands;        // x shadow step, y mid step, z mid level, w softness (SkiSafe/Pip Toon defaults)
half4 _ToonShadowTint;    // multiplies ambient where the main light does not reach
half _ToonGradient;       // scales every material's gradient (0 = off)
float4 _ToonOutline;      // x screen width (max), y world width (far); 0 = no outline
half4 _ToonOutlineColor;
// baked scenes (SkiSafe.ToonLook.ApplyBake): the flat ambient kept on top of the lightmap (lodge), and how much the current
// look's ambient differs from the baked one (rgb) and the share of the lightmap the fill replaces (w); all 0 = neutral
half4 _ToonFillSky, _ToonFillMid, _ToonFillGround;
half4 _ToonBakeShift;

struct ToonAttributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; float2 uvLM : TEXCOORD1; };
struct ToonVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float3 positionWS : TEXCOORD2;
    half fog : TEXCOORD3;
    float3 posM : TEXCOORD5;     // object space in metres (scale applied), for the box mapping
    float3 normalM : TEXCOORD6;
    #if defined(LIGHTMAP_ON)
    float2 uvLM : TEXCOORD7;
    #endif
    half height : TEXCOORD4;   // 0 at the object's pivot height, 1 at _GradientHeight above it
};

float3 ToonObjectScale()
{
    float4x4 m = UNITY_MATRIX_M;
    return float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
}

ToonVaryings ToonVert(ToonAttributes v)
{
    ToonVaryings o;
    VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
    o.positionCS = p.positionCS;
    o.positionWS = p.positionWS;
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
    o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
    #if defined(LIGHTMAP_ON)
    o.uvLM = v.uvLM * unity_LightmapST.xy + unity_LightmapST.zw;
    #endif
    float3 s = ToonObjectScale();
    o.posM = _MapMode > 3.5h ? v.positionOS.xyz : v.positionOS.xyz * s;
    o.normalM = v.normalOS / max(s, 1e-5);
    o.fog = ComputeFogFactor(p.positionCS.z);
    o.height = saturate((p.positionWS.y - UNITY_MATRIX_M._m13) / max(_GradientHeight, 0.01));
    return o;
}

// one light on this surface: unlit, mid or full (Pip Toon's steps); returns how much of the light reaches (0..1)
half ToonAmount(Light light, float3 n)
{
    half ndl = dot(n, light.direction);
    half soft = _ToonBands.w;
    half mid = smoothstep(_ToonBands.x - soft, _ToonBands.x + soft, ndl);
    half full = smoothstep(_ToonBands.y - soft, _ToonBands.y + soft, ndl);
    half shadow = smoothstep(0.3h, 0.7h, light.shadowAttenuation);   // crisp edge on cast shadows
    return lerp(_ToonBands.z * mid, 1, full) * light.distanceAttenuation * shadow;
}

float ToonHash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float ToonNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(ToonHash(i), ToonHash(i + float2(1, 0)), f.x), lerp(ToonHash(i + float2(0, 1)), ToonHash(i + 1), f.x), f.y);
}

// Texture lookup. _MapMode 0 = the mesh's UVs. Otherwise box mapping from object space, so plain cubes and cylinders of any
// size show the texture undistorted at _MapScale tiles per metre: 1 = upright, 2 = texture x runs along the object's longest
// side (wood grain, pole bands), 3 = turned 90 degrees (upright boards), 4 = the whole picture once on each face (doors, signs).
half4 ToonBaseMap(ToonVaryings i)
{
    if (_MapMode < 0.5h) return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
    float3 p = i.posM, dx = ddx(p), dy = ddy(p), a = abs(i.normalM);
    float3 uAxis = float3(1, 0, 0), vAxis = float3(0, 1, 0);            // front / back
    if (a.x >= a.y && a.x > a.z) uAxis = float3(0, 0, 1);               // sides
    else if (a.y > a.z) vAxis = float3(0, 0, 1);                        // top / bottom
    bool turn = _MapMode > 2.5h && _MapMode < 3.5h;
    if (_MapMode > 1.5h && _MapMode < 2.5h)
    {
        float3 s = ToonObjectScale();
        turn = dot(vAxis, s) > dot(uAxis, s);
    }
    if (turn) { float3 t = uAxis; uAxis = vAxis; vAxis = t; }
    bool fit = _MapMode > 3.5h;
    float k = fit ? 1 : _MapScale;
    float2 uv = float2(dot(p, uAxis), dot(p, vAxis)) * k + (fit ? 0.5 : 0);
    // gradients from the unswitched position: no mip seam where the chosen face changes
    return SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uv, float2(dot(dx, uAxis), dot(dx, vAxis)) * k, float2(dot(dy, uAxis), dot(dy, vAxis)) * k);
}

// everything but direct light: the lightmap on baked scenery, else light probes / the scene's ambient
half3 ToonAmbient(ToonVaryings i, float3 n)
{
    #if defined(LIGHTMAP_ON)
    half3 fill = lerp(_ToonFillMid.rgb, n.y > 0 ? _ToonFillSky.rgb : _ToonFillGround.rgb, abs(n.y));
    return SampleLightmap(i.uvLM, n) * (1 + _ToonBakeShift.rgb) * (1 - _ToonBakeShift.w) + fill;
    #else
    return SampleSH(n) * (1 + _ToonBakeShift.rgb);
    #endif
}

// baked shadows of the still scenery: from the shadow mask on baked scenery, from the light probes on everything else
half4 ToonBakedShadow(ToonVaryings i)
{
    #if defined(LIGHTMAP_ON)
    float2 uv = i.uvLM;
    #else
    float2 uv = 0;
    #endif
    half4 mask = SAMPLE_SHADOWMASK(uv);
    return mask;
}

half4 ToonFrag(ToonVaryings i) : SV_Target
{
    half4 map = ToonBaseMap(i);
    half4 albedo = map * _BaseColor;
    float3 n = normalize(i.normalWS);

    // height gradient: darker at the base, a touch lighter at the top
    half k = _Gradient * _ToonGradient;
    albedo.rgb *= lerp(1 - 0.45h * k, 1 + 0.12h * k, i.height);

    // soft cel patches (two octaves of value noise snapped into two tones), cool in the darker patches
    if (_Noise > 0.001h)
    {
        float2 q = i.positionWS.xz * _NoiseScale;
        half nz = (half)(ToonNoise(q) * 0.65 + ToonNoise(q * 3.1 + 17.0) * 0.35);
        half patch = smoothstep(0.42h, 0.58h, nz);
        albedo.rgb *= lerp(half3(0.93h, 0.96h, 1.0h), half3(1.02h, 1.02h, 1.0h), lerp(1, patch, _Noise));
    }

    float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
    Light mainLight = GetMainLight(shadowCoord, i.positionWS, ToonBakedShadow(i));
    half lit = ToonAmount(mainLight, n);
    half3 tint = lerp(half3(1, 1, 1), _ToonShadowTint.rgb, _ShadowTintMul);
    half3 light = ToonAmbient(i, n) * lerp(tint, half3(1, 1, 1), lit) + mainLight.color * lit;

    #if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;   // the clustered (Forward+) light loop reads these two
    inputData.positionWS = i.positionWS;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
    uint count = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(count)
        Light l = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
        light += l.color * ToonAmount(l, n);
    LIGHT_LOOP_END
    #endif

    half3 col = MixFog(albedo.rgb * light + _EmissionColor.rgb * lerp(half3(1, 1, 1), map.rgb, _EmitMap), i.fog);
    return half4(col, 1);
}

// inverted hull: back faces pushed out along the (smoothed) normal; width as for SkiSafe/Pip Outline
struct OutlineVaryings { float4 positionCS : SV_POSITION; half fog : TEXCOORD0; };

OutlineVaryings OutlineVert(ToonAttributes v)
{
    OutlineVaryings o;
    float4 cs = TransformObjectToHClip(v.positionOS.xyz);
    float3 nOS = normalize(lerp(v.normalOS, v.tangentOS.xyz, _SmoothTangent) + 1e-6);   // tangent = baked smooth normal
    float3 nCS = mul((float3x3)UNITY_MATRIX_VP, TransformObjectToWorldNormal(nOS));
    float widest = _ToonOutline.x * 2;
    float width = clamp(_ToonOutline.y * abs(UNITY_MATRIX_P._m11) / cs.w, min(3 / _ScreenParams.y, widest), widest);
    float2 offset = normalize(nCS.xy + 1e-5) * width * cs.w;
    offset.x *= _ScreenParams.y / _ScreenParams.x;
    cs.xy += offset;
    if (_ToonOutline.x <= 0) cs = float4(0, 0, 0, 0);   // outline off: degenerate, draws nothing
    o.positionCS = cs;
    o.fog = ComputeFogFactor(cs.z);
    return o;
}

half4 OutlineFrag(OutlineVaryings i) : SV_Target { return half4(MixFog(_ToonOutlineColor.rgb, i.fog), 1); }

float3 _LightDirection;
float4 ToonShadowVert(float4 positionOS : POSITION, float3 normalOS : NORMAL) : SV_POSITION
{
    float3 ws = TransformObjectToWorld(positionOS.xyz);
    float3 n = TransformObjectToWorldNormal(normalOS);
    return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, n, _LightDirection)));
}

#endif
