#ifndef HO_EFFECT_COLOR_HSV_INCLUDED
#define HO_EFFECT_COLOR_HSV_INCLUDED
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

float3 EffectAdjustLayerHSV(float3 color, float enabled, float hueOffset, float saturationScale, float valueScale, float hueSpeed)
{
    if(enabled < 0.5) return color;
    float gain = max(valueScale,0);
    float offset = frac(hueOffset + hueSpeed*_Time.y);
    // Neutral settings are an exact RGB no-op, including signed/HDR colours.
    if(offset == 0 && saturationScale == 1) return color*gain;

    float3 positive = max(color,0);
    float3 negative = min(color,0);
    float peak = max(positive.r,max(positive.g,positive.b));
    if(peak <= 0) return color*gain;
    // Separate HDR energy before conversion. HSV operates only on the unit colour,
    // in perceptual RGB; restore the original scene-space peak afterwards.
    float3 unit = positive/peak;
    #if !defined(UNITY_COLORSPACE_GAMMA)
        unit = FastLinearToSRGB(unit);
    #endif
    float hi = max(unit.r,max(unit.g,unit.b));
    float lo = min(unit.r,min(unit.g,unit.b));
    float chroma = hi-lo;
    float hue = 0;
    if(chroma > 0.0000001)
    {
        if(hi == unit.r) hue = (unit.g-unit.b)/chroma;
        else if(hi == unit.g) hue = (unit.b-unit.r)/chroma + 2;
        else hue = (unit.r-unit.g)/chroma + 4;
        hue /= 6;
    }
    float saturation = saturate((chroma/max(hi,0.0000001))*max(saturationScale,0));
    hue = frac(hue+offset);
    float3 wheel = saturate(abs(frac(hue+float3(0,2.0/3.0,1.0/3.0))*6-3)-1);
    float3 adjusted = lerp(1,wheel,saturation);
    #if !defined(UNITY_COLORSPACE_GAMMA)
        adjusted = FastSRGBToLinear(adjusted);
    #endif
    // Never saturate the HDR output or change alpha. Signed residuals retain their sign.
    return (adjusted*peak+negative)*gain;
}
#endif
