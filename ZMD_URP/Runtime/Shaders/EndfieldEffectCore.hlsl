#ifndef HOSHADER_ENDFIELD_EFFECT_CORE_INCLUDED
#define HOSHADER_ENDFIELD_EFFECT_CORE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// Source: exact VFXBaseV2 ForwardOnly LOD600 D3D11 programs. Keyword topology
// is selected from serialized source variants, rather than inactive floats.
// Active ScreenUV remains an explicit source contract gate.
// the source responsive/MV MRT is a separate, currently unported contract.
TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
TEXTURE2D(_SampleTex0); SAMPLER(sampler_SampleTex0);
TEXTURE2D(_SampleTex1); SAMPLER(sampler_SampleTex1);
TEXTURE2D(_SampleTex2); SAMPLER(sampler_SampleTex2);
TEXTURE2D(_SampleTex3); SAMPLER(sampler_SampleTex3);
TEXTURE2D(_OffsetTex); SAMPLER(sampler_OffsetTex);
#if defined(_ENDFIELD_EFFECT_POLAR0) || defined(_ENDFIELD_EFFECT_POLAR01) || defined(_ENDFIELD_EFFECT_POLAR0123)
    #define ENDFIELD_EFFECT_POLAR
#endif
#if defined(_ENDFIELD_EFFECT_SAMPLE0123) || defined(_ENDFIELD_EFFECT_POLAR0123)
    #define ENDFIELD_EFFECT_SAMPLE3
#endif
#if defined(_ENDFIELD_EFFECT_SAMPLE01) || defined(_ENDFIELD_EFFECT_SAMPLE012) || defined(_ENDFIELD_EFFECT_POLAR01) || defined(ENDFIELD_EFFECT_SAMPLE3)
    #define ENDFIELD_EFFECT_SAMPLE1
#endif
#if defined(_ENDFIELD_EFFECT_SAMPLE012) || defined(ENDFIELD_EFFECT_SAMPLE3)
    #define ENDFIELD_EFFECT_SAMPLE2
#endif
#if defined(_ENDFIELD_EFFECT_SAMPLE0) || defined(_ENDFIELD_EFFECT_POLAR0) || defined(ENDFIELD_EFFECT_SAMPLE1)
    #define ENDFIELD_EFFECT_SAMPLE0
