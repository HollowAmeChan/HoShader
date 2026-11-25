#ifndef HOSHADER_ENDFIELD_PUNCTUAL_BINDING_INCLUDED
#define HOSHADER_ENDFIELD_PUNCTUAL_BINDING_INCLUDED

#include "EndfieldPunctualDiffuse.hlsl"
#include "EndfieldPunctualAttenuation.hlsl"
#include "EndfieldForwardHairRim.hlsl"
#include "EndfieldNativeRimTint.hlsl"

// Material identities, not _MaterialType values or serialized lamp names.
#define ENDFIELD_PUNCTUAL_FAMILY_BODY 0u
#define ENDFIELD_PUNCTUAL_FAMILY_CLOTH 1u
#define ENDFIELD_PUNCTUAL_FAMILY_FACE 2u
#define ENDFIELD_PUNCTUAL_FAMILY_HAIR 3u
#define ENDFIELD_PUNCTUAL_FAMILY_HAIRT 4u
#define ENDFIELD_PUNCTUAL_FAMILY_IRIS 5u
#define ENDFIELD_PUNCTUAL_FAMILY_BROW 6u

#define ENDFIELD_PUNCTUAL_SAMPLE_HAIR_RS 1u
#define ENDFIELD_PUNCTUAL_SAMPLE_HAIR_DEPTH 2u

// Explicit release-program cut points. No constructor infers missing values
// from EndfieldSurface, URP Light, a final radiance product or a white texture.
// See Documentation~/PunctualBindingNativeAudit.md for the source identities.
struct EndfieldPunctualMaterialContext
{
    float3 lightNormal;
    float3 specularNormal;
    float3 rimNormal;
    float3 geometricNormal;
    float3 viewDirection;
    float3 cameraBackward;
    float3 sourceMainDiffuseColor;
    float3 nativeDiffuseColor;
    float nativeRimTintEnabled;
    float nativeRimTintEnergy;
    float3 nativeRimTintPrelight;
    float3 nativeRimTintOffset;
    float3 nativeAutoRimTintOffset;
    float3 nativeShadowColor;
    float3 sourceMainSpecularColor;
    float saturatedSpecularNormalView;
    float roughness;
    float metallic;
    float castShadow;
    // Body/Face omit this product in their source; those dispatches use 1.
    float alphaPremultiply;
    #if defined(_CLEARCOAT)
    EndfieldPunctualClearCoat clearCoat;
    #endif

    float3 faceDefaultNormal;
    float faceCmmGreen;
    float faceCmmAlpha;
    float faceMainDirectionSdfAlpha;
    float faceCameraForwardXZ;

    float3 hairShiftedPrimaryTangent;
    float hairReflectivity;
    float hairNativeEdgeFade;
    float hairWeatherSpecularScale;
    float hairAnisotropyIntensity;
    // Original diffuse normal transformed into current-camera view XY.
    float2 hairRimDiffuseNormalViewXY;
    float hairSourceRim;
    float hairSourceInputsValid;
    float3 hairSourceRadialWS;
    float2 screenUV;
    float4 nativeScreenParams;
    // Original 1/gl_FragCoord.w, in the same eye-depth units as the sample.
    float fragmentLinearEyeDepth;
};

struct EndfieldPunctualMaterialQuery
{
    uint requiredSamples;
    EndfieldPunctualHairSpecularQuery hairPrimary;
    float2 hairRimDepthUV;
};

struct EndfieldPunctualMaterialSamples
{
    // A bit means the caller actually resolved this query with its documented
    // source resource. It is not a fallback-enable switch or proof of parity.
    uint validSamples;
    float3 hairSpecRampRGB;
    float hairRimLinearEyeDepth;
};

EndfieldPunctualLight EndfieldBindResolvedPunctualLight(
    EndfieldPunctualPackedLight packed, EndfieldPunctualGeometry geometry,
    float resolvedPunctualShadow)
{
    EndfieldPunctualLight light;
    light.direction = geometry.direction;
    light.color = packed.record0.rgb;
    light.attenuation = geometry.attenuation;
    light.shadow = resolvedPunctualShadow;
    light.specularMultiplier = packed.record7.z;
    light.npr = packed.record4;
    return light;
}

