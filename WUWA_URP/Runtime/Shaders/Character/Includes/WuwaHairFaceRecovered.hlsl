#ifndef HOSHADER_WUWA_HAIR_FACE_RECOVERED_INCLUDED
#define HOSHADER_WUWA_HAIR_FACE_RECOVERED_INCLUDED

// Exact active dry-material paths from captured PS 65e8d9f9fda1f87b (hair)
// and ff25136a3f587aef (face). This produces the native deferred material
// inputs, not final lighting. Native vectors use Unreal's X/Y/Z basis.
// Caller declares _HairUVTex, _HairNoiseTex, _HairRampTex,
// _VariantMaskTex and _RampTex with their sampler_<texture> samplers.
// Imported PNGs have their vertical axis reversed relative to native DDS.
struct WuwaRecoveredToonData
{
    float3 baseColor;       // Native MRT3 RGB, dry path.
    float3 subsurfaceColor;// Native MRT2 RGB before sqrt encoding.
    float3 emission;        // Native MRT0 RGB, without scene pre-exposure.
    float materialShadow;   // Native MRT1.z, not ambient occlusion.
    float2 rampUV;
    float3 bandUV;
};

float2 WuwaHairFaceTextureUV(float2 nativeUV)
{
    return float2(nativeUV.x, 1.0 - nativeUV.y);
}

float3 WuwaHairFaceNormalize(float3 v)
{
    return v * rsqrt(max(dot(v, v), 1e-20));
}

float2 WuwaHairFaceNormalize2(float2 v)
{
    return v * rsqrt(max(dot(v, v), 1e-20));
}

float WuwaHairFaceSmooth(float value, float lower, float upper)
{
    float t = saturate((value - lower) / max(upper - lower, 1e-20));
    return t * t * (3.0 - 2.0 * t);
}

float3 WuwaHairFaceDesaturate(float3 value, float amount)
{
    return lerp(value, dot(value, float3(0.3, 0.589999974, 0.109999999)), amount);
}

float WuwaHairFaceSelect5(float region, float4 values, float fifth)
{
    return dot(float4(region == 0.0, region == 1.0, region == 2.0, region == 3.0), values)
        + (region == 4.0 ? fifth : 0.0);
}

// Both captured shaders use original vertex normals, with no normal map.
// Hair uses floor(5*FTM.a), whereas face uses the RegionID texture nibbles.
float WuwaHairNativeRegion(float typeMaskAlpha)
{
    return floor(5.0 * min(0.99000001, typeMaskAlpha));
}

float3 WuwaRecoverHairFaceBase(float4 baseSample, float4 typeMaskSample,
    float region, bool face, float4 materialCB[192],
    out float skinWeight, out float decodedShadow, out float emissionMask,
    out float damageSkinMask)
{
    int damageRegister = face ? 81 : 102;
    int skinRegister = face ? 82 : 103;
    int faceAniRegister = face ? 83 : 104;
    int decodeRegister = face ? 84 : 105;
    float damage = materialCB[damageRegister].z * (typeMaskSample.b - 0.5);
    damageSkinMask = saturate(2.00803208 * materialCB[damageRegister].w
        * (damage - 0.00199997425));
    float skinRange = region + 0.5 >= materialCB[skinRegister].z
        && materialCB[skinRegister].y >= region - 0.5 ? 1.0 : 0.0;
    float skinMask = max(skinRange, damageSkinMask);
    skinWeight = lerp(materialCB[faceAniRegister].w, 1.0, skinMask);
    float3 tint = lerp(1.0, materialCB[9].rgb, skinWeight);
    float3 dirtyTint = lerp(materialCB[14].rgb, materialCB[13].rgb, skinMask);
    float dirtyWeight = saturate(1.0 - (1.0 - saturate(2.0 * (damage + 0.5)))
        * materialCB[decodeRegister].x);
    dirtyTint = lerp(dirtyTint, 1.0, dirtyWeight);
    float3 baseColor = lerp(baseSample.rgb, materialCB[16].rgb, damageSkinMask)
        * dirtyTint * materialCB[17].rgb * tint;
    decodedShadow = clamp(baseSample.a, 0.0, materialCB[decodeRegister].y)
        / materialCB[decodeRegister].y;
    emissionMask = (clamp(baseSample.a, materialCB[decodeRegister].z, 1.0)
        - materialCB[decodeRegister].z) / (1.0 - materialCB[decodeRegister].z);
    return baseColor;
}

