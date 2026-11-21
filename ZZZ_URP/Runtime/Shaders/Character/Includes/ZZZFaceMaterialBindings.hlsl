#ifndef HOSHADER_ZZZ_FACE_MATERIAL_BINDINGS_INCLUDED
#define HOSHADER_ZZZ_FACE_MATERIAL_BINDINGS_INCLUDED

#include "ZZZFaceComposition.hlsl"

// Explicit values only. Uniform/resource declarations belong to the caller.
// Successful supplied-value evaluation does not qualify native producers.
struct ZZZFaceVertexBindings
{
    float4 routing; // Selected U, signed angle, blue bit16, selected UV3 fallback.
    float2 receiverValidity; // 1-actor52, source angle-domain validity.
    float regionCode; // Low-two-bit decoding occurs before float interpolation.
};

ZZZFaceVertexBindings ZZZBuildFaceVertexBindings(float4 nativeColor, float2 uv0, float2 uv3,
    float3 actorPosition, float actor52, float3 middlePosition, float3 objectBasisX,
    float3 objectBasisY, float3 worldToObjectX, float3 worldToObjectY, float3 worldToObjectZ)
{
    ZZZFaceAngleResult angle = ZZZFaceVertexLightAngle(actorPosition, middlePosition,
        objectBasisX, objectBasisY, worldToObjectX, worldToObjectY, worldToObjectZ);
    ZZZFaceVertexBlue blue = ZZZDecodeFaceVertexBlue(nativeColor.b);
    ZZZFaceVertexBindings result;
    result.routing = float4(ZZZFaceEyeLightmapUV(uv0, angle.signedAngle).x,
        angle.signedAngle, blue.useLightmap, ZZZFaceEyeFallbackThreshold(uv3, angle.signedAngle));
    result.receiverValidity = float2(1.0 - actor52, (float)angle.valid);
    result.regionCode = blue.regionCode;
    return result;
}

struct ZZZFaceFragmentBindings
{
    float3 diagnosticTintedAlbedo;
    float3 tintedPostOverlayAlbedo; // Complete tinted pre-nose RGB; no second tint.
    float diffuseAlpha; // Original MainTex alpha; supplied map alpha is unused.
    float regionCode, vertexAlpha, signedLightAngle, vertexReceiver;
    float interpolatedAngleValid;
    ZZZFaceEyeLightmap lightmap;
    float3 interpolatedNormal, interpolatedView, positionWS, cameraPosition;
    float3 interpolatedAdditionalLight;
    uint baseColorMissingInputs;
    uint surfaceAvailable;
};

struct ZZZFaceBoundResult
{
    ZZZFaceMaterialResult material;
    uint missingSupplied, unqualifiedNative, evaluatedSupplied;
};

void ZZZEvaluateFaceBoundValuesInto(ZZZFaceFragmentBindings fragment,
    ZZZFaceMaterialInputs material, ZZZFaceCompositionSources sources,
    float valueMode, uint qualifiedMask, out ZZZFaceBoundResult result)
{
    bool enabled = valueMode > 0.5 && valueMode < 1.5;
    sources.availableMask &= ZZZ_FACE_REQUIRED;
    if (!enabled) sources.availableMask = 0u;
    if (fragment.baseColorMissingInputs != 0u)
        sources.availableMask &= ~ZZZ_FACE_BASE_COLOR_AVAILABLE;
    if (fragment.surfaceAvailable == 0u || !(fragment.interpolatedAngleValid > 0.5))
        sources.availableMask &= ~ZZZ_FACE_SURFACE_AVAILABLE;
    result.missingSupplied = ZZZ_FACE_REQUIRED & ~sources.availableMask;
    result.unqualifiedNative = ZZZ_FACE_REQUIRED & ~(qualifiedMask & sources.availableMask);
    ZZZEvaluateFaceMaterialInto(material, sources, result.material);
    result.evaluatedSupplied = result.material.missingInputs == 0u ? 1u : 0u;
}

ZZZFaceBoundResult ZZZEvaluateFaceBoundValues(ZZZFaceFragmentBindings fragment,
    ZZZFaceMaterialInputs material, ZZZFaceCompositionSources sources,
    float valueMode, uint qualifiedMask)
{
    ZZZFaceBoundResult result;
    ZZZEvaluateFaceBoundValuesInto(fragment, material, sources, valueMode, qualifiedMask, result);
    return result;
}

#if defined(ZZZ_FACE_BINDINGS_MATERIAL_UNIFORMS)
ZZZFaceMaterialInputs ZZZReadFaceMaterialInputs(ZZZFaceFragmentBindings fragment)
{
    ZZZFaceMaterialInputs result;
    result.diagnosticTintedAlbedo = fragment.diagnosticTintedAlbedo;
    result.tintedPostOverlayAlbedo = fragment.tintedPostOverlayAlbedo;
    result.diffuseAlpha = fragment.diffuseAlpha;
    result.regionCode = fragment.regionCode;
    result.vertexAlpha = fragment.vertexAlpha;
    result.signedLightAngle = fragment.signedLightAngle;
    result.vertexReceiver = fragment.vertexReceiver;
    result.lightmap = fragment.lightmap;
    result.interpolatedNormal = fragment.interpolatedNormal;
    result.interpolatedView = fragment.interpolatedView;
    result.positionWS = fragment.positionWS;
    result.materialColorAlpha = _Color.a;
    result.albedoSmoothness = float3(_AlbedoSmoothness, _AlbedoSmoothness2, _AlbedoSmoothness3);
    result.shallow0 = _ShallowColor.rgb;
    result.shallow1 = _ShallowColor2.rgb;
    result.shallow2 = _ShallowColor3.rgb;
    result.shadow0 = _ShadowColor.rgb;
    result.shadow1 = _ShadowColor2.rgb;
    result.shadow2 = _ShadowColor3.rgb;
    result.outline0 = _OutlineColor.rgb;
    result.outline1 = _OutlineColor2.rgb;
    result.outline2 = _OutlineColor3.rgb;
    result.noseDisplacement = float2(_NoseLineHoriDisp, _NoseLineLkDnDisp);
    result.fadeByZ = _ShadowColorFadeByZ;
    result.receiveShadows = _ReceiveShadows;
    result.decolorizationContrast = _DecolorizationContrast.xy;
    result.overrideAmount = _Override;
    result.overrideColor = _OverrideColor;
    return result;
}

