// Shared production expressions for audited Endministrator VFXRefract programs.
// No scene-color capture or render-target lifetime is hidden in this include.
// The host supplies three read-only texture sampling functions before inclusion:
//   float4 EndfieldRefractSampleMain(float2 uv, float bias);
//   float4 EndfieldRefractSampleAux(float2 uv, float bias);
//   float4 EndfieldRefractSampleScene(float2 uv, float bias);
// Main/Aux retain their authored sampler; Scene requires linear clamp. Scene must
// be a separate immutable snapshot, never the attachment currently being drawn.
#ifndef ENDFIELD_REFRACT_EXPRESSIONS_INCLUDED
#define ENDFIELD_REFRACT_EXPRESSIONS_INCLUDED

struct EndfieldRefractParameters
{
    float intensity, tintAlpha, biRefract, isNormal;
    float2 direction;
    float4 mainST, mainSpeed;
    float mainRotation, mipBias, time;
    float useNearFade, fadeStart, fadeEnd, fadeStart2, fadeEnd2;
    float4 auxST, auxSpeed;
    float auxRotation;
    float dissolveOffset, dissolveSharpness, dissolveAffectBlend;
    float useMainAsMask, useBlendAsAlpha, blendUseRefract;
    float4 blendColor;
    float gOffset, rbIntensity;
    float2 rbOffset;
    float3 rbMainMask, rbOffset1Mask, rbOffset2Mask;
    float surfaceType, enableTransparentMV;
};

struct EndfieldRefractPixelInput
{
    float2 uv;
    // Original UV1/custom1: x affects main UV; y affects blend UV;
    // z affects dissolve schedule. These are not vertex color components.
    float3 particle;
    float colorAlpha;
    float lodFadeY;
    float2 screenUV;
    float viewDistance;
    float3 currentClipXYW, previousClipXYW;
};

struct EndfieldRefractPixelOutput
{
    float4 color;
    // Original second attachment. A host must separately decide whether its
    // motion-vector/TAA target has this encoding and blend contract.
    float4 motion;
};

float2 EndfieldRefractUV(float2 uv, float2 offset, float degrees, float4 st)
{
    float2 centered = uv + offset - 0.5;
    float angle = 0.01745329238474369 * degrees;
    float sine = sin(angle), cosine = cos(angle);
    float2 rotated = float2(dot(centered, float2(cosine, sine)),
        dot(centered, float2(-sine, cosine))) + 0.5;
    return mad(rotated, st.xy, st.zw);
}

// Source matrix rows are supplied without changing their packing. inv0..3 are
// original _InvViewProjMatrix rows; view0..3 are original _ViewMatrix rows.
float EndfieldRefractViewDistance(float2 screenUV, float deviceDepth,
    float4 inv0, float4 inv1, float4 inv2, float4 inv3,
    float4 view0, float4 view1, float4 view2, float4 view3)
{
    float2 ndc = mad(screenUV, float2(2, -2), float2(-1, 1));
    float4 worldH = mad(inv2, deviceDepth, mad(inv0, ndc.x, inv1 * ndc.y)) + inv3;
    float3 world = worldH.xyz / worldH.w;
    return abs(mad(view2.z, world.z,
        mad(view0.z, world.x, world.y * view1.z)) + view3.z);
}

float EndfieldRefractCameraFade(EndfieldRefractParameters p, float distance)
{
    if (p.useNearFade == 0.0) return 1.0;
    return saturate((distance - p.fadeStart2) / (p.fadeEnd2 - p.fadeStart2))
        * saturate((distance - p.fadeStart) / (p.fadeEnd - p.fadeStart));
}

float4 EndfieldRefractMotion(EndfieldRefractParameters p, EndfieldRefractPixelInput i)
{
    float2 delta = i.currentClipXYW.xy / max(i.currentClipXYW.z, 1e-8)
        - i.previousClipXYW.xy / max(i.previousClipXYW.z, 1e-8);
    float2 signedDelta = delta * float2(1, -1);
    float enable = saturate(1.0 + p.enableTransparentMV - p.surfaceType);
    float2 encoded = mad(sign(signedDelta) * sqrt(sqrt(abs(delta * 0.5))), 0.5, 0.5);
    return float4(min(enable * encoded, 1.0), 1.0, 0.0);
}

void EndfieldRefractMain(EndfieldRefractParameters p, EndfieldRefractPixelInput i,
    out float value, out float2 offset, out float2 normalOffset)
{
    float2 speed = mad(p.mainSpeed.zw, i.particle.x, p.mainSpeed.xy * p.time);
    float4 texel = EndfieldRefractSampleMain(
        EndfieldRefractUV(i.uv, speed, p.mainRotation, p.mainST), p.mipBias);
    value = mad(texel.r, 1.0 + p.biRefract, -p.biRefract);
    float strength = ((1.0 - i.lodFadeY) * (p.intensity * p.tintAlpha)) * i.colorAlpha;
    float2 regularOffset = (value * p.direction) * strength;
    normalOffset = (mad(float2(value * texel.a, texel.g), 2.0, -1.0) * strength) * p.direction;
    offset = mad(p.isNormal, normalOffset - regularOffset, regularOffset);
}

