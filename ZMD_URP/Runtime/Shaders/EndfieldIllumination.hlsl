#ifndef HOSHADER_ENDFIELD_ILLUMINATION_INCLUDED
#define HOSHADER_ENDFIELD_ILLUMINATION_INCLUDED

// Release build 20261016_66da2b09, selected Body/Face/Cloth/Hair/Eye programs.
// Standalone arithmetic only: no URP light, SH, texture or global-state binding.
// See Documentation~/IlluminationNativeAudit.md for source-line cross references.
struct EndfieldCharacterParams
{
    float4 cp0;
    float4 cp1;
    float4 cp2;
    float4 cp3;
    float4 cp4;
    float4 cp5;
    float4 cp6;
    float4 cp7;
    float4 cp8;
    float4 cp9;
    float4 cp10;
    float4 cp11;
    float4 cp12;
    float4 cp13;
    float4 cp14;
    float4 cp15;
    float4 cp16;
};

struct EndfieldIlluminationScene
{
    // Original _DirectionalLightDirection points WITH the light; the material
    // direction below points toward it. Do not pass an already negated value.
    float3 directionalDirection;
    // These two inputs are deliberately retained but not consumed by the
    // recovered base/direct section, which reads CustomData1 instead.
    float4 directionalColor;
    float4 directionalCustomData1;
    float4 directionalCustomData2;
    float4 environmentGlobalParams0;
    float4 exposureWithMiscParams;
    float directionalShadowStrength;
};

struct EndfieldIlluminationMainLight
{
    float3 direction;
    float3 color;
    float intensity;
};

// For Auto mode the caller supplies the ORIGINAL IV/VisibilitySH result after
// its exposure/environment scaling: Body _730/732/734 and _728 respectively.
// This is not an SH color or SampleSH(normal) substitute. CustomTint bypasses
// that input entirely and resolves from CP2/CP3 and the explicit scene globals.
struct EndfieldIlluminationEnvironment
{
    float3 shadowTint;
    float intensity;
};

struct EndfieldIlluminationGates
{
    float direct;
    float fallback;
    float lift;
};

struct EndfieldIlluminationMaterial
{
    // Native diffuse energy is already applied, exactly once. The qualified
    // no-Packed Fur profile retains original MAD(-rawMetal,.96,.96); other
    // adapters use .96*(1-metallic). Hair has fixed dielectric energy .96.
    float3 diffuseColor;
    // Likewise energy-scaled ShadowLUT/ShadowColor result, before CP0.z.
    float3 shadowColor;
    float4 ramp;
};

struct EndfieldIlluminationResult
{
    float3 radiance;
    float3 diffuseColor;
    float3 diffuse;
    // CP13.w multiplies native specular, but NOT Face Highlight or Eye MatCap.
    float3 specularRadiance;
    float specularAmbientFactor;
};

struct EndfieldIlluminationFaceRamp
{
    float rampU;
    float3 diffuseNormal;
    float lightFrontXZ;
    float wrappedFront;
    float sdfSigned;
    float geometrySigned;
};

float EndfieldIlluminationLuminance(float3 rgb)
{
    return dot(rgb, float3(0.2126729041, 0.7151522040, 0.0721750036));
}

float3 EndfieldIlluminationSaturation(float3 rgb, float saturation)
{
    float luminance = EndfieldIlluminationLuminance(rgb);
    return mad(rgb - luminance, saturation, luminance);
}

float3 EndfieldIlluminationHorizontalNormal(float3 normalWS)
{
    // Original bit pattern 947912704: y=2^-14, retained before normalization.
    float3 projected = float3(normalWS.x, 0.00006103515625, normalWS.z);
    return projected * rsqrt(dot(projected, projected));
}

float3 EndfieldIlluminationFaceProbeDirection(float3 radialDirectionWS,
    float3 geometricNormalWS, float cmmG)
{
    // The radial input needs the original skinning-palette origin. Do not
    // silently replace it with an inferred head/root/object pivot.
    float3 direction = lerp(radialDirectionWS,
        EndfieldIlluminationHorizontalNormal(geometricNormalWS), cmmG);
    return direction * rsqrt(dot(direction, direction));
}

EndfieldIlluminationMainLight EndfieldResolveIlluminationMainLight(
    EndfieldCharacterParams cp, EndfieldIlluminationScene scene, bool skinFamily)
{
    EndfieldIlluminationMainLight result;
    result.direction = lerp(-scene.directionalDirection, cp.cp11.xyz, cp.cp1.w);
    float3 overrideColor = skinFamily ? cp.cp4.rgb : cp.cp5.rgb;
    result.color = lerp(scene.directionalCustomData1.rgb,
        overrideColor, cp.cp12.y);
    result.intensity = lerp(scene.directionalCustomData1.w,
        cp.cp5.w, cp.cp12.w);
    // No normalize, saturate or DirectionalLightColor multiplier occurs here.
    return result;
}

