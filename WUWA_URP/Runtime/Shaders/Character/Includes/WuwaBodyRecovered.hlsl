#ifndef HOSHADER_WUWA_BODY_RECOVERED_INCLUDED
#define HOSHADER_WUWA_BODY_RECOVERED_INCLUDED

#include "WuwaSurfaceDecode.hlsl"

// Exact shared body-material equations from captured PS 9e859bf355d88069 (Up),
// 9589cc1405d5ae8d (Down), fd532c6982c312a9 (Cloth). These are local material
// terms, before the native deferred lighting consumer. All vectors involved in
// directional terms must use the ORIGINAL UE coordinate system (Z is up).
// Texture samples are arguments: the caller owns texture orientation and LOD.
// The caller declares float4 _WuwaNativeMaterial[192] before this include.
// variant: 0=Up, 1=Down, 2=Cloth. Wet/damage effects are not synthetic lighting.

struct WuwaBodyNativeParameters
{
    float4 normal;             // strength, damage intensity, damage skin, reflection normal fix
    float2 skinRange;
    float2 extraMatcapRange;
    float faceAniSkinMask;
    float dirtyIntensity;
    float3 skinColor;
    float3 dirtySkinColor;
    float3 dirtyColor;
    float3 damageSkinColor;
    float3 baseTint;
    float4 metallic0123;
    float metallic4;
    float4 roughness0123;
    float roughness4;
    float4 pbrInput;           // UseIDMetallic, MetallicIntensity, UseIDRoughness, RoughnessIntensity
    float4 alpha;              // DecodeShadowThreshold, DecodeSpecThreshold, SolidShadowProcess, SolidShadowWidth
    float4 shadow;             // ShadowProcess, ShadowWidth, ShadowWidthUseID, SolidShadow_RampPosition
    float4 shadowWidth0123;
    float shadowWidth4;
    float4 specIntensity0123;
    float specIntensity4;
    float4 specWidth0123;
    float specWidth4;
    float4 specSmooth0123;
    float specSmooth4;
    float4 matcap;             // UseTexNormal, native mip-base expression, EdgeEnvBRDFIntensity, PBRRateIntensity
    float3 matcapIntensity;    // nonmetal, metal front, metal back
    float3 matcapColor;
    float3 envSpecColor;
    float3 specColor;
    float4 rampID0123;
    float rampID4;
    float4 rampIntensity0123;
    float rampIntensity4;
    float desaturation;
    float3 subsurfaceColor;
    float3 skinSubsurfaceColor;
    float3 emissionColor;
    float solidShadowStrength;
    float2 fresnelRange;
    float hasFresnelRange;
    float4 lightOffset;         // pitch, UseLightOffset_Pitch_DYN, yaw, saturate(abs(pitch)/45)
};