// Exact local-keyword topology _USE_DISSOLVE (native entries 189 / 288).
EndfieldRefractPixelOutput EndfieldRefractDissolve(
    EndfieldRefractParameters p, EndfieldRefractPixelInput i)
{
    EndfieldRefractPixelOutput o;
    float value; float2 offset, normalOffset;
    EndfieldRefractMain(p, i, value, offset, normalOffset);
    float2 auxUV = EndfieldRefractUV(i.uv, p.auxSpeed.xy * p.time, p.auxRotation, p.auxST);
    float threshold = mad(i.particle.z + p.dissolveOffset, 2.0199999809265137, -1.0099999904632568);
    float dissolve = saturate((EndfieldRefractSampleAux(auxUV, p.mipBias).r - threshold) * p.dissolveSharpness);
    o.color.rgb = clamp(EndfieldRefractSampleScene(mad(offset, dissolve, i.screenUV), p.mipBias).rgb, 0.0, 1000.0);
    o.color.a = saturate(mad(p.dissolveAffectBlend, dissolve - 1.0, 1.0)
        * EndfieldRefractCameraFade(p, i.viewDistance));
    o.motion = EndfieldRefractMotion(p, i);
    return o;
}

// Exact topology _USE_BLEND + _USE_RBOFFSET + _USE_RGBOFFSET (205 / 304).
EndfieldRefractPixelOutput EndfieldRefractBlendRGB(
    EndfieldRefractParameters p, EndfieldRefractPixelInput i)
{
    EndfieldRefractPixelOutput o;
    float value; float2 offset, normalOffset;
    EndfieldRefractMain(p, i, value, offset, normalOffset);
    float mask = mad(mad(p.isNormal, length(normalOffset) - value, value),
        p.useMainAsMask, 1.0 - p.useMainAsMask);
    float2 rb = (i.colorAlpha * p.intensity) * (0.009999999776482582 * p.rbOffset);
    float2 sceneUV = i.screenUV + offset;
    float3 displaced2 = EndfieldRefractSampleScene(mad(mask * rb, p.gOffset, sceneUV), p.mipBias).rgb;
    float3 mainColor = EndfieldRefractSampleScene(sceneUV, p.mipBias).rgb;
    float3 displaced1 = EndfieldRefractSampleScene(mad(rb, mask, sceneUV), p.mipBias).rgb;
    float2 auxSpeed = mad(p.auxSpeed.zw, i.particle.y, p.auxSpeed.xy * p.time);
    float2 auxUV = mad(offset, p.blendUseRefract,
        EndfieldRefractUV(i.uv, auxSpeed, p.auxRotation, p.auxST));
    float4 blend = EndfieldRefractSampleAux(auxUV, p.mipBias);
    float3 channelMax = max(displaced2 * p.rbOffset2Mask,
        max(displaced1 * p.rbOffset1Mask, mainColor * p.rbMainMask));
    float3 splitColor = max(mad(p.rbIntensity, channelMax - mainColor, mainColor), 0.0);
    float3 blendRGB = mad(p.useBlendAsAlpha, 1.0 - blend.rgb, blend.rgb);
    float3 multiplier = mad(blendRGB * p.blendColor.rgb, p.blendColor.a, 1.0 - p.blendColor.a);
    o.color.rgb = clamp(multiplier * splitColor, 0.0, 1000.0);
    o.color.a = saturate(EndfieldRefractCameraFade(p, i.viewDistance)
        * mad(p.useBlendAsAlpha, blend.r - blend.a, blend.a));
    o.motion = EndfieldRefractMotion(p, i);
    return o;
}

// The production Core and the production-expression oracle call this same
// uniform-to-expression mapping. Original Color properties arrive as their
// already linearized upload values; no additional conversion happens here.
#if defined(ENDFIELD_REFRACT_MATERIAL_PARAMETERS)
EndfieldRefractParameters EndfieldRefractBuildParameters()
{
    EndfieldRefractParameters p = (EndfieldRefractParameters)0;
    p.intensity = _Intensity; p.tintAlpha = _TintColorAlpha;
    p.biRefract = _Bi_Refract; p.isNormal = _RefractIsNormal;
    p.direction = _RefractDir.xy; p.mainST = _RefractTex_ST;
    p.mainSpeed = _RefractUVSpeed; p.mainRotation = _RefractTexUVRotate;
    p.mipBias = _EffectGlobalMipBias; p.time = _EffectTime;
    p.useNearFade = _UseNearCameraFade;
    p.fadeStart = _NearCameraFadeDistanceStart; p.fadeEnd = _NearCameraFadeDistanceEnd;
    p.fadeStart2 = _NearCameraFadeDistanceStart2; p.fadeEnd2 = _NearCameraFadeDistanceEnd2;
    p.surfaceType = _SurfaceType; p.enableTransparentMV = _EnableTransparentMV;
#if defined(_ENDFIELD_REFRACT_DISSOLVE) && !defined(_ENDFIELD_REFRACT_BLEND_RGB)
    p.auxST = _DissolveTex_ST; p.auxSpeed = _DissolveUVSpeed; p.auxRotation = _DissolveUVRotate;
    p.dissolveOffset = _DissolveScheduleOffset; p.dissolveSharpness = _DissolveEdgeSharp;
    p.dissolveAffectBlend = _DissolveAffectBlend;
#elif defined(_ENDFIELD_REFRACT_BLEND_RGB) && !defined(_ENDFIELD_REFRACT_DISSOLVE)
    p.auxST = _BlendTex_ST; p.auxSpeed = _BlendTexUVSpeed; p.auxRotation = _BlendTexUVRotate;
    p.useMainAsMask = _UseMainTexAsMask; p.useBlendAsAlpha = _UseBlendTexAsAlpha;
    p.blendUseRefract = _BlendTexUseRefract; p.blendColor = _BlendColor;
    p.gOffset = _GOffset; p.rbIntensity = _RBIntensity; p.rbOffset = _RBOffset.xy;
    p.rbMainMask = _RBMainColorMask.rgb; p.rbOffset1Mask = _RBOffset1ColorMask.rgb;
    p.rbOffset2Mask = _RBOffset2ColorMask.rgb;
#endif
    return p;
}
#endif

#endif