ZZZFaceCompositionSources ZZZReadFaceCompositionSources(ZZZFaceFragmentBindings fragment)
{
    ZZZFaceCompositionSources result;
    result.availableMask = (uint)_ZZZFaceProvidedMask & ZZZ_FACE_REQUIRED;
    result.cameraPosition = fragment.cameraPosition;
    result.actorPosition = _ZZZStandardActorPositionRadius.xyz;
    result.actorRadius = _ZZZStandardActorPositionRadius.w;
    result.actorColor = _ZZZStandardActorColor7.xyz;
    result.actor16W = _ZZZStandardActorColor7.w;
    result.actor28 = _ZZZStandardActorColor7.w;
    result.actor32 = _ZZZStandardActor8_13_EntityY_PackedW.x;
    result.actor52 = _ZZZStandardActor8_13_EntityY_PackedW.y;
    result.actorAmbientSkin = _ZZZStandardActorAmbientSkin.xyz;
    result.actorAmbientOther = _ZZZStandardActorAmbientOther.xyz;
    result.avatarColor = _ZZZStandardAvatarMainColor;
    result.entityY = _ZZZStandardActor8_13_EntityY_PackedW.z;
    result.packedParams0W = _ZZZStandardActor8_13_EntityY_PackedW.w;
    result.gradientShape = _ZZZStandardAmbientGradientShape;
    result.gradientColor = _ZZZStandardAmbientGradientColor;
    result.headRow0 = _ZZZFaceHeadRow0.xyz;
    result.headRow1 = _ZZZFaceHeadRow1.xyz;
    result.headRow2 = _ZZZFaceHeadRow2.xyz;
    result.skinPalette.shallow = _ZZZStandardSkinShallowTint.rgb;
    result.skinPalette.shallowFade = _ZZZStandardSkinShallowFadeTint.rgb;
    result.skinPalette.shadow = _ZZZStandardSkinShadowTint.rgb;
    result.skinPalette.shadowFade = _ZZZStandardSkinShadowFadeTint.rgb;
    result.skinPalette.front = _ZZZStandardSkinFrontTint.rgb;
    result.skinPalette.sss = _ZZZStandardSkinSssTint.rgb;
    result.otherPalette.shallow = _ZZZStandardPostShallowTint.rgb;
    result.otherPalette.shallowFade = _ZZZStandardPostShallowFadeTint.rgb;
    result.otherPalette.shadow = _ZZZStandardPostShadowTint.rgb;
    result.otherPalette.shadowFade = _ZZZStandardPostShadowFadeTint.rgb;
    result.otherPalette.front = _ZZZStandardPostFrontTint.rgb;
    result.otherPalette.sss = _ZZZStandardPostSssTint.rgb;
    result.characterAmbient = _ZZZStandardCharacterAmbientBlackCanvas.xyz;
    result.vertexAdditionalLight = fragment.interpolatedAdditionalLight;
    result.tonemapRange = _ZZZStandardLightTonemap.xy;
    result.blackCanvas = _ZZZStandardCharacterAmbientBlackCanvas.w;
    result.mainShadowsOn = _ZZZStandardShadowState.x;
    result.sampledMainVisibility = _ZZZStandardShadowState.z;
    result.perObjectDelta = _ZZZStandardShadowState.w;
    result.perObjectEnabled = _ZZZStandardShadowState.y;
    result.stencilReceiver = _ZZZFaceStencilReceiver;
    return result;
}

ZZZFaceVertexBindings ZZZReadFaceVertexBindings(float4 nativeColor, float2 uv0, float2 uv3,
    float4x4 objectToWorld, float4x4 worldToObject)
{
    // Native vector multiply/add uses the logical matrix columns, not rows.
    return ZZZBuildFaceVertexBindings(nativeColor, uv0, uv3, _ZZZStandardActorPositionRadius.xyz,
        _ZZZStandardActor8_13_EntityY_PackedW.y, _ZZZFaceMiddlePosition.xyz,
        float3(objectToWorld[0][0], objectToWorld[1][0], objectToWorld[2][0]),
        float3(objectToWorld[0][1], objectToWorld[1][1], objectToWorld[2][1]),
        float3(worldToObject[0][0], worldToObject[1][0], worldToObject[2][0]),
        float3(worldToObject[0][1], worldToObject[1][1], worldToObject[2][1]),
        float3(worldToObject[0][2], worldToObject[1][2], worldToObject[2][2]));
}

ZZZFaceBoundResult ZZZBindAndEvaluateFace(ZZZFaceFragmentBindings fragment)
{
    return ZZZEvaluateFaceBoundValues(fragment, ZZZReadFaceMaterialInputs(fragment),
        ZZZReadFaceCompositionSources(fragment), _ZZZFaceValueMode, (uint)_ZZZFaceQualifiedMask);
}
#endif

#endif