float3 EndfieldPunctualFaceDefaultNormal(float2 sourceNormalizedRadialXZ,
    float3 sourcePunctualNormal, float cmmGreen)
{
    // Face PS 353-360,1071-1077: X/Z are the normalized palette-origin
    // radial direction. Y is the separate literal 2^-14, NOT radial.y and
    // NOT the geometric normal. Preserve the second unguarded normalize.
    float3 radial = float3(sourceNormalizedRadialXZ.x, 0.00006103515625,
        sourceNormalizedRadialXZ.y);
    float3 mixed = mad(cmmGreen, sourcePunctualNormal - radial, radial);
    return mixed * rsqrt(dot(mixed, mixed));
}

bool EndfieldPunctualIsHairFamily(uint family)
{
    return family == ENDFIELD_PUNCTUAL_FAMILY_HAIR
        || family == ENDFIELD_PUNCTUAL_FAMILY_HAIRT;
}

bool EndfieldPunctualIsEyeFamily(uint family)
{
    return family == ENDFIELD_PUNCTUAL_FAMILY_IRIS
        || family == ENDFIELD_PUNCTUAL_FAMILY_BROW;
}

bool EndfieldQueryPunctualMaterial(EndfieldPunctualLight light,
    uint nprType, uint family, EndfieldPunctualMaterialContext material,
    out EndfieldPunctualMaterialQuery query)
{
    query.requiredSamples = 0u;
    query.hairPrimary.rampUV = 0.0;
    query.hairPrimary.strand = 0.0;
    query.hairRimDepthUV = 0.0;
    if (family > ENDFIELD_PUNCTUAL_FAMILY_BROW || nprType > 4u)
        return false;
    // Do not evaluate an unguarded half-vector or rim projection and hope
    // multiplication by zero will erase its NaN. The source skips first.
    if (EndfieldPunctualActiveAttenuation(light.attenuation) == 0.0)
        return true;
    if (nprType <= 2u && EndfieldPunctualIsHairFamily(family))
    {
        query.requiredSamples = ENDFIELD_PUNCTUAL_SAMPLE_HAIR_RS;
        query.hairPrimary = EndfieldPunctualHairSpecQuery(
            material.hairShiftedPrimaryTangent, material.viewDirection,
            light.direction, material.hairReflectivity, material.hairNativeEdgeFade);
    }
    else if (nprType == 3u && family == ENDFIELD_PUNCTUAL_FAMILY_HAIR)
    {
        query.requiredSamples = ENDFIELD_PUNCTUAL_SAMPLE_HAIR_DEPTH;
        query.hairRimDepthUV = EndfieldPunctualHairRimSampleUV(material.screenUV,
            material.hairRimDiffuseNormalViewXY, material.nativeScreenParams, light.npr.x);
    }
    return true;
}

