#ifndef HOSHADER_ENDFIELD_PUNCTUAL_INCLUDED
#define HOSHADER_ENDFIELD_PUNCTUAL_INCLUDED

// Selected release-build material consumers only. The caller must decode the
// original HG light, visibility, cookie and shadow results; URP Light is not an
// interchangeable representation. No light enumeration or resource is bound.
struct EndfieldPunctualLight
{
    float3 direction;
    float3 color;
    // Final original volume/range/spot/cookie product, before material effects.
    float attenuation;
    // Original resolved punctual shadow. Rim/Ramp consume it; Spec2 does not.
    float shadow;
    // Original LightDataBuffer record7.z, independent of CP13.w.
    float specularMultiplier;
    // Original GetLightNPRData output, not parameters inferred from lamp names.
    float4 npr;
};

struct EndfieldPunctualHairSpecularQuery
{
    float2 rampUV;
    float strand;
};

struct EndfieldPunctualClearCoat
{
    float3 normal;
    float3 f0;
    float alphaSq;
    float visibility;
    float mask;
};

float EndfieldPunctualSmooth(float value)
{
    return (value * value) * mad(value, -2.0, 3.0);
}

float EndfieldPunctualActiveAttenuation(float attenuation)
{
    // Native per-light material dispatch uses a strict > 1e-4 test.
    return attenuation > 0.00009999999747378752 ? attenuation : 0.0;
}

float EndfieldPunctualFogAlpha(EndfieldPunctualLight light, float3 geometricNormal)
{
    float normalLight = saturate(dot(geometricNormal, light.direction) + 0.5);
    float directional = mad(EndfieldPunctualSmooth(normalLight), light.npr.w, 1.0 - light.npr.w);
    return EndfieldPunctualActiveAttenuation(light.attenuation) * (directional * light.npr.x);
}

float3 EndfieldApplyPunctualFog(float3 accumulatedColor,
    EndfieldPunctualLight light, float3 geometricNormal)
{
    // NPR4 replaces part of the CURRENT color. Order is observable; neither an
    // additive sum nor lighting only the diffuse term reproduces this program.
    float alpha = EndfieldPunctualFogAlpha(light, geometricNormal);
    return mad(alpha, light.color - accumulatedColor, accumulatedColor);
}

float EndfieldPunctualSpecMask(float roughness, float metallic, float4 npr)
{
    float smoothRoughness = saturate((roughness - (0.05000000074505806 + npr.x)) * -10.0);
    float metalGate = metallic >= 0.5 ? 1.0 : 0.0;
    return EndfieldPunctualSmooth(smoothRoughness) * mad(metalGate, npr.z, 1.0 - npr.z);
}

float EndfieldPunctualSkinClothLobe(float3 specularNormal, float3 viewDirection,
    float3 lightDirection, float saturatedNormalView, float nativeAlpha, float roughnessBias)
{
    float alpha = mad(roughnessBias, 0.009999999776482582 - nativeAlpha, nativeAlpha);
    float3 halfVector = viewDirection + lightDirection;
    halfVector = halfVector * rsqrt(dot(halfVector, halfVector));
    float normalHalf = dot(specularNormal, halfVector);
    float alpha2 = alpha * alpha;
    float denominator = mad(mad(normalHalf, alpha2, -normalHalf), normalHalf, 1.0);
    float denominator2 = denominator * denominator;
    float ndf = denominator2 != alpha2 ? alpha2 / denominator2 : 1.0;
    return clamp(mad(ndf, 0.5 / (mad(saturatedNormalView, 2.0, alpha)
        + 0.00009999999747378752), -0.00006103515625), 0.0, 20.0);
}