// Native uniform offsets differ across compiled variants. These bindings are
// resolved from preshader target/expression mappings, never from MI defaults.
WuwaBodyNativeParameters WuwaReadBodyNativeParameters(uint variant)
{
    WuwaBodyNativeParameters p = (WuwaBodyNativeParameters)0;
    p.skinColor = _WuwaNativeMaterial[9].xyz;
    p.dirtySkinColor = _WuwaNativeMaterial[13].xyz;
    p.dirtyColor = _WuwaNativeMaterial[14].xyz;
    p.damageSkinColor = _WuwaNativeMaterial[16].xyz;
    p.baseTint = _WuwaNativeMaterial[17].xyz;
    if (variant == 0u)
    {
        p.normal = float4(_WuwaNativeMaterial[91].zw, _WuwaNativeMaterial[92].xy);
        p.skinRange = _WuwaNativeMaterial[92].wz;
        p.extraMatcapRange = _WuwaNativeMaterial[93].xy;
        p.faceAniSkinMask = _WuwaNativeMaterial[93].z;
        p.dirtyIntensity = _WuwaNativeMaterial[93].w;
        p.metallic0123 = float4(_WuwaNativeMaterial[101].z, _WuwaNativeMaterial[102].z, _WuwaNativeMaterial[103].y, _WuwaNativeMaterial[104].x);
        p.metallic4 = _WuwaNativeMaterial[104].w;
        p.roughness0123 = float4(_WuwaNativeMaterial[105].z, _WuwaNativeMaterial[106].y, _WuwaNativeMaterial[107].x, _WuwaNativeMaterial[107].w);
        p.roughness4 = _WuwaNativeMaterial[108].z;
        p.pbrInput = float4(_WuwaNativeMaterial[109].yz, _WuwaNativeMaterial[114].w, _WuwaNativeMaterial[115].x);
        p.alpha = float4(_WuwaNativeMaterial[94].xy, _WuwaNativeMaterial[110].y, _WuwaNativeMaterial[109].w);
        p.shadow = float4(_WuwaNativeMaterial[112].w, _WuwaNativeMaterial[114].yz, _WuwaNativeMaterial[134].w);
        p.shadowWidth0123 = _WuwaNativeMaterial[113];
        p.shadowWidth4 = _WuwaNativeMaterial[114].x;
        p.specIntensity0123 = float4(_WuwaNativeMaterial[115].yzw, _WuwaNativeMaterial[116].x);
        p.specIntensity4 = _WuwaNativeMaterial[116].y;
        p.specWidth0123 = float4(_WuwaNativeMaterial[116].zw, _WuwaNativeMaterial[117].xy);
        p.specWidth4 = _WuwaNativeMaterial[117].z;
        p.specSmooth0123 = float4(_WuwaNativeMaterial[117].w, _WuwaNativeMaterial[118].xyz);
        p.specSmooth4 = _WuwaNativeMaterial[118].w;
        // The native LOD path consumes cb4[120].z, which is MatcapMaxMip + 1,
        // then subtracts one in the shader before the roughness adjustment.
        p.matcap = float4(_WuwaNativeMaterial[119].y, _WuwaNativeMaterial[120].z, _WuwaNativeMaterial[119].x, _WuwaNativeMaterial[121].z);
        p.matcapIntensity = float3(_WuwaNativeMaterial[121].xy, _WuwaNativeMaterial[120].w);
        p.matcapColor = _WuwaNativeMaterial[31].xyz;
        p.envSpecColor = _WuwaNativeMaterial[32].xyz;
        p.specColor = _WuwaNativeMaterial[33].xyz;
        p.rampID0123 = _WuwaNativeMaterial[135];
        p.rampID4 = _WuwaNativeMaterial[136].x;
        p.rampIntensity0123 = _WuwaNativeMaterial[76];
        p.rampIntensity4 = _WuwaNativeMaterial[137].y;
        p.desaturation = _WuwaNativeMaterial[137].z;
        p.subsurfaceColor = _WuwaNativeMaterial[86].xyz;
        p.skinSubsurfaceColor = _WuwaNativeMaterial[85].xyz;
        p.emissionColor = _WuwaNativeMaterial[18].xyz;
        p.solidShadowStrength = _WuwaNativeMaterial[148].y;
        p.fresnelRange = 0.0;
        p.hasFresnelRange = 0.0;
        p.lightOffset = float4(_WuwaNativeMaterial[90].z, _WuwaNativeMaterial[91].xy, _WuwaNativeMaterial[112].z);
    }
    else if (variant == 1u)
    {
        p.normal = float4(_WuwaNativeMaterial[87].zw, _WuwaNativeMaterial[88].xy);
        p.skinRange = _WuwaNativeMaterial[88].wz;
        p.extraMatcapRange = _WuwaNativeMaterial[89].zw;
        p.faceAniSkinMask = _WuwaNativeMaterial[90].x;
        p.dirtyIntensity = _WuwaNativeMaterial[90].y;
        p.metallic0123 = float4(_WuwaNativeMaterial[93].w, _WuwaNativeMaterial[94].w, _WuwaNativeMaterial[95].z, _WuwaNativeMaterial[96].y);
        p.metallic4 = _WuwaNativeMaterial[97].x;
        p.roughness0123 = float4(_WuwaNativeMaterial[97].w, _WuwaNativeMaterial[98].z, _WuwaNativeMaterial[99].y, _WuwaNativeMaterial[100].x);
        p.roughness4 = _WuwaNativeMaterial[100].w;
        p.pbrInput = float4(_WuwaNativeMaterial[101].zw, _WuwaNativeMaterial[107].xy);
        p.alpha = float4(_WuwaNativeMaterial[93].xy, _WuwaNativeMaterial[102].zx);
        p.shadow = float4(_WuwaNativeMaterial[105].x, _WuwaNativeMaterial[106].zw, _WuwaNativeMaterial[125].w);
        p.shadowWidth0123 = float4(_WuwaNativeMaterial[105].yzw, _WuwaNativeMaterial[106].x);
        p.shadowWidth4 = _WuwaNativeMaterial[106].y;
        p.specIntensity0123 = float4(_WuwaNativeMaterial[107].zw, _WuwaNativeMaterial[108].xy);
        p.specIntensity4 = _WuwaNativeMaterial[108].z;
        p.specWidth0123 = float4(_WuwaNativeMaterial[108].w, _WuwaNativeMaterial[109].xyz);
        p.specWidth4 = _WuwaNativeMaterial[109].w;
        p.specSmooth0123 = _WuwaNativeMaterial[110];
        p.specSmooth4 = _WuwaNativeMaterial[111].x;
        // Down uses the same encoded +1 register at cb4[112].w.
        p.matcap = float4(_WuwaNativeMaterial[111].z, _WuwaNativeMaterial[112].w, _WuwaNativeMaterial[111].y, _WuwaNativeMaterial[113].w);
        p.matcapIntensity = float3(_WuwaNativeMaterial[113].yz, _WuwaNativeMaterial[113].x);
        p.matcapColor = _WuwaNativeMaterial[27].xyz;
        p.envSpecColor = _WuwaNativeMaterial[28].xyz;
        p.specColor = _WuwaNativeMaterial[29].xyz;
        p.rampID0123 = _WuwaNativeMaterial[126];
        p.rampID4 = _WuwaNativeMaterial[127].x;
        p.rampIntensity0123 = _WuwaNativeMaterial[72];
        p.rampIntensity4 = _WuwaNativeMaterial[128].y;
        p.desaturation = _WuwaNativeMaterial[128].z;
        p.subsurfaceColor = _WuwaNativeMaterial[82].xyz;
        p.skinSubsurfaceColor = _WuwaNativeMaterial[81].xyz;
        p.emissionColor = _WuwaNativeMaterial[22].xyz;
        p.solidShadowStrength = _WuwaNativeMaterial[139].y;
        p.fresnelRange = _WuwaNativeMaterial[89].yx;
        p.hasFresnelRange = 1.0;
        p.lightOffset = float4(_WuwaNativeMaterial[86].z, _WuwaNativeMaterial[87].xy, _WuwaNativeMaterial[104].w);
    }
    else
    {
        p.normal = float4(_WuwaNativeMaterial[111].zw, _WuwaNativeMaterial[112].xy);
        p.skinRange = _WuwaNativeMaterial[112].wz;
        p.extraMatcapRange = _WuwaNativeMaterial[114].xy;
        p.faceAniSkinMask = _WuwaNativeMaterial[114].z;
        p.dirtyIntensity = _WuwaNativeMaterial[114].w;
        p.metallic0123 = float4(_WuwaNativeMaterial[118].y, _WuwaNativeMaterial[119].y, _WuwaNativeMaterial[120].x, _WuwaNativeMaterial[120].w);
        p.metallic4 = _WuwaNativeMaterial[121].z;
        p.roughness0123 = float4(_WuwaNativeMaterial[122].y, _WuwaNativeMaterial[123].x, _WuwaNativeMaterial[123].w, _WuwaNativeMaterial[124].z);
        p.roughness4 = _WuwaNativeMaterial[125].y;
        p.pbrInput = float4(_WuwaNativeMaterial[126].xy, _WuwaNativeMaterial[131].zw);
        p.alpha = float4(_WuwaNativeMaterial[117].zw, _WuwaNativeMaterial[127].x, _WuwaNativeMaterial[126].z);
        p.shadow = float4(_WuwaNativeMaterial[129].z, _WuwaNativeMaterial[131].xy, _WuwaNativeMaterial[159].x);
        p.shadowWidth0123 = float4(_WuwaNativeMaterial[129].w, _WuwaNativeMaterial[130].xyz);
        p.shadowWidth4 = _WuwaNativeMaterial[130].w;
        p.specIntensity0123 = _WuwaNativeMaterial[132];
        p.specIntensity4 = _WuwaNativeMaterial[133].x;
        p.specWidth0123 = float4(_WuwaNativeMaterial[133].yzw, _WuwaNativeMaterial[134].x);
        p.specWidth4 = _WuwaNativeMaterial[134].y;
        p.specSmooth0123 = float4(_WuwaNativeMaterial[134].zw, _WuwaNativeMaterial[135].xy);
        p.specSmooth4 = _WuwaNativeMaterial[135].z;
        // Cloth consumes cb4[137].y, the encoded MatcapMaxMip + 1 value.
        p.matcap = float4(_WuwaNativeMaterial[136].x, _WuwaNativeMaterial[137].y, _WuwaNativeMaterial[135].w, _WuwaNativeMaterial[138].y);
        p.matcapIntensity = float3(_WuwaNativeMaterial[137].w, _WuwaNativeMaterial[138].x, _WuwaNativeMaterial[137].z);
        p.matcapColor = _WuwaNativeMaterial[27].xyz;
        p.envSpecColor = _WuwaNativeMaterial[28].xyz;
        p.specColor = _WuwaNativeMaterial[29].xyz;
        p.rampID0123 = float4(_WuwaNativeMaterial[159].yzw, _WuwaNativeMaterial[160].x);
        p.rampID4 = _WuwaNativeMaterial[160].y;
        p.rampIntensity0123 = _WuwaNativeMaterial[96];
        p.rampIntensity4 = _WuwaNativeMaterial[161].z;
        p.desaturation = _WuwaNativeMaterial[161].w;
        p.subsurfaceColor = _WuwaNativeMaterial[106].xyz;
        p.skinSubsurfaceColor = _WuwaNativeMaterial[105].xyz;
        p.emissionColor = _WuwaNativeMaterial[22].xyz;
        p.solidShadowStrength = _WuwaNativeMaterial[172].z;
        p.fresnelRange = _WuwaNativeMaterial[113].yx;
        p.hasFresnelRange = 1.0;
        p.lightOffset = float4(_WuwaNativeMaterial[110].z, _WuwaNativeMaterial[111].xy, _WuwaNativeMaterial[129].y);
    }
    return p;
}

