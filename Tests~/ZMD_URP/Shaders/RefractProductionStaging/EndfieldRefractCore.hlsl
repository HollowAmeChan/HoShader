#ifndef HOSHADER_ENDFIELD_REFRACT_CORE_INCLUDED
#define HOSHADER_ENDFIELD_REFRACT_CORE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// Independent source family: HGRP/Effect/VFXRefract, LOD600 Refraction.
// Only exact PS 189/288 (_USE_DISSOLVE) and 205/304
// (_USE_BLEND + _USE_RBOFFSET + _USE_RGBOFFSET) are accepted.
TEXTURE2D(_RefractTex); SAMPLER(sampler_RefractTex);
TEXTURE2D(_DissolveTex); SAMPLER(sampler_DissolveTex);
TEXTURE2D(_BlendTex); SAMPLER(sampler_BlendTex);

// Feature-owned immutable HDR snapshot. It MUST differ from the raster color
// attachment. The Feature validates full viewport, D3D11, non-XR, MSAA=1 and
// no dynamic resolution, then sets validity and the exact stage for this pass;
// it clears validity after drawing. These are not material properties.
TEXTURE2D(_EndfieldRefractSceneColor);
float _EndfieldRefractSceneColorValid;
float _EndfieldRefractSnapshotStage;

CBUFFER_START(UnityPerMaterial)
    float4 _RefractTex_ST, _RefractUVSpeed, _RefractDir;
    float4 _DissolveTex_ST, _DissolveUVSpeed;
    float4 _BlendTex_ST, _BlendTexUVSpeed, _BlendColor;
    float4 _RBOffset, _RBMainColorMask, _RBOffset1ColorMask, _RBOffset2ColorMask;
    float4 _EffectLodFade;
    float _Intensity, _TintColorAlpha, _Bi_Refract, _RefractIsNormal;
    float _RefractTexUVRotate, _DisableParticleInstanceColor;
    float _UseNearCameraFade, _NearCameraFadeDistanceStart, _NearCameraFadeDistanceEnd;
    float _NearCameraFadeDistanceStart2, _NearCameraFadeDistanceEnd2;
    float _DissolveUVRotate, _DissolveScheduleOffset, _DissolveEdgeSharp, _DissolveAffectBlend;
    float _UseMainTexAsMask, _UseBlendTexAsAlpha, _BlendTexUseRefract, _BlendTexUVRotate;
    float _GOffset, _RBIntensity;
    // Original MV-only controls are retained as explicit deferred interfaces;
    // the color fragment below never writes the native second attachment.
    float _SurfaceType, _EnableTransparentMV;
    float _RenderTransparentAfterDOF, _RenderTransparentAfterDistortion;
    float _EffectContractValid, _EffectNativeProgram;
    // Explicit Viewer adapters, not VFXBase instance time controls/exposure.
    // Original Refract reads _VFXParams0.w directly, and original VS reads only
    // row13.w of instance color subtraction for the alpha consumed by this PS.
    float _EffectTime, _EffectGlobalMipBias, _EffectDisableAnimateVert, _EffectInstanceAlphaSubtract;
CBUFFER_END

float4 EndfieldRefractSampleMain(float2 uv, float bias)
{
    return SAMPLE_TEXTURE2D_BIAS(_RefractTex, sampler_RefractTex, uv, bias);
}
float4 EndfieldRefractSampleAux(float2 uv, float bias)
{
#if defined(_ENDFIELD_REFRACT_DISSOLVE) && !defined(_ENDFIELD_REFRACT_BLEND_RGB)
    return SAMPLE_TEXTURE2D_BIAS(_DissolveTex, sampler_DissolveTex, uv, bias);
#elif defined(_ENDFIELD_REFRACT_BLEND_RGB) && !defined(_ENDFIELD_REFRACT_DISSOLVE)
    return SAMPLE_TEXTURE2D_BIAS(_BlendTex, sampler_BlendTex, uv, bias);
#else
    return 0;
#endif
}
float4 EndfieldRefractSampleScene(float2 sourceScreenUV, float bias)
{
    // Full-viewport same-descriptor snapshot: raster UV is already its storage
    // UV. Do not apply GetNormalizedScreenSpaceUV or _ScaleBiasRt flips again.
    return SAMPLE_TEXTURE2D_BIAS(_EndfieldRefractSceneColor, sampler_LinearClamp, sourceScreenUV, bias);
}

#define ENDFIELD_REFRACT_MATERIAL_PARAMETERS 1
#include "EndfieldRefractExpressions.hlsl"

struct EndfieldRefractAttributes
{
    float3 positionOS : POSITION;
    float4 color : COLOR;
    float4 uv : TEXCOORD0;
    float4 particle : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};
