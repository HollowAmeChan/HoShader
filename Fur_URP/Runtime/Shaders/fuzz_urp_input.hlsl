#ifndef HOSHADER_FUZZ_INPUT_INCLUDED
#define HOSHADER_FUZZ_INPUT_INCLUDED
#include "../../ShaderLibrary/AO/HoAmbientOcclusion.hlsl"
#include "../../ShaderLibrary/Specular/HoSpecular.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"

TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
TEXTURE2D(_DensityMap); SAMPLER(sampler_DensityMap);
TEXTURE2D(_LengthMap); SAMPLER(sampler_LengthMap);
TEXTURE2D(_DirectionMap); SAMPLER(sampler_DirectionMap);
TEXTURE2D(_RoughnessMap); SAMPLER(sampler_RoughnessMap);
TEXTURE2D(_TransmissionMap); SAMPLER(sampler_TransmissionMap);

TEXTURE2D(_ShadowStrengthMask);
TEXTURE2D(_ShadowReceiveMask);
TEXTURE2D(_ShadowColorTex);
TEXTURE2D(_Shadow2ndColorTex);
TEXTURE2D(_Shadow3rdColorTex);

// Fixed layout shared by every pass and every local keyword variant.
CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
half4 _BaseColor;
half4 _TipColor;
float4 _FurDirection;
float _EnableFuzz;
float _FurLength;
float _LayerCount;
float _FurTiling;
float _FurWidth;
float _FurDensity;
float _LengthVariation;
float _TipTaper;
float _DirectionStrength;
float _DirectionRandom;
float _Bend;
float _Gravity;
float _Seed;
half _NormalScale;
half _TipColorStrength;
half _EnableFuzzLighting;
half _Roughness;
half _SpecularStrength;
half _SheenStrength;
half _Transmission;
half _RootOcclusion;
half _ReceiveShadows;
half _CoverageCutoff;
half _AlphaToCoverage;
half _Cull;
half _DebugMode;
    #include "../../ShaderLibrary/Shadow/HoThreeBandShadowParameters.hlsl"
float _AdditionalLightStrength;
float _AdditionalLightSaturation;
float _AdditionalLightSpecular;
float _AdditionalLightLimit;
CBUFFER_END

float2 FuzzUV(float2 uv) { return uv * _BaseMap_ST.xy + _BaseMap_ST.zw; }

float3 FuzzHash(float2 cell)
{
    float3 p = frac(float3(cell.xyx) * float3(0.1031, 0.1030, 0.0973) + _Seed * 0.0137);
    p += dot(p, p.yxz + 33.33);
    return frac((p.xxy + p.yzz) * p.zyx);
}

struct FuzzSample
{
    half coverage;
    float2 flowUV;
};

// Density 1 fills three independent root sets. Above twelve sets, increase spatial
// frequency instead of increasing per-pixel loop counts. Artistic values remain extensible.
// Each root keeps its seed and its slanted centerline through all shell heights.
FuzzSample FuzzEvaluate(float2 uv, float height)
{
    FuzzSample result = (FuzzSample)0;
    if (height <= 0.0) { result.coverage = 1.0h; return result; }
    float density = max(_FurDensity, 0.0) * saturate(SAMPLE_TEXTURE2D(_DensityMap, sampler_DensityMap, uv).r);
    float localLength = saturate(SAMPLE_TEXTURE2D(_LengthMap, sampler_LengthMap, uv).r);
    if (density <= 0.0001 || localLength <= 0.0001 || _FurLength <= 0.0 || _FurWidth <= 0.0) return result;
    float rootBudget = density * 3.0;
    float sampledBudget = min(rootBudget, 12.0);
    float frequencyScale = sqrt(max(rootBudget / 12.0, 1.0));
    float frequency = max(_FurTiling, 1.0) * frequencyScale;
    float2 p = uv * frequency;
    float2 cell = floor(p);
    float2 local = frac(p);
    float footprint = max(length(fwidth(p)), 0.001);
    float randomAmount = max(_DirectionRandom, 0.0);
    // Normalize increasing random strength into a bounded direction cone. Strong
    // randomness changes the direction, never the cost of an unbounded root search.
    float spread = 0.65 * (1.0 - rcp(1.0 + randomAmount));
    float bend = sign(_Bend) * (1.0 - rcp(1.0 + abs(_Bend)));
    float curve = height + bend * height * height;
    float baseRadius = max(_FurWidth, 0.0) * 0.5 * frequencyScale;
    int reach = clamp((int)ceil(min(baseRadius, 1.0) + spread * abs(curve)), 1, 2);
    uint sets = min((uint)ceil(sampledBudget), 12u);
    float wideTip = saturate(1.0 - height);
    float wideRadius = baseRadius * (_TipTaper > 0.0 ? pow(wideTip, _TipTaper) : 1.0);
    float life = _LengthVariation > 0.0001
        ? saturate(wideTip / (0.45 * saturate(_LengthVariation))) : 1.0;
    float statisticalCoverage = 1.0 - exp(-min(PI * wideRadius * wideRadius * sampledBudget * life, 80.0));
    if (wideRadius >= 1.2) { result.coverage = (half)statisticalCoverage; return result; }
    [loop] for (uint set = 0; set < sets; ++set)
    [loop] for (int y = -reach; y <= reach; ++y)
    [loop] for (int x = -reach; x <= reach; ++x)
    {
        float2 offset = float2(x, y);
        float2 root = cell + offset + float2(set * 37.23, set * 91.79);
        float3 random = FuzzHash(root);
        float alive = step(random.z, saturate(sampledBudget - (float)set));
        if (alive <= 0.0) continue;
        float strandLength = lerp(1.0, lerp(0.55, 1.0, random.x), saturate(_LengthVariation));
        if (height >= strandLength) continue;
        float tip = saturate(1.0 - height / max(strandLength, 0.001));
        float taper = _TipTaper > 0.0 ? pow(tip, _TipTaper) : 1.0;
        float radius = baseRadius * taper;
        float3 randomDirection = FuzzHash(root + float2(19.17, 47.31));
        float angle = randomDirection.x * TWO_PI;
        float2 slope = float2(cos(angle), sin(angle)) * sqrt(randomDirection.y) * spread;
        float2 center = offset + 0.2 + random.xy * 0.6 + slope * curve;
        float distanceToRoot = length(local - center);
        float edge = saturate((radius - distanceToRoot) / footprint + 0.5);
        if (edge > result.coverage)
        {
            result.coverage = (half)edge;
            result.flowUV = slope * (1.0 + 2.0 * bend * height) / frequency;
        }
    }
    // Very wide fibers are mostly unresolved overlap. Blend towards statistical
    // disk coverage rather than querying an ever larger grid of distant roots.
    result.coverage = lerp(result.coverage, (half)statisticalCoverage, smoothstep(0.65, 1.2, wideRadius));
    return result;
}

half FuzzClip(float2 uv, float height)
{
    half coverage = FuzzEvaluate(uv, height).coverage;
    clip(coverage - max(_CoverageCutoff, 0.001h));
    return coverage;
}
#endif
