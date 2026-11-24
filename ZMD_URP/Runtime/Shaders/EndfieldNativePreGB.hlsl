#ifndef HOSHADER_ENDFIELD_NATIVE_PREGB_INCLUDED
#define HOSHADER_ENDFIELD_NATIVE_PREGB_INCLUDED
#include "EndfieldGeometry.hlsl"
#include "EndfieldHairPreGBNormal.hlsl"
#include "EndfieldSurfacePreGBNormal.hlsl"
#include "EndfieldOutlineMaterialNormal.hlsl"
#include "EndfieldNativePreGBOwner.hlsl"
uint _EndfieldNativePreGBOwnerPacked;

EndfieldVaryings EndfieldNativePreGBVertex(EndfieldAttributes input)
{
    EndfieldVaryings output=EndfieldVertex(input);
    // The published producer Frame owns the projection which actually draws
    // this attachment. Late color orientation cannot change its lookup grid.
    if(!EndfieldNativePreGBOwnedRasterPosition(output.positionWS,output.positionCS))
        output.positionCS=0;
    return output;
}

// Independent source-ordered raster sequence. This deliberately does not
// reuse the geometric receiver's depth/stencil state or normal attachment.
struct EndfieldNativePreGBOutput
{
    float4 normal : SV_Target0;
    float coverage : SV_Target1;
    float rawDepth : SV_Target2;
    float4 owner : SV_Target3;
};

void EndfieldNativePreGBClip(float2 uv)
{
    if (_NativePreGBClipMode == 1.0)
    {
        // Source48/49 PreGB samples BaseMap with source linear-repeat and
        // cbGlobals[26].x bias before alpha*BaseColor.a-cutoff. Do not call
        // generic EndfieldClip: that path has a different sampling contract.
        float sourceAlpha=ENDFIELD_SAMPLE_NATIVE_TEXTURE2D(_BaseMap,sampler_LinearRepeat,uv).a;
        clip(sourceAlpha*_BaseColor.a-_Cutoff);
    }
    else if (_NativePreGBClipMode == 2.0)
        clip(ENDFIELD_SAMPLE_NATIVE_TEXTURE2D(_HairBrowMask,sampler_LinearRepeat,uv).r
            - _HairBrowMaskThreshold);
}

EndfieldNativePreGBOutput EndfieldNativePreGBFragment(EndfieldVaryings input,
    FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC)
{
    UNITY_SETUP_INSTANCE_ID(input);
    EndfieldNativePreGBClip(input.uv);

    EndfieldNativePreGBOutput result;
    // An unaudited normal does not become a geometric/white fallback. Its
    // verified source raster state still writes depth, stencil and coverage0.
    result.normal = 0;
    result.coverage = 0;
    result.rawDepth = input.positionCS.z;
    result.owner = EndfieldNativePreGBOwnerEncode(_EndfieldNativePreGBOwnerPacked);
    if (_NativePreGBNormalMode == 1.0 && _MaterialType == 3.0 && _Surface == 0.0
        && _UseBumpMap == 1.0 && _UseSpecBumpMap == 1.0)
    {
        float2 hn = EndfieldHairPreGBSampleHN(_BumpMap,sampler_LinearRepeat,
            input.uv,EndfieldNativeSamplingBias(1.0));
        EndfieldHairPreGBNormal normal;
        if (EndfieldHairPreGBNormalEvaluate(input.normalWS,input.tangentWS,hn,_BumpScale,
            IS_FRONT_VFACE(facing,true,false),_BackFaceNormalFlip,normal))
        {
            result.normal = normal.encodedMetadata;
            result.coverage = 1;
        }
    }
    else if (_Surface == 0.0 && _UseSpecBumpMap == 0.0
        && ((_NativePreGBNormalMode == 2.0 && _UseBumpMap == 0.0
            && (_MaterialType == 2.0 || _MaterialType == 4.0))
        || (_NativePreGBNormalMode == 3.0 && _UseBumpMap == 1.0
            && (_MaterialType == 0.0 || _MaterialType == 1.0))))
    {
        // Only the installed source programs qualify these modes/types. The
        // alpha literals are source PS output values, not a generic GBuffer
        // policy for unaudited future material variants.
        float metadataA=_MaterialType == 4.0 ? asfloat(0x3f333333u)
            : _MaterialType == 1.0 ? 0.0 : asfloat(0x3ecccccdu);
        float4 sampledN=0;
        if (_NativePreGBNormalMode == 3.0)
            sampledN=EndfieldSurfacePreGBSampleN(_BumpMap,sampler_LinearRepeat,
                input.uv,EndfieldNativeSamplingBias(1.0));
        EndfieldSurfacePreGBNormal normal;
        if (EndfieldSurfacePreGBNormalEvaluate((uint)_NativePreGBNormalMode,
            input.normalWS,input.tangentWS,sampledN,_BumpScale,
            IS_FRONT_VFACE(facing,true,false),_BackFaceNormalFlip,metadataA,normal))
        {
            result.normal=normal.encodedMetadata;
            result.coverage=1;
        }
    }
    return result;
}
#endif
