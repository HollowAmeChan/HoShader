#ifndef HOSHADER_ENDFIELD_NATIVE_POST_CORE_INCLUDED
#define HOSHADER_ENDFIELD_NATIVE_POST_CORE_INCLUDED

// Consumer of an already-built original log LUT. This does not build a LUT,
// select an environment, generate Bloom or recover live exposure. The selected
// route is the original Bloom-disabled, Vignette-enabled Uber program.
// The return value is ENCODED sRGB with source dither, not linear scene RGB.
float3 EndfieldNativePostEncode(float3 linearColor)
{
    float3 high = mad(exp2(log2(abs(linearColor)) * 0.4166666567325592),
        1.0549999475479126, -0.05499999970197678);
    float3 low = linearColor * 12.920000076293945;
    return float3(linearColor.r <= 0.0031308000907301903 ? low.r : high.r,
        linearColor.g <= 0.0031308000907301903 ? low.g : high.g,
        linearColor.b <= 0.0031308000907301903 ? low.b : high.b);
}

bool EndfieldNativePostInputUV(float2 uv, float4 split0, float4 split1,
    float4 split2, out float2 inputUV)
{
    float side = dot(split0.xy, uv) + split0.z;
    float4 transform = side < 0.0 ? split1 : split2;
    inputUV = mad(uv, transform.xy, transform.zw);
    return abs(side) > split0.w && all(inputUV >= 0.0) && all(inputUV <= 1.0);
}

float EndfieldNativePostVignette(float2 uv, float4 exposure,
    float4 parameters1, float4 parameters2)
{
    float radius = mad(parameters1.w, 1.0 - parameters2.x, parameters2.x);
    float aspect = mad(parameters2.w, -1.0 + exposure.z, 1.0);
    float x = mad(parameters1.w, mad(exposure.z, 0.5625, -aspect), aspect)
        * (mad(parameters1.w, mad(saturate(1.0499999523162842 * parameters2.x),
            1.5, -1.0), 1.0) * (radius * abs(uv.x - parameters1.x)));
    float y = mad(radius * abs(uv.y - parameters1.y),
        mad(parameters1.w, mad(parameters2.x, 2.0, -1.0), 1.0),
        saturate(-2.799999952316284 + parameters2.x) * 5.0);
    float2 shape = exp2(log2(saturate(float2(x,y))) * parameters2.z);
    return exp2(log2(max(1.0 - dot(shape,shape), 0.0)) * parameters2.y);
}

float4 EndfieldNativePostApply(float4 inputColor, float2 uv, float4 screenSize,
    float4 exposure, float4 lutParameters, float4 vignette1, float4 vignette2,
    float4 vignetteColor, TEXTURE2D_PARAM(logLut, linearClampSampler))
{
    float vignette = EndfieldNativePostVignette(uv, exposure, vignette1, vignette2);
    float3 linearColor = ((inputColor.rgb * exposure.x)
        * mad(vignette, 1.0 - vignetteColor.rgb, vignetteColor.rgb)) * lutParameters.w;
    float3 logColor = saturate(mad(log2(max(mad(linearColor,
        5.555555820465088, 0.047995999455451965), 0.0)),
        0.07349978387355804, 0.3860360085964203));
    float slice = floor(logColor.b * lutParameters.z);
    float2 lutUV;
    lutUV.y = mad(logColor.g * lutParameters.z, lutParameters.y, 0.5 * lutParameters.y);
    lutUV.x = mad(slice, lutParameters.y,
        mad(logColor.r * lutParameters.z, lutParameters.x, 0.5 * lutParameters.x));
    float3 lower = SAMPLE_TEXTURE2D_LOD(logLut,linearClampSampler,lutUV,0).rgb;
    float3 upper = SAMPLE_TEXTURE2D_LOD(logLut,linearClampSampler,
        lutUV + float2(lutParameters.y,0.0),0).rgb;
    float sliceWeight = mad(logColor.b, lutParameters.z, -slice);
    float3 graded = mad(sliceWeight, upper - lower, lower);
    float grainIndex = dot(float2(171.0,231.0),uv * screenSize.xy);
    float3 dither = frac(grainIndex * float3(0.009708737954497337,
        0.014084506779909134,0.010309278033673763)) - 0.5;
    return float4(mad(dither,0.001372549100778997,EndfieldNativePostEncode(graded)),
        min(inputColor.a,1.0));
}
#endif