float3 WuwaHairNativeHue(float2 nativeUV, float3 nativeNormal,
    float3 nativeViewDir, float4 materialCB[192])
{
    float ndv = dot(nativeNormal, nativeViewDir);
    float3 halfUp = WuwaHairFaceNormalize(nativeViewDir + float3(0.0, 0.0, 1.0));
    float n = lerp(ndv, dot(halfUp, nativeNormal), materialCB[106].x);
    n = abs(n) <= 2.98023295e-8 ? 0.0 : min(1.0, pow(abs(n), materialCB[106].y));
    n = lerp(n, 1.0 - n, materialCB[106].z);
    float angle = lerp(nativeUV.x * materialCB[106].w + n,
        materialCB[106].w * n, materialCB[107].x);
    angle = 6.28318548 * (angle + materialCB[107].y);
    const float3 axis = float3(0.577350259, 0.577350259, 0.577350259);
    float3 axial = dot(axis, materialCB[21].rgb) * axis;
    float3 radial = materialCB[21].rgb - axial;
    float sine, cosine;
    sincos(angle, sine, cosine);
    // Native decompiler's swizzle sequence equals cross(axis, radial).
    return axial + radial * cosine + cross(axis, radial) * sine;
}

float3 WuwaHairNativeBands(float2 nativeUV, float ndv, float viewFacingXZ,
    float viewHeadDot, float4 materialCB[192])
{
    float2 hairUV = SAMPLE_TEXTURE2D(_HairUVTex, sampler_HairUVTex,
        WuwaHairFaceTextureUV(nativeUV)).rg;
    float3 coordinate = hairUV.y - materialCB[28].xyz * viewHeadDot
        + (1.0 - saturate(ndv)) * materialCB[29].xyz;
    float3 above = step(materialCB[30].xyz, coordinate);
    float3 noiseSelector = above * materialCB[32].xyz + materialCB[34].xyz;
    float noise0 = SAMPLE_TEXTURE2D(_HairNoiseTex, sampler_HairNoiseTex,
        WuwaHairFaceTextureUV(float2(hairUV.x * materialCB[113].w + materialCB[114].x, 0.5))).r;
    float noise1 = SAMPLE_TEXTURE2D(_HairNoiseTex, sampler_HairNoiseTex,
        WuwaHairFaceTextureUV(float2(hairUV.x * materialCB[114].z + materialCB[114].w, 0.5))).r;
    noise0 = (noise0 * 2.0 - 1.0) * materialCB[114].y;
    noise1 = (noise1 * 2.0 - 1.0) * materialCB[115].x;
    float3 noise = lerp(noise0, noise1, noiseSelector);
    float3 facing = clamp(materialCB[38].xyz * (2.0 * viewFacingXZ - 1.0)
        + 1.0 - viewFacingXZ, materialCB[39].xyz, 1.0);
    float3 lower = materialCB[30].xyz - materialCB[40].xyz * facing;
    float3 upper = materialCB[30].xyz + materialCB[40].xyz * facing;
    // Band 2 has zero width in the captured materials. Its noise is zero;
    // use a safe denominator only for that inactive 0/0 computation.
    float3 distanceToCenter = saturate(abs(coordinate - materialCB[30].xyz)
        / max(abs(materialCB[40].xyz), 1e-20));
    float3 mute = 1.0 + materialCB[43].xyz * (distanceToCenter - 1.0);
    noise *= mute * lerp(materialCB[42].xyz, materialCB[41].xyz, above);
    return saturate((coordinate + noise - lower) / max(upper - lower, 0.0001));
}

float3 WuwaHairNativeBlend(float3 baseColor, float3 rampSample,
    float3 hue, float mask, float intensity, float useAdd)
{
    float3 multiplier = 1.0 + mask * (2.0 * rampSample * hue - 1.0);
    float3 amount = mask * hue * intensity;
    float3 contrast = rampSample * 2.0 - 1.0;
    float3 screen = 1.0 - (1.0 - amount * contrast) * (1.0 - baseColor);
    float3 add = baseColor + amount * contrast;
    float3 bright = lerp(screen, add, useAdd);
    return lerp(baseColor * multiplier, bright, step(0.5, rampSample));
}

