#ifndef HO_CHARACTER_CAPTURE_SCREEN_SHADOW_INCLUDED
#define HO_CHARACTER_CAPTURE_SCREEN_SHADOW_INCLUDED

TEXTURE2D(_HoShadowsCaptureFaceSurface);
TEXTURE2D(_HoShadowsCaptureEyeSurface);
TEXTURE2D(_HoShadowsCaptureFaceVisibility);
TEXTURE2D(_HoShadowsCaptureEyeVisibility);
TEXTURE2D_ARRAY(_HoShadowsCaptureAdditionalVisibility);
int _HoShadowsCaptureFaceActive;
int _HoShadowsCaptureEyeActive;
int _HoShadowsCaptureAdditionalActive;
int _HoShadowsCaptureLayerCount;
float4 _HoShadowsCaptureAdditionalSlots[64];
float4 _HoShadowsCaptureSize;

int HoShadowsFindCaptureSurface(float4 positionCS)
{
    uint identity = HoRendererIdentity();
    uint group = HoRendererIdentityGroup(identity);
    bool eye = _HoCharacterCaptureMode > 1.5;
    bool mainActive = eye ? _HoShadowsCaptureEyeActive != 0 : _HoShadowsCaptureFaceActive != 0;
    UNITY_BRANCH if ((!mainActive && _HoShadowsCaptureAdditionalActive == 0)
        || group == 0u || any(positionCS.xy < 0.0) || any(positionCS.xy >= _HoShadowsCaptureSize.xy))
        return -1;

    uint2 pixel = (uint2)positionCS.xy;
    float4 surface = eye ? LOAD_TEXTURE2D(_HoShadowsCaptureEyeSurface, pixel)
        : LOAD_TEXTURE2D(_HoShadowsCaptureFaceSurface, pixel);
    if (surface.a < 0.5 || any(surface.gb != float2(group, HoRendererIdentitySlot(identity))))
        return -1;
    float eyeDepth = HoShadowsLinearEyeDepth(positionCS.z);
    float surfaceDepth = HoShadowsLinearEyeDepth(surface.r);
    return abs(surfaceDepth - eyeDepth) <= max(0.0001, abs(eyeDepth) * 0.00001) ? (eye ? 1 : 0) : -1;
}

HoShadowsMainSample HoShadowsLoadCaptureMain(float4 positionCS)
{
    HoShadowsMainSample result;
    result.realtime = 1.0h;
    result.characterCast = 1.0h;
    result.characterBlend = 0.0h;
    result.realtimeValid = false;
    bool mainActive = _HoCharacterCaptureMode > 1.5 ? _HoShadowsCaptureEyeActive != 0 : _HoShadowsCaptureFaceActive != 0;
    UNITY_BRANCH if (!mainActive) return result;
    int layer = HoShadowsFindCaptureSurface(positionCS);
    UNITY_BRANCH if (layer < 0) return result;

    uint2 pixel = (uint2)positionCS.xy;
    half4 visibility = layer != 0 ? LOAD_TEXTURE2D(_HoShadowsCaptureEyeVisibility, pixel)
        : LOAD_TEXTURE2D(_HoShadowsCaptureFaceVisibility, pixel);
    result.realtime = visibility.r;
    result.characterCast = visibility.g;
    result.characterBlend = visibility.b;
    result.realtimeValid = visibility.a > 0.5h;
    return result;
}

half HoShadowsLoadCaptureAdditional(int sourceIndex, uint2 pixel, int layer)
{
    UNITY_BRANCH if (layer < 0 || _HoShadowsCaptureAdditionalActive == 0 || (uint)sourceIndex >= 256u)
        return 1.0h;
    int slot = (int)_HoShadowsCaptureAdditionalSlots[sourceIndex >> 2][sourceIndex & 3] - 1;
    UNITY_BRANCH if (slot < 0 || layer >= _HoShadowsCaptureLayerCount)
        return 1.0h;
    return saturate(LOAD_TEXTURE2D_ARRAY(_HoShadowsCaptureAdditionalVisibility, pixel, slot * _HoShadowsCaptureLayerCount + layer).r);
}

#endif
