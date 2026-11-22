#ifndef HOSHADER_ENDFIELD_OVERLAY_INCLUDED
#define HOSHADER_ENDFIELD_OVERLAY_INCLUDED
#include "EndfieldGeometry.hlsl"
#include "EndfieldOverlayCore.hlsl"
TEXTURE2D_X(_EndfieldOverlayNormalMetadata);
TEXTURE2D_X_FLOAT(_EndfieldOverlaySceneDepth);
TEXTURE2D_X_FLOAT(_EndfieldOverlayActorDepth);
float4 _EndfieldOverlayVisibility; // enabled, linear-depth tolerance, source light.x, reserved

EndfieldVaryings EndfieldOverlayVertex(EndfieldAttributes input)
{
    EndfieldVaryings output = EndfieldVertex(input);
    // Original VS offsets view X, not a fragment alpha/face threshold.
    float3 view = TransformWorldToView(output.positionWS);
    view.x -= _EndfieldOverlayVisibility.z * _ShadowAngleRange;
    output.positionCS = mul(UNITY_MATRIX_P,float4(view,1.0));
    return output;
}
void EndfieldOverlayVisibilityClip(EndfieldVaryings input)
{
    if (_EndfieldOverlayVisibility.x < .5) return;
    uint2 pixel = uint2(input.positionCS.xy);
    float scene = LOAD_TEXTURE2D_X(_EndfieldOverlaySceneDepth,pixel).r;
    float actor = LOAD_TEXTURE2D_X(_EndfieldOverlayActorDepth,pixel).r;
    // Compare actual opaque-scene depth to the classified actor surface,
    // not to the displaced helper. Foreground scene geometry wins.
    clip(actor > 0.0 ? 1.0 : -1.0);
    float sceneEye = LinearEyeDepth(scene,_ZBufferParams);
    float actorEye = LinearEyeDepth(actor,_ZBufferParams);
    clip(sceneEye + _EndfieldOverlayVisibility.y - actorEye);
    if (_EnableSceneDepthClip > .5)
        clip(_SceneDepthClipThreshold-abs(sceneEye-input.positionCS.w));
}
float4 EndfieldOverlayPreDepthFragment(EndfieldVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    EndfieldOverlayVisibilityClip(input);
    return 1.0;
}
float4 EndfieldOverlayFragment(EndfieldVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    EndfieldOverlayVisibilityClip(input);
    float4 sample = ENDFIELD_SAMPLE_NATIVE_TEXTURE2D(_BaseMap,sampler_LinearRepeat,input.uv);
    float metadata = 0;
    if (_OverlayDisableDrawUnderHair < .5)
        metadata = LOAD_TEXTURE2D_X(_EndfieldOverlayNormalMetadata,uint2(input.positionCS.xy)).w;
    float3 source = mul(_EndfieldOverlayWorldToSource,float4(input.positionWS,1)).xyz;
    // Native decompiler wrapper restores clip-W before the original PS body.
    float4 pixel = float4(input.positionCS.xyz,rcp(input.positionCS.w));
    return EndfieldOverlayFactor(sample,EndfieldOverlayPunctualSuppression(input.positionWS),metadata,source,pixel);
}
#endif