float WuwaHairFaceHorizontalViewLight(float3 nativeLightDir, float3 nativeViewDir)
{
    float d = dot(WuwaHairFaceNormalize2(nativeLightDir.xy),
        WuwaHairFaceNormalize2(nativeViewDir.xy));
    float t = (clamp(d, -1.0, -0.25) + 1.0) * 1.33333337;
    return t * t;
}

WuwaRecoveredToonData WuwaRecoverHairSurface(float2 nativeUV,
    float4 baseSample, float4 typeMaskSample, float3 nativeNormal,
    float3 nativeViewDir, float2 normalViewXZ, float2 viewViewXZ,
    float viewHeadDot, float3 nativeLightDir, float nativeLightEnable,
    float4 materialCB[192])
{
    WuwaRecoveredToonData result = (WuwaRecoveredToonData)0;
    float region = WuwaHairNativeRegion(typeMaskSample.a);
    float skinWeight, decodedShadow, emissionMask, damageMask;
    float3 baseColor = WuwaRecoverHairFaceBase(baseSample, typeMaskSample,
        region, false, materialCB, skinWeight, decodedShadow, emissionMask, damageMask);
    float ndv = dot(nativeNormal, nativeViewDir);
    float facing = dot(WuwaHairFaceNormalize2(normalViewXZ), viewViewXZ);
    result.bandUV = WuwaHairNativeBands(nativeUV, ndv, facing, viewHeadDot, materialCB);
    float3 hue = WuwaHairNativeHue(nativeUV, nativeNormal, nativeViewDir, materialCB);
    float4 selectHue = float4(materialCB[117].z == 0.0, materialCB[117].z == 1.0,
        materialCB[117].z == 2.0, materialCB[117].z == 3.0);
    float3 bandEnvelope = 1.0 - abs(result.bandUV - 0.5) * 2.0;
    float hueAmount = dot(float4(1.0, bandEnvelope), selectHue);
    float3 hueDelta = (hue * materialCB[107].z - 1.0) * hueAmount;
    float3 baseHue = 1.0 + selectHue.x * hueDelta;
    float3 hue0 = 1.0 + selectHue.y * hueDelta;
    float3 hue1 = 1.0 + selectHue.z * hueDelta;
    float3 hue2 = 1.0 + selectHue.w * hueDelta;
    float2 rim = SAMPLE_TEXTURE2D(_HairRampTex, sampler_HairRampTex,
        WuwaHairFaceTextureUV(float2(saturate(ndv), 0.875))).rg;
    float3 rimMask = lerp(rim.x, rim.y,
        float3(materialCB[117].w, materialCB[118].xy));
    float3 hairMask = SAMPLE_TEXTURE2D(_VariantMaskTex, sampler_VariantMaskTex,
        WuwaHairFaceTextureUV(nativeUV)).rgb;
    float3 mask = rimMask * lerp(hairMask.r, hairMask.b,
        float3(materialCB[118].zw, materialCB[119].x));
    float offset = hairMask.g * materialCB[125].y;
    offset = offset <= 2.98023295e-8 ? 0.0 : exp2(log2(offset) * materialCB[125].z) * materialCB[125].w;
    float halfLambert = dot(nativeNormal, nativeLightDir) * 0.5 + 0.5 + offset;
    float solid = min(materialCB[121].y, decodedShadow) / materialCB[121].z;
    solid = (clamp(solid, materialCB[122].x, materialCB[121].w)
        - materialCB[122].x) / materialCB[122].z;
    // cb4[123].yzw and cb4[124].x form the first four widths.
    float width = WuwaHairFaceSelect5(region,
        float4(materialCB[123].yzw, materialCB[124].x), materialCB[124].y);
    width = lerp(materialCB[124].z, materialCB[124].z * width, materialCB[124].w);
    float lightWeight = solid * WuwaHairFaceSmooth(halfLambert,
        materialCB[125].x - width, materialCB[125].x + width);
    float3 intensity = lerp(materialCB[47].xyz, materialCB[46].xyz, lightWeight);
    float3 ramp0 = SAMPLE_TEXTURE2D(_HairRampTex, sampler_HairRampTex,
        WuwaHairFaceTextureUV(float2(result.bandUV.x, 0.125))).rgb;
    float3 ramp1 = SAMPLE_TEXTURE2D(_HairRampTex, sampler_HairRampTex,
        WuwaHairFaceTextureUV(float2(result.bandUV.y, 0.375))).rgb;
    float3 ramp2 = SAMPLE_TEXTURE2D(_HairRampTex, sampler_HairRampTex,
        WuwaHairFaceTextureUV(float2(result.bandUV.z, 0.625))).rgb;
    float3 color = WuwaHairNativeBlend(baseColor * baseHue, ramp0, hue0,
        mask.x, intensity.x, materialCB[126].w);
    color = WuwaHairNativeBlend(color, ramp1, hue1, mask.y, intensity.y, materialCB[126].w);
    color = WuwaHairNativeBlend(color, ramp2, hue2, mask.z, intensity.z, materialCB[126].w);
    result.emission = max(color - 1.0, 0.0) * materialCB[127].x
        + materialCB[18].rgb * baseColor * emissionMask;
    result.baseColor = WuwaHairFaceDesaturate(saturate(materialCB[138].x * color), materialCB[139].x);
    float rampX = saturate(materialCB[150].x + halfLambert);
    rampX = lerp(min(materialCB[150].y, rampX), rampX, solid);
    result.rampUV = float2(rampX, materialCB[151].x);
    float3 ramp = SAMPLE_TEXTURE2D(_RampTex, sampler_RampTex, WuwaHairFaceTextureUV(result.rampUV)).rgb;
    float rampIntensity = materialCB[151].y * step(0.05, nativeLightEnable);
    result.subsurfaceColor = saturate(WuwaHairFaceDesaturate(lerp(
        lerp(materialCB[97].rgb, materialCB[96].rgb, skinWeight), ramp, rampIntensity), materialCB[139].x));
    float viewWeight = WuwaHairFaceHorizontalViewLight(nativeLightDir, nativeViewDir);
    float shadowFacing = viewWeight * (1.0 - solid) + solid;
    result.materialShadow = (1.0 - (1.0 - shadowFacing) * materialCB[151].z)
        * (0.5 + 0.5 * lightWeight);
    return result;
}

