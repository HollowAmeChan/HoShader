#ifndef HOSHADER_ENDFIELD_CHARACTER_SPOT_SHADOW_FILTER_INCLUDED
#define HOSHADER_ENDFIELD_CHARACTER_SPOT_SHADOW_FILTER_INCLUDED

Texture2D<float> _EndfieldSpotDepthAtlas;
#ifndef UNIVERSAL_SHADOWS_INCLUDED
SamplerComparisonState sampler_LinearClampCompare;
#endif

// Original punctual 5x5 tent reconstruction: nine bilinear hardware
// comparisons. This is deliberately separate from role Gather16.
float EndfieldSpotCompare(float2 uv,float depth)
{
    return _EndfieldSpotDepthAtlas.SampleCmpLevelZero(sampler_LinearClampCompare,uv,depth);
}

float EndfieldCurrentSpotVisibility(float3 inputWorld,float3 normal,
    float4x4 worldToShadow,float4 positionBias,float4 atlasInfo,float4 biasFade,float4 tile)
{
    precise float3 world=inputWorld;
    precise float3 delta=world-positionBias.xyz;
    precise float inverseDistance=rsqrt(max(dot(delta,delta),1.1754943508222875e-38));
    world=mad(normal,biasFade.y*5.0,mad(-delta*inverseDistance,biasFade.x,world));
    precise float4 projected=mul(worldToShadow,float4(world,1));
    precise float3 shadow=projected.xyz/projected.w;
    if(any(shadow<=0)||any(shadow>=1)||isnan(shadow.z))return 1;
    precise float2 atlasUV=mad(shadow.xy,tile.zw-tile.xy,tile.xy);
    precise float2 center=floor(mad(atlasUV,atlasInfo.zw,.5));
    precise float2 f=mad(atlasUV,atlasInfo.zw,-center);
    precise float2 a=f+.5,b=f+1,inv=1-f,neg=min(f,0),pos=max(f,0);
    precise float2 A=inv*.1599999964237213;
    precise float2 B=(mad(-pos,pos,b)+1)*.1599999964237213;
    precise float2 C=(a*a)*.07999999821186066;
    precise float2 D=(mad(-neg,neg,inv)+1)*.1599999964237213;
    precise float2 w2=C+b*.1599999964237213;
    precise float2 w0=A+mad(a*a,.5,-f)*.1599999964237213;
    precise float2 w1=B+D;
    precise float2 o0=(A/w0-2.5)*atlasInfo.xy;
    precise float2 o1=(B/w1-.5)*atlasInfo.xy;
    precise float2 o2=(C/w2+1.5)*atlasInfo.xy;
    precise float2 baseUV=center*atlasInfo.xy;
    precise float s00=EndfieldSpotCompare(baseUV+float2(o0.x,o0.y),shadow.z);
    precise float s10=EndfieldSpotCompare(baseUV+float2(o1.x,o0.y),shadow.z);
    precise float s20=EndfieldSpotCompare(baseUV+float2(o2.x,o0.y),shadow.z);
    precise float s01=EndfieldSpotCompare(baseUV+float2(o0.x,o1.y),shadow.z);
    precise float s11=EndfieldSpotCompare(baseUV+float2(o1.x,o1.y),shadow.z);
    precise float s21=EndfieldSpotCompare(baseUV+float2(o2.x,o1.y),shadow.z);
    precise float s02=EndfieldSpotCompare(baseUV+float2(o0.x,o2.y),shadow.z);
    precise float s12=EndfieldSpotCompare(baseUV+float2(o1.x,o2.y),shadow.z);
    precise float s22=EndfieldSpotCompare(baseUV+float2(o2.x,o2.y),shadow.z);
    precise float firstSix=mad(w2.x*w1.y,s21,mad(w1.x*w1.y,s11,mad(w0.x*w1.y,s01,
        mad(w2.x*w0.y,s20,mad(w0.x*w0.y,s00,s10*(w1.x*w0.y))))));
    precise float filtered=mad(w2.x*w2.y,s22,mad(w1.x*w2.y,s12,mad(w0.x*w2.y,s02,firstSix)));
    precise float edge=min(min(shadow.y,1-shadow.y),min(shadow.x,1-shadow.x));
    precise float fade=saturate(min((biasFade.z-projected.w)*.25,edge)*20);
    precise float strength=min((fade*fade)*mad(fade,-2,3),biasFade.w);
    return mad(strength,filtered-1,1);
}

#endif
