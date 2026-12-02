#ifndef HOSHADER_EYE_HO_BUFFERS_INCLUDED
#define HOSHADER_EYE_HO_BUFFERS_INCLUDED
#include "../../ShaderLibrary/HoPass/Encoding/HoBufferEncoding.hlsl"

#include "EyeInput.hlsl"
#if defined(HOSHADER_EYE_HO_CAPTURE)
float _HoCharacterCaptureMode;
#include "EyeForward.hlsl"
#elif defined(HOSHADER_EYE_HO_OBJECT)
#include "EyeDepth.hlsl"
#endif

uint EyeHoOwner()
{
    return unity_RendererUserValue & 0xFFFFu;
}

float2 EyeHoOwnerBytes(uint owner)
{
    return HoSurfaceOwnerEncode(owner);
}

#if defined(HOSHADER_EYE_HO_GEOMETRY)
float4 EyeHoGeometryFragment(EyeVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target0
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    EyeClipSolidCoverage(input.uv);
    half3 normal = EyeNormalWS(input, NormalizeNormalPerPixel(input.normalWS)) * IS_FRONT_VFACE(face, 1.0h, -1.0h);
    return float4(HoBufferNormalRGBEncode(normal), -TransformWorldToView(input.positionWS).z);
}
#endif

#if defined(HOSHADER_EYE_HO_OBJECT)
struct EyeHoObjectOutput
{
#if defined(_HO_OBJECT_BUFFER_MSAA)
    float sampleId : SV_Target0;
    #if defined(_HO_OBJECT_BUFFER_SELECTION)
    float4 selection : SV_Target1;
    #endif
#else
    float4 id0 : SV_Target0;
    float4 id1 : SV_Target1;
    float4 coverage : SV_Target2;
    #if defined(_HO_OBJECT_BUFFER_SELECTION)
    float4 selection : SV_Target3;
    #endif
#endif
};

EyeHoObjectOutput EyeHoObjectFragment(EyeDepthVaryings input)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    EyeClipSolidCoverage(input.uv);
    uint owner = EyeHoOwner();
    clip((float)owner - 0.5);
    EyeHoObjectOutput output = (EyeHoObjectOutput)0;
#if defined(_HO_OBJECT_BUFFER_MSAA)
    output.sampleId = HoBufferOwnerSampleEncode(owner);
#else
    output.id0.rg = EyeHoOwnerBytes(owner);
    output.coverage.r = 1.0;
#endif
    return output;
}
#endif

#if defined(HOSHADER_EYE_HO_SURFACE)
struct EyeHoSurfaceOutput
{
    float4 color : SV_Target0;
    float4 normal : SV_Target1;
    float4 material : SV_Target2;
    float4 reflection : SV_Target3;
    float4 classification : SV_Target4;
#if defined(HOSHADER_EYE_HO_UNIFIED)
    float4 emission : SV_Target5;
    float4 geometry : SV_Target6;
#else
    float4 owner : SV_Target5;
    float4 emission : SV_Target6;
#endif
};

EyeHoSurfaceOutput EyeHoSurfaceFragment(EyeVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    EyeClipSolidCoverage(input.uv);
    half facing = IS_FRONT_VFACE(face, 1.0h, -1.0h);
    half3 meshNormal = NormalizeNormalPerPixel(input.normalWS);
    half3 mappedNormal = EyeNormalWS(input, meshNormal);
    EyeHoSurfaceOutput output = (EyeHoSurfaceOutput)0;
    output.color = float4(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb, 1.0);
    output.normal = float4(HoBufferNormalOctEncode(mappedNormal * facing),
        HoBufferNormalOctEncode(meshNormal * facing));
    output.material = float4(1.0 - EyeSmoothness(input.rawUV), 0.0, 0.0, 1.0);
    output.reflection.r = 0.04;
#if defined(HOSHADER_EYE_HO_UNIFIED)
    // Preserve legacy UNorm reflectance and snapshot opaque depth before geometry overlays.
    output.reflection = float4(round(saturate(output.reflection.r) * 255.0) / 255.0, EyeHoOwnerBytes(EyeHoOwner()), input.positionCS.z);
    output.geometry = float4(HoBufferNormalRGBEncode(mappedNormal * facing), -TransformWorldToView(input.positionWS).z);
#else
    output.owner.rg = EyeHoOwnerBytes(EyeHoOwner());
#endif
    output.emission = float4(EyeEmission(input.rawUV,output.color.rgb),1.0);
    return output;
}
#endif

#if defined(HOSHADER_EYE_HO_CAPTURE)
// Exact layout of the Ho ObjectBuffer's 64-byte part and 16-byte group rows.
struct EyeHoPartRow
{
    uint partId;
    uint nameHash;
    uint tags;
    uint canonicalPartId;
    float thickness;
    float curvature;
    float transmittance;
    float roughness;
    float metallic;
    float reflectance;
    float planarReflectionStrength;
    uint materialClass;
    float4 displayColor;
};

struct EyeHoGroupRow
{
    uint rowBase;
    uint slotCount;
    uint tags;
    uint reserved;
};

StructuredBuffer<EyeHoPartRow> _HoObjectBufferEntries;
StructuredBuffer<EyeHoGroupRow> _HoObjectBufferGroups;
float _HoObjectBufferPartCount;

uint EyeHoPartTags(uint owner)
{
    uint groupId = owner >> 8u;
    uint slotId = owner & 0xFFu;
    uint count = (uint)max(_HoObjectBufferPartCount, 0.0);
    if (groupId == 0u || count == 0u)
        return 0u;

    EyeHoGroupRow group = _HoObjectBufferGroups[groupId];
    uint row = group.rowBase + slotId;
    if (slotId >= group.slotCount || row >= count)
        return 0u;
    return _HoObjectBufferEntries[row].tags;
}

struct EyeHoCaptureOutput
{
    half4 color : SV_Target0;
    half4 eyeData : SV_Target1;
};

EyeHoCaptureOutput EyeHoCaptureFragment(EyeVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    uint owner = EyeHoOwner();
    uint tags = EyeHoPartTags(owner);
    // Ho palette assigns Face to bit 1 and Eye to bit 3.
    bool capturesFace = abs(_HoCharacterCaptureMode - 1.0) < 0.5 && (tags & 2u) != 0u;
    bool capturesEye = abs(_HoCharacterCaptureMode - 2.0) < 0.5 && (tags & 8u) != 0u;
    clip(capturesFace || capturesEye ? 1.0 : -1.0);

    // Display coverage clips holes. Ho captures a separate optical opacity for the registered Eye region.
    EyeDisplayAlpha(input.uv, false);
    half alpha = capturesEye ? saturate(_HoCharacterCaptureOpacity) : 1.0h;
    half3 color = EyeShade(input, IS_FRONT_VFACE(face, 1.0h, -1.0h));
    float eyeDepth = -TransformWorldToView(input.positionWS).z;
    float group = (owner >> 8u) / 255.0;
    EyeHoCaptureOutput output;
    output.color = half4(color * alpha, alpha);
    output.eyeData = capturesEye ? half4(1.0, eyeDepth, group, 1.0) * alpha : 0.0h;
    return output;
}
#endif

#endif