EndfieldIlluminationEnvironment EndfieldResolveIlluminationEnvironment(
    EndfieldCharacterParams cp, EndfieldIlluminationScene scene,
    EndfieldIlluminationEnvironment autoIV, bool skinFamily)
{
    if (cp.cp1.y < 0.5)
        return autoIV;

    EndfieldIlluminationEnvironment result;
    // CP2/3 already contain native AutoTintColor output from the CPU publisher.
    // Reapplying HSV/AutoTintColor here would be a second, incorrect transform.
    result.shadowTint = skinFamily ? cp.cp3.rgb : cp.cp2.rgb;
    result.intensity = lerp(scene.environmentGlobalParams0.x, 1.0,
        cp.cp12.w) * scene.exposureWithMiscParams.x;
    return result;
}

float EndfieldResolveIlluminationCastShadow(EndfieldCharacterParams cp,
    EndfieldIlluminationScene scene, float screenShadowR)
{
    float castShadow = mad(scene.directionalShadowStrength,
        screenShadowR - 1.0, 1.0);
    return lerp(castShadow, 1.0, cp.cp1.z);
}

EndfieldIlluminationGates EndfieldIlluminationBodyGates(float baseMapAlpha,
    float screenShadowG, float rampAlpha)
{
    EndfieldIlluminationGates result;
    result.direct = min(rampAlpha, min(baseMapAlpha, screenShadowG));
    result.fallback = baseMapAlpha * screenShadowG;
    result.lift = saturate(result.fallback + rampAlpha);
    return result;
}

EndfieldIlluminationGates EndfieldIlluminationClothHairGates(float packedB,
    float screenShadowG, float rampAlpha, float viewRampAlpha)
{
    EndfieldIlluminationGates result;
    result.direct = min(rampAlpha, min(packedB, screenShadowG));
    result.fallback = viewRampAlpha * (packedB * screenShadowG);
    result.lift = saturate(result.fallback + rampAlpha);
    return result;
}

EndfieldIlluminationGates EndfieldIlluminationFaceGates(float materialAO,
    float screenShadowG, float rampAlpha, float4 cmm, float cameraForwardXZ)
{
    // Native Face line 934: cameraForwardXZ is the palette-derived camera
    // projection used by Skin, not dot(headForward,camera) chosen by convention.
    float cameraGate = saturate((cameraForwardXZ - 0.75) * -2.0);
    cameraGate = cameraGate * cameraGate * (3.0 - 2.0 * cameraGate);
    float maskWeight = max(cmm.b * cameraGate, cmm.g);
    // cmm.b here is original CMM.B: source _517. CMM.A (_518) is not used.
    float localShadow = lerp(1.0, screenShadowG, maskWeight);
    EndfieldIlluminationGates result;
    result.direct = min(rampAlpha, min(materialAO, localShadow));
    result.fallback = materialAO * localShadow;
    result.lift = saturate(materialAO * lerp(1.0, localShadow, cmm.g)
        + rampAlpha);
    return result;
}

EndfieldIlluminationGates EndfieldIlluminationEyeGates(float rampAlpha,
    float viewRampAlpha)
{
    EndfieldIlluminationGates result;
    result.direct = min(rampAlpha, 1.0);
    result.fallback = viewRampAlpha;
    result.lift = saturate(rampAlpha + viewRampAlpha);
    return result;
}

float EndfieldIlluminationBodyRampU(EndfieldCharacterParams cp,
    float3 diffuseNormal, float3 lightDirection)
{
    return clamp(dot(diffuseNormal, lightDirection)
        + cp.cp11.w * cp.cp12.x, -1.0, 1.0) * 0.5 + 0.5;
}

float EndfieldIlluminationClothHairRampFromNoL(EndfieldCharacterParams cp,
    float normalLight, float3 lightDirection, float3 cameraBackward)
{
    float3 horizontalLight = EndfieldIlluminationHorizontalNormal(lightDirection);
    float2 horizontalCamera = cameraBackward.xz
        * rsqrt(dot(cameraBackward.xz, cameraBackward.xz));
    float cameraLight = saturate(-dot(horizontalLight.xz, horizontalCamera));
    float cameraFade = saturate(2.0 * (0.75 - abs(cameraBackward.y)));
    cameraFade = cameraFade * cameraFade * (3.0 - 2.0 * cameraFade);
    // The source MAD adds this increment to NoL; it is not a lerp endpoint.
    float wrappedIncrement = -normalLight * (normalLight * 0.5 - 1.0)
        - normalLight + 0.5;
    float wrapped = mad((1.0 - cp.cp12.x) * cameraLight * cameraFade,
        wrappedIncrement, normalLight);
    return clamp(wrapped + cp.cp11.w * cp.cp12.x, -1.0, 1.0) * 0.5 + 0.5;
}