float3 EndfieldPunctualClothClearCoatSpecular(EndfieldPunctualClearCoat coat,
    float3 viewDirection, float3 lightDirection)
{
    // October CharacterNPR Cloth, ForwardLit entry 838: independent additive coat lobe.
    float3 halfVector = viewDirection + lightDirection;
    halfVector *= rsqrt(dot(halfVector, halfVector));
    float normalHalf = dot(coat.normal, halfVector);
    float denominator = mad(mad(normalHalf, coat.alphaSq, -normalHalf), normalHalf, 1.0);
    float denominatorSq = denominator * denominator;
    float ndf = denominatorSq == coat.alphaSq ? 1.0 : coat.alphaSq / denominatorSq;
    float grazing = 1.0 - saturate(dot(viewDirection, halfVector));
    float grazingSq = grazing * grazing;
    float grazingFourth = grazingSq * grazingSq;
    float3 fresnel = mad(coat.f0, mad(-grazingFourth, grazing, 1.0), grazing * grazingFourth);
    return clamp(coat.visibility * (ndf * (coat.mask * fresnel)), 0.0, 20.0);
}

float3 EndfieldEvaluatePunctualSkinClothSpec(EndfieldPunctualLight light,
    float3 lightNormal, float3 specularNormal, float3 viewDirection,
    float saturatedNormalView, float roughness, float metallic,
    float3 sourceMainSpecularColor, float3 coatSpecular = 0.0)
{
    // Body/Cloth/Face NPR2 reuse the source main-material specular color/RS
    // cut point. They do not sample a new RS using this punctual half vector.
    float mask = EndfieldPunctualSpecMask(roughness, metallic, light.npr);
    float alpha = max(roughness * roughness, 0.0078125);
    float lobe = EndfieldPunctualSkinClothLobe(specularNormal, viewDirection,
        light.direction, saturatedNormalView, alpha, light.npr.y);
    float normalLight = saturate(dot(lightNormal, light.direction));
    float3 specular = (mask * mad(lobe, sourceMainSpecularColor, coatSpecular))
        * light.specularMultiplier;
    float3 radiance = EndfieldPunctualActiveAttenuation(light.attenuation) * light.color;
    // No CP13.w, radiance from the main light, or punctual-shadow multiplier.
    return normalLight * (specular * radiance);
}

float3 EndfieldPunctualRimDirection(float3 cameraBackward, float3 lightDirection)
{
    // Preserve the original camera-vector length and the unguarded normalize.
    float3 firstCross = cross(cameraBackward, lightDirection);
    float3 doubleCross = cross(cameraBackward, firstCross);
    return -doubleCross * rsqrt(dot(doubleCross, doubleCross));
}

float EndfieldPunctualRimWidthGate(float viewEdge, float width)
{
    float lo = mad(width, -0.6000000238418579, 0.800000011920929);
    float hi = mad(width, -0.3999999761581421, 0.8999999761581421);
    float value = saturate((viewEdge - lo) / (hi - lo));
    return EndfieldPunctualSmooth(value);
}

float EndfieldPunctualBodyClothRimGate(float3 viewDirection,
    float3 rimNormal, float width)
{
    float viewEdge = 1.0 - abs(dot(viewDirection, rimNormal));
    return EndfieldPunctualRimWidthGate(viewEdge, width);
}

float EndfieldPunctualFaceRimGate(float3 viewDirection, float3 rimNormal,
    float3 cameraBackward, float3 projectedRimDirection,
    float cameraForwardXZ, float cmmAlpha, float width)
{
    float viewEdge = 1.0 - abs(dot(viewDirection, rimNormal));
    float cameraGate = saturate((abs(cameraForwardXZ) - 0.8999999761581421) * 9.999998092651367);
    cameraGate = EndfieldPunctualSmooth(cameraGate);
    float narrowGate = cameraGate * EndfieldPunctualRimWidthGate(viewEdge, width);
    float backSide = dot(cameraBackward, projectedRimDirection) < -0.009999999776482582 ? 1.0 : 0.0;
    float wideGate = max(cameraGate, backSide) * cmmAlpha;
    float wideWeight = saturate(mad(width, 10.0, -3.0));
    return mad(wideWeight, wideGate - narrowGate, narrowGate);
}

float2 EndfieldPunctualHairRimSampleUV(float2 screenUV,
    float2 diffuseNormalViewXY, float4 nativeScreenParams, float width)
{
    // Exact source query only. The caller must sample the original current-
    // camera point-clamp depth producer and linearize with its ZBufferParams.
    float2 direction = diffuseNormalViewXY * rsqrt(dot(diffuseNormalViewXY, diffuseNormalViewXY));
    direction.x = direction.x * (nativeScreenParams.y / nativeScreenParams.x);
    // Retain the original published z/w rounding (1 + reciprocal extent),
    // instead of replacing these two operations with a fresh reciprocal.
    float2 minimumUV = nativeScreenParams.zw - 1.0;
    float2 maximumUV = 2.0 - nativeScreenParams.zw;
    return min(maximumUV, max(minimumUV,
        mad(direction * width, 0.006000000052154064, screenUV)));
}

