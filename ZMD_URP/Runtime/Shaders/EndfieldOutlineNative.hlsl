#ifndef HOSHADER_ENDFIELD_OUTLINE_NATIVE_INCLUDED
#define HOSHADER_ENDFIELD_OUTLINE_NATIVE_INCLUDED
#include "EndfieldOutlineGeometry.hlsl"
#include "EndfieldOutlineLighting.hlsl"
#include "EndfieldOutlineRole4.hlsl"
#include "EndfieldOutlineSpot.hlsl"
#include "EndfieldShadowLut.hlsl"
#include "EndfieldOutlineFog.hlsl"

// The dedicated LateHair pass is the only consumer. These values are owned
// by the same camera's recorded raster pass, and cleared after this draw.
float4 _EndfieldOutlineCameraState, _EndfieldOutlineCameraProjection;
float4 _EndfieldOutlineCameraScreen, _EndfieldOutlineCameraRasterJitterUV;
float4x4 _EndfieldOutlineCameraNoJitterVP;

EndfieldCharacterParams EndfieldOutlineBoundCP()
{
    EndfieldCharacterParams cp;
    cp.cp0=_EndfieldCharacterParams0;cp.cp1=_EndfieldCharacterParams1;
    cp.cp2=_EndfieldCharacterParams2;cp.cp3=_EndfieldCharacterParams3;
    cp.cp4=_EndfieldCharacterParams4;cp.cp5=_EndfieldCharacterParams5;
    cp.cp6=_EndfieldCharacterParams6;cp.cp7=_EndfieldCharacterParams7;
    cp.cp8=_EndfieldCharacterParams8;cp.cp9=_EndfieldCharacterParams9;
    cp.cp10=_EndfieldCharacterParams10;cp.cp11=_EndfieldCharacterParams11;
    cp.cp12=_EndfieldCharacterParams12;cp.cp13=_EndfieldCharacterParams13;
    cp.cp14=_EndfieldCharacterParams14;cp.cp15=_EndfieldCharacterParams15;
    cp.cp16=_EndfieldCharacterParams16;
    return cp;
}

EndfieldIlluminationScene EndfieldOutlineBoundScene()
{
    EndfieldIlluminationScene scene;
    scene.directionalDirection=_EndfieldSceneDirectionalDirection.xyz;
    scene.directionalColor=_EndfieldSceneDirectionalColor;
    scene.directionalCustomData1=_EndfieldSceneDirectionalCustomData1;
    scene.directionalCustomData2=_EndfieldSceneDirectionalCustomData2;
    scene.environmentGlobalParams0=_EndfieldSceneEnvironment0;
    scene.exposureWithMiscParams=_EndfieldSceneExposure;
    scene.directionalShadowStrength=_EndfieldSceneDirectionalShadowStrength;
    return scene;
}

bool EndfieldOutlineNativeInputsReady()
{
    // Only the audited transparent Akekuri CustomTint program is installed.
    // Opaque GBuffer normals, AutoIV, material color adjustment and temporal
    // camera inputs require their separate source producers.
    return _EndfieldOutlineCameraState.x==1.0 && _EndfieldOutlineFogState.x==1.0
        && _EndfieldOutlineShadowState.x==1.0
        && (_EndfieldOutlineShadowState.y==1.0 || _EndfieldOutlineShadowState.y==2.0)
        && (_EndfieldOutlineShadowState.z==1.0 || _EndfieldOutlineShadowState.z==2.0)
        && _NativeIllumination>.5 && _EndfieldIlluminationState.x>.5
        && _EndfieldIlluminationState.y>=1.5 && _EndfieldIlluminationState.z>.5
        && _MaterialType==3.0 && _Surface==1.0
        && _EndfieldCharacterParams1.y>=.5 && !any(_EndfieldCharacterParams8.rgb!=0.0)
        && _EnableVFXColorAdjustment==0.0 && _EndfieldForcedSceneShadow.x>.5
        && _EndfieldPunctualState.x>.5 && _EndfieldPunctualState.y>=0.0
        && _EndfieldPunctualState.y<=ENDFIELD_MAX_PUNCTUAL_LIGHTS;
}