bool EndfieldTryApplyPunctualMaterial(EndfieldPunctualLight light,
    uint nprType, uint family, EndfieldPunctualMaterialContext material,
    EndfieldPunctualMaterialSamples samples, inout float3 accumulatedColor)
{
    EndfieldPunctualMaterialQuery query;
    if (!EndfieldQueryPunctualMaterial(light, nprType, family, material, query))
        return false;
    if (EndfieldPunctualActiveAttenuation(light.attenuation) == 0.0)
        return true;
    if ((samples.validSamples & query.requiredSamples) != query.requiredSamples)
        return false;
    if (nprType == 4u)
    {
        // Main + IBL + authored additions + all previous lights are already
        // in this RGB. Apply source-order Fog BEFORE color-adjust/exposure.
        accumulatedColor = EndfieldApplyPunctualFog(accumulatedColor,
            light, material.geometricNormal);
        return true;
    }

    bool eyeFamily = EndfieldPunctualIsEyeFamily(family);
    bool hairFamily = EndfieldPunctualIsHairFamily(family);
    bool faceFamily = family == ENDFIELD_PUNCTUAL_FAMILY_FACE;
    bool skinFaceVariant = family == ENDFIELD_PUNCTUAL_FAMILY_BODY || faceFamily;
    float premultiply = skinFaceVariant ? 1.0 : material.alphaPremultiply;
    if (nprType == 3u)
    {
        // The selected Iris/Brow programs contain dead intermediate Rim
        // arithmetic, but their actual final material contribution is zero.
        if (eyeFamily)
            return true;
        float3 projectedDirection = EndfieldPunctualRimDirection(
            material.cameraBackward, light.direction);
        float rimGate;
        if (faceFamily)
            rimGate = EndfieldPunctualFaceRimGate(material.viewDirection,
                material.rimNormal, material.cameraBackward, projectedDirection,
                material.faceCameraForwardXZ, material.faceCmmAlpha, light.npr.x);
        else if (family == ENDFIELD_PUNCTUAL_FAMILY_HAIR)
            rimGate = EndfieldPunctualHairRimDepthGate(
                samples.hairRimLinearEyeDepth, material.fragmentLinearEyeDepth);
        else
            // HairT follows Body/Cloth; never issue opaque Hair's depth query.
            rimGate = EndfieldPunctualBodyClothRimGate(material.viewDirection,
                material.rimNormal, light.npr.x);
        if(material.nativeRimTintEnabled>0.5)
            accumulatedColor += EndfieldEvaluatePunctualRimFromTint(light,
                material.rimNormal,projectedDirection,
                EndfieldNativeRimTintApply(material.nativeRimTintOffset,light.npr.y,0.5),rimGate,premultiply);
        else
            accumulatedColor += EndfieldEvaluatePunctualRim(light,
                material.rimNormal, projectedDirection, material.nativeDiffuseColor,
                rimGate, premultiply);
        return true;
    }
    float3 coatSpecular = 0.0;
    #if defined(_CLEARCOAT)
    if (family == ENDFIELD_PUNCTUAL_FAMILY_CLOTH && material.clearCoat.mask > 0.001)
        coatSpecular = EndfieldPunctualClothClearCoatSpecular(
            material.clearCoat, material.viewDirection, light.direction);
    #endif
    if (nprType == 2u)
    {
        if (eyeFamily)
            return true;
        if (hairFamily)
            accumulatedColor += EndfieldEvaluatePunctualHairSpec(light,
                material.lightNormal, material.hairReflectivity,
                material.hairNativeEdgeFade, material.hairWeatherSpecularScale,
                material.hairAnisotropyIntensity, query.hairPrimary,
                samples.hairSpecRampRGB);
        else
            accumulatedColor += EndfieldEvaluatePunctualSkinClothSpec(light,
                material.lightNormal, material.specularNormal,
                material.viewDirection, material.saturatedSpecularNormalView,
                material.roughness, material.metallic, material.sourceMainSpecularColor,
                coatSpecular);
        return true;
    }

    float3 unmaskedSpecular = 0.0;
    if (hairFamily)
        unmaskedSpecular = EndfieldPunctualHairPrimarySpecularColor(light,
            material.hairReflectivity, material.hairNativeEdgeFade,
            material.hairWeatherSpecularScale, material.hairAnisotropyIntensity,
            query.hairPrimary, samples.hairSpecRampRGB);
    else if (!eyeFamily)
        unmaskedSpecular = EndfieldPunctualSkinClothUnmaskedSpecularColor(light,
            material.specularNormal, material.viewDirection,
            material.saturatedSpecularNormalView, material.roughness,
            material.sourceMainSpecularColor, coatSpecular);

    float rawNormalLight = dot(material.lightNormal, light.direction);
    if (nprType == 0u)
    {
        float rawDefaultNormalLight = faceFamily
            ? dot(material.faceDefaultNormal, light.direction) : rawNormalLight;
        float3 defaultLightColor = EndfieldPunctualDefaultLightColor(light,
            rawDefaultNormalLight, material.castShadow, skinFaceVariant);
        accumulatedColor += EndfieldEvaluatePunctualDefault(light,
            defaultLightColor, material.sourceMainDiffuseColor, unmaskedSpecular,
            saturate(rawNormalLight), premultiply);
    }
    else
    {
        float rampGate = faceFamily
            ? EndfieldPunctualFaceRampGate(light, rawNormalLight,
                material.faceCmmGreen, material.faceMainDirectionSdfAlpha)
            : EndfieldPunctualRampGate(light, rawNormalLight);
        accumulatedColor += EndfieldEvaluatePunctualRamp(light,
            material.nativeDiffuseColor, material.nativeShadowColor,
            unmaskedSpecular, rampGate, premultiply);
    }
    return true;
}

#endif