struct EndfieldRefractVaryings
{
    float4 positionCS : SV_POSITION;
    float2 sourceUV : TEXCOORD0;
    float3 sourceParticle : TEXCOORD1;
    float colorAlpha : TEXCOORD2;
};

EndfieldRefractVaryings EndfieldRefractVertex(EndfieldRefractAttributes input)
{
    UNITY_SETUP_INSTANCE_ID(input);
    EndfieldRefractVaryings output = (EndfieldRefractVaryings)0;
    float3 positionWS = TransformObjectToWorld(input.positionOS);
    // Source rigid path: direction is calculated from the original transformed
    // POSITION, before the fixed 1 mm world-space to-camera offset. Native
    // normalization is not clamped to a made-up epsilon. Source skinning and
    // previous-position decoding remain outside this rigid-particle adapter.
    float3 toCamera = GetCameraPositionWS() - positionWS;
    float3 offset = (toCamera / sqrt(dot(toCamera, toCamera))) * 0.0010000000474974513;
    positionWS += offset * (1.0 - _EffectDisableAnimateVert);
    // URP supplies the current raster VP, including any current jitter. Do not
    // apply the source jitter a second time. No native-MV varyings are invented.
    output.positionCS = TransformWorldToHClip(positionWS);
    output.sourceUV = input.uv.xy;
    output.sourceParticle = input.particle.xyz;
    output.colorAlpha = _DisableParticleInstanceColor != 0.0
        ? input.color.a : (1.0 - _EffectInstanceAlphaSubtract) * input.color.a;
    return output;
}

float EndfieldRefractCurrentViewDistance(float4 positionCS)
{
    float2 sourceScreenUV = positionCS.xy * rcp(GetScaledScreenParams().xy);
    // ComputeWorldSpacePosition performs D3D top-origin UV -> Y-up NDC once.
    // The raster device depth and inverse VP belong to this same current camera.
    float3 world = ComputeWorldSpacePosition(sourceScreenUV, positionCS.z, UNITY_MATRIX_I_VP);
    return abs(TransformWorldToView(world).z);
}

float4 EndfieldRefractFragment(EndfieldRefractVaryings input) : SV_Target
{
    if (!(_EffectContractValid >= 0.5) || !(_EndfieldRefractSceneColorValid >= 0.5)) discard;
    // Current audited materials all have AfterDistortion=0; there is no
    // inferred extra snapshot phase for another flag value.
    if (_RenderTransparentAfterDistortion != 0.0) discard;
#if defined(ENDFIELD_REFRACT_AFTER_DOF_PASS)
    if (!(_RenderTransparentAfterDOF >= 0.5) || _EndfieldRefractSnapshotStage != 1.0) discard;
#elif defined(ENDFIELD_REFRACT_BEFORE_DOF_PASS)
    if (!(_RenderTransparentAfterDOF < 0.5) || _EndfieldRefractSnapshotStage != 0.0) discard;
#else
    discard;
#endif
#if defined(_ENDFIELD_REFRACT_DISSOLVE) && !defined(_ENDFIELD_REFRACT_BLEND_RGB)
    if (_EffectNativeProgram != 189.0 && _EffectNativeProgram != 288.0) discard;
#elif defined(_ENDFIELD_REFRACT_BLEND_RGB) && !defined(_ENDFIELD_REFRACT_DISSOLVE)
    if (_EffectNativeProgram != 205.0 && _EffectNativeProgram != 304.0) discard;
#else
    discard;
#endif
    EndfieldRefractParameters parameters = EndfieldRefractBuildParameters();
    EndfieldRefractPixelInput pixel = (EndfieldRefractPixelInput)0;
    pixel.uv = input.sourceUV;
    pixel.particle = input.sourceParticle;
    pixel.colorAlpha = input.colorAlpha;
    pixel.lodFadeY = _EffectLodFade.y;
    pixel.screenUV = input.positionCS.xy * rcp(GetScaledScreenParams().xy);
    pixel.viewDistance = EndfieldRefractCurrentViewDistance(input.positionCS);
    // Native MRT1 has a different encoding/blend contract from URP motion.
    // Only color is returned; the expression helper retains the deferred native
    // function for separate future verification, not current=previous fakes.
#if defined(_ENDFIELD_REFRACT_DISSOLVE) && !defined(_ENDFIELD_REFRACT_BLEND_RGB)
    return EndfieldRefractDissolve(parameters, pixel).color;
#elif defined(_ENDFIELD_REFRACT_BLEND_RGB) && !defined(_ENDFIELD_REFRACT_DISSOLVE)
    return EndfieldRefractBlendRGB(parameters, pixel).color;
#else
    return 0;
#endif
}

#endif
