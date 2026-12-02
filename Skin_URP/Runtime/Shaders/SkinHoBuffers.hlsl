#ifndef HOSHADER_SKIN_HO_BUFFERS_INCLUDED
#define HOSHADER_SKIN_HO_BUFFERS_INCLUDED
#include "../../ShaderLibrary/HoPass/Encoding/HoBufferEncoding.hlsl"

#include "SkinInput.hlsl"

#if defined(HOSHADER_SKIN_HO_CAPTURE)
float _HoCharacterCaptureMode;
#include "SkinForward.hlsl"
#elif defined(HOSHADER_SKIN_HO_GEOMETRY) || defined(HOSHADER_SKIN_HO_SURFACE)
#include "SkinSurface.hlsl"
#endif

#if !defined(HOSHADER_SKIN_HO_GEOMETRY)
uint SkinHoRendererOwner()
{
    // The high bits address GeometryData. Ho ObjectBuffer owns the low 16 bits.
    return unity_RendererUserValue & 0xFFFFu;
}

float2 SkinHoOwnerBytes(uint owner)
{
    return HoSurfaceOwnerEncode(owner);
}
#endif

#if defined(HOSHADER_SKIN_HO_OBJECT) || defined(HOSHADER_SKIN_HO_SEMANTIC) || defined(HOSHADER_SKIN_HO_CORRELATED)
struct SkinHoIdentityAttributes
{
    float3 positionOS : POSITION;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct SkinHoIdentityVaryings
{
    float4 positionCS : SV_POSITION;
#if defined(HOSHADER_SKIN_HO_CORRELATED)
    sample float2 uv : TEXCOORD0;
#else
    float2 uv : TEXCOORD0;
#endif
    nointerpolation uint owner : TEXCOORD1;
    UNITY_VERTEX_OUTPUT_STEREO
};

SkinHoIdentityVaryings SkinHoIdentityVertex(SkinHoIdentityAttributes input)
{
    SkinHoIdentityVaryings output = (SkinHoIdentityVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    output.positionCS = TransformObjectToHClip(input.positionOS);
    output.uv = input.uv;
    output.owner = SkinHoRendererOwner();
    return output;
}
#endif

#if defined(HOSHADER_SKIN_HO_SEMANTIC) || defined(HOSHADER_SKIN_HO_CAPTURE)
// These layouts track HoObjectBufferPaletteData.cs: 64-byte part and 16-byte group rows.
struct SkinHoPartRow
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

struct SkinHoGroupRow
{
    uint rowBase;
    uint slotCount;
    uint tags;
    uint reserved;
};

StructuredBuffer<SkinHoPartRow> _HoObjectBufferEntries;
StructuredBuffer<SkinHoGroupRow> _HoObjectBufferGroups;
float _HoObjectBufferPartCount;

uint SkinHoPartTags(uint owner)
{
    uint groupId = owner >> 8u;
    uint slotId = owner & 0xFFu;
    uint partCount = (uint)max(_HoObjectBufferPartCount, 0.0);
    if (groupId == 0u || partCount == 0u)
        return 0u;

    SkinHoGroupRow group = _HoObjectBufferGroups[groupId];
    uint row = group.rowBase + slotId;
    if (slotId >= group.slotCount || row >= partCount)
        return 0u;

    return _HoObjectBufferEntries[row].tags;
}
#endif

#if defined(HOSHADER_SKIN_HO_GEOMETRY)
float4 SkinHoGeometryFragment(SkinVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target0
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    SkinClipCoverage(input.uv);
    half3 normalWS = SkinNormalWS(input, NormalizeNormalPerPixel(input.normalWS)) * IS_FRONT_VFACE(face, 1.0h, -1.0h);
    // View-space Z gives the eye depth for perspective and orthographic cameras.
    float eyeDepth = -TransformWorldToView(input.positionWS).z;
    return float4(HoBufferNormalRGBEncode(normalWS), eyeDepth);
}
#endif

#if defined(HOSHADER_SKIN_HO_OBJECT)
// Ho chooses one of these signatures to match the camera's actual attachments.
struct SkinHoObjectOutput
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

SkinHoObjectOutput SkinHoObjectFragment(SkinHoIdentityVaryings input)
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    SkinClipCoverage(input.uv);
    // Owner zero must leave the identity buffer and its depth untouched.
    clip((float)input.owner - 0.5);
    SkinHoObjectOutput output = (SkinHoObjectOutput)0;
#if defined(_HO_OBJECT_BUFFER_MSAA)
    output.sampleId = HoBufferOwnerSampleEncode(input.owner);
#else
    output.id0.rg = SkinHoOwnerBytes(input.owner);
    output.coverage.r = 1.0;
#endif
    return output;
}
#endif

#if defined(HOSHADER_SKIN_HO_SURFACE) || defined(HOSHADER_SKIN_HO_SEMANTIC)
float SkinHoEncodeByte(float value)
{
    return HoBufferByteEncode(value);
}
#endif

#if defined(HOSHADER_SKIN_HO_SURFACE)
struct SkinHoSurfaceOutput
{
    float4 color : SV_Target0;
    float4 normal : SV_Target1;
    float4 material : SV_Target2;
    float4 reflection : SV_Target3;
    float4 classification : SV_Target4;
#if defined(HOSHADER_SKIN_HO_UNIFIED)
    float4 emission : SV_Target5;
    float4 geometry : SV_Target6;
#else
    float4 owner : SV_Target5;
    float4 emission : SV_Target6;
#endif
};

SkinHoSurfaceOutput SkinHoSurfaceFragment(SkinVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    SkinSurface surface = SkinEvaluateSurface(input, IS_FRONT_VFACE(face, 1.0h, -1.0h));
    float2 mappedNormal = HoBufferNormalOctEncode(surface.normalWS);
    float2 meshNormal = HoBufferNormalOctEncode(surface.geometricNormalWS);

    // Ho's thickness field is a dimensionless thinness weight. Zero keeps SSS off.
    float thickness = 0.0;
    if (_HoSurfaceThickness > 0.0 && _HoSSSThicknessScale > 0.0)
    {
        float map = SAMPLE_TEXTURE2D(_SSSThicknessMap, sampler_SSSThicknessMap, input.uv).r;
        thickness = saturate(_HoSurfaceThickness * map * _HoSSSThicknessScale);
    }

    SkinHoSurfaceOutput output;
    output.color = float4(surface.albedo, 1.0);
    output.normal = float4(mappedNormal, meshNormal);
    output.material = float4(1.0 - saturate(surface.smoothness), 0.0, thickness, 1.0);
    output.reflection = float4(saturate(surface.reflectance), 0.0, 0.0, 0.0);
    output.classification = float4(SkinHoEncodeByte(_HoSSSProfileId),
        saturate(abs(_HoSurfaceCurvature)), saturate(_HoSurfaceTransmittanceHint),
        SkinHoEncodeByte(_HoSurfaceMaterialClassId));
#if defined(HOSHADER_SKIN_HO_UNIFIED)
    // Preserve legacy UNorm reflectance and snapshot opaque depth before geometry overlays.
    output.reflection = float4(round(saturate(output.reflection.r) * 255.0) / 255.0, SkinHoOwnerBytes(SkinHoRendererOwner()), input.positionCS.z);
    output.geometry = float4(HoBufferNormalRGBEncode(surface.normalWS), -TransformWorldToView(input.positionWS).z);
#else
    output.owner = float4(SkinHoOwnerBytes(SkinHoRendererOwner()), 0.0, 0.0);
#endif
    // Alpha identifies a surface writer, including a renderer with owner zero.
    output.emission = float4(surface.emission, 1.0);
    return output;
}
#endif

#if defined(HOSHADER_SKIN_HO_SEMANTIC) || defined(HOSHADER_SKIN_HO_CORRELATED)
float SkinHoSemanticWeight(float2 uv)
{
    return saturate(_HoSemanticWeight) * saturate(SAMPLE_TEXTURE2D(_HoSemanticMask, sampler_HoSemanticMask, uv).r);
}
#endif

#if defined(HOSHADER_SKIN_HO_CORRELATED)
float4 SkinHoCorrelatedFragment(SkinHoIdentityVaryings input, uint sampleIndex : SV_SampleIndex) : SV_Target0
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip((float)input.owner - 0.5);
    float2 uv = EvaluateAttributeAtSample(input.uv, sampleIndex);
    SkinClipCoverage(uv);
    // The reduction pass correlates owner high/low, weight and write flag with OB coverage.
    return float4(SkinHoOwnerBytes(input.owner), SkinHoSemanticWeight(uv), 1.0);
}
#endif

