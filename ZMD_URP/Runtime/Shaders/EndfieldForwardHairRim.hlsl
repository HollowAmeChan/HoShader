#ifndef HOSHADER_ENDFIELD_FORWARD_HAIR_RIM_INCLUDED
#define HOSHADER_ENDFIELD_FORWARD_HAIR_RIM_INCLUDED

// Hair01 PS3d2d6ee19fc7732f,125-130/1903-1904. Horizontal is in
// source world, not preview world or the animated head-bone frame.
float3 EndfieldForwardHairRimSourceRadial(float3 carrierWS,float3 paletteOriginWS,
    float3x3 worldToSource,float3x3 sourceToWorld)
{
    float3 delta=mul(worldToSource,carrierWS-paletteOriginWS);
    float3 radial=float3(delta.x,0.00006103515625,delta.z);
    radial*=rsqrt(dot(radial,radial));
    return mul(sourceToWorld,radial);
}

float EndfieldForwardHairRimEligibility(float3 sourceRadialWS,float3 lightDirectionWS)
{
    return saturate(dot(sourceRadialWS,lightDirectionWS)+1.0);
}

float EndfieldForwardHairRimDepthGate(float sampledRawDepth,float4 zBufferParams,
    float sourceFragmentW)
{
    float sampledDepth=rcp(mad(zBufferParams.z,sampledRawDepth,zBufferParams.w));
    float gap=saturate((sampledDepth-sourceFragmentW-0.10000000149011612)*10.0);
    return gap*gap*mad(-2.0,gap,3.0);
}
#endif
