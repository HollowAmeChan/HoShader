#ifndef HOSHADER_ZZZ_MATCAP_INCLUDED
#define HOSHADER_ZZZ_MATCAP_INCLUDED

// Installed Standard Blob 3665 / Hair Blob 3669: local arithmetic only.
// No array, sampler, table producer, global time source or activation is installed.
// Native table identities and unbound ID100 limitations are recorded separately.
bool ZZZMatCapSampleEnabled(float globalEnable, float layer)
{
    return globalEnable >= 0.5 && layer < 50.0;
}

struct ZZZMatCapMasks
{
    float transparency;
    float matcap;
    float emission;
};

ZZZMatCapMasks ZZZDecodeMatCapMasks(float3 auxiliarySample, float emissionEnabled, float useMatCapMask)
{
    float3 data = saturate(auxiliarySample);
    bool emissionOn = emissionEnabled > 0.5;
    bool emissionAndMask = useMatCapMask > 0.5 && emissionOn;
    float emissionMask = data.b;
    float smallMask = min(1.0, 5.0999999 * emissionMask);
    smallMask *= emissionMask <= 0.200000003 ? 1.0 : 0.0;
    float matcapMask = emissionAndMask ? smallMask : emissionMask;
    matcapMask = useMatCapMask >= 0.5 ? matcapMask : 1.0;
    float remappedEmission = max(0.0, (emissionMask - 0.200000003) * 1.25);
    ZZZMatCapMasks result;
    result.transparency = data.r;
    result.matcap = matcapMask;
    result.emission = emissionOn ? (emissionAndMask ? remappedEmission : emissionMask) : 0.0;
    return result;
}

// The three view coefficients are exactly the xy factors multiplying world N.x/y/z.
// uv0 is raw UV0 even when the diffuse/data surface chooses UV3.
// Standard uses saturated A.R; Hair uses the view-dependent value below. No second
// clamp is applied to that explicit effectiveTransparency input.
float2 ZZZCalculateMatCapUV(float3 normalWS, float2 normalXToViewXY,
    float2 normalYToViewXY, float2 normalZToViewXY, float2 uv0, float4 refractST,
    float refractionEnabled, float refractionDepth, float effectiveTransparency,
    float2 uvSpeed, float ignoreTimeScale, float timeA, float timeB)
{
    float2 viewXY = normalYToViewXY * normalWS.y;
    viewXY = normalXToViewXY * normalWS.x + viewXY;
    viewXY = normalZToViewXY * normalWS.z + viewXY;
    float2 uv = viewXY * 0.5 + 0.5;
    if (refractionEnabled > 0.5)
    {
        float depth = refractionDepth * effectiveTransparency;
        float2 transformedUV = refractST.xy * uv0 + refractST.zw;
        uv = depth * uv + transformedUV;
    }
    float time = ignoreTimeScale > 0.5 ? timeA : timeB;
    float2 motion = uvSpeed * time;
    return motion + uv;
}

// Hair Blob 3669, lines 143/176-181: callers provide normalized surface-to-camera
// direction and the two resolved actor basis vectors. Their producer is separate.
float ZZZCalculateHairMatCapTransparency(float transparency, float3 directionToCamera,
    float3 actorBasisA, float3 actorBasisB)
{
    float a = dot(actorBasisA, directionToCamera);
    float b = dot(actorBasisB, directionToCamera);
    a = a + 0.449999988;
    b = b - 0.400000006;
    a = saturate(2.22222233 * a);
    b = saturate(1.66666663 * b);
    float angle = min(a, b);
    return angle * (transparency - 1.0) + 1.0;
}

float3 ZZZBlendMatCap(float3 albedo, float4 sampledMatcap, float3 tint,
    float colorBurst, float alphaBurst, float mask, float blendMode)
{
    float3 color = tint * sampledMatcap.rgb;
    float sampleAlpha = sampledMatcap.a * mask;
    if (blendMode < 0.5)
    {
        float weight = saturate(alphaBurst * sampleAlpha);
        float3 delta = color * colorBurst - albedo;
        return weight * delta + albedo;
    }
    if (blendMode < 1.5)
    {
        float weight = saturate(alphaBurst * sampleAlpha);
        float3 scaled = color * weight;
        return scaled * colorBurst + albedo;
    }
    float3 factor = color - 0.5;
    factor = saturate(factor * colorBurst + color);
    float weight = saturate(alphaBurst * sampleAlpha);
    factor = factor - 0.5;
    factor = weight * factor + 0.5;
    float3 product = factor * albedo;
    float3 low = product + product;
    float3 high = 1.0 - albedo;
    high = high + high;
    float3 inverseFactor = 1.0 - factor;
    high = -high * inverseFactor + 1.0;
    float3 selector = float3(albedo.r >= 0.5 ? 1.0 : 0.0,
        albedo.g >= 0.5 ? 1.0 : 0.0, albedo.b >= 0.5 ? 1.0 : 0.0);
    float3 delta = -product * 2.0 + high;
    return selector * delta + low;
}

#endif
