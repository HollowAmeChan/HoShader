#ifndef HOSHADER_ENDFIELD_OUTLINE_PUNCTUAL_CONTRIBUTION_CANDIDATE_INCLUDED
#define HOSHADER_ENDFIELD_OUTLINE_PUNCTUAL_CONTRIBUTION_CANDIDATE_INCLUDED
#include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldPunctualDiffuse.hlsl"

// TESTS ONLY: selected original Akekuri Default0/Ramp1 source suffix. All
// materials, light geometry/visibility and prior color are explicit arithmetic
// cutpoints. This wrapper tests the minimal caller change against independent
// source instructions; it neither publishes scene inputs nor edits Runtime.
struct EndfieldOutlinePunctualContributionCandidate
{
    float3 contribution, accumulated, materialMix, adjustedColor;
    float gate;
};

EndfieldOutlinePunctualContributionCandidate EndfieldOutlinePunctualContributionEvaluateCandidate(
    EndfieldPunctualLight light, uint type, float rawNormalLight, float castShadow,
    float3 resolvedMainDiffuse, float3 nativeDiffuse, float3 nativeShadow,
    float sourceAlphaFactor, float3 priorColor)
{
    EndfieldOutlinePunctualContributionCandidate result=(EndfieldOutlinePunctualContributionCandidate)0;
    if(type==0u)
    {
        result.adjustedColor=EndfieldPunctualDefaultLightColor(light,rawNormalLight,castShadow,false);
        result.materialMix=resolvedMainDiffuse;
        result.gate=saturate(rawNormalLight);
        precise float3 raw=EndfieldEvaluatePunctualDefault(light,result.adjustedColor,
            resolvedMainDiffuse,0.0.xxx,0.0,1.0);
        result.contribution=raw;
    }
    else
    {
        result.adjustedColor=light.color;
        result.gate=EndfieldPunctualRampGate(light,rawNormalLight);
        precise float3 shadow=nativeShadow*light.npr.y;
        result.materialMix=mad(result.gate,nativeDiffuse-shadow,shadow);
        precise float3 raw=EndfieldEvaluatePunctualRamp(light,nativeDiffuse,nativeShadow,
            0.0.xxx,result.gate,1.0);
        result.contribution=raw;
    }
    // Original1162 has already rounded the raw contribution. Original1163
    // applies its alpha factor and nonzero accumulated color in ONE MAD.
    result.accumulated=mad(result.contribution,sourceAlphaFactor,priorColor);
    return result;
}
#endif
