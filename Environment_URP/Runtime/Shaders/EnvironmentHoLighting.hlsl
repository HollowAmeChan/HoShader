#ifndef HO_ENVIRONMENT_URP_HO_LIGHTING_INCLUDED
#define HO_ENVIRONMENT_URP_HO_LIGHTING_INCLUDED

TEXTURE2D_X(_HoAOTexture);
float _HoAOAvailable;

void EnvironmentAdjustHoIndirect(InputData inputData, inout half3 occlusion)
{
#if !defined(_ENVIRONMENT_DIFFUSE_AO)
    UNITY_BRANCH
    if (HoAOUsesRealtime(_AOSource) && _HoAOAvailable > 0.5 && _RealtimeAOStrength > 0.0)
    {
        float2 uv = UnityStereoTransformScreenSpaceTex(inputData.normalizedScreenSpaceUV);
        half visibility = SAMPLE_TEXTURE2D_X(_HoAOTexture, sampler_LinearClamp, uv).r;
        occlusion = min(occlusion, lerp(1.0h, visibility, saturate(_RealtimeAOStrength)));
    }
#endif
}

#if defined(_ENVIRONMENT_DIFFUSE_AO)
half3 EnvironmentDiffuseAODarkening(InputData inputData)
{
    UNITY_BRANCH
    if (!HoAOUsesRealtime(_AOSource) || _RealtimeAOStrength <= 0.0h || _HoAOAvailable <= 0.5)
        return 1.0h;

    float2 uv = UnityStereoTransformScreenSpaceTex(inputData.normalizedScreenSpaceUV);
    float visibility = SAMPLE_TEXTURE2D_X(_HoAOTexture, sampler_LinearClamp, uv).r;
    float contrast = _RealtimeAOContrast > 0.0 ? _RealtimeAOContrast : 1.0;
    visibility = HoAOFilter(visibility,contrast,_RealtimeAOLevel);
    return HoAODarkening(visibility.xxx,_RealtimeAOTint.rgb,_RealtimeAOStrength,1.0);
}
#endif

#endif
