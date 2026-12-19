#ifndef HO_EXT_CHARACTER_CAPTURE_COMMON_INCLUDED
#define HO_EXT_CHARACTER_CAPTURE_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.hoshader.urp-extension/ShaderLibrary/Shadow/Receiver/HoRendererIdentity.hlsl"
#include "Packages/com.hoshader.urp-extension/Runtime/Surfaces/Queries/Shaders/HoACSurfaceSemantics.hlsl"

// Material capture passes should keep their own cutout/dissolve rules and use
// Tags { "LightMode" = "HoCharacterCapture" }. Material alpha is intentionally
// not used as capture coverage; AC queries the region for this draw.
#ifndef HO_EXT_CHARACTER_CAPTURE_HAS_CAPTURE_MODE
float _HoCharacterCaptureMode;
#endif

struct HoExtCharacterCaptureOutput
{
    half4 eyeColor : SV_Target0;
    half4 eyeData : SV_Target1;
};

float HoExtCharacterCaptureByteToNormalized(float value)
{
    return saturate(round(clamp(value, 0.0, 255.0)) / 255.0);
}

uint HoExtCharacterCaptureTags()
{
    return HoAC_SurfaceSemanticBits(HoRendererIdentity());
}

float HoExtCharacterCaptureHasTag(uint tags, uint tagBit)
{
    return (tags & tagBit) != 0u ? 1.0 : 0.0;
}

float HoExtCharacterCaptureCharacterId()
{
    return (float)HoAC_SurfaceScope(HoRendererIdentity());
}

float HoExtCharacterCaptureShouldDraw()
{
    uint tags = HoExtCharacterCaptureTags();
    float isFace = HoExtCharacterCaptureHasTag(tags, HO_OBJECT_TAG_FACE);
    float isEye = HoExtCharacterCaptureHasTag(tags, HO_OBJECT_TAG_EYE);
    float faceMode = 1.0 - step(0.5, abs(_HoCharacterCaptureMode - 1.0));
    float eyeMode = 1.0 - step(0.5, abs(_HoCharacterCaptureMode - 2.0));
    return saturate(faceMode * isFace + eyeMode * isEye);
}

HoExtCharacterCaptureOutput HoExtCharacterBuildCaptureOutput(float4 color, float positionCSZ, float captureOpacity)
{
    float drawWeight = HoExtCharacterCaptureShouldDraw();
    clip(drawWeight - 0.5);

    float captureAlpha = saturate(captureOpacity);
    float isFaceMode = 1.0 - step(0.5, abs(_HoCharacterCaptureMode - 1.0));
    float isEyeMode = 1.0 - step(0.5, abs(_HoCharacterCaptureMode - 2.0));
    float isEyeColorMode = saturate(isFaceMode + isEyeMode);
    float linearDepth = LinearEyeDepth(positionCSZ, _ZBufferParams);
    float characterId = HoExtCharacterCaptureByteToNormalized(HoExtCharacterCaptureCharacterId());

    HoExtCharacterCaptureOutput output;
    float colorAlpha = lerp(1.0, captureAlpha, isEyeMode) * isEyeColorMode;
    output.eyeColor = half4(color.rgb * colorAlpha, colorAlpha);
    output.eyeData = half4(isEyeMode * captureAlpha, linearDepth * captureAlpha * isEyeMode, characterId * captureAlpha * isEyeMode, captureAlpha * isEyeMode);
    return output;
}

HoExtCharacterCaptureOutput HoExtCharacterBuildCaptureOutput(float4 color, float positionCSZ)
{
    return HoExtCharacterBuildCaptureOutput(color, positionCSZ, 1.0);
}

#endif
