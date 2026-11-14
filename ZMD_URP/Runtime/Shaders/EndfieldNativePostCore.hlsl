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

// Original UberPost native352 / parameter64, BLOOM,VIGNETTE.
// PS SHA256 AB47BE6896022308B646557F6AC329DD1D6AB9750E3DDDE0A4497091EC6B7F49.
// The caller samples t0 scene and t1 prebuilt Bloom at the same split-screen
// input UV; t2 is the original log LUT. All use the original LinearClamp sampler.
// CB inputs: b0 c0 screenSize, c27 exposure; b1 c1/c2/c4 vignette,
// c7 LUT, c9 Bloom parameters, c10 threshold, c11 tint. Unread lanes stay unread.
// This consumer neither generates Bloom nor selects its runtime/environment inputs.
// Preserve the source scalar operations, branch comparisons and nested mad order.
// In particular, a black Bloom texture at nonzero strength is not native304.
float4 EndfieldNativePostApply352(float4 inputColor, float4 bloomColor,
    float2 uv, float4 screenSize, float4 exposure, float4 lutParameters,
    float4 vignette1, float4 vignette2, float4 vignetteColor,
    float4 bloomParameters, float4 bloomThreshold, float4 bloomTint,
    TEXTURE2D_PARAM(logLut, linearClampSampler))
{
    float4 _119 = inputColor;
    float4 outputColor;
    float _121 = _119.x;
    float _122 = _119.y;
    float _123 = _119.z;
    float _128 = _123 * exposure.x;
    float _129 = _121 * exposure.x;
    float _130 = _122 * exposure.x;
    float4 _132 = bloomColor;
    float _134 = _132.x;
    float _135 = _132.y;
    float _136 = _132.z;
    float _143 = 1.0f + ((-0.0f) - bloomParameters.z);
    float _167 = max(_128, max(_130, _129));
    float _181 = min(max(_167 + ((-0.0f) - bloomThreshold.y), 0.0f), bloomThreshold.z);
    float _205 = mad(vignette1.w, 1.0f + ((-0.0f) - vignette2.x), vignette2.x);
    float _250 = mad(vignette2.w, (-1.0f) + exposure.z, 1.0f);
    float _270 = exp2(log2(clamp((mad(vignette1.w, mad(clamp(1.0499999523162841796875f * vignette2.x, 0.0f, 1.0f), 1.5f, -1.0f), 1.0f) * (_205 * abs(uv.x + ((-0.0f) - vignette1.x)))) * mad(vignette1.w, mad(exposure.z, 0.5625f, (-0.0f) - _250), _250), 0.0f, 1.0f)) * vignette2.z);
    float _271 = exp2(log2(clamp(mad(_205 * abs(uv.y + ((-0.0f) - vignette1.y)), mad(vignette1.w, mad(vignette2.x, 2.0f, -1.0f), 1.0f), clamp((-2.7999999523162841796875f) + vignette2.x, 0.0f, 1.0f) * 5.0f), 0.0f, 1.0f)) * vignette2.z);
    float _280 = max(_167 + ((-0.0f) - bloomThreshold.x), (_181 * _181) * bloomThreshold.w) / max(_167, 9.9999997473787516355514526367188e-05f);
    float _340 = exp2(log2(max(((-0.0f) - dot(float2(_270, _271), float2(_270, _271))) + 1.0f, 0.0f)) * vignette2.y);
    float _387 = clamp(mad(log2(max(mad((mad(bloomParameters.x, mad((-0.0f) - _123, exposure.x, mad(asfloat((0.300000011920928955078125f < (_143 * _136)) ? asuint(mad(exp2(log2(_136) * 0.3300000131130218505859375f), 1.49380004405975341796875f, -0.699999988079071044921875f)) : asuint(_136)), bloomTint.z, mad((-0.0f) - (_280 * _128), bloomParameters.z, _128))), _128) * mad(_340, 1.0f + ((-0.0f) - vignetteColor.z), vignetteColor.z)) * lutParameters.w, 5.555555820465087890625f, 0.04799599945545196533203125f), 0.0f)), 0.07349978387355804443359375f, 0.3860360085964202880859375f), 0.0f, 1.0f);
    float _396 = floor(_387 * lutParameters.z);
    float _409 = mad(clamp(mad(log2(max(mad((mad(bloomParameters.x, mad((-0.0f) - _122, exposure.x, mad(asfloat((0.300000011920928955078125f < (_143 * _135)) ? asuint(mad(exp2(log2(_135) * 0.3300000131130218505859375f), 1.49380004405975341796875f, -0.699999988079071044921875f)) : asuint(_135)), bloomTint.y, mad((-0.0f) - (_280 * _130), bloomParameters.z, _130))), _130) * mad(_340, 1.0f + ((-0.0f) - vignetteColor.y), vignetteColor.y)) * lutParameters.w, 5.555555820465087890625f, 0.04799599945545196533203125f), 0.0f)), 0.07349978387355804443359375f, 0.3860360085964202880859375f), 0.0f, 1.0f) * lutParameters.z, lutParameters.y, 0.5f * lutParameters.y);
    float _413 = mad(_396, lutParameters.y, mad(clamp(mad(log2(max(mad((mad(bloomParameters.x, mad((-0.0f) - _121, exposure.x, mad(asfloat((0.300000011920928955078125f < (_143 * _134)) ? asuint(mad(exp2(log2(_134) * 0.3300000131130218505859375f), 1.49380004405975341796875f, -0.699999988079071044921875f)) : asuint(_134)), bloomTint.x, mad((-0.0f) - (_280 * _129), bloomParameters.z, _129))), _129) * mad(_340, 1.0f + ((-0.0f) - vignetteColor.x), vignetteColor.x)) * lutParameters.w, 5.555555820465087890625f, 0.04799599945545196533203125f), 0.0f)), 0.07349978387355804443359375f, 0.3860360085964202880859375f), 0.0f, 1.0f) * lutParameters.z, lutParameters.x, 0.5f * lutParameters.x));
    float4 _415 = SAMPLE_TEXTURE2D_LOD(logLut,linearClampSampler, float2(_413, _409), 0.0f);
    float _417 = _415.x;
    float _418 = _415.y;
    float _419 = _415.z;
    float4 _428 = SAMPLE_TEXTURE2D_LOD(logLut,linearClampSampler, float2(_413 + asfloat(asuint(lutParameters).y), _409 + asfloat(0u)), 0.0f);
    float _437 = mad(_387, lutParameters.z, (-0.0f) - _396);
    float _444 = mad(_437, ((-0.0f) - _417) + _428.x, _417);
    float _445 = mad(_437, ((-0.0f) - _418) + _428.y, _418);
    float _446 = mad(_437, ((-0.0f) - _419) + _428.z, _419);
    float _495 = dot(float2(171.0f, 231.0f), float2(uv.x * screenSize.x, uv.y * screenSize.y));
    outputColor.x = mad(frac(_495 * 0.00970873795449733734130859375f) + (-0.5f), 0.001372549100778996944427490234375f, asfloat((0.003130800090730190277099609375f >= _444) ? asuint(_444 * 12.9200000762939453125f) : asuint(mad(exp2(log2(abs(_444)) * 0.4166666567325592041015625f), 1.05499994754791259765625f, -0.054999999701976776123046875f))));
    outputColor.y = mad(frac(_495 * 0.0140845067799091339111328125f) + (-0.5f), 0.001372549100778996944427490234375f, asfloat((0.003130800090730190277099609375f >= _445) ? asuint(_445 * 12.9200000762939453125f) : asuint(mad(exp2(log2(abs(_445)) * 0.4166666567325592041015625f), 1.05499994754791259765625f, -0.054999999701976776123046875f))));
    outputColor.z = mad(frac(_495 * 0.010309278033673763275146484375f) + (-0.5f), 0.001372549100778996944427490234375f, asfloat((0.003130800090730190277099609375f >= _446) ? asuint(_446 * 12.9200000762939453125f) : asuint(mad(exp2(log2(abs(_446)) * 0.4166666567325592041015625f), 1.05499994754791259765625f, -0.054999999701976776123046875f))));
    outputColor.w = min(_119.w, 1.0f);
    return outputColor;
}

#endif
