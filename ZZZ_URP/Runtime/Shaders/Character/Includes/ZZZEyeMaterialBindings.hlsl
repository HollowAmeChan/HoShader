#ifndef HOSHADER_ZZZ_EYE_MATERIAL_BINDINGS_INCLUDED
#define HOSHADER_ZZZ_EYE_MATERIAL_BINDINGS_INCLUDED

#include "ZZZEyeLighting.hlsl"

// Explicit value binding only. The calling shader owns uniforms and resources;
// neither supplied values nor a successful calculation qualify native producers.
struct ZZZEyeVertexBindings
{
    float4 routing; // selected U, signed angle, blue bit16, fallback threshold
    float2 receiverValidity; // 1-actor52, angle valid
};

ZZZEyeVertexBindings ZZZBuildEyeVertexBindings(float4 nativeColor, float2 uv0, float2 uv3,
    float3 actorPosition, float actor52, float3 middlePosition, float3 objectBasisX,
    float3 objectBasisY, float3 worldToObjectX, float3 worldToObjectY, float3 worldToObjectZ)
{
    ZZZFaceAngleResult angle = ZZZFaceVertexLightAngle(actorPosition, middlePosition,
        objectBasisX, objectBasisY, worldToObjectX, worldToObjectY, worldToObjectZ);
    ZZZFaceVertexBlue blue = ZZZDecodeFaceVertexBlue(nativeColor.b);
    ZZZEyeVertexBindings result;
    result.routing = float4(ZZZFaceEyeLightmapUV(uv0, angle.signedAngle).x,
        angle.signedAngle, blue.useLightmap, ZZZFaceEyeFallbackThreshold(uv3, angle.signedAngle));
    // Eye VS0 does not multiply this receiver by COLOR.a as Standard does.
    result.receiverValidity = float2(1.0 - actor52, (float)angle.valid);
    return result;
}

struct ZZZEyeFragmentBindings
{
    float4 diagnosticDiffuse;
    float4 tintedPostOverlayDiffuse; // Complete tinted post-overlay RGB, original MainTex alpha.
    float4 interpolatedVertexLookup; // Decoded in VS, still separate from diffuse.
    ZZZFaceEyeLightmap lightmap;
    float signedLightAngle;
    float vertexReceiver;
    float interpolatedAngleValid;
    float3 interpolatedNormal;
    float3 positionWS;
    float3 cameraPosition;
    float3 interpolatedAdditionalLight;
    uint baseColorMissingInputs;
    uint vertexLookupAvailable;
};

struct ZZZEyeBoundResult
{
    ZZZEyeMaterialResult material;
    uint missingSupplied;
    uint unqualifiedNative;
    uint evaluatedSupplied;
};

void ZZZEvaluateEyeBoundValuesInto(ZZZEyeFragmentBindings fragment,
    ZZZEyeMaterialInputs material, ZZZEyeCompositionSources sources,
    float valueMode, uint qualifiedMask, out ZZZEyeBoundResult result)
{
    bool enabled = valueMode > 0.5 && valueMode < 1.5;
    sources.availableMask &= ZZZ_EYE_REQUIRED;
    if (!enabled) sources.availableMask = 0u;
    if (fragment.baseColorMissingInputs != 0u)
        sources.availableMask &= ~ZZZ_EYE_BASE_COLOR_AVAILABLE;
    if (fragment.vertexLookupAvailable == 0u)
        sources.availableMask &= ~ZZZ_EYE_VERTEX_LOOKUP_AVAILABLE;
    if (!(fragment.interpolatedAngleValid > 0.5))
        sources.availableMask &= ~ZZZ_EYE_FACE_SURFACE_AVAILABLE;
    result.missingSupplied = ZZZ_EYE_REQUIRED & ~sources.availableMask;
    result.unqualifiedNative = ZZZ_EYE_REQUIRED & ~(qualifiedMask & sources.availableMask);
    // The aggregate owns diagnostic premultiplication and invalid-domain1024.
    // It rejects missing producers before using their domains or light equations.
    ZZZEvaluateEyeMaterialInto(material, sources, result.material);
    result.evaluatedSupplied = result.material.missingInputs == 0u ? 1u : 0u;
}

ZZZEyeBoundResult ZZZEvaluateEyeBoundValues(ZZZEyeFragmentBindings fragment,
    ZZZEyeMaterialInputs material, ZZZEyeCompositionSources sources, float valueMode, uint qualifiedMask)
{
    ZZZEyeBoundResult result;
    ZZZEvaluateEyeBoundValuesInto(fragment, material, sources, valueMode, qualifiedMask, result);
    return result;
}

#if defined(ZZZ_EYE_BINDINGS_MATERIAL_UNIFORMS)
ZZZEyeMaterialInputs ZZZReadEyeMaterialInputs(ZZZEyeFragmentBindings fragment)
{
    ZZZEyeMaterialInputs result;
    result.diagnosticDiffuse = fragment.diagnosticDiffuse;
    result.tintedPostOverlayDiffuse = fragment.tintedPostOverlayDiffuse;
    result.interpolatedVertexLookup = fragment.interpolatedVertexLookup;
    result.lightmap = fragment.lightmap;
    result.signedLightAngle = fragment.signedLightAngle;
    result.vertexReceiver = fragment.vertexReceiver;
    result.interpolatedNormal = fragment.interpolatedNormal;
    result.positionWS = fragment.positionWS;
    result.materialColorAlpha = _Color.a;
    result.smoothness = _AlbedoSmoothness;
    result.shallowColor = _ShallowColor.rgb;
    result.shadowColor = _ShadowColor.rgb;
    result.fadeByZ = _ShadowColorFadeByZ;
    result.receiveShadows = _ReceiveShadows;
    result.decolorizationContrast = _DecolorizationContrast.xy;
    result.overrideAmount = _Override;
    result.overrideColor = _OverrideColor;
    return result;
}

