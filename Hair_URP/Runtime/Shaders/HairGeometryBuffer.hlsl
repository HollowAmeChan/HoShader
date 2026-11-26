#ifndef HOSHADER_HAIR_GEOMETRY_BUFFER_INCLUDED
#define HOSHADER_HAIR_GEOMETRY_BUFFER_INCLUDED

#include "HairSurface.hlsl"

float4 HairGeometryBufferFragment(HairSurfaceVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    ClipHairHoFrontCoverage(input.uv);

    float3 normalWS = GetHairNormalWS(input, IS_FRONT_VFACE(face, 1.0h, -1.0h));
    // The packed depth is the camera-space distance along Z for either projection.
    float eyeDepth = -TransformWorldToView(input.positionWS).z;
    return float4(HoBufferNormalRGBEncode(normalWS), eyeDepth);
}

#endif
