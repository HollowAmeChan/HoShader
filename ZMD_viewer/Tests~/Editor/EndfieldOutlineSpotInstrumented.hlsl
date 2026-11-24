// Generated observer of Runtime EndfieldOutlineSpot.hlsl; no arithmetic edit.
// RuntimeSHA256:c44b5da6eeeab99bbb91a3ffa976ed491bb94ac1b09b5c1a221729010dc05be0
#ifndef HOSHADER_ENDFIELD_OUTLINE_SPOT_INCLUDED
#define HOSHADER_ENDFIELD_OUTLINE_SPOT_INCLUDED

// Original direct-depth source kernel. Ake Hair Outline native523/ref453, PS A89F16C2...ECD048D5.
// Spot-only source path. Does not change the previously accepted Fur/Forward
// helper, resolve a point/cube shadow index, or sample screen visibility.
Texture2D<float> _EndfieldOutlineSpotDepthAtlas;
#ifndef UNIVERSAL_SHADOWS_INCLUDED
SamplerComparisonState sampler_LinearClampCompare;
#endif
float4 _EndfieldOutlineSpotAtlasInfo; // exact original ShadowData64, never reconstructed
float4x4 _EndfieldOutlineSpotWorldToShadow[32]; // RECEIVER projection, not caster GPU VP
float4 _EndfieldOutlineSpotPositionBias[32];
float4 _EndfieldOutlineSpotBiasFade[32];
float4 _EndfieldOutlineSpotTileMinMax[32];
float4 _EndfieldOutlineSpotSliceMetadata[32]; // x=present, y=source NPR enum

float EndfieldOutlineSpotCompare(float2 uv,float depth)
{
    uint probeIndex=_ProbeSpotCursor++;
    if(probeIndex<9u)_ProbeSpotTaps[probeIndex]=float4(uv,depth,1);
    return _EndfieldOutlineSpotDepthAtlas.SampleCmpLevelZero(sampler_LinearClampCompare,uv,depth);
}

// Original ASM993..996: preserve Y mul, X mad, Z mad, translation add.
float4 EndfieldOutlineSpotProject(float3 world,float4x4 receiver)
{
    precise float4 projected=world.y*float4(receiver[0][1],receiver[1][1],receiver[2][1],receiver[3][1]);
    projected=mad(world.x,float4(receiver[0][0],receiver[1][0],receiver[2][0],receiver[3][0]),projected);
    projected=mad(world.z,float4(receiver[0][2],receiver[1][2],receiver[2][2],receiver[3][2]),projected);
    return projected+float4(receiver[0][3],receiver[1][3],receiver[2][3],receiver[3][3]);
}