struct WuwaBodyRegion
{
    uint low;
    uint high;
    uint selected;
    float blend;
};

WuwaBodyRegion WuwaBodyDecodeRegion(float packedRegion, float typeMaskAlpha)
{
    uint packedID = (uint)(packedRegion * 255.5);
    WuwaBodyRegion r;
    r.low = packedID & 15u;
    r.high = packedID >> 4u;
    r.blend = r.high > 0u ? typeMaskAlpha : 0.0;
    r.selected = r.high > 0u && typeMaskAlpha >= 0.5 ? r.high : r.low;
    return r;
}

float WuwaBodySelect5(float4 values0123, float value4, uint id)
{
    float4 mask = float4(id == 0u, id == 1u, id == 2u, id == 3u);
    return dot(values0123, mask) + value4 * (id == 4u ? 1.0 : 0.0);
}

float WuwaBodyBlend5(float4 values0123, float value4, WuwaBodyRegion region)
{
    float low = WuwaBodySelect5(values0123, value4, region.low);
    float high = WuwaBodySelect5(values0123, value4, region.high);
    return low + region.blend * (high - low);
}

float WuwaBodyRangeMask(uint id, float2 rangeMinMax)
{
    return (id + 0.5 >= rangeMinMax.x && rangeMinMax.y >= (float)id - 0.5) ? 1.0 : 0.0;
}

