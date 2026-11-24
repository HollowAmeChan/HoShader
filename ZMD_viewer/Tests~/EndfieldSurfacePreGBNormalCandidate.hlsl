#ifndef HOSHADER_ENDFIELD_SURFACE_PREGB_NORMAL_CANDIDATE_INCLUDED
#define HOSHADER_ENDFIELD_SURFACE_PREGB_NORMAL_CANDIDATE_INCLUDED
#include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldNativeNormalCore.hlsl"

// TESTS ONLY: exact selected Ardelia Eye/Face geometric and Body/Cloth R*A
// PreGB cutpoints. Hair730 RG is a separate frozen kernel. No geometry, clip,
// source metadata producer or source-state eligibility is fabricated here.
struct EndfieldSurfacePreGBNormalCandidate
{
    float3 tangentNormal,rawCombined,signedMapped,normalizedMaterial;
    float sourceFacingFactor;
    float4 encodedMetadata;
};

float4 EndfieldSurfacePreGBSampleNCandidate(Texture2D<float4> normalMap,
    SamplerState sourceLinearRepeat,float2 sharedBaseUV,float nativeBias)
{
    // Source .xywz / R*A swizzle is performed by NativeNormalCoreTangent.
    // RGBA sampling preserves sRGB conversion for the selected Fur01 BC7 map.
    return normalMap.SampleBias(sourceLinearRepeat,sharedBaseUV,nativeBias);
}

bool EndfieldSurfacePreGBNormalEvaluateCandidate(uint normalMode,
    float3 rawInterpolatedNormal,float4 rawInterpolatedTangent,float4 sampledN_RGBA,
    float bumpScale,bool frontFace,float backFaceNormalFlip,float sourceMetadataA,
    out EndfieldSurfacePreGBNormalCandidate result)
{
    result=(EndfieldSurfacePreGBNormalCandidate)0;
    result.sourceFacingFactor=frontFace?1.0:mad(backFaceNormalFlip,2.0,-1.0);
    if(normalMode==2u)
    {
        // No tangent/map prerequisite and no first-normalization floor.
        result.signedMapped=EndfieldNativeNormalCoreGeometric(rawInterpolatedNormal,
            result.sourceFacingFactor);
    }
    else if(normalMode==3u)
    {
        result.tangentNormal=EndfieldNativeNormalCoreTangent(sampledN_RGBA,bumpScale);
        result.rawCombined=EndfieldNativeNormalCoreCombine(rawInterpolatedNormal,
            rawInterpolatedTangent,result.tangentNormal);
        result.signedMapped=EndfieldNativeNormalCoreMapped(rawInterpolatedNormal,
            rawInterpolatedTangent,sampledN_RGBA,bumpScale,result.sourceFacingFactor);
    }
    else return false;
    // All five selected source PSs normalize a second time after facing.
    result.normalizedMaterial=result.signedMapped*rsqrt(dot(result.signedMapped,result.signedMapped));
    precise float l1=dot(abs(result.normalizedMaterial),float3(1,1,1));
    precise float2 oct=result.normalizedMaterial.xz/l1;
    precise float2 signs=float2(oct.x>=0.0?1.0:-1.0,oct.y>=0.0?1.0:-1.0);
    precise float2 folded=signs*(1.0-abs(oct.yx));
    oct=result.normalizedMaterial.y<=0.0?folded:oct;
    result.encodedMetadata=float4(mad(oct,.5,.5),0.0,sourceMetadataA);
    return all(isfinite(result.normalizedMaterial))&&all(isfinite(result.encodedMetadata));
}
#endif