#endif
CBUFFER_START(UnityPerMaterial)
    float4 _MainTex_ST, _TintColor;
    float4 _MainTexUVSpeed, _MainTexUVRotateMat, _MainTexUVWeights;
    float4 _SampleTex0UVSpeed, _SampleTex0UVRotateMat, _SampleTex0UVWeights;
    float4 _SampleTex1UVSpeed, _SampleTex1UVRotateMat, _SampleTex1UVWeights;
    float4 _SampleTex2UVSpeed, _SampleTex2UVRotateMat, _SampleTex2UVWeights;
    float4 _DisturbTex1_ST, _WeightTex_ST, _MaskTex_ST, _BlendTex_ST, _DissolveTex_ST;
    float4 _BlendTint, _DissolveEmissiveColor;
    float4 _TintColorSourceGamma, _BlendTintSourceGamma, _DissolveEmissiveColorSourceGamma;
    float4 _EffectTimeControls, _EffectLodFade, _EffectInstanceColorSubtract;
    float _TintColorIntensity, _TintColorAlpha, _UseMainTexAsAlpha, _UseSampleTex0AsAlpha;
    float _DisableVertColor, _DisableParticleInstanceColor, _BlendMode, _InParticle;
    float _MainTexMipmapBias, _SampleTex0MipmapBias, _UseMask, _UseWeightTex;
    float _WeightTexIntensity, _SampleTex0UseWeight0, _SampleTex0UseWeight2, _SampleTex0UseWeight3;
    float _SampleTex0UseWeight4, _SampleTex0UseWeight5, _UseDisturb, _UseParticleDisturb;
    float _Bi_Disturb, _DisturbTex1Normal, _DisturbUIntensity1, _DisturbVIntensity1;
    float _MainTexUseDisturb, _UseDissolve, _DissolveUseWeight, _DissolveScheduleOffset;
    float _DissolveEdgeSharp, _DissolveEmissiveEdge, _ExpThreshold, _ExpIntensity;
    float _IgnorePostExposure, _VertCameraOffset, _EffectContractValid, _EffectTime;
    float _EffectExposure, _EffectGlobalMipBias, _EffectDisableAnimateVert;
    float _TintColorUsesSourceCurve, _BlendTintUsesSourceCurve, _DissolveEmissiveColorUsesSourceCurve;
    float4 _DisturbTex2_ST;
    float _SampleTex1MipmapBias, _SampleTex2MipmapBias, _UseSampleTex1AsAlpha, _UseSampleTex2AsAlpha;
    float _SampleTex1UseWeight1, _SampleTex1UseWeight2, _SampleTex1UseWeight3, _SampleTex1UseWeight4;
    float _SampleTex1UseWeight5, _SampleTex2UseWeight2, _SampleTex2UseWeight3, _SampleTex2UseWeight4;
    float _SampleTex2UseWeight5, _SampleTex1UseDisturb, _SampleTex2UseDisturb, _DisturbUseWeight;
    float _UsePolarUV, _UseScreenUV, _UseDisturb2, _RenderTransparentAfterDOF;
    float4 _SampleTex3UVSpeed, _SampleTex3UVRotateMat, _SampleTex3UVWeights;
    float4 _OffsetTex_ST, _OffsetSpeed, _OffsetDir;
    float4 _FresnelColor, _FresnelColorSourceGamma;
    float _SampleTex3MipmapBias, _UseSampleTex3AsAlpha, _SampleTex3UseDisturb;
    float _SampleTex3UseWeight3, _SampleTex3UseWeight4, _SampleTex3UseWeight5;
    float _DisturbTex2Normal, _DisturbUIntensity2, _DisturbVIntensity2;
    float _SoftDistance, _SoftBias, _FresnelBias, _FresnelPower;
    float _FresnelFlip, _FresnelAffectOpacity, _FresnelColorUsesSourceCurve;
    float _OffsetUVSet, _Bi_Offset, _OffsetIntensity, _OffsetSwitchDir;
    float _UseVertexColorAlphaAsVertOffsetWeight;
CBUFFER_END

#if defined(_ENDFIELD_EFFECT_SOFT) || defined(_ENDFIELD_EFFECT_FRESNEL)
    #include "EndfieldEffectDepth.hlsl"
#endif

struct EndfieldEffectAttributes
{
    float3 positionOS : POSITION;
    float4 color : COLOR;
    float4 uv : TEXCOORD0;
    float4 particle : TEXCOORD1;
    float3 normalOS : NORMAL;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};
struct EndfieldEffectVaryings
{
    float4 positionCS : SV_POSITION;
    float4 uv : TEXCOORD0;
    float4 sampleAndParticle : TEXCOORD1;
    float4 color : TEXCOORD2;
    float4 sample1And2 : TEXCOORD3;
#if defined(ENDFIELD_EFFECT_POLAR)
    float4 sourceUV : TEXCOORD4;
    float4 sourceParticle : TEXCOORD5;
#endif
#if defined(ENDFIELD_EFFECT_SAMPLE3)
    float2 sample3UV : TEXCOORD6;
#endif
#if defined(_ENDFIELD_EFFECT_FRESNEL)
    float3 normalWS : TEXCOORD7;
#endif
    UNITY_VERTEX_OUTPUT_STEREO
};

float2 EndfieldEffectUV(float2 uv, float2 secondary, float particlePhase,
    float4 weights, float4 speed, float4 rotation, float4 st, float time)
{
    float2 p = uv * weights.x + secondary * weights.y + speed.xy * time + speed.zw * particlePhase - .5;
    p = float2(p.y * rotation.z + p.x * rotation.x, p.y * rotation.w + p.x * rotation.y) + .5;
    return p * st.xy + st.zw;
}