float EndfieldOutlineSpotKernel(float3 carrierWS,float3 psNormalizedGeometricNormal,
    float4x4 receiver,float4 positionBias,float4 atlasInfo,float4 biasFade,float4 tileMinMax)
{
    // PS normal is normalized ONCE by the upstream Outline PS after interpolation.
    // No normalize/SafeNormalize, face factor, bump or smooth/raster normal here.
    precise float3 delta=carrierWS-positionBias.xyz;
    precise float inverseDistance=rsqrt(max(dot(delta,delta),asfloat(0x00800000u)));
    precise float3 biased=mad(-delta*inverseDistance,biasFade.x,carrierWS);
    biased=mad(psNormalizedGeometricNormal,biasFade.y*5.0,biased);
    precise float4 projected=EndfieldOutlineSpotProject(biased,receiver);
    precise float3 shadow=projected.xyz/projected.w;
    // Source samples then masks this invalid domain. Returning its final1
    // avoids undefined sampler coordinates; it is not a missing-input fallback.
    if(any(shadow<=0)||any(shadow>=1)||isnan(shadow.z))return 1;
    precise float2 uv=mad(shadow.xy,tileMinMax.zw-tileMinMax.xy,tileMinMax.xy);
    precise float2 center=floor(mad(uv,atlasInfo.zw,.5));
    precise float2 fraction=mad(uv,atlasInfo.zw,-center);
    precise float2 a=fraction+.5,b=fraction+1,inv=1-fraction;
    precise float2 neg=min(fraction,0),pos=max(fraction,0);
    precise float2 A=inv*asfloat(0x3e23d70au);
    precise float2 B=(mad(-pos,pos,b)+1)*asfloat(0x3e23d70au);
    precise float2 C=(a*a)*asfloat(0x3da3d70au);
    precise float2 D=(mad(-neg,neg,inv)+1)*asfloat(0x3e23d70au);
    precise float2 w2=C+b*asfloat(0x3e23d70au);
    precise float2 w0=A+mad(a*a,.5,-fraction)*asfloat(0x3e23d70au);
    precise float2 w1=B+D;
    precise float2 o0=(A/w0-2.5)*atlasInfo.xy;
    precise float2 o1=(B/w1-.5)*atlasInfo.xy;
    precise float2 o2=(C/w2+1.5)*atlasInfo.xy;
    // Original ASM1049..1084 uses one MAD per tap coordinate.
    // Keep this separate from the older baseUV=center*reciprocal; baseUV+offset path.
    precise float s00=EndfieldOutlineSpotCompare(mad(center,atlasInfo.xy,float2(o0.x,o0.y)),shadow.z);
    precise float s10=EndfieldOutlineSpotCompare(mad(center,atlasInfo.xy,float2(o1.x,o0.y)),shadow.z);
    precise float s20=EndfieldOutlineSpotCompare(mad(center,atlasInfo.xy,float2(o2.x,o0.y)),shadow.z);
    precise float s01=EndfieldOutlineSpotCompare(mad(center,atlasInfo.xy,float2(o0.x,o1.y)),shadow.z);
    precise float s11=EndfieldOutlineSpotCompare(mad(center,atlasInfo.xy,float2(o1.x,o1.y)),shadow.z);
    precise float s21=EndfieldOutlineSpotCompare(mad(center,atlasInfo.xy,float2(o2.x,o1.y)),shadow.z);
    precise float s02=EndfieldOutlineSpotCompare(mad(center,atlasInfo.xy,float2(o0.x,o2.y)),shadow.z);
    precise float s12=EndfieldOutlineSpotCompare(mad(center,atlasInfo.xy,float2(o1.x,o2.y)),shadow.z);
    precise float s22=EndfieldOutlineSpotCompare(mad(center,atlasInfo.xy,float2(o2.x,o2.y)),shadow.z);
    precise float firstSix=mad(w2.x*w1.y,s21,mad(w1.x*w1.y,s11,mad(w0.x*w1.y,s01,
        mad(w2.x*w0.y,s20,mad(w0.x*w0.y,s00,s10*(w1.x*w0.y))))));
    precise float filtered=mad(w2.x*w2.y,s22,mad(w1.x*w2.y,s12,mad(w0.x*w2.y,s02,firstSix)));
    _ProbeSpotFiltered=filtered;
    precise float edge=min(min(shadow.y,1-shadow.y),min(shadow.x,1-shadow.x));
    precise float fade=saturate(min((biasFade.z-projected.w)*.25,edge)*20);
    precise float strength=min((fade*fade)*mad(fade,-2,3),biasFade.w);
    _ProbeSpotStrength=strength;
    // This is Spot's own fade/strength. Do not apply Role/Main directional strength here.
    return mad(strength,filtered-1,1);
}

// Call only for the source's valid inline Spot shadow-record branch.
// requestShadow=false means NO QUERY and returns false/unresolved, not white.
// For NPR1/3 without a valid source record the caller must instead use source
// saturate(dot(paletteRadial,lightDirection)+1) eligibility. Default0/Spec2/Fog4
// have their separately recovered source behavior; do not reinterpret them here.
bool EndfieldOutlineTryRequestedSpot(bool requestShadow,uint stableSlice,
    float3 carrierWS,bool hasSourceCarrier,float3 psNormalizedGeometricNormal,bool hasSourceNormalizedNormal,
    out float visibility)
{
    visibility=0;
    if(!requestShadow||!hasSourceCarrier||!hasSourceNormalizedNormal||_EndfieldOutlineShadowState.x<.5
        ||stableSlice>=32u||_EndfieldOutlineSpotSliceMetadata[stableSlice].x!=1)return false;
    uint policy=(uint)_EndfieldOutlineShadowState.z;
    if(policy==2u){visibility=1;return true;} // explicit no-cast with preserved source identity
    if(policy!=1u)return false; // unavailable is not a white fallback
    visibility=EndfieldOutlineSpotKernel(carrierWS,psNormalizedGeometricNormal,
        _EndfieldOutlineSpotWorldToShadow[stableSlice],_EndfieldOutlineSpotPositionBias[stableSlice],
        _EndfieldOutlineSpotAtlasInfo,_EndfieldOutlineSpotBiasFade[stableSlice],_EndfieldOutlineSpotTileMinMax[stableSlice]);
    return true;
}
bool EndfieldOutlineSpotVisibility(float stableSlice,uint nprType,float packedLightType,
    float3 carrierWS,float3 psNormalizedGeometricNormal,out float visibility)
{
    visibility=0.0;
    if(stableSlice<0.0||stableSlice>=32.0||stableSlice!=floor(stableSlice)
        ||packedLightType!=0.0||(nprType!=1u&&nprType!=3u))return false;
    uint slice=(uint)stableSlice;
    if(_EndfieldOutlineSpotSliceMetadata[slice].y!=(float)nprType)return false;
    return EndfieldOutlineTryRequestedSpot(true,slice,carrierWS,true,
        psNormalizedGeometricNormal,true,visibility);
}
#endif