// First PS light-direction stage. The captured pitch is zero for all variants,
// so this selects native primitive cb3[42].xyz. Local-light blending and the
// character-light VS varying override occur after this stage, at cb1[3].z and
// cb2[27].y respectively, and belong to the calling native-light contract.
float3 WuwaBodyBaseLightDirection(WuwaBodyNativeParameters p,
    float3 primitiveDefaultDirectionUE, float3 primitivePitchDirectionUE)
{
    float blend = abs(p.lightOffset.x) >= 0.5 ? p.lightOffset.w : 0.0;
    return normalize(lerp(primitiveDefaultDirectionUE, primitivePitchDirectionUE, blend));
}

struct WuwaBodySurface
{
    WuwaBodyRegion region;
    float3 normal;
    float3 baseColor;
    float3 baseWithoutSkin;
    float3 skinTint;
    float skinInfluence;
    float damageMask;
    float extraMatcapMask;
    float shadowContrast;
    float specMask;
    float metallic;
    float metallicNormalized;
    float roughnessRaw;
    float roughness09;
    float roughnessNormalized;
    float roughnessHigh;
};

WuwaBodySurface WuwaEvaluateBodySurface(WuwaBodyNativeParameters p,
    float4 baseSample, float4 normalSample, float4 typeMask, float packedRegion,
    float3 vertexNormal, float3 tangent, float3 bitangent, float globalNormalBlend)
{
    WuwaBodySurface s;
    s.region = WuwaBodyDecodeRegion(packedRegion, typeMask.a);
    float damageAxis = (typeMask.b - 0.5) * p.normal.y;
    s.damageMask = saturate(2.00803208 * p.normal.z * (damageAxis - 0.00199997425));
    float3 tn = WuwaDecodeBodyTangentNormal(normalSample.xy, p.normal.x);
    float3 mappedNormal = tangent * tn.x + bitangent * tn.y + vertexNormal * tn.z;
    mappedNormal = lerp(mappedNormal, vertexNormal, s.damageMask);
    s.normal = normalize(lerp(vertexNormal, mappedNormal, globalNormalBlend));
    float skinMask = max(WuwaBodyRangeMask(s.region.selected, p.skinRange), s.damageMask);
    s.skinInfluence = skinMask + (1.0 - skinMask) * p.faceAniSkinMask;
    s.skinTint = 1.0 + s.skinInfluence * (p.skinColor - 1.0);
    float3 dirtyTint = lerp(p.dirtyColor, p.dirtySkinColor, skinMask);
    float dirtyMix = saturate(1.0 - (1.0 - saturate(2.0 * (damageAxis + 0.5))) * p.dirtyIntensity);
    dirtyTint = lerp(dirtyTint, 1.0, dirtyMix);
    s.baseWithoutSkin = lerp(baseSample.rgb, p.damageSkinColor, s.damageMask) * dirtyTint * p.baseTint;
    s.baseColor = s.baseWithoutSkin * s.skinTint;
    s.extraMatcapMask = min(WuwaBodyRangeMask(s.region.selected, p.extraMatcapRange), 1.0 - s.damageMask);
    // Native r1.z is reset from MainTex.a immediately before the lighting
    // stage: clamp(a,0,DecodeShadowThreshold)/DecodeShadowThreshold. The
    // similarly named SolidShadowProcess/Width controls belong to separate
    // material branches and must not replace this alpha contrast.
    s.shadowContrast = clamp(baseSample.a, 0.0, p.alpha.x) / max(p.alpha.x, 1e-20);
    s.specMask = (clamp(baseSample.a, p.alpha.y, 1.0) - p.alpha.y) / (1.0 - p.alpha.y);
    float regionMetal = WuwaBodyBlend5(p.metallic0123, p.metallic4, s.region);
    float regionRough = WuwaBodyBlend5(p.roughness0123, p.roughness4, s.region);
    s.metallic = lerp(typeMask.g + regionMetal, regionMetal, p.pbrInput.x) * p.pbrInput.y;
    s.metallicNormalized = saturate(1.11111104 * s.metallic);
    s.roughnessRaw = lerp(normalSample.a + regionRough, regionRough, p.pbrInput.z) * p.pbrInput.w;
    s.roughness09 = clamp(s.roughnessRaw, 0.0, 0.899999976);
    s.roughnessNormalized = 1.11111116 * s.roughness09;
    s.roughnessHigh = clamp(s.roughnessRaw, 0.899999976, 1.0);
    return s;
}