float4 EndfieldEffectSample0ST()
{
    float4 st = _DisturbTex1_ST * _SampleTex0UseWeight0 + _WeightTex_ST * _SampleTex0UseWeight2;
#if !defined(ENDFIELD_EFFECT_SAMPLE3)
    st += _MaskTex_ST * _SampleTex0UseWeight3;
#endif
#if !defined(ENDFIELD_EFFECT_SAMPLE2)
    st += _BlendTex_ST * _SampleTex0UseWeight4;
#endif
#if !defined(ENDFIELD_EFFECT_SAMPLE1)
    st += _DissolveTex_ST * _SampleTex0UseWeight5;
#endif
    return st;
}
float4 EndfieldEffectSample1ST()
{
    float4 st = _DisturbTex2_ST * _SampleTex1UseWeight1 + _WeightTex_ST * _SampleTex1UseWeight2
        + _MaskTex_ST * _SampleTex1UseWeight3;
#if !defined(ENDFIELD_EFFECT_SAMPLE3)
    st += _BlendTex_ST * _SampleTex1UseWeight4;
#endif
#if !defined(ENDFIELD_EFFECT_SAMPLE2)
    st += _DissolveTex_ST * _SampleTex1UseWeight5;
#endif
    return st;
}
float4 EndfieldEffectSample2ST()
{
    float4 st = _WeightTex_ST * _SampleTex2UseWeight2 + _MaskTex_ST * _SampleTex2UseWeight3
        + _BlendTex_ST * _SampleTex2UseWeight4;
#if !defined(ENDFIELD_EFFECT_SAMPLE3)
    st += _DissolveTex_ST * _SampleTex2UseWeight5;
#endif
    return st;
}
float4 EndfieldEffectSample3ST()
{
    return _MaskTex_ST * _SampleTex3UseWeight3 + _BlendTex_ST * _SampleTex3UseWeight4
        + _DissolveTex_ST * _SampleTex3UseWeight5;
}

// Match the native atan approximation, orientation, radius and UV transform.
// This is evaluated per fragment in native2182, never interpolated from VS.
float2 EndfieldEffectSourcePolar(float2 uv)
{
    float2 p = uv - .5;
    float ratio = p.x / p.y;
    float t = abs(ratio) < 1 ? abs(ratio) : 1 / abs(ratio);
    float square = t * t;
    float polynomial = mad(mad(square, .0872929021716117859, -.301894992589950562), square, 1);
    float angle = abs(ratio) < 1 ? t * polynomial : mad(-polynomial, t, 1.57079637050628662);
    angle = ratio < 0 ? -angle : angle;
    angle = mad(p.x >= 0 ? asfloat(1078530010u) : asfloat(3226013658u), p.y < 0 ? 1 : 0, angle);
    return float2((angle + 3.14159274101257324) * .159154936671257019, 2 * sqrt(dot(p, p)));
}
float2 EndfieldEffectPolarUV(float2 uv, float2 secondary, float2 polar, float phase,
    float4 weights, float4 speed, float4 rotation, float4 st, float time)
{
    float2 p = uv * weights.x + secondary * weights.y + polar * weights.z + speed.xy * time + speed.zw * phase - .5;
    p = float2(p.y * rotation.z + p.x * rotation.x, p.y * rotation.w + p.x * rotation.y) + .5;
    return p * st.xy + st.zw;
}