float2 WuwaFaceNativeHeadLight(float3 nativeLightDir, float4 primitiveCB[64])
{
    float2 headLight = float2(
        primitiveCB[27].w * nativeLightDir.x + primitiveCB[28].z * nativeLightDir.y + primitiveCB[29].y * nativeLightDir.z,
        primitiveCB[28].x * nativeLightDir.x + primitiveCB[28].w * nativeLightDir.y + primitiveCB[29].z * nativeLightDir.z);
    return WuwaHairFaceNormalize2(headLight);
}

float WuwaHairFaceSignedFrac(float v)
{
    return v >= 0.0 ? frac(v) : -frac(-v);
}

float2 WuwaFaceSdfUV(float2 nativeUV, float2 normalizedHeadLightXY,
    float4 primitiveCB[64], float4 materialCB[192], out float lightThreshold)
{
    float overrideAngle = primitiveCB[29].w;
    float overrideHalf = saturate(2.0 * WuwaHairFaceSignedFrac(floor(overrideAngle) * 0.5));
    float mirror = normalizedHeadLightXY.y <= 0.0 ? 1.0 : 0.0;
    mirror = lerp(mirror, overrideHalf, primitiveCB[30].x);
    float2 uv = float2(lerp(nativeUV.x, 1.0 - nativeUV.x, mirror), nativeUV.y);
    float2 pitchUV = float2(nativeUV.x,
        nativeUV.y * 0.5 + (materialCB[103].w >= 0.0 ? 0.0 : 0.5));
    uv = lerp(uv, pitchUV, materialCB[104].x >= 0.001 ? 1.0 : 0.0);
    float fracAngle = WuwaHairFaceSignedFrac(overrideAngle);
    float overrideThreshold = overrideHalf * (1.0 - 2.0 * fracAngle) + fracAngle;
    lightThreshold = lerp(0.5 * (1.0 - normalizedHeadLightXY.x),
        overrideThreshold, primitiveCB[30].x);
    return uv;
}

