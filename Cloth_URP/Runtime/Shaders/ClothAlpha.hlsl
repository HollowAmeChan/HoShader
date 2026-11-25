#ifndef HOSHADER_CLOTH_ALPHA_INCLUDED
#define HOSHADER_CLOTH_ALPHA_INCLUDED
#include "ClothInput.hlsl"

float4 ClothSampleBase(float2 uv)
{
    return SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,TRANSFORM_TEX(uv,_BaseMap));
}

float ClothAlpha(float2 uv,float baseAlpha)
{
    float alpha = baseAlpha;
    [branch] if (_AlphaMaskMode > 0.5)
    {
        float mask = SAMPLE_TEXTURE2D(_AlphaMask,sampler_BaseMap,TRANSFORM_TEX(uv,_AlphaMask)).r;
        mask = saturate(mask * _AlphaMaskScale + _AlphaMaskValue);
        if (_AlphaMaskMode < 1.5) alpha = mask;
        else if (_AlphaMaskMode < 2.5) alpha *= mask;
        else if (_AlphaMaskMode < 3.5) alpha += mask;
        else alpha -= mask;
    }
    return saturate(alpha) * saturate(_BaseColor.a);
}

void ClothClipAlpha(float alpha)
{
#if defined(_ALPHATEST_ON)
    clip(alpha - _Cutoff);
#endif
}


#endif