float EndfieldIlluminationClothHairRampU(EndfieldCharacterParams cp,
    float3 diffuseNormal, float3 lightDirection, float3 cameraBackward)
{
    return EndfieldIlluminationClothHairRampFromNoL(cp,
        dot(diffuseNormal, lightDirection), lightDirection, cameraBackward);
}

float EndfieldIlluminationFurRampU(EndfieldCharacterParams cp,
    float3 diffuseNormal, float3 lightDirection, float3 cameraBackward, float layerLift)
{
    // Native fur applies TT to NoL before camera-wrap, followed by CP grade shift.
    return EndfieldIlluminationClothHairRampFromNoL(cp,
        clamp(dot(diffuseNormal, lightDirection) + layerLift, -1.0, 1.0), lightDirection, cameraBackward);
}

float2 EndfieldIlluminationFaceSdfUV(float2 uv, float3 lightDirection,
    float3 referenceX, float3 referenceZ)
{
    // Source Face 886-893: the strict sign belongs to the palette X column.
    // At exactly zero the original chooses mirrored U, not the other branch.
    float lightX = dot(lightDirection, referenceX);
    float lightZ = dot(lightDirection, referenceZ);
    float inversePlanarLength = rsqrt(lightX * lightX + lightZ * lightZ
        + 0.00006103515625 * 0.00006103515625);
    float positiveSide = lightX * inversePlanarLength > 0.0 ? 1.0 : 0.0;
    return float2(lerp(1.0 - uv.x, uv.x, positiveSide), uv.y);
}

EndfieldIlluminationFaceRamp EndfieldEvaluateIlluminationFaceRamp(
    EndfieldCharacterParams cp, float3 lightDirection, float3 cameraBackward,
    float3 referenceX, float3 referenceY, float3 referenceZ,
    float3 materialNormal, float4 sdf, float4 cmm)
{
    EndfieldIlluminationFaceRamp result;
    float lightX = dot(lightDirection, referenceX);
    float lightZ = dot(lightDirection, referenceZ);
    float inversePlanarLength = rsqrt(lightX * lightX + lightZ * lightZ
        + 0.00006103515625 * 0.00006103515625);
    result.lightFrontXZ = lightZ * inversePlanarLength;
    float positiveSide = lightX * inversePlanarLength > 0.0 ? 1.0 : 0.0;

    // SDF.B also publishes the native diffuse normal. Preserve the original
    // reference columns' lengths/handedness and the intermediate normalization.
    float signedSdfNormal = lerp(1.0 - 2.0 * sdf.b,
        2.0 * sdf.b - 1.0, positiveSide);
    float3 localSdfNormal = float3(signedSdfNormal, 0.00006103515625,
        1.0 - abs(signedSdfNormal));
    localSdfNormal = localSdfNormal * rsqrt(dot(localSdfNormal, localSdfNormal));
    float3 worldSdfNormal = referenceX * localSdfNormal.x
        + referenceY * localSdfNormal.y + referenceZ * localSdfNormal.z;
    worldSdfNormal = worldSdfNormal * rsqrt(max(dot(worldSdfNormal, worldSdfNormal), 1.17549435e-38));
    float3 mixedNormal = lerp(worldSdfNormal, materialNormal, cmm.g);
    result.diffuseNormal = mixedNormal * rsqrt(dot(mixedNormal, mixedNormal));

    float3 horizontalLight = EndfieldIlluminationHorizontalNormal(lightDirection);
    float2 horizontalCamera = cameraBackward.xz
        * rsqrt(dot(cameraBackward.xz, cameraBackward.xz));
    float cameraLight = saturate(-dot(horizontalLight.xz, horizontalCamera));
    float wrapWeight = cameraLight * saturate(-result.lightFrontXZ)
        * (1.0 - cp.cp12.x);
    float front = result.lightFrontXZ;
    float wrapIncrement = -front * (front * 0.5 - 1.0) - front + 0.5;
    result.wrappedFront = clamp(mad(cp.cp16.w, cp.cp1.w,
        mad(wrapWeight, wrapIncrement, front)), -1.0, 1.0);

    float halfFront = result.wrappedFront * 0.5;
    float threshold = clamp(-result.wrappedFront * 0.5 + 0.5, 0.001, 0.999);
    float lo = max(threshold - (1.0 - threshold), 0.0);
    float hi = min(threshold + threshold, 1.0);
    float t = saturate(((sdf.r + sdf.g) * 0.5 - lo) / (hi - lo));
    float smoothSdf = (3.0 - 2.0 * t) * t * t;
    result.sdfSigned = abs(-smoothSdf - halfFront * ceil(halfFront)) * 2.0 - 1.0;
    result.geometrySigned = clamp(dot(materialNormal, lightDirection)
        + cp.cp11.w * cp.cp12.x, -1.0, 1.0);
    // Source Face 928 has no final saturation here: the linear-clamp RD sampler
    // clamps its coordinate. Do not clamp the SDF before CMM.G interpolation.
    result.rampU = lerp(result.sdfSigned, result.geometrySigned, cmm.g) * 0.5 + 0.5;
    return result;
}

