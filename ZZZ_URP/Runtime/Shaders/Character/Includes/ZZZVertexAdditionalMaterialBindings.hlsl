#ifndef HOSHADER_ZZZ_VERTEX_ADDITIONAL_MATERIAL_BINDINGS_INCLUDED
#define HOSHADER_ZZZ_VERTEX_ADDITIONAL_MATERIAL_BINDINGS_INCLUDED

#include "ZZZVertexAdditionalLighting.hlsl"

// Numerical source binding only. Mode0 preserves the existing supplied mesh
// stream; mode1 evaluates explicit records at each actual VS world position.
// No native producer, Unity-light mapping, resource or uniform is declared here.
struct ZZZVertexAdditionalVertexBindings
{
    float4 colorRequired; // RGB, required input-group mask (0 for legacy stream).
    float3 failureState; // Missing, unqualified, invalid. Zero is good; >0 is bad.
};

ZZZVertexAdditionalVertexBindings ZZZEvaluateVertexAdditionalBoundValues(
    ZZZVertexAdditionalInputs input, float sourceMode, float3 suppliedStream)
{
    ZZZVertexAdditionalVertexBindings result;
    result.colorRequired = float4(suppliedStream, 0.0);
    result.failureState = 0.0;
    if (sourceMode == 0.0) return result;
    if (!(sourceMode > 0.5 && sourceMode < 1.5)) input.providedMask = 0u;
    ZZZVertexAdditionalResult evaluated = ZZZEvaluateVertexAdditional(input);
    result.colorRequired = float4(evaluated.color, (float)evaluated.requiredMask);
    result.failureState = float3((float)evaluated.missingSupplied,
        (float)evaluated.unqualifiedNative, (float)evaluated.invalidDomain);
    return result;
}

// Use interpolated failure values before rounding. A bad vertex affects every
// pixel with positive interpolation weight; neither a flat flag nor a .5 test
// can preserve that contract. Consumers may only tighten their own group bits.
void ZZZApplyVertexAdditionalAvailability(float3 failureState, uint consumerBit,
    inout uint providedMask, inout uint qualifiedMask)
{
    bool finiteState = ZZZVertexAdditionalFinite3(failureState);
    bool incomplete = !finiteState || failureState.x > 0.0 || failureState.z > 0.0;
    bool unqualified = incomplete || failureState.y > 0.0;
    if (incomplete) providedMask &= ~consumerBit;
    if (unqualified) qualifiedMask &= ~consumerBit;
}

#if defined(ZZZ_VERTEX_ADDITIONAL_BINDINGS_MATERIAL_UNIFORMS)
ZZZVertexAdditionalInputs ZZZReadVertexAdditionalInputs(float3 positionWS)
{
    ZZZVertexAdditionalInputs result;
    result.providedMask = (uint)_ZZZVertexAdditionalProvidedMask & ZZZ_VERTEX_ADDITIONAL_ALL_GROUPS;
    result.qualifiedMask = (uint)_ZZZVertexAdditionalQualifiedMask & ZZZ_VERTEX_ADDITIONAL_ALL_GROUPS;
    result.sourceCount = _ZZZVertexAdditionalCount;
    result.positionWS = positionWS;
    result.globalIntensity = _ZZZVertexAdditionalGlobalIntensity;
    result.light0.position = _ZZZVertexAdditionalLight0Position;
    result.light0.angularVector = _ZZZVertexAdditionalLight0AngularVector;
    result.light0.distanceAngular = _ZZZVertexAdditionalLight0DistanceAngular;
    result.light0.color = _ZZZVertexAdditionalLight0Color;
    result.light1.position = _ZZZVertexAdditionalLight1Position;
    result.light1.angularVector = _ZZZVertexAdditionalLight1AngularVector;
    result.light1.distanceAngular = _ZZZVertexAdditionalLight1DistanceAngular;
    result.light1.color = _ZZZVertexAdditionalLight1Color;
    result.light2.position = _ZZZVertexAdditionalLight2Position;
    result.light2.angularVector = _ZZZVertexAdditionalLight2AngularVector;
    result.light2.distanceAngular = _ZZZVertexAdditionalLight2DistanceAngular;
    result.light2.color = _ZZZVertexAdditionalLight2Color;
    result.light3.position = _ZZZVertexAdditionalLight3Position;
    result.light3.angularVector = _ZZZVertexAdditionalLight3AngularVector;
    result.light3.distanceAngular = _ZZZVertexAdditionalLight3DistanceAngular;
    result.light3.color = _ZZZVertexAdditionalLight3Color;
    return result;
}

ZZZVertexAdditionalVertexBindings ZZZReadVertexAdditionalBindings(float3 positionWS, float3 suppliedStream)
{
    // The early legacy route does not inspect any count, row or provenance value.
    if (_ZZZVertexAdditionalSourceMode == 0.0)
    {
        ZZZVertexAdditionalVertexBindings result;
        result.colorRequired = float4(suppliedStream, 0.0);
        result.failureState = 0.0;
        return result;
    }
    return ZZZEvaluateVertexAdditionalBoundValues(ZZZReadVertexAdditionalInputs(positionWS),
        _ZZZVertexAdditionalSourceMode, suppliedStream);
}
#endif

#endif