struct WuwaBodyToon
{
    float center;
    float width;
    float halfNdotL;
    float smooth;
    float shadow;
    float spec;
    float3 shadingNormal;
    float3 modifiedLight;
};

float WuwaBodyFresnelRangeMask(WuwaBodyNativeParameters p, WuwaBodySurface s)
{
    return p.hasFresnelRange * min(WuwaBodyRangeMask(s.region.selected, p.fresnelRange), 1.0 - s.damageMask);
}

WuwaBodyToon WuwaEvaluateBodyToon(WuwaBodyNativeParameters p, WuwaBodySurface s,
    float3 vertexNormalUE, float3 lightUE, float3 viewUE)
{
    WuwaBodyToon t;
    t.shadingNormal = lerp(s.normal, vertexNormalUE, p.normal.w);
    float ndotv = dot(t.shadingNormal, viewUE);
    float viewTerm = (dot(lightUE, viewUE) * (1.0 - abs(viewUE.z)) + 1.0) * 0.25 - 0.100000001;
    t.center = viewTerm * (1.0 - saturate(ndotv)) + p.shadow.x;
    float regionWidth = WuwaBodySelect5(p.shadowWidth0123, p.shadowWidth4, s.region.selected);
    t.width = p.shadow.z * (p.shadow.y * regionWidth - p.shadow.y) + p.shadow.y;
    t.halfNdotL = dot(t.shadingNormal, lightUE) * 0.5 + 0.5;
    float transition = saturate((t.halfNdotL - (t.center - t.width)) / (2.0 * t.width));
    t.smooth = transition * transition * (3.0 - 2.0 * transition);
    t.shadow = t.smooth * s.shadowContrast;
    float specInt = WuwaBodySelect5(p.specIntensity0123, p.specIntensity4, s.region.selected);
    float specIntensity = 6.69999981 * specInt + s.roughnessNormalized * (0.00999999978 - 6.69999981 * specInt);
    float threshold = 1.0 - WuwaBodySelect5(p.specWidth0123, p.specWidth4, s.region.selected);
    float softness = WuwaBodySelect5(p.specSmooth0123, p.specSmooth4, s.region.selected);
    float exponent = s.roughness09 <= 2.68220948e-08 ? 1000.0 : 1000.0 - 999.0 * pow(s.roughnessNormalized, 0.100000001);
    float signedShadow = 2.0 * t.shadow - 1.0;
    t.modifiedLight = lightUE * float3(signedShadow, signedShadow, 1.0);
    float3 h = normalize(viewUE + t.modifiedLight);
    float lobe = pow(saturate(dot(s.normal, h)), exponent);
    lobe *= signedShadow * signedShadow * signedShadow * signedShadow;
    float lower = max(0.0, threshold - softness + (1.0 - threshold) * softness);
    float upper = min(1.0, threshold + softness - (1.0 - threshold) * softness);
    // Cloth region0 has Spec_Smooth=0. Native reciprocal produces a hard step.
    float specTransition = upper > lower ? saturate((lobe - lower) / (upper - lower)) : step(lower, lobe);
    float smoothSpec = specTransition * specTransition * (3.0 - 2.0 * specTransition);
    float dielectricGate = saturate(s.metallic * -10.0 + 10.0);
    float energy = lerp(dielectricGate, saturate(t.shadow), 1.0 - dielectricGate);
    t.spec = specIntensity * smoothSpec * energy;
    return t;
}