ZZZEyeCompositionSources ZZZReadEyeCompositionSources(ZZZEyeFragmentBindings fragment)
{
    ZZZEyeCompositionSources result;
    // Reuse only numerical vectors. Eye owns all ten availability bits.
    result.availableMask = (uint)_ZZZEyeProvidedMask & ZZZ_EYE_REQUIRED;
    result.cameraPosition = fragment.cameraPosition;
    result.actorPosition = _ZZZStandardActorPositionRadius.xyz;
    result.actorRadius = _ZZZStandardActorPositionRadius.w;
    result.actorColor = _ZZZStandardActorColor7.xyz;
    result.actor16W = _ZZZStandardActorColor7.w;
    result.actor28 = _ZZZStandardActorColor7.w;
    result.actor32 = _ZZZStandardActor8_13_EntityY_PackedW.x;
    result.actor52 = _ZZZStandardActor8_13_EntityY_PackedW.y;
    result.actorAmbientOther = _ZZZStandardActorAmbientOther.xyz;
    result.avatarColor = _ZZZStandardAvatarMainColor;
    result.entityY = _ZZZStandardActor8_13_EntityY_PackedW.z;
    result.packedParams0W = _ZZZStandardActor8_13_EntityY_PackedW.w;
    result.gradientShape = _ZZZStandardAmbientGradientShape;
    result.gradientColor = _ZZZStandardAmbientGradientColor;
    result.palette.shallow = _ZZZStandardPostShallowTint.rgb;
    result.palette.shallowFade = _ZZZStandardPostShallowFadeTint.rgb;
    result.palette.shadow = _ZZZStandardPostShadowTint.rgb;
    result.palette.shadowFade = _ZZZStandardPostShadowFadeTint.rgb;
    result.palette.front = _ZZZStandardPostFrontTint.rgb;
    result.palette.sss = _ZZZStandardPostSssTint.rgb;
    result.characterAmbient = _ZZZStandardCharacterAmbientBlackCanvas.xyz;
    result.vertexAdditionalLight = fragment.interpolatedAdditionalLight;
    result.tonemapRange = _ZZZStandardLightTonemap.xy;
    result.blackCanvas = _ZZZStandardCharacterAmbientBlackCanvas.w;
    result.mainShadowsOn = _ZZZStandardShadowState.x;
    result.sampledMainVisibility = _ZZZStandardShadowState.z;
    result.perObjectDelta = _ZZZStandardShadowState.w;
    result.perObjectEnabled = _ZZZStandardShadowState.y;
    // Native fog MainLightColor alpha is distinct from AvatarMainLightColor.a.
    result.fogMainLightDirection = _ZZZEyeFogMainLight.xyz;
    result.fogMainLightColorAlpha = _ZZZEyeFogMainLight.w;
    result.fog.row171 = _ZZZEyeFogRow171;
    result.fog.row172 = _ZZZEyeFogRow172;
    result.fog.row173 = _ZZZEyeFogRow173;
    result.fog.row174 = _ZZZEyeFogRow174;
    result.fog.row175 = _ZZZEyeFogRow175;
    result.fog.row176 = _ZZZEyeFogRow176;
    result.fog.row177 = _ZZZEyeFogRow177;
    result.fog.row178 = _ZZZEyeFogRow178;
    result.fog.row179 = _ZZZEyeFogRow179;
    result.fog.row180 = _ZZZEyeFogRow180;
    result.fog.row181 = _ZZZEyeFogRow181;
    result.fog.row182 = _ZZZEyeFogRow182;
    result.fog.row183 = _ZZZEyeFogRow183;
    result.fog.row184 = _ZZZEyeFogRow184;
    result.fog.row185 = _ZZZEyeFogRow185;
    result.fog.row186 = _ZZZEyeFogRow186;
    result.fog.weatherSaturation = _ZZZEyeWeatherSaturation;
    return result;
}

ZZZEyeVertexBindings ZZZReadEyeVertexBindings(float4 nativeColor, float2 uv0, float2 uv3,
    float4x4 objectToWorld, float4x4 worldToObject)
{
    // These are the vectors multiplied by x/y/z in the selected VS, i.e. columns
    // in Unity's logical matrices. Do not pass row vectors by naming convention.
    return ZZZBuildEyeVertexBindings(nativeColor, uv0, uv3, _ZZZStandardActorPositionRadius.xyz,
        _ZZZStandardActor8_13_EntityY_PackedW.y, _ZZZEyeMiddlePosition.xyz,
        float3(objectToWorld[0][0], objectToWorld[1][0], objectToWorld[2][0]),
        float3(objectToWorld[0][1], objectToWorld[1][1], objectToWorld[2][1]),
        float3(worldToObject[0][0], worldToObject[1][0], worldToObject[2][0]),
        float3(worldToObject[0][1], worldToObject[1][1], worldToObject[2][1]),
        float3(worldToObject[0][2], worldToObject[1][2], worldToObject[2][2]));
}

ZZZEyeBoundResult ZZZBindAndEvaluateEye(ZZZEyeFragmentBindings fragment)
{
    return ZZZEvaluateEyeBoundValues(fragment, ZZZReadEyeMaterialInputs(fragment),
        ZZZReadEyeCompositionSources(fragment), _ZZZEyeValueMode, (uint)_ZZZEyeQualifiedMask);
}
#endif

#endif