#if defined(HOSHADER_SKIN_HO_SEMANTIC)
float4 _HoSemanticLaneIds0;
float4 _HoSemanticLaneIds1;
float4 _HoSemanticLaneTagMasks0;
float4 _HoSemanticLaneTagMasks1;

float2 SkinHoSemanticLane(float semanticId, float tagMask, uint partTags, float weight)
{
    return HoBufferSemanticLaneEncode(semanticId,tagMask,partTags,weight);
}

float4 SkinHoSemanticPair(float2 semanticIds, float2 tagMasks, uint partTags, float weight)
{
    return HoBufferSemanticPairEncode(semanticIds,tagMasks,partTags,weight);
}

struct SkinHoSemanticOutput
{
    float4 owner : SV_Target0;
    float4 lanes01 : SV_Target1;
    float4 lanes23 : SV_Target2;
    float4 lanes45 : SV_Target3;
    float4 lanes67 : SV_Target4;
};

SkinHoSemanticOutput SkinHoSemanticFragment(SkinHoIdentityVaryings input)
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    SkinClipCoverage(input.uv);
    // Unregistered geometry must leave semantic depth untouched, matching ObjectBuffer.
    clip((float)input.owner - 0.5);
    uint tags = SkinHoPartTags(input.owner);
    float weight = tags != 0u ? SkinHoSemanticWeight(input.uv) : 0.0;
    SkinHoSemanticOutput output;
    output.owner = float4(SkinHoOwnerBytes(input.owner), 0.0, 0.0);
    output.lanes01 = SkinHoSemanticPair(_HoSemanticLaneIds0.xy, _HoSemanticLaneTagMasks0.xy, tags, weight);
    output.lanes23 = SkinHoSemanticPair(_HoSemanticLaneIds0.zw, _HoSemanticLaneTagMasks0.zw, tags, weight);
    output.lanes45 = SkinHoSemanticPair(_HoSemanticLaneIds1.xy, _HoSemanticLaneTagMasks1.xy, tags, weight);
    output.lanes67 = SkinHoSemanticPair(_HoSemanticLaneIds1.zw, _HoSemanticLaneTagMasks1.zw, tags, weight);
    return output;
}
#endif

#if defined(HOSHADER_SKIN_HO_CAPTURE)

struct SkinHoCaptureOutput
{
    half4 color : SV_Target0;
    half4 eyeData : SV_Target1;
};

SkinHoCaptureOutput SkinHoCaptureFragment(SkinVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    // HoObjectBufferPalette.hlsl assigns Face to bit 1.
    bool isFace = (SkinHoPartTags(SkinHoRendererOwner()) & 2u) != 0u;
    clip(isFace && abs(_HoCharacterCaptureMode - 1.0) < 0.5 ? 1.0 : -1.0);

    SkinHoCaptureOutput output;
    output.color = half4(SkinForwardFragment(input, face).rgb, 1.0h);
    output.eyeData = 0.0h;
    return output;
}
#endif

#endif
