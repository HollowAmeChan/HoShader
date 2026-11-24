#ifndef HOSHADER_ENDFIELD_SHADOW_LUT_INCLUDED
#define HOSHADER_ENDFIELD_SHADOW_LUT_INCLUDED
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
// 32x32x32 RGB LUT in a 1024x32 strip; source channel order and orientation.
float3 EndfieldSampleShadowLut(float3 c)
{
    float slice = c.b * 31.0;
    float lo = floor(slice), hi = min(lo+1.0,31.0);
    float y = c.g;
    float2 uv0 = float2((lo*32.0+c.r*31.0+0.5)/1024.0,(y*31.0+0.5)/32.0);
    float2 uv1 = float2((hi*32.0+c.r*31.0+0.5)/1024.0,uv0.y);
    return lerp(SAMPLE_TEXTURE2D_LOD(_SkinShadowLUT,sampler_LinearClamp,uv0,0).rgb,
        SAMPLE_TEXTURE2D_LOD(_SkinShadowLUT,sampler_LinearClamp,uv1,0).rgb,frac(slice));
}

half3 EndfieldSkinLookup(half3 linearColor)
{
    half3 c = saturate(LinearToSRGB(linearColor));
    return EndfieldSampleShadowLut(c);
}

float3 EndfieldClothShadowLookup(float3 linearColor)
{
    float3 low = linearColor * 12.92;
    float3 high = mad(exp2(log2(abs(linearColor)) * (1.0 / 2.4)), 1.055, -0.055);
    float3 encoded = float3(linearColor.r <= 0.0031308 ? low.r : high.r,
        linearColor.g <= 0.0031308 ? low.g : high.g,
        linearColor.b <= 0.0031308 ? low.b : high.b);
    return EndfieldSampleShadowLut(saturate(encoded));
}

#endif
