#ifndef HOSHADER_ENDFIELD_OUTLINE_ROLE4_INCLUDED
#define HOSHADER_ENDFIELD_OUTLINE_ROLE4_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

// Source four-comparison kernel for Ake transparent Outline PS5c9fcb65273d35f5/native523/ref453.
// Scoped Outline inputs; no Fur9 or opaque Gather16 alias.
Texture2D<float> _EndfieldOutlineRoleDepthAtlas;
float4x4 _EndfieldOutlineRoleWorldToShadow;
float4 _EndfieldOutlineRoleLightRay, _EndfieldOutlineRoleBias;
float4 _EndfieldOutlineRoleAtlasInfo, _EndfieldOutlineRoleTileOffsetSize;
float4 _EndfieldOutlineShadowState, _EndfieldOutlineShadowOwner;
float _EndfieldOutlineRoleStrength;

float4 EndfieldOutlineRole4Coordinates(float3 carrierAbsWS, float3 sourceNormalizedBiasNormalWS)
{
    // sourceNormalizedBiasNormalWS is PS87..89 normalize(v3.xyz), exactly once;
    // smooth VS raster normal and palette radial light normal are different.
    // The ray is raw cb5[role+203].xyz: do not substitute a normalized role ray.
    precise float grazing=1.0-min(max(dot(sourceNormalizedBiasNormalWS,_EndfieldOutlineRoleLightRay.xyz),0.0),asfloat(0x3f666666u));
    precise float2 bias=grazing*_EndfieldOutlineRoleBias.xy;
    precise float3 world=mad(-_EndfieldOutlineRoleLightRay.xyz,bias.x,carrierAbsWS);
    world=mad(sourceNormalizedBiasNormalWS,bias.y,world);
    precise float3 shadow=world.y*float3(_EndfieldOutlineRoleWorldToShadow[0][1],_EndfieldOutlineRoleWorldToShadow[1][1],_EndfieldOutlineRoleWorldToShadow[2][1]);
    shadow=mad(world.x,float3(_EndfieldOutlineRoleWorldToShadow[0][0],_EndfieldOutlineRoleWorldToShadow[1][0],_EndfieldOutlineRoleWorldToShadow[2][0]),shadow);
    shadow=mad(world.z,float3(_EndfieldOutlineRoleWorldToShadow[0][2],_EndfieldOutlineRoleWorldToShadow[1][2],_EndfieldOutlineRoleWorldToShadow[2][2]),shadow);
    shadow+=float3(_EndfieldOutlineRoleWorldToShadow[0][3],_EndfieldOutlineRoleWorldToShadow[1][3],_EndfieldOutlineRoleWorldToShadow[2][3]);
    // Preserve raw XYZ and clamped compare depth as separate cutpoints.
    return float4(shadow,max(shadow.z,asfloat(0x3c23d70au)));
}

float EndfieldOutlineRole4Compare(float2 uv,float depth)
{
    return _EndfieldOutlineRoleDepthAtlas.SampleCmpLevelZero(sampler_LinearClampCompare,uv,depth);
}

float EndfieldOutlineRole4Raw(float3 carrierAbsWS,float3 sourceNormalizedBiasNormalWS)
{
    if(_EndfieldOutlineShadowState.y==2.0)return 1.0;
    float4 shadow=EndfieldOutlineRole4Coordinates(carrierAbsWS,sourceNormalizedBiasNormalWS);
    if(any(shadow.xy<=0.0)||any(shadow.xy>=1.0)||shadow.w>=1.0)return 1.0;
    precise float2 uv=mad(shadow.xy,_EndfieldOutlineRoleTileOffsetSize.zw,_EndfieldOutlineRoleTileOffsetSize.xy);
    precise float k=asfloat(0x3f34fdf4u);
    precise float2 left=mad(_EndfieldOutlineRoleAtlasInfo.xy,float2(-k,0),uv);
    precise float2 right=mad(_EndfieldOutlineRoleAtlasInfo.xy,float2(k,0),uv);
    precise float visibility=EndfieldOutlineRole4Compare(left,shadow.w)+EndfieldOutlineRole4Compare(right,shadow.w);
    precise float2 lower=mad(_EndfieldOutlineRoleAtlasInfo.xy,float2(0,-k),uv);
    precise float2 upper=mad(_EndfieldOutlineRoleAtlasInfo.xy,float2(0,k),uv);
    visibility+=EndfieldOutlineRole4Compare(lower,shadow.w);
    visibility+=EndfieldOutlineRole4Compare(upper,shadow.w);
    return visibility*.25;
}

// Standalone fixture helper only. The real Outline Main caller owns613/614
// and must not apply this again to an already strengthened RoleG.
float EndfieldOutlineRole4Strengthened(float raw)
{
    precise float delta=raw-1.0;
    return mad(_EndfieldOutlineRoleStrength,delta,1.0);
}
#endif