float4 EndfieldOutlineNativePosition(float3 carrierWS, float3 normalWS,
    float4 tangentWS, float2 smoothNormalTS, float2 sharedUV)
{
    float yScale=_EndfieldOutlineCameraState.z;
    float4x4 canonicalVP=_EndfieldOutlineCameraNoJitterVP;
    canonicalVP[1]*=yScale;
    float4 carrier=mul(canonicalVP,float4(carrierWS,1));
    float3 rasterNormal=EndfieldOutlineNativeRasterNormal(normalWS,tangentWS,
        smoothNormalTS,_OutlineAverageNormal);
    float2 mask=1.0;
    if(_OutlineMaskEnable>.5)
        mask=SAMPLE_TEXTURE2D_LOD(_OutlineMask,sampler_LinearRepeat,sharedUV,0).rg;
    float2 jitter=_EndfieldOutlineCameraRasterJitterUV.xy*float2(1,yScale);
    EndfieldOutlineGeometryResult geometry=EndfieldOutlineNativeGeometry(carrier,
        carrier.xyw,rasterNormal,(float3x3)canonicalVP,
        _EndfieldOutlineCameraProjection.x*yScale,_EndfieldOutlineCameraProjection.yz,
        _EndfieldOutlineCameraScreen,_EndfieldOutlineCameraProjection.w,
        _EndfieldOutlineCameraState.y,jitter,mask,_OutlineWidth,_OutlineOffsetZ);
    geometry.positionCS.y*=yScale;
    return geometry.positionCS;
}

bool EndfieldOutlineNativeFrame(float3 carrierWS,float3 rawVSNormalWS,
    float4 carrierMainClip,float4 rasterPosition,out EndfieldOutlineAkeFrame frame)
{
    frame=(EndfieldOutlineAkeFrame)0;
    float3 sourceCarrier=mul(_EndfieldOverlayWorldToSource,float4(carrierWS,1)).xyz;
    float3 sourceOrigin=mul(_EndfieldOverlayWorldToSource,float4(_EndfieldIlluminationPaletteOrigin.xyz,1)).xyz;
    float3 sourceRadial=EndfieldOutlineAkeSourceRadial(sourceCarrier,sourceOrigin);
    float3x3 sourceToPreview=transpose((float3x3)_EndfieldOverlayWorldToSource);
    frame.carrierWS=carrierWS;
    frame.carrierMainClip=carrierMainClip;
    frame.paletteRadialWS=mul(sourceToPreview,sourceRadial);
    frame.rawInterpolatedVSNormalWS=rawVSNormalWS;
    frame.cameraBackwardWS=mul(sourceToPreview,_EndfieldOverlaySourceCameraBackward.xyz);
    float3 sourceView=_EndfieldOutlineCameraState.y==0.0
        ? _EndfieldOverlaySourceCamera.xyz-sourceCarrier : _EndfieldOverlaySourceCameraBackward.xyz;
    frame.viewWS=mul(sourceToPreview,sourceView*rsqrt(max(dot(sourceView,sourceView),asfloat(0x322bcc77u))));
    frame.expandedRasterPixel=uint2(rasterPosition.xy);
    frame.expandedRasterUV=rasterPosition.xy*_EndfieldOutlineCameraScreen.zw;
    frame.fragmentLinearEyeDepth=rcp(rasterPosition.w);
    frame.hasSourceCarrier=all(isfinite(carrierWS))&&all(isfinite(carrierMainClip));
    frame.hasSourcePaletteRadial=all(isfinite(frame.paletteRadialWS));
    frame.hasSourceRawInterpolatedVSNormal=all(isfinite(rawVSNormalWS));
    frame.hasSourceView=all(isfinite(frame.viewWS))&&all(isfinite(frame.cameraBackwardWS));
    return EndfieldOutlineAkeNormalizeBiasNormal(frame)&&frame.hasSourceCarrier
        &&frame.hasSourcePaletteRadial&&frame.hasSourceView;
}

