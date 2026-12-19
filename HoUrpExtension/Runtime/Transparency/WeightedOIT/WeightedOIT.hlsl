#ifndef HO_EXT_WEIGHTED_OIT_INCLUDED
#define HO_EXT_WEIGHTED_OIT_INCLUDED

float _HoExtOITWeight;
float _HoExtOITAlphaClipThreshold;

struct hoWeightedOITOutput
{
    float4 accumulation : SV_Target0;
    float4 revealage : SV_Target1;
};

float hoWeightedOITCalculateWeight(float alpha, float linearDepth)
{
    float depthWeight = saturate(1.0 - linearDepth);
    depthWeight = max(0.01, depthWeight * depthWeight);
    return max(1.0e-3, alpha * _HoExtOITWeight * depthWeight);
}

hoWeightedOITOutput hoWeightedOITResolveOutput(float4 color, float linearDepth)
{
    clip(color.a - _HoExtOITAlphaClipThreshold);

    float alpha = saturate(color.a);
    float weight = hoWeightedOITCalculateWeight(alpha, linearDepth);

    hoWeightedOITOutput output;
    output.accumulation = float4(color.rgb * weight, alpha * weight);
    output.revealage = float4(alpha, 0.0, 0.0, 0.0);
    return output;
}

#endif