float2 WuwaBodyMatcapUV(float3 viewPositionUE, float3 viewNormalUE)
{
    float3 v = normalize(viewPositionUE);
    return float2(v.z * viewNormalUE.x - viewNormalUE.z * v.x,
                  v.y * viewNormalUE.z - viewNormalUE.y * v.z) * 0.5 + 0.5;
}

float WuwaBodyMatcapLod(WuwaBodyNativeParameters p, WuwaBodySurface s)
{
    return p.matcap.y - 2.0 + 1.20000005 * log2(max(0.00100000005, s.roughnessNormalized));
}

float3 WuwaBodyMatcapResponse(WuwaBodyNativeParameters p, WuwaBodySurface s,
    WuwaBodyToon t, float4 matcapSample)
{
    float3 sampleColor = lerp(matcapSample.rgb, matcapSample.aaa, s.extraMatcapMask);
    float backIntensity = lerp(p.matcapIntensity.x, p.matcapIntensity.z, s.metallicNormalized) * (1.0 - t.shadow);
    float frontIntensity = lerp(p.matcapIntensity.x, p.matcapIntensity.y, s.metallicNormalized);
    return sampleColor * lerp(backIntensity, frontIntensity, t.shadow) * p.matcapColor;
}

// Shared native dry material response. This is NOT incident-light accumulation.
// Caller supplies native dot(shadingNormal, view), plus original Fresnel range
// mask (zero for Up; Down/Cloth native FresnelMin/Max range). The active captured
// wet offsets are all zero. Up's DualSpec correction multiplies skinInfluence,
// then the dry reflection fade multiplies 1-skinInfluence, so vanishes for the
// current binary skin region. Fractional damage/wet cases require that branch.
float3 WuwaBodyComposeDryMaterial(WuwaBodyNativeParameters p, WuwaBodySurface s,
    WuwaBodyToon t, float3 matcapResponse, float ndotv, float fresnelRangeMask)
{
    float m = s.metallicNormalized;
    float dielectricF0 = 0.0799999982 * (m * 0.5 + 0.5);
    float3 f0 = lerp(dielectricF0.xxx, s.baseColor, m);
    float edgeIntensity = p.matcap.z * (1.0 - fresnelRangeMask);
    float brdfNdotV = (ndotv - 1.0) * edgeIntensity + 1.0;
    float4 c = s.roughness09 * float4(-1.11111116, -0.0305555575, -0.635555625, 0.024444446)
             + float4(1.0, 0.0425000004, 1.03999996, -0.0399999991);
    float a004 = min(c.x * c.x, exp2(-9.27999973 * brdfNdotV)) * c.x + c.y;
    float2 ab = a004 * float2(-1.03999996, 1.03999996) + c.zw;
    float3 envBRDF = f0 * ab.x + saturate(50.0 * f0.g) * ab.y;
    float3 envSpec = envBRDF * p.matcap.w * p.envSpecColor * matcapResponse;
    float3 specColor = lerp(1.0, f0 * matcapResponse, m) * f0;
    float3 directSpec = specColor * p.matcap.w * p.specColor * t.spec;
    float3 diffuse = s.baseColor - p.matcap.w * m * s.baseColor;
    float reflectionFade = (1.0 - s.skinInfluence) * (1.0 - (s.roughnessHigh - 0.899999976) * 9.99999809);
    return lerp(s.baseColor, diffuse + envSpec + directSpec, reflectionFade);
}