float EndfieldPunctualHairRimDepthGate(float sampledLinearEyeDepth, float fragmentLinearEyeDepth)
{
    float gap = saturate((sampledLinearEyeDepth - fragmentLinearEyeDepth
        - 0.10000000149011612) * 10.0);
    return EndfieldPunctualSmooth(gap);
}

float3 EndfieldEvaluatePunctualRim(EndfieldPunctualLight light,
    float3 rimNormal, float3 projectedRimDirection, float3 nativeDiffuseColor,
    float familyRimGate, float alphaPremultiply)
{
    float attenuation = EndfieldPunctualActiveAttenuation(light.attenuation)
        * (light.shadow * familyRimGate);
    float normalLight = saturate(dot(rimNormal, projectedRimDirection));
    float3 materialColor = mad(light.npr.y, nativeDiffuseColor - 0.5, 0.5);
    return (attenuation * light.color) * (normalLight * materialColor) * alphaPremultiply;
}

float3 EndfieldEvaluatePunctualRimFromTint(EndfieldPunctualLight light,
    float3 rimNormal,float3 projectedRimDirection,float3 sourceTint,
    float familyRimGate,float alphaPremultiply)
{
    float attenuation=EndfieldPunctualActiveAttenuation(light.attenuation)*(light.shadow*familyRimGate);
    float normalLight=saturate(dot(rimNormal,projectedRimDirection));
    return (attenuation*light.color)*(normalLight*sourceTint)*alphaPremultiply;
}

EndfieldPunctualHairSpecularQuery EndfieldPunctualHairSpecQuery(
    float3 shiftedPrimaryTangent, float3 viewDirection, float3 lightDirection,
    float reflectivity, float nativeEdgeFade)
{
    float3 halfVector = viewDirection + lightDirection;
    halfVector = halfVector * rsqrt(max(dot(halfVector, halfVector), 0.00006103515625));
    float tangentHalf = dot(shiftedPrimaryTangent, halfVector);
    // The source has no saturate under sqrt here; the normalized upstream
    // tangent/half cut points own that domain, including their float behavior.
    float sinHalf = max(sqrt(mad(-tangentHalf, tangentHalf, 1.0)), 0.00009999999747378752);
    EndfieldPunctualHairSpecularQuery query;
    query.strand = saturate(reflectivity * exp2(log2(sinHalf) * 200.0));
    query.rampUV = float2(query.strand,
        (nativeEdgeFade * nativeEdgeFade) * (tangentHalf > 0.0 ? 1.0 : 0.0));
    return query;
}

float3 EndfieldEvaluatePunctualHairSpec(EndfieldPunctualLight light,
    float3 diffuseNormal, float reflectivity, float nativeEdgeFade,
    float weatherSpecularScale, float anisotropyIntensity,
    EndfieldPunctualHairSpecularQuery query, float3 sampledSpecRampRGB)
{
    // Hair NPR2 ignores Skin/Cloth's max-roughness, bias and metalOnly mask;
    // it consumes only the primary strand lobe, with a new punctual RS query.
    float f0 = reflectivity * 0.03999999910593033;
    float3 specular = ((weatherSpecularScale * ((f0
        * (nativeEdgeFade * (sampledSpecRampRGB * query.strand)))
        * anisotropyIntensity)) * 5.0) * light.specularMultiplier;
    float3 radiance = EndfieldPunctualActiveAttenuation(light.attenuation) * light.color;
    float normalLight = saturate(dot(diffuseNormal, light.direction));
    return normalLight * (specular * radiance);
}

// Selected Iris/Brow NPR2 (Spec) and NPR3 (Rim) have zero material contribution.
// They still consume NPR4 Fog in the source's ordered light loop.
// HairT NPR3 uses BodyClothRimGate; only opaque Hair uses the depth query/gate.
#endif
