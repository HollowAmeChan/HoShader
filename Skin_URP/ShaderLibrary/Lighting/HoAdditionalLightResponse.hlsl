#ifndef HOSHADER_ADDITIONAL_LIGHT_RESPONSE_INCLUDED
#define HOSHADER_ADDITIONAL_LIGHT_RESPONSE_INCLUDED

// Work in lighting space after light cookies, before the material's own colour.
// Express the mix relative to the original so that saturation = 1 is an exact no-op.
float3 HoAdditionalLightColor(float3 radiance, float saturation)
{
    if (saturation >= 1.0)
        return radiance;
    float gray = dot(radiance, float3(0.2126, 0.7152, 0.0722));
    return radiance + (gray.xxx - radiance) * saturate(1.0 - saturation);
}

// Limit the additional-light group after attenuation, shading, and intensity.
// A common scale preserves hue. The key, GI, emission and environment stay independent.
float3 HoLimitAdditionalLight(float3 contribution, float peakLimit)
{
    if (peakLimit > 0.0)
    {
        float peak = max(contribution.r, max(contribution.g, contribution.b));
        if (peak > peakLimit)
            contribution *= peakLimit / peak;
    }
    return contribution;
}

#endif