WuwaRecoveredToonData WuwaRecoverFaceSurface(float2 nativeUV,
    float4 baseSample, float4 typeMaskSample, float region,
    float3 nativeViewDir, float3 nativeLightDir, float nativeLightEnable,
    float4 primitiveCB[64], float4 materialCB[192])
{
    WuwaRecoveredToonData result = (WuwaRecoveredToonData)0;
    float skinWeight, decodedShadow, emissionMask, damageMask;
    float3 baseColor = WuwaRecoverHairFaceBase(baseSample, typeMaskSample,
        region, true, materialCB, skinWeight, decodedShadow, emissionMask, damageMask);
    float2 headLight = WuwaFaceNativeHeadLight(nativeLightDir, primitiveCB);
    float lightThreshold;
    float2 sdfUV = WuwaFaceSdfUV(nativeUV, headLight, primitiveCB, materialCB, lightThreshold);
    float4 sdf = SAMPLE_TEXTURE2D(_VariantMaskTex, sampler_VariantMaskTex,
        WuwaHairFaceTextureUV(sdfUV));
    float2 animationUV = frac((materialCB[59].xy + nativeUV) * float2(0.5, 0.25));
    float animationEnabled = materialCB[100].z >= 0.1 ? 1.0 : 0.0;
    animationUV = lerp(nativeUV, animationUV, animationEnabled);
    float animationSample = SAMPLE_TEXTURE2D(_VariantMaskTex, sampler_VariantMaskTex,
        WuwaHairFaceTextureUV(animationUV)).g;
    float animationMask = lerp(1.0, animationSample, animationEnabled);
    float animation = WuwaHairFaceSmooth(animationMask, materialCB[102].x, materialCB[101].w);
    float3 emissionBase = baseColor;
    baseColor *= lerp(materialCB[98].w, materialCB[99].x, animation);
    float shadowWeight = min(materialCB[105].z, decodedShadow) / materialCB[105].w;
    float animationWeight = 1.0 + materialCB[106].x *
        ((materialCB[101].w - materialCB[102].x) * animation - 1.0);
    shadowWeight *= animationWeight;
    float sdfPower = sdf.b <= 2.98023295e-8 ? 0.0 : exp2(log2(sdf.b) * 1.5);
    float rampX = saturate(materialCB[105].x + 0.5 * (sdfPower + lightThreshold));
    rampX = lerp(min(materialCB[105].y, rampX), rampX, shadowWeight);
    float4 select = float4(region == 0.0, region == 1.0, region == 2.0, region == 3.0);
    select.x = max(select.x, damageMask);
    select.yzw = min(select.yzw, 1.0 - damageMask);
    float select4 = min(region == 4.0 ? 1.0 : 0.0, 1.0 - damageMask);
    float row = dot(select, float4(materialCB[106].yzw, materialCB[107].x) * 0.2 + 0.1);
    row += select4 * (materialCB[107].y * 0.2 + 0.1);
    result.rampUV = float2(rampX, row);
    float3 ramp = SAMPLE_TEXTURE2D(_RampTex, sampler_RampTex, WuwaHairFaceTextureUV(result.rampUV)).rgb;
    float rampIntensity = dot(select, materialCB[66]) + select4 * materialCB[108].z;
    rampIntensity *= step(0.05, nativeLightEnable);
    result.baseColor = WuwaHairFaceDesaturate(saturate(
        lerp(baseColor, ramp, 0.5 * rampIntensity * skinWeight)), materialCB[108].w);
    result.subsurfaceColor = saturate(WuwaHairFaceDesaturate(lerp(
        lerp(materialCB[76].rgb, materialCB[75].rgb, skinWeight), ramp, rampIntensity), materialCB[108].w));
    result.emission = materialCB[18].rgb * emissionBase * emissionMask;
    float width = WuwaHairFaceSelect5(region, materialCB[120], materialCB[121].x);
    width = lerp(materialCB[121].y, materialCB[121].y * width, materialCB[121].z);
    float rawShadow = 0.25 * (sdf.r + sdf.a) + 0.5 * lightThreshold;
    float shadow = shadowWeight * WuwaHairFaceSmooth(rawShadow,
        materialCB[104].w - width, materialCB[104].w + width);
    float viewWeight = WuwaHairFaceHorizontalViewLight(nativeLightDir, nativeViewDir);
    float shadowFacing = viewWeight * (1.0 - decodedShadow * animation) + shadowWeight;
    result.materialShadow = (1.0 - (1.0 - shadowFacing) * materialCB[119].w)
        * (0.5 + 0.5 * shadow);
    return result;
}

#endif
