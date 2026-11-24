#ifndef HOSHADER_ENDFIELD_HAIR_PREGB_NORMAL_CANDIDATE_INCLUDED
#define HOSHADER_ENDFIELD_HAIR_PREGB_NORMAL_CANDIDATE_INCLUDED
#include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldHairCore.hlsl"

// TESTS ONLY: Ardelia captured Hair PreGB native730/ref696 PS00cf31fc5c40c10d.
// All N/T inputs are explicitly supplied interpolated arithmetic cutpoints.
// There is no carrier, geometry/frame publisher or fake material-normal source.
// The caller must have already passed source HairBrowMask clip52..55.
struct EndfieldHairPreGBNormalCandidate
{
    float3 tangentNormal, rawCombined, signedMapped, normalizedMaterial;
    float4 encodedMetadata;
    float sourceFacingFactor;
};

float2 EndfieldHairPreGBSampleHNCandidate(Texture2D<float4> splitNormal,
    SamplerState sourceLinearRepeat, float2 sharedBaseUV, float nativeBias)
{
    // Source58 is t1/s0 SampleBias(cb0[26].x), RG only. The selected capture
    // binds original linear BC7 HN; BA belong to a different specular consumer.
    return splitNormal.SampleBias(sourceLinearRepeat,sharedBaseUV,nativeBias).rg;
}

bool EndfieldHairPreGBNormalEvaluateCandidate(float3 rawInterpolatedNormal,
    float4 rawInterpolatedTangent,float2 decodedHN_RG,float bumpScale,
    bool frontFace,float sourceBackFaceNormalFlip,out EndfieldHairPreGBNormalCandidate result)
{
    result=(EndfieldHairPreGBNormalCandidate)0;
    result.tangentNormal=EndfieldHairCoreTangentNormal(decodedHN_RG,bumpScale);
    result.rawCombined=EndfieldHairCoreCombineTbn(rawInterpolatedNormal,
        rawInterpolatedTangent,result.tangentNormal);
    result.sourceFacingFactor=frontFace?1.0:mad(sourceBackFaceNormalFlip,2.0,-1.0);
    // Source58..71 and88..94 are exactly the existing Hair RG core, including
    // raw (not independently normalized) TBN, Z-before-scale and FLT_MIN floor.
    result.signedMapped=EndfieldHairCoreDiffuseNormal(rawInterpolatedNormal,
        rawInterpolatedTangent,decodedHN_RG,bumpScale,result.sourceFacingFactor);
    // Source95..97 normalizes AGAIN after the facing factor. In particular a
    // nonzero fractional back-face factor does not remain a normal magnitude.
    result.normalizedMaterial=result.signedMapped*rsqrt(dot(result.signedMapped,result.signedMapped));
    precise float l1=dot(abs(result.normalizedMaterial),float3(1,1,1));
    precise float2 oct=result.normalizedMaterial.xz/l1;
    precise float2 signs=float2(oct.x>=0.0?1.0:-1.0,oct.y>=0.0?1.0:-1.0);
    precise float2 folded=signs*(1.0-abs(oct.yx));
    oct=result.normalizedMaterial.y<=0.0?folded:oct;
    // Source106+118 writes normal o3, not the motion/type data in o1.
    result.encodedMetadata=float4(mad(oct,0.5,0.5),0.0,1.0);
    // Undefined source normalization domains remain invalid; never substitute
    // a made-up axis, geometric normal, oct midpoint or carrier in this helper.
    return all(isfinite(result.normalizedMaterial))&&all(isfinite(result.encodedMetadata));
}
#endif