void WuwaBodyRampWeights(WuwaBodySurface s, out float4 weights0123, out float weight4)
{
    uint id = s.region.selected;
    float4 oneHot = float4(id == 0u, id == 1u, id == 2u, id == 3u);
    weights0123.x = max(oneHot.x, s.damageMask);
    weights0123.yzw = min(oneHot.yzw, 1.0 - s.damageMask);
    weight4 = min(id == 4u ? 1.0 : 0.0, 1.0 - s.damageMask);
}

float2 WuwaBodyRampUV(WuwaBodyNativeParameters p, WuwaBodySurface s, WuwaBodyToon t)
{
    float rampPosition = saturate(0.5 + t.halfNdotL - t.center);
    float lower = min(p.shadow.w, rampPosition);
    float u = s.shadowContrast * (rampPosition - lower) + lower;
    float4 weights;
    float weight4;
    WuwaBodyRampWeights(s, weights, weight4);
    float v = dot(p.rampID0123 * 0.200000003 + 0.100000001, weights)
            + (p.rampID4 * 0.200000003 + 0.100000001) * weight4;
    return float2(u, v);
}

float3 WuwaBodyApplyRamp(WuwaBodyNativeParameters p, WuwaBodySurface s,
    float3 nativeMaterialColor, float3 rampSample, float directionalLightEnabled)
{
    float4 weights;
    float weight4;
    WuwaBodyRampWeights(s, weights, weight4);
    float intensity = (dot(weights, p.rampIntensity0123) + weight4 * p.rampIntensity4) * directionalLightEnabled;
    float3 color = saturate(nativeMaterialColor + s.skinInfluence * (0.5 * intensity) * (rampSample - nativeMaterialColor));
    return lerp(color, dot(color, float3(0.300000012, 0.589999974, 0.109999999)).xxx, p.desaturation);
}

