#ifndef HOSHADER_CLOTH_FORWARD_INCLUDED
#define HOSHADER_CLOTH_FORWARD_INCLUDED
#define CLOTH_FORWARD 1
#include "ClothLighting.hlsl"

float _HoOITActive, _HoOITWeight, _HoOITAlphaClipThreshold;
float4 _HoOITQueueRange;
bool ClothUsesOIT()
{
    return ClothIsTransparent() && _UseHoOIT > 0.5 && _HoOITActive > 0.5
        && _HoOITMaterialQueue > 2500.0 && _HoOITMaterialQueue >= _HoOITQueueRange.x
        && _HoOITMaterialQueue <= _HoOITQueueRange.y;
}

void ClothForwardFragment(ClothVaryings input,FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC,
    out float4 outColor : SV_Target0
#if defined(_WRITE_RENDERING_LAYERS)
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(ClothUsesOIT() ? -1.0 : 1.0);
    ClothSurface surface = ClothEvaluateSurface(input,IS_FRONT_VFACE(face,1.0,-1.0));
    InputData data = ClothInputData(input,surface);
    float3 color = MixFog(ClothShade(input,surface,data,IS_FRONT_VFACE(face,1.0,-1.0)),data.fogCoord);
    float alpha = ClothIsTransparent() ? surface.alpha : 1.0;
    outColor = float4(color*alpha,alpha);
#if defined(_WRITE_RENDERING_LAYERS)
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

struct ClothWeightedOutput { float4 accumulation : SV_Target0; float4 revealage : SV_Target1; };
ClothWeightedOutput ClothWeightedFragment(ClothVaryings input,FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(ClothUsesOIT() ? 1.0 : -1.0);
    ClothSurface surface = ClothEvaluateSurface(input,IS_FRONT_VFACE(face,1.0,-1.0));
    clip(surface.alpha-_HoOITAlphaClipThreshold);
    InputData data = ClothInputData(input,surface);
    float3 color = MixFog(ClothShade(input,surface,data,IS_FRONT_VFACE(face,1.0,-1.0)),data.fogCoord);
    float eyeDepth = -TransformWorldToView(input.positionWS).z;
    float nearToFar = saturate((_ProjectionParams.z-eyeDepth)/max(_ProjectionParams.z-_ProjectionParams.y,1e-4));
    float weight = max(1e-3,surface.alpha*_HoOITWeight*max(0.01,nearToFar*nearToFar));
    ClothWeightedOutput output;
    output.accumulation = float4(color,1.0)*(surface.alpha*weight);
    output.revealage = float4(surface.alpha,0,0,0);
    return output;
}
#endif
