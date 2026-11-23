#ifndef HOSHADER_ENDFIELD_CHARACTER_FUR_ROLE_SHADOW_INCLUDED
#define HOSHADER_ENDFIELD_CHARACTER_FUR_ROLE_SHADOW_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
// The old opaque Gather16 remains available only for a diagnostic A/B. It is
// not the original Fur role consumer, and its result must not be quantized to RG8.
#include "EndfieldCharacterShadowFilter.hlsl"
Texture2D<float> _EndfieldFurRoleDepthAtlas;
float4x4 _EndfieldFurRoleWorldToShadow;
float4 _EndfieldFurRoleLightRay, _EndfieldFurRoleBias;
float4 _EndfieldFurRoleAtlasInfo, _EndfieldFurRoleTile;
float _EndfieldFurRoleStrength, _EndfieldFurRoleShadowValid;
float _EndfieldFurLegacyRoleForDiagnostics;

float EndfieldFurRoleCompare(float2 uv, float depth)
{
    return _EndfieldFurRoleDepthAtlas.SampleCmpLevelZero(sampler_LinearClampCompare, uv, depth);
}

// Original PS 587dae3af5b76673 t5/s2: nine hardware comparisons reconstruct
// a 5x5 tent. Role bias has neither the Spot normal-bias x5 nor its fade.
float EndfieldCurrentFurRoleVisibility(float3 positionWS, float3 normalWS)
{
    precise float3 light = _EndfieldFurRoleLightRay.xyz;
    precise float grazing = 1.0 - min(max(dot(normalWS, light), 0.0), .8999999761581421);
    precise float2 bias = grazing * _EndfieldFurRoleBias.xy;
    precise float3 world = mad(normalWS, bias.y, mad(-light, bias.x, positionWS));
    // Preserve the source Y-mul, X-mad, Z-mad, translation-add order.
    precise float3 shadow = world.y * float3(_EndfieldFurRoleWorldToShadow[0][1], _EndfieldFurRoleWorldToShadow[1][1], _EndfieldFurRoleWorldToShadow[2][1]);
    shadow = mad(world.x, float3(_EndfieldFurRoleWorldToShadow[0][0], _EndfieldFurRoleWorldToShadow[1][0], _EndfieldFurRoleWorldToShadow[2][0]), shadow);
    shadow = mad(world.z, float3(_EndfieldFurRoleWorldToShadow[0][2], _EndfieldFurRoleWorldToShadow[1][2], _EndfieldFurRoleWorldToShadow[2][2]), shadow);
    shadow += float3(_EndfieldFurRoleWorldToShadow[0][3], _EndfieldFurRoleWorldToShadow[1][3], _EndfieldFurRoleWorldToShadow[2][3]);
    shadow.z = max(shadow.z, .009999999776482582);
    if (shadow.z >= 1.0 || any(shadow.xy <= 0) || any(shadow.xy >= 1)) return 1;
    precise float2 uv = mad(shadow.xy, _EndfieldFurRoleTile.zw, _EndfieldFurRoleTile.xy);
    precise float4 info = _EndfieldFurRoleAtlasInfo;
    precise float2 center = floor(mad(uv, info.zw, .5));
    precise float2 f = mad(uv, info.zw, -center);
    precise float2 a = f + .5, b = f + 1, inv = 1 - f, neg = min(f, 0), pos = max(f, 0);
    precise float2 A = inv * .1599999964237213;
    precise float2 B = (mad(-pos, pos, b) + 1) * .1599999964237213;
    precise float2 C = (a*a) * .07999999821186066;
    precise float2 D = (mad(-neg, neg, inv) + 1) * .1599999964237213;
    precise float2 w2 = C + b * .1599999964237213;
    precise float2 w0 = A + mad(a*a, .5, -f) * .1599999964237213;
    precise float2 w1 = B + D;
    precise float2 o0 = (A/w0 - 2.5) * info.xy;
    precise float2 o1 = (B/w1 - .5) * info.xy;
    precise float2 o2 = (C/w2 + 1.5) * info.xy;
    precise float2 baseUV = center * info.xy;
    precise float s00 = EndfieldFurRoleCompare(baseUV + float2(o0.x, o0.y), shadow.z);
    precise float s10 = EndfieldFurRoleCompare(baseUV + float2(o1.x, o0.y), shadow.z);
    precise float s20 = EndfieldFurRoleCompare(baseUV + float2(o2.x, o0.y), shadow.z);
    precise float s01 = EndfieldFurRoleCompare(baseUV + float2(o0.x, o1.y), shadow.z);
    precise float s11 = EndfieldFurRoleCompare(baseUV + float2(o1.x, o1.y), shadow.z);
    precise float s21 = EndfieldFurRoleCompare(baseUV + float2(o2.x, o1.y), shadow.z);
    precise float s02 = EndfieldFurRoleCompare(baseUV + float2(o0.x, o2.y), shadow.z);
    precise float s12 = EndfieldFurRoleCompare(baseUV + float2(o1.x, o2.y), shadow.z);
    precise float s22 = EndfieldFurRoleCompare(baseUV + float2(o2.x, o2.y), shadow.z);
    precise float firstSix = mad(w2.x*w1.y, s21, mad(w1.x*w1.y, s11, mad(w0.x*w1.y, s01,
        mad(w2.x*w0.y, s20, mad(w0.x*w0.y, s00, s10*(w1.x*w0.y))))));
    precise float filtered = mad(w2.x*w2.y, s22, mad(w1.x*w2.y, s12, mad(w0.x*w2.y, s02, firstSix)));
    return min(filtered, 1.0);
}

float EndfieldFurRoleStrengthened(float3 positionWS, float3 geometricNormal, uint2 pixel)
{
    if (_EndfieldFurRoleShadowValid < .5) return 1.0;
    // Positive controls prove that the actual Fur Forward consumes this input.
    if (_EndfieldFurLegacyRoleForDiagnostics > 1.5)
        return _EndfieldFurLegacyRoleForDiagnostics > 2.5 ? 1.0 : 0.0;
    float raw = _EndfieldFurLegacyRoleForDiagnostics > .5
        ? EndfieldCurrentRoleVisibility(positionWS, geometricNormal, pixel)
        : EndfieldCurrentFurRoleVisibility(positionWS, geometricNormal);
    return mad(_EndfieldFurRoleStrength, raw - 1.0, 1.0);
}
#endif
