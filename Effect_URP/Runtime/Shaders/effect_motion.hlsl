#ifndef HO_EFFECT_MOTION_INCLUDED
#define HO_EFFECT_MOTION_INCLUDED

#include "effect_depth.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MotionVectorsCommon.hlsl"

float4 EffectMotionFrag(EffectDepthVaryings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(1.5 - _RenderMode);
    // Match body/depth coverage, including projected layer masks and alpha
    // composition. Transparent presets do not write opaque motion depth.
    EffectClipDepth(input,normalize(input.normalWS)*IS_FRONT_VFACE(facing,1.0,-1.0));
    return float4(CalcNdcMotionVectorFromCsPositions(input.positionNow,input.positionPrevious),0,0);
}

#endif