EndfieldEffectVaryings EndfieldEffectVertex(EndfieldEffectAttributes input)
{
    EndfieldEffectVaryings output = (EndfieldEffectVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    output.color = input.color * (_DisableParticleInstanceColor != 0 ? 1 : 1 - _EffectInstanceColorSubtract);
    float3 ws = TransformObjectToWorld(input.positionOS);
    float3 toCamera = GetCameraPositionWS() - ws;
    float distanceToCamera = length(toCamera);
    // Even authored offset zero retains the original 1 mm anti-z-fighting
    // displacement. DisableAnimateVert bypasses both parts in the source.
    float cameraOffset = min(max(distanceToCamera - 1, 0), _VertCameraOffset) + .001;
    float3 displacement = toCamera / max(distanceToCamera, 1e-20) * cameraOffset;
    float2 secondary = lerp(input.particle.xy, input.uv.zw, _InParticle);
    float time = _EffectTime * (1 - _EffectTimeControls.x) + _EffectTimeControls.y;
#if defined(_ENDFIELD_EFFECT_VERTEX_OFFSET)
    // Exact native2202: secondary phase is the particle Y lane. Source normal
    // displacement uses object-to-world direction, retaining authored scale.
    float phase = input.particle.y * _InParticle;
    float2 offsetUV = lerp(input.uv.xy, secondary, _OffsetUVSet) * _OffsetTex_ST.xy
        + _OffsetTex_ST.zw + _OffsetSpeed.xy * time + _OffsetSpeed.zw * phase;
    float sampleOffset = SAMPLE_TEXTURE2D_LOD(_OffsetTex, sampler_OffsetTex, offsetUV, 0).r
        * (1 + _Bi_Offset) - _Bi_Offset;
    float3 offsetDirection = _OffsetSwitchDir == 1 ? _OffsetDir.xyz
        : TransformObjectToWorldDir(_OffsetSwitchDir == 2 ? input.normalOS : _OffsetDir.xyz, false);
    displacement += sampleOffset * (_OffsetIntensity + _OffsetDir.w * phase) * offsetDirection
        * lerp(1, output.color.a, _UseVertexColorAlphaAsVertOffsetWeight);
#endif
    ws += displacement * (1 - _EffectDisableAnimateVert);
    output.positionCS = TransformWorldToHClip(ws);
    output.uv.xy = EndfieldEffectUV(input.uv.xy, secondary, input.particle.x * _InParticle,
        _MainTexUVWeights, _MainTexUVSpeed, _MainTexUVRotateMat, _MainTex_ST, time);
    output.uv.zw = input.particle.zw * _InParticle;
    output.sampleAndParticle = input.particle;
#if defined(ENDFIELD_EFFECT_SAMPLE0)
    // The native shared sampler's ST is a weighted sum of logical slots, NOT
    // _SampleTex0_ST. This matters for tiled mask cards in Seraph overview.
    output.sampleAndParticle.xy = EndfieldEffectUV(input.uv.xy, secondary, input.particle.y * _InParticle,
        _SampleTex0UVWeights, _SampleTex0UVSpeed, _SampleTex0UVRotateMat, EndfieldEffectSample0ST(), time);
#endif
#if defined(ENDFIELD_EFFECT_SAMPLE1)
    output.sample1And2.xy = EndfieldEffectUV(input.uv.xy, secondary, input.particle.y * _InParticle,
        _SampleTex1UVWeights, _SampleTex1UVSpeed, _SampleTex1UVRotateMat, EndfieldEffectSample1ST(), time);
#endif
#if defined(ENDFIELD_EFFECT_SAMPLE2)
    output.sample1And2.zw = EndfieldEffectUV(input.uv.xy, secondary, input.particle.y * _InParticle,
        _SampleTex2UVWeights, _SampleTex2UVSpeed, _SampleTex2UVRotateMat, EndfieldEffectSample2ST(), time);
#endif
#if defined(ENDFIELD_EFFECT_SAMPLE3)
    output.sample3UV = EndfieldEffectUV(input.uv.xy, secondary, input.particle.y * _InParticle,
        _SampleTex3UVWeights, _SampleTex3UVSpeed, _SampleTex3UVRotateMat, EndfieldEffectSample3ST(), time);
#endif
#if defined(ENDFIELD_EFFECT_POLAR)
    output.sourceUV = input.uv; output.sourceParticle = input.particle;
#endif
#if defined(_ENDFIELD_EFFECT_FRESNEL)
    // Native VS normalizes before interpolation; PS deliberately does not.
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
#endif
    return output;
}

float4 EndfieldEffectReadSample(float4 value, float redAsAlpha)
{
    return float4(lerp(value.rgb, 1, redAsAlpha), lerp(value.a, value.r, redAsAlpha));
}

float4 EndfieldEffectColor(float4 linearColor, float4 sourceColor, float sourceCurve)
{
    if (sourceCurve == 0) return linearColor;
    // Evaluate the original gamma/HDR color curve first, then convert exactly
    // as native material upload. Converting only key values changes cubic RGB.
    float3 c = sourceColor.rgb;
    float3 positive = max(c, 0);
    float3 converted = lerp(pow((positive + .055) / 1.055, 2.4), pow(positive, 2.2), step(1, c));
    converted = lerp(converted, c / 12.92, step(c, .04045));
    return float4(converted, sourceColor.a);
}

float4 EndfieldEffectFragment(EndfieldEffectVaryings input) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    // Renderer lists contain both source stages. A material contributes to
    // exactly one custom pass; the color/coverage arithmetic below is shared.
    // Use complementary comparisons so the .5 boundary cannot draw twice.
#if defined(ENDFIELD_EFFECT_AFTER_DOF_PASS)
    if (!(_RenderTransparentAfterDOF >= .5)) discard;
#elif defined(ENDFIELD_EFFECT_BEFORE_DOF_PASS)
    if (!(_RenderTransparentAfterDOF < .5)) discard;
#else
    discard;
#endif
    clip(_EffectContractValid - .5);
#if defined(ENDFIELD_EFFECT_POLAR)
    if (_UseScreenUV > .5) discard;
#endif
    float2 mainUV = input.uv.xy;
    float2 sample0UV = input.sampleAndParticle.xy;
    float2 sample1UV = input.sample1And2.xy;
    float2 sample2UV = input.sample1And2.zw;
#if defined(ENDFIELD_EFFECT_SAMPLE3)
    float2 sample3UV = input.sample3UV;
#endif
#if defined(ENDFIELD_EFFECT_POLAR)
    float2 secondary = lerp(input.sourceParticle.xy, input.sourceUV.zw, _InParticle);
    float2 polar = _UsePolarUV > .5 ? EndfieldEffectSourcePolar(input.sourceUV.xy) : 0;
    float time = _EffectTime * (1 - _EffectTimeControls.x) + _EffectTimeControls.y;
    mainUV = EndfieldEffectPolarUV(input.sourceUV.xy, secondary, polar, input.sourceParticle.x * _InParticle,
        _MainTexUVWeights, _MainTexUVSpeed, _MainTexUVRotateMat, _MainTex_ST, time);
    sample0UV = EndfieldEffectPolarUV(input.sourceUV.xy, secondary, polar, input.sourceParticle.y * _InParticle,
        _SampleTex0UVWeights, _SampleTex0UVSpeed, _SampleTex0UVRotateMat, EndfieldEffectSample0ST(), time);
#if defined(ENDFIELD_EFFECT_SAMPLE1)
    sample1UV = EndfieldEffectPolarUV(input.sourceUV.xy, secondary, polar, input.sourceParticle.y * _InParticle,
        _SampleTex1UVWeights, _SampleTex1UVSpeed, _SampleTex1UVRotateMat, EndfieldEffectSample1ST(), time);
#endif
#if defined(ENDFIELD_EFFECT_SAMPLE2)
    sample2UV = EndfieldEffectPolarUV(input.sourceUV.xy, secondary, polar, input.sourceParticle.y * _InParticle,
        _SampleTex2UVWeights, _SampleTex2UVSpeed, _SampleTex2UVRotateMat, EndfieldEffectSample2ST(), time);
#endif
#if defined(ENDFIELD_EFFECT_SAMPLE3)
    sample3UV = EndfieldEffectPolarUV(input.sourceUV.xy, secondary, polar, input.sourceParticle.y * _InParticle,
        _SampleTex3UVWeights, _SampleTex3UVSpeed, _SampleTex3UVRotateMat, EndfieldEffectSample3ST(), time);
#endif
#endif
    float4 sharedSample = 0;
    float4 sharedSample1 = 0, sharedSample2 = 0;
    float4 sharedSample3 = 0;
    float2 disturbDelta = 0;
    float weightSample = 1 - _UseWeightTex;
#if defined(ENDFIELD_EFFECT_SAMPLE0)
    sharedSample = EndfieldEffectReadSample(PLATFORM_SAMPLE_TEXTURE2D_BIAS(_SampleTex0, sampler_SampleTex0,
        sample0UV, trunc(_SampleTex0MipmapBias) + _EffectGlobalMipBias), _UseSampleTex0AsAlpha);
    weightSample += sharedSample.r * _SampleTex0UseWeight2;
    if (_SampleTex0UseWeight0 != 0)
    {
        float baseWeight = 1 - _UseDisturb;
        float4 disturb = sharedSample * _SampleTex0UseWeight0 + baseWeight;
        float first = disturb.r * (1 + _Bi_Disturb) - _Bi_Disturb;
        float particleWeight = _UseParticleDisturb != 0 ? input.uv.w : 1;
        float2 delta = _DisturbTex1Normal != 0
            ? float2(first * disturb.a * 2 - 1, disturb.g * 2 - 1) * _DisturbUIntensity1
            : first * float2(_DisturbUIntensity1, _DisturbVIntensity1);
        disturbDelta = delta * particleWeight;
    }
#endif
#if defined(ENDFIELD_EFFECT_SAMPLE1)
    sharedSample1 = EndfieldEffectReadSample(PLATFORM_SAMPLE_TEXTURE2D_BIAS(_SampleTex1, sampler_SampleTex1,
        sample1UV + disturbDelta * _SampleTex1UseDisturb, trunc(_SampleTex1MipmapBias) + _EffectGlobalMipBias), _UseSampleTex1AsAlpha);
    weightSample += sharedSample1.r * _SampleTex1UseWeight2;
    if (_SampleTex1UseWeight1 != 0)
    {
        float baseWeight = 1 - _UseDisturb * _UseDisturb2;
        float4 disturb = sharedSample1 * _SampleTex1UseWeight1 + baseWeight;
        float first = disturb.r * (1 + _Bi_Disturb) - _Bi_Disturb;
        float particleWeight = _UseParticleDisturb != 0 ? input.uv.w : 1;
        float2 delta = _DisturbTex2Normal != 0
            ? float2(first * disturb.a * 2 - 1, disturb.g * 2 - 1) * _DisturbUIntensity2
            : first * float2(_DisturbUIntensity2, _DisturbVIntensity2);
        disturbDelta += delta * particleWeight;
    }
    float disturbWeight1 = _SampleTex1UseWeight2 * _WeightTexIntensity * _DisturbUseWeight;
    disturbDelta *= mad(weightSample, disturbWeight1, 1 - disturbWeight1);
#endif
#if defined(ENDFIELD_EFFECT_SAMPLE2)
    sharedSample2 = EndfieldEffectReadSample(PLATFORM_SAMPLE_TEXTURE2D_BIAS(_SampleTex2, sampler_SampleTex2,
        sample2UV + disturbDelta * _SampleTex2UseDisturb, trunc(_SampleTex2MipmapBias) + _EffectGlobalMipBias), _UseSampleTex2AsAlpha);
    weightSample += sharedSample2.r * _SampleTex2UseWeight2;
    float disturbWeight2 = _SampleTex2UseWeight2 * _WeightTexIntensity * _DisturbUseWeight;
    disturbDelta *= mad(weightSample, disturbWeight2, 1 - disturbWeight2);
#endif
#if defined(ENDFIELD_EFFECT_SAMPLE3)
    sharedSample3 = EndfieldEffectReadSample(PLATFORM_SAMPLE_TEXTURE2D_BIAS(_SampleTex3, sampler_SampleTex3,
        sample3UV + disturbDelta * _SampleTex3UseDisturb, trunc(_SampleTex3MipmapBias) + _EffectGlobalMipBias), _UseSampleTex3AsAlpha);
#endif
    mainUV += disturbDelta * _MainTexUseDisturb;
    float4 main = EndfieldEffectReadSample(PLATFORM_SAMPLE_TEXTURE2D_BIAS(_MainTex, sampler_MainTex,
        mainUV, trunc(_MainTexMipmapBias) + _EffectGlobalMipBias), _UseMainTexAsAlpha);
    float4 nativeTint = EndfieldEffectColor(_TintColor, _TintColorSourceGamma, _TintColorUsesSourceCurve);
    float4 nativeBlend = EndfieldEffectColor(_BlendTint, _BlendTintSourceGamma, _BlendTintUsesSourceCurve);
    float4 nativeEmissive = EndfieldEffectColor(_DissolveEmissiveColor, _DissolveEmissiveColorSourceGamma, _DissolveEmissiveColorUsesSourceCurve);
    float4 tint = (_DisableVertColor != 0 ? 1 : input.color) * nativeTint;
    float3 rgb = tint.rgb * _TintColorIntensity * main.rgb;
    float alpha = tint.a * _TintColorAlpha * main.a;
    float dissolveSample = 0;
#if defined(ENDFIELD_EFFECT_SAMPLE0)
    float4 mask = sharedSample * _SampleTex0UseWeight3 + (1 - _UseMask);
    float4 blendSample = sharedSample * _SampleTex0UseWeight4;
    dissolveSample = sharedSample.r * _SampleTex0UseWeight5;
#if defined(ENDFIELD_EFFECT_SAMPLE1)
    mask += sharedSample1 * _SampleTex1UseWeight3;
    blendSample += sharedSample1 * _SampleTex1UseWeight4;
    dissolveSample = sharedSample1.r * _SampleTex1UseWeight5;
#endif
#if defined(ENDFIELD_EFFECT_SAMPLE2)
    mask += sharedSample2 * _SampleTex2UseWeight3;
    blendSample = sharedSample1 * _SampleTex1UseWeight4 + sharedSample2 * _SampleTex2UseWeight4;
    dissolveSample = sharedSample2.r * _SampleTex2UseWeight5;
#endif
#if defined(ENDFIELD_EFFECT_SAMPLE3)
    mask = (1 - _UseMask) + sharedSample1 * _SampleTex1UseWeight3
        + sharedSample2 * _SampleTex2UseWeight3 + sharedSample3 * _SampleTex3UseWeight3;
    blendSample = sharedSample2 * _SampleTex2UseWeight4 + sharedSample3 * _SampleTex3UseWeight4;
    dissolveSample = sharedSample3.r * _SampleTex3UseWeight5;
#endif
    float blendAlpha = saturate((alpha * mask.a + blendSample.a) * nativeBlend.a);
    rgb = rgb * mask.rgb + blendAlpha * blendSample.rgb * nativeBlend.rgb;
    alpha *= mask.a;
#else
    rgb *= 1 - _UseMask;
    alpha *= 1 - _UseMask;
#endif
    float weight = weightSample * _WeightTexIntensity * _DissolveUseWeight
        + (1 - _WeightTexIntensity * _DissolveUseWeight);
    float dissolve = dissolveSample - (weight * ((input.uv.z + _DissolveScheduleOffset) * 2.02 - .009999990463256836) - 1);
    if (_UseDissolve != 0)
    {
        float edge = saturate((-dissolve + _DissolveEmissiveEdge) * _DissolveEdgeSharp);
        rgb = lerp(rgb, edge * nativeEmissive.rgb * _TintColorIntensity, edge);
        alpha *= saturate(dissolve * _DissolveEdgeSharp);
    }
#if defined(_ENDFIELD_EFFECT_FRESNEL)
    float fresnel = EndfieldEffectSourceFresnel(input.positionCS, input.normalWS,
        _FresnelBias, _FresnelPower, _FresnelFlip);
    float4 nativeFresnel = EndfieldEffectColor(_FresnelColor, _FresnelColorSourceGamma, _FresnelColorUsesSourceCurve);
    rgb = lerp(rgb, nativeFresnel.rgb, fresnel * nativeFresnel.a);
    // Unlike Softblend, native2167 clamps base opacity before Fresnel opacity.
    alpha = saturate(alpha) * lerp(1, fresnel, _FresnelAffectOpacity);
#endif
#if defined(_ENDFIELD_EFFECT_SOFT)
    // Original soft programs multiply before the final coverage clamp.
    alpha *= EndfieldEffectSourceSoftFactor(input.positionCS, _SoftBias, _SoftDistance);
#endif
    float exposure = 1 - _IgnorePostExposure + _EffectExposure * _IgnorePostExposure;
    rgb = clamp((rgb + max(rgb - _ExpThreshold, 0) * _ExpIntensity) * exposure, 0, 1000);
    float noise = frac(frac(dot(input.positionCS.xy, float2(.0671105608344078, .005837149918079376))) * 52.98291778564453);
    float lod = _EffectLodFade.x - (_EffectLodFade.x >= 0 ? noise : -noise);
    alpha = (lod > 0 ? 1 : 0) * (1 - _EffectLodFade.y) * saturate(alpha);
    // Source Alpha and Additive share One/OneMinusSrcAlpha blending; additive
    // emits alpha zero only AFTER premultiplication by the computed coverage.
    return float4(rgb * alpha, max(1 - _BlendMode, 0) * alpha);
}
#endif