// Native o2.rgb BEFORE sqrt encoding. In particular, this ramp blend has the
// full native intensity, unlike the half-intensity skin-gated o3 color blend.
float3 WuwaBodySubsurfaceColor(WuwaBodyNativeParameters p, WuwaBodySurface s,
    float3 rampSample, float directionalLightEnabled)
{
    float4 weights;
    float weight4;
    WuwaBodyRampWeights(s, weights, weight4);
    float intensity = (dot(weights, p.rampIntensity0123) + weight4 * p.rampIntensity4) * directionalLightEnabled;
    float3 color = lerp(p.subsurfaceColor, p.skinSubsurfaceColor, s.skinInfluence);
    color = lerp(color, rampSample, intensity);
    color = lerp(color, dot(color, float3(0.300000012, 0.589999974, 0.109999999)).xxx, p.desaturation);
    return saturate(color);
}

// Exact local shadow value written to o1.z. The directional vectors use UE XY
// as the horizontal plane. The small denominator guard only defines the native
// undefined case of a perfectly vertical light or view vector.
float WuwaBodyMaterialShadow(WuwaBodyNativeParameters p, WuwaBodySurface s,
    WuwaBodyToon t, float3 lightUE, float3 viewUE)
{
    float2 lightXY = lightUE.xy * rsqrt(max(dot(lightUE.xy, lightUE.xy), 1e-20));
    float2 viewXY = viewUE.xy * rsqrt(max(dot(viewUE.xy, viewUE.xy), 1e-20));
    float horizontalFacing = (1.0 + clamp(dot(lightXY, viewXY), -1.0, -0.25)) * 1.33333337;
    horizontalFacing *= horizontalFacing;
    float solid = s.shadowContrast + horizontalFacing * (1.0 - s.shadowContrast);
    solid = 1.0 - (1.0 - solid) * p.solidShadowStrength;
    return (t.shadow * 0.5 + 0.5) * solid;
}

// Native dry o0.rgb before the optional cb0[286].rgb global color multiplier.
// Includes the material's specular overflow emission. The active EmissionColor
// is zero for all three captures, but the overflow need not be zero. Cloth's
// Sparkle and animated SecondColor, and Up's XingHen effect, are intentionally
// separate native effect terms and are not fabricated by this helper.
float3 WuwaBodyDryEmission(WuwaBodyNativeParameters p, WuwaBodySurface s,
    WuwaBodyToon t, float3 matcapResponse)
{
    float m = s.metallicNormalized;
    float dielectricF0 = 0.0799999982 * (m * 0.5 + 0.5);
    float3 f0 = lerp(dielectricF0.xxx, s.baseColor, m);
    float3 specColor = lerp(1.0, f0 * matcapResponse, m) * f0;
    float3 directSpec = specColor * p.matcap.w * p.specColor * t.spec;
    float3 overflow = max(0.0, directSpec * (1.0 - s.skinInfluence) - 1.0);
    return max(0.0, s.baseColor * s.specMask * p.emissionColor + overflow);
}

#endif
