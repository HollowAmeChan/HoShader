#ifndef HOSHADER_ENDFIELD_OUTLINE_FOG_RGB_NO_VOLUME_CANDIDATE_INCLUDED
#define HOSHADER_ENDFIELD_OUTLINE_FOG_RGB_NO_VOLUME_CANDIDATE_INCLUDED

// TESTS ONLY: Akekuri original Outline native523/ref453, PS1207..1226,
// 1315..1364 and1366..1381. One RGB transmission/scattering intermediate is
// shared by RGB and Overlay-alpha consumers; the alpha reduction is not RGB.
// Only the explicitly selected no-volume route is implemented. This is NOT
// the complete Overlay fog function and does not fetch/invent a 3D volume.
struct EndfieldOutlineFogRGBNoVolumeCandidate
{
    float3 transmissionRGB, scatteringRGB;
    float3 analyticTransmissionRGB, heightScatteringRGB;
    float heightTransmission, sourceDistance;
    float3 sourceTowardCamera;
};

float EndfieldOutlineFogHeightIntegralCandidate(float x)
{
    // Source1323..1328 /1334..1339: preserve the near-zero series branch.
    return abs(x)>asfloat(0x33800000u)
        ? (1.0-exp2(-x))/x
        : mad(-x,asfloat(0x3e75fdf0u),asfloat(0x3f317218u));
}

bool EndfieldOutlineFogRGBNoVolumeEvaluateCandidate(float4 fog[17],
    float3 sourceCameraRelativeCarrier, float3 sourceCamera,
    float3 sourceCameraBackward, float sourceOrthographic,
    float cp12w, bool sourceFogInputsResolved,
    out EndfieldOutlineFogRGBNoVolumeCandidate result)
{
    result=(EndfieldOutlineFogRGBNoVolumeCandidate)0;
    if(cp12w>=0.5)
    {
        result.transmissionRGB=1.0;
        result.analyticTransmissionRGB=1.0;
        result.heightTransmission=1.0;
        return true;
    }
    if(!sourceFogInputsResolved || fog[12].z>0.0) return false;

    // Actual source perspective/orthographic view producer. Inputs remain in
    // source world so tilted preview bases cannot change height/scattering.
    precise float3 rawView=mad(sourceOrthographic,
        sourceCameraBackward+sourceCameraRelativeCarrier,-sourceCameraRelativeCarrier);
    precise float viewLengthSquared=dot(rawView,rawView);
    precise float inverseLength=rsqrt(max(viewLengthSquared,asfloat(0x322bcc77u)));
    precise float3 view=rawView*inverseLength;
    precise float distance=viewLengthSquared*inverseLength;
    precise float sourceHeight=sourceCameraRelativeCarrier.y+sourceCamera.y;
    result.sourceDistance=distance;
    result.sourceTowardCamera=view;

    precise float analyticHeight=max(mad(sourceHeight,fog[3].w,fog[4].w),asfloat(0x3c23d70au));
    precise float analyticDepth=mad(sourceHeight,fog[3].w,fog[5].w);
    analyticDepth=exp2(analyticDepth*asfloat(0x3fb8aa3bu))
        *((1.0-exp2(analyticHeight*asfloat(0xbfb8aa3bu)))/analyticHeight);
    analyticDepth*= -max(mad(distance,fog[1].w,-fog[0].w),0.0);
    precise float3 analyticTransmission=exp2((analyticDepth*fog[2].xyz)*asfloat(0x3fb8aa3bu));
    result.analyticTransmissionRGB=analyticTransmission;
    precise float phaseCosine=dot(-view,fog[1].xyz);
    precise float mieDenominator=mad(fog[2].w,fog[2].w,1.0)-dot(phaseCosine.xx,fog[2].ww);

    precise float2 heightArgument=max(sourceCameraRelativeCarrier.yy*float2(fog[6].z,fog[9].x),-127.0);
    precise float firstDensity=exp2(-max((sourceCamera.y-fog[6].x)*fog[6].z,-127.0))*fog[6].y;
    precise float secondDensity=exp2(-max((sourceCamera.y-fog[9].z)*fog[9].x,-127.0))*fog[9].y;
    precise float density=mad(firstDensity,EndfieldOutlineFogHeightIntegralCandidate(heightArgument.x),
        secondDensity*EndfieldOutlineFogHeightIntegralCandidate(heightArgument.y));
    precise float2 distanceGate=saturate(mad(distance,float2(fog[7].w,fog[7].y),float2(fog[7].z,fog[7].x)));
    precise float heightTransmission=min(distanceGate.x+(distanceGate.y
        +max(min(exp2(-(distance*density)),1.0),fog[8].w)),1.0);
    result.heightTransmission=heightTransmission;
    precise float heightPhase=exp2(log2(saturate(dot(view,fog[10].xyz)))*fog[11].w);
    precise float3 forwardScattering=heightPhase*fog[11].xyz;
    precise float nearDistance=max(mad(viewLengthSquared,inverseLength,-fog[10].w),0.0);
    precise float distanceScattering=1.0-min(exp2(-(nearDistance*density)),1.0);
    forwardScattering*=distanceScattering;
    forwardScattering*=1.0-distanceGate.x;
    precise float3 heightScattering=mad(fog[8].xyz,1.0-heightTransmission,forwardScattering);
    result.heightScatteringRGB=heightScattering;

    result.transmissionRGB=heightTransmission*analyticTransmission;
    precise float rayleigh=mad(phaseCosine,phaseCosine,1.0)*asfloat(0x3d747645u);
    precise float3 scattering=mad(fog[3].xyz,rayleigh,fog[5].xyz);
    precise float mieNumerator=mad(-fog[2].w,fog[2].w,1.0);
    precise float phaseDenominator=max((mieDenominator*asfloat(0x41490fdbu))*sqrt(mieDenominator),asfloat(0x3a83126fu));
    scattering=saturate(mad(fog[4].xyz,mieNumerator/phaseDenominator,scattering));
    scattering*=255.0;
    scattering*=1.0-analyticTransmission;
    result.scatteringRGB=mad(scattering,heightTransmission,heightScattering);
    return true;
}

float3 EndfieldOutlineFogRGBApplyCandidate(float3 sourceExposedRGB,
    EndfieldOutlineFogRGBNoVolumeCandidate fog)
{
    // Original PS1381: leave separately resolved SurfaceType alpha unchanged.
    return mad(sourceExposedRGB,fog.transmissionRGB,fog.scatteringRGB);
}

float EndfieldOutlineFogOverlayAlphaFromTSCandidate(float opacity,
    EndfieldOutlineFogRGBNoVolumeCandidate fog)
{
    // Overlay's final scalar reduction, supplied to demonstrate the distinct
    // consumer of these SAME intermediates; never used by Outline RGB.
    return (1.0-saturate(dot(fog.scatteringRGB,asfloat(0x3eaaaaabu).xxx)))
        *dot(fog.transmissionRGB,asfloat(0x3eaaaaabu).xxx)*opacity;
}
#endif