float3 EndfieldEvaluateIlluminationRadiance(EndfieldCharacterParams cp,
    EndfieldIlluminationEnvironment environment,
    EndfieldIlluminationMainLight mainLight, float3 probeDirection,
    float directGate, float castShadow)
{
    float globalAmbient = mad(saturate(dot(probeDirection, cp.cp6.xyz)
        + cp.cp7.x), cp.cp7.y, cp.cp7.z);
    float3 ambientTint = globalAmbient
        * lerp(environment.shadowTint, 1.0.xxx, directGate * cp.cp1.y);
    float normalAmbient = min(environment.intensity * 0.3500000238418579
        + 0.6499999761581421, 1.5);
    float dialogAmbient = clamp(environment.intensity, 1.25, 1.75);
    float3 shadowRadiance = lerp(normalAmbient, dialogAmbient, cp.cp1.x)
        * ambientTint * cp.cp0.w;
    float3 lightRadiance = mainLight.color * mainLight.intensity;
    float lightLuminance = EndfieldIlluminationLuminance(lightRadiance);
    float3 litRadiance = (ambientTint * clamp(environment.intensity, 0.0, 1.5)
        * lerp(1.0.xxx, mainLight.color, cp.cp12.y)
        + lerp(lightLuminance.xxx, lightRadiance, directGate)) * cp.cp0.y;
    return lerp(shadowRadiance, litRadiance, castShadow);
}

EndfieldIlluminationResult EndfieldEvaluateIllumination(
    EndfieldCharacterParams cp, EndfieldIlluminationEnvironment environment,
    EndfieldIlluminationMainLight mainLight, float3 probeDirection,
    float castShadow, EndfieldIlluminationMaterial material,
    EndfieldIlluminationGates gates, bool irisVariant)
{
    EndfieldIlluminationResult result;
    result.radiance = EndfieldEvaluateIlluminationRadiance(cp, environment,
        mainLight, probeDirection, gates.direct, castShadow);

    float3 shadowColor = material.shadowColor * cp.cp0.z;
    float3 deepShadow = EndfieldIlluminationSaturation(shadowColor * 0.65, 1.2);
    float3 liftedShadow = lerp(deepShadow, shadowColor, gates.lift);
    float3 uncolored = lerp(liftedShadow, material.diffuseColor, gates.direct);
    float chroma = max(material.ramp.r, max(material.ramp.g, material.ramp.b))
        - min(material.ramp.r, min(material.ramp.g, material.ramp.b));
    float3 colored = uncolored * lerp(1.0.xxx, material.ramp.rgb, chroma);
    float lumaRecovery = clamp(EndfieldIlluminationLuminance(uncolored)
        / max(EndfieldIlluminationLuminance(colored), 0.001), 0.0, 1.5);
    // Eye's iris/highlight variant omits this saturation, but the Eye-family
    // brow/LUT variant retains it. The family alone is not the branch selector.
    float3 fallbackDiffuse = irisVariant ? material.diffuseColor
        : EndfieldIlluminationSaturation(material.diffuseColor, 1.2);
    float3 fallback = lerp(shadowColor, fallbackDiffuse, gates.fallback);
    result.diffuseColor = lerp(fallback, colored * lumaRecovery, castShadow);
    result.diffuse = result.diffuseColor * result.radiance;

    float specularGate = lerp(gates.fallback, gates.direct, castShadow);
    result.specularAmbientFactor = lerp(cp.cp0.z, 1.0, specularGate)
        * (specularGate * 0.5 + 0.5);
    result.specularRadiance = result.radiance * result.specularAmbientFactor;
    return result;
}

float3 EndfieldIlluminationEyeAdditive(EndfieldCharacterParams cp,
    float3 baseAlbedo, float3 authoredHighlight, float3 authoredScattering,
    float premultiply)
{
    // Original Eye adds these after its lit diffuse/MatCap accumulation.
    // The authored terms include their material mask/color; CP13.xyz does not
    // scale the entire lighting result or the MatCap.
    return (baseAlbedo * cp.cp13.x + authoredHighlight * cp.cp13.y
        + authoredScattering * cp.cp13.z) * premultiply;
}

float3 EndfieldApplyIlluminationExposure(float3 sceneLinear,
    EndfieldIlluminationScene scene)
{
    // Once, after main/additional/other original material contributions.
    return sceneLinear * scene.exposureWithMiscParams.y;
}

#endif
