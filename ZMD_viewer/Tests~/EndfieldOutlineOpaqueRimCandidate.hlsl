#ifndef HOSHADER_ENDFIELD_OUTLINE_OPAQUE_RIM_CANDIDATE_INCLUDED
#define HOSHADER_ENDFIELD_OUTLINE_OPAQUE_RIM_CANDIDATE_INCLUDED
#include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldPunctual.hlsl"

// TESTS ONLY: selected Ardelia Outline94 PS75576a00d3d97fdf native526/ref455.
// Pure arithmetic with explicit original cutpoints. This does not fetch a
// normal/depth, produce geometry, assign SV_Position.w semantics, resolve a
// Spot944 shadow, or assert the source depth raster/copy has been restored.
struct EndfieldOutlineOpaqueRimCandidate
{
    float2 rawNormalViewXY,aspectDirection,rasterUV,depthUV;
    float sampledLinearDepth,depthGapGate,weightedAttenuation,normalLight;
    float3 projectedLightDirection,tint,rawContribution,accumulatedColor;
};

float2 EndfieldOutlineOpaqueRimNormalViewCandidate(float3 sourceMaterialNormal,
    float4 sourceViewColumn0,float4 sourceViewColumn1,float4 sourceViewColumn2)
{
    // Actual source482..484: y multiply first, x MAD, then z MAD.
    precise float2 projected=sourceMaterialNormal.y*sourceViewColumn1.xy;
    projected=mad(sourceViewColumn0.xy,sourceMaterialNormal.x,projected);
    return mad(sourceViewColumn2.xy,sourceMaterialNormal.z,projected);
}

bool EndfieldOutlineOpaqueRimEvaluateCandidate(float2 expandedRasterPosition,
    float2 sourceScreenReciprocal,float4 sourceScreenParams,
    float3 sourceMaterialNormal,float4 sourceViewColumn0,float4 sourceViewColumn1,float4 sourceViewColumn2,
    float4 sourceZBufferParams,float sampledRawDepth,float sourceFragmentWOperand,
    float3 sourceCameraBackward,float3 sourceLightDirection,float3 sourceLightColor,
    float sourceNprWidth,float sourceNprTint,float resolvedActiveAttenuation,
    float resolvedNativeVisibilityOrRadialEligibility,float3 originalPrelightRGB,
    float originalAlphaPremultiplyFactor,float3 incomingColor,
    out EndfieldOutlineOpaqueRimCandidate result)
{
    result=(EndfieldOutlineOpaqueRimCandidate)0;
    result.rawNormalViewXY=EndfieldOutlineOpaqueRimNormalViewCandidate(sourceMaterialNormal,
        sourceViewColumn0,sourceViewColumn1,sourceViewColumn2);
    precise float inverseViewLength=rsqrt(dot(result.rawNormalViewXY,result.rawNormalViewXY));
    result.aspectDirection=result.rawNormalViewXY*inverseViewLength;
    result.aspectDirection*=float2(sourceScreenParams.y/sourceScreenParams.x,1.0);
    result.rasterUV=expandedRasterPosition*sourceScreenReciprocal;
    result.depthUV=EndfieldPunctualHairRimSampleUV(result.rasterUV,
        result.rawNormalViewXY,sourceScreenParams,sourceNprWidth);
    // The source t3/s0 fetch is point-clamp SampleLevel0 .r. Tests inject its
    // raw result and keep z/w linearization separate from the other operand.
    precise float denominator=mad(sourceZBufferParams.z,sampledRawDepth,sourceZBufferParams.w);
    result.sampledLinearDepth=1.0/denominator;
    // sourceFragmentWOperand is raw PS v0.w. A current Unity camera producer
    // must establish its mapping; neither Unity SV_Position.w nor its reciprocal
    // is asserted here to be that original input.
    result.depthGapGate=EndfieldPunctualHairRimDepthGate(result.sampledLinearDepth,sourceFragmentWOperand);
    precise float visibilityGate=resolvedNativeVisibilityOrRadialEligibility*result.depthGapGate;
    result.weightedAttenuation=resolvedActiveAttenuation*visibilityGate;
    result.projectedLightDirection=EndfieldPunctualRimDirection(sourceCameraBackward,sourceLightDirection);
    result.normalLight=saturate(dot(sourceMaterialNormal,result.projectedLightDirection));
    // Original537 then909. Passing rounded nativeDiffuse-.5 to the generic
    // surface-Rim helper would lose this first original MAD cutpoint.
    precise float3 tintBase=mad(originalPrelightRGB,asfloat(0x3f75c28fu),-.5);
    result.tint=mad(sourceNprTint,tintBase,.5);
    precise float3 radiance=result.weightedAttenuation*sourceLightColor;
    precise float3 material=mad(result.normalLight,result.tint,0.0);
    result.rawContribution=radiance*material;
    result.accumulatedColor=mad(result.rawContribution,originalAlphaPremultiplyFactor,incomingColor);
    return all(isfinite(result.depthUV))&&isfinite(result.sampledLinearDepth)
        &&all(isfinite(result.projectedLightDirection))&&all(isfinite(result.accumulatedColor));
}
#endif