bool EndfieldOutlineNativePunctual(EndfieldOutlineAkeFrame frame,
    EndfieldCharacterParams cp,EndfieldOutlineAkeMain main,inout float3 color)
{
    UNITY_LOOP for(uint index=0u;index<(uint)_EndfieldPunctualState.y;++index)
    {
        uint offset=index*8u;
        float4 metadata=_EndfieldPunctualMetadata[index];
        uint nprType=(uint)metadata.z;
        EndfieldPunctualPackedLight packed;
        packed.record0=_EndfieldPunctualRecords[offset];
        packed.record1=_EndfieldPunctualRecords[offset+1u];
        packed.record2=_EndfieldPunctualRecords[offset+2u];
        packed.record3=_EndfieldPunctualRecords[offset+3u];
        packed.record3.w=asfloat(nprType);
        packed.record4=_EndfieldPunctualRecords[offset+4u];
        packed.record5=_EndfieldPunctualRecords[offset+5u];
        packed.record6=_EndfieldPunctualRecords[offset+6u];
        packed.record7=_EndfieldPunctualRecords[offset+7u];
        if(nprType>4u||packed.record7.w!=0.0)return false;
        EndfieldPunctualGeometry geometry=EndfieldResolvePunctualGeometry(packed,frame.carrierWS,cp.cp12.z,1.0);
        if(EndfieldPunctualActiveAttenuation(geometry.attenuation)==0.0)continue;
        EndfieldPunctualLight light;
        light.direction=geometry.direction;light.color=packed.record0.rgb;
        light.attenuation=geometry.attenuation;light.shadow=1.0;
        light.specularMultiplier=packed.record7.z;light.npr=packed.record4;
        float eligibility=EndfieldOutlineAkeUnshadowedEligibility(frame,light.direction);
        if((nprType==1u||nprType==3u)&&metadata.x>.5)
        {
            if(!EndfieldOutlineSpotVisibility(metadata.y,nprType,packed.record0.w,
                frame.carrierWS,frame.sourceNormalizedBiasNormalWS,eligibility))return false;
        }
        if(!EndfieldOutlineAkeApplyPunctual(light,nprType,frame,main,eligibility,true,color))return false;
    }
    return all(isfinite(color));
}

float4 EndfieldOutlineNativeFragment(float3 carrierWS,float3 rawVSNormalWS,
    float4 carrierMainClip,float2 uv,float4 rasterPosition)
{
    clip(EndfieldOutlineNativeInputsReady()?1.0:-1.0);
    EndfieldOutlineAkeFrame frame;
    clip(EndfieldOutlineNativeFrame(carrierWS,rawVSNormalWS,carrierMainClip,rasterPosition,frame)?1.0:-1.0);
    EndfieldCharacterParams cp=EndfieldOutlineBoundCP();
    EndfieldIlluminationScene scene=EndfieldOutlineBoundScene();
    float4 baseSample=ENDFIELD_SAMPLE_NATIVE_TEXTURE2D(_BaseMap,sampler_LinearRepeat,uv);
    float4 prelight=EndfieldOutlinePrelight(baseSample,_BaseColor,_OutlineColorBrightness,
        _OutlineColorSaturation,_OutlineTintEnable,_OutlineTintColor);
    float2 rampUV=EndfieldOutlineAkeRampQuery(frame,cp,scene);
    // Native523 PS648 uses SampleLevel(0), independent of surface mip bias.
    float4 ramp=SAMPLE_TEXTURE2D_LOD(_DiffRampMap,sampler_LinearClamp,rampUV,0);
    float3 lut=EndfieldClothShadowLookup(prelight.rgb);
    EndfieldOutlineAkeVisibility visibility;
    visibility.rawGeometryRole4=EndfieldOutlineRole4Raw(carrierWS,frame.sourceNormalizedBiasNormalWS);
    visibility.rawSceneVisibility=_EndfieldForcedSceneShadow.y;
    visibility.hasGeometryRole4=true;visibility.hasSourceSceneVisibility=true;
    EndfieldIlluminationEnvironment unusedAutoIV=(EndfieldIlluminationEnvironment)0;
    EndfieldOutlineAkeMain main;
    clip(EndfieldOutlineAkeEvaluateMain(frame,cp,scene,unusedAutoIV,false,visibility,
        prelight,ramp,lut,_NativeAlphaPremultiply,main)?1.0:-1.0);
    float3 color=main.composedMain;
    clip(EndfieldOutlineNativePunctual(frame,cp,main,color)?1.0:-1.0);
    color=EndfieldApplyIlluminationExposure(color,scene);
    float3 sourcePosition=mul(_EndfieldOverlayWorldToSource,float4(carrierWS,1)).xyz;
    EndfieldOutlineFogRGBNoVolume fog;
    clip(EndfieldOutlineFog(sourcePosition,fog)?1.0:-1.0);
    color=EndfieldOutlineFogRGBApply(color,fog);
    return float4(color,EndfieldOutlineFinalAlpha(prelight.a,_Surface));
}
#endif
