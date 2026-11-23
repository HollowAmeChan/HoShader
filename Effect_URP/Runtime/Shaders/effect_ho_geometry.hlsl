#ifndef HO_EFFECT_GEOMETRY_INCLUDED
#define HO_EFFECT_GEOMETRY_INCLUDED

#include "effect_depth.hlsl"

// Ho-GeometryBuffer stores an encoded world normal and linear eye depth.
half4 EffectGeometryBufferFrag(EffectDepthVaryings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    float3 normalWS = normalize(input.normalWS) * IS_FRONT_VFACE(facing, 1.0, -1.0);
    EffectClipDepth(input, normalWS);
    float linearDepth = LinearEyeDepth(input.pos.z, _ZBufferParams);
    return half4(normalWS * 0.5 + 0.5, linearDepth);
}

#if defined(_HO_OBJECT_BUFFER_MSAA)
struct EffectObjectBufferOutput
{
    float sampleId : SV_Target0;
    #if defined(_HO_OBJECT_BUFFER_SELECTION)
    float4 selection0 : SV_Target1;
    #endif
};
#else
struct EffectObjectBufferOutput
{
    float4 id0 : SV_Target0;
    float4 id1 : SV_Target1;
    float4 coverage : SV_Target2;
    #if defined(_HO_OBJECT_BUFFER_SELECTION)
    float4 selection0 : SV_Target3;
    #endif
};
#endif

uint EffectObjectBufferPartId()
{
    return unity_RendererUserValue & 0xFFFFu;
}

float4 EffectObjectBufferPackIdRow(uint partIdA, uint partIdB)
{
    return float4(
        (float)((partIdA >> 8u) & 0xFFu) / 255.0,
        (float)(partIdA & 0xFFu) / 255.0,
        (float)((partIdB >> 8u) & 0xFFu) / 255.0,
        (float)(partIdB & 0xFFu) / 255.0);
}

EffectObjectBufferOutput EffectObjectBufferFrag(EffectDepthVaryings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    float3 normalWS = normalize(input.normalWS) * IS_FRONT_VFACE(facing, 1.0, -1.0);
    EffectClipDepth(input, normalWS);

    uint partId = EffectObjectBufferPartId();
    // An unregistered renderer is background for the identity buffer.
    clip((float)partId - 0.5);

    EffectObjectBufferOutput output;
    #if defined(_HO_OBJECT_BUFFER_MSAA)
        output.sampleId = (float)partId / 65535.0;
        #if defined(_HO_OBJECT_BUFFER_SELECTION)
        output.selection0 = float4(0.0, 0.0, 0.0, 0.0);
        #endif
    #else
        output.id0 = EffectObjectBufferPackIdRow(partId, 0u);
        output.id1 = float4(0.0, 0.0, 0.0, 0.0);
        output.coverage = float4(1.0, 0.0, 0.0, 0.0);
        #if defined(_HO_OBJECT_BUFFER_SELECTION)
        output.selection0 = float4(0.0, 0.0, 0.0, 0.0);
        #endif
    #endif
    return output;
}

#endif
