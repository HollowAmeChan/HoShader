#ifndef HOSHADER_ENDFIELD_OUTLINE_OPAQUE_NATIVE_INCLUDED
#define HOSHADER_ENDFIELD_OUTLINE_OPAQUE_NATIVE_INCLUDED
#include "EndfieldOutlineNative.hlsl"
#include "EndfieldOutlineMaterialNormal.hlsl"
#include "EndfieldOutlineArdeliaLighting.hlsl"
#include "EndfieldOutlineOpaqueRim.hlsl"

float4 _EndfieldOpaqueOutlineState; // enabled, depth kind(1=preview,2=source40..58), source Hair01
Texture2D<float2> _EndfieldOpaqueOutlineRoleRG;
Texture2D<float> _EndfieldOpaqueOutlineRimDepth;
float4 _EndfieldOpaqueOutlineZBufferParams;
float4x4 _EndfieldOpaqueOutlineView;

bool EndfieldOutlineOpaqueInputsReady()
{
    return _EndfieldOpaqueOutlineState.x==1.0&&_EndfieldOpaqueOutlineState.z==1.0
        &&(_EndfieldOpaqueOutlineState.y==1.0||_EndfieldOpaqueOutlineState.y==2.0)
        &&all(_EndfieldOutlineMaterialNormalState.xyz==1.0)
        &&_EndfieldOutlineCameraState.x==1.0&&_EndfieldOutlineFogState.x==1.0
        &&_EndfieldOutlineShadowState.x==1.0
        &&(_EndfieldOutlineShadowState.z==1.0||_EndfieldOutlineShadowState.z==2.0)
        &&_NativeIllumination==1.0&&_EndfieldIlluminationState.x>.5
        &&_EndfieldIlluminationState.y>=1.5&&_EndfieldIlluminationState.z>.5
        &&_MaterialType==3.0&&_Surface==0.0&&_UseDiffRamp==1.0
        &&_HairDrawUnderBrow==1.0&&_NativeAlphaPremultiply==0.0
        &&_OutlineTintEnable==0.0&&_EnableVFXColorAdjustment==0.0
        &&_EndfieldCharacterParams1.y>=.5&&!any(_EndfieldCharacterParams8.rgb!=0.0)
        &&_EndfieldPunctualState.x>.5&&_EndfieldPunctualState.y>=0.0
        &&_EndfieldPunctualState.y<=ENDFIELD_MAX_PUNCTUAL_LIGHTS;
}

bool EndfieldOutlineOpaquePunctual(EndfieldOutlineAkeFrame geometryFrame,float3 materialNormal,
    float4 rasterPosition,EndfieldCharacterParams cp,EndfieldOutlineArdeliaMain main,inout float3 color)
{
    UNITY_LOOP for(uint index=0u;index<(uint)_EndfieldPunctualState.y;++index)
    {
        uint offset=index*8u;float4 metadata=_EndfieldPunctualMetadata[index];uint nprType=(uint)metadata.z;
        EndfieldPunctualPackedLight packed;
        packed.record0=_EndfieldPunctualRecords[offset];packed.record1=_EndfieldPunctualRecords[offset+1u];
        packed.record2=_EndfieldPunctualRecords[offset+2u];packed.record3=_EndfieldPunctualRecords[offset+3u];
        packed.record3.w=asfloat(nprType);packed.record4=_EndfieldPunctualRecords[offset+4u];
        packed.record5=_EndfieldPunctualRecords[offset+5u];packed.record6=_EndfieldPunctualRecords[offset+6u];
        packed.record7=_EndfieldPunctualRecords[offset+7u];
        if(nprType>4u||packed.record7.w!=0.0)return false;
        EndfieldPunctualGeometry geometry=EndfieldResolvePunctualGeometry(packed,geometryFrame.carrierWS,cp.cp12.z,1.0);
        float active=EndfieldPunctualActiveAttenuation(geometry.attenuation);
        if(active==0.0||nprType==2u)continue;
        EndfieldPunctualLight light;
        light.direction=geometry.direction;light.color=packed.record0.rgb;light.attenuation=geometry.attenuation;
        light.shadow=1.0;light.specularMultiplier=packed.record7.z;light.npr=packed.record4;
        if(nprType==4u){color=EndfieldOutlineAkeNpr4(color,light.color,active,light.npr.x);continue;}
        float eligibility=EndfieldOutlineAkeUnshadowedEligibility(geometryFrame,light.direction);
        if((nprType==1u||nprType==3u)&&metadata.x>.5)
            if(!EndfieldOutlineSpotVisibility(metadata.y,nprType,packed.record0.w,
                geometryFrame.carrierWS,geometryFrame.sourceNormalizedBiasNormalWS,eligibility))return false;
        light.shadow=eligibility;
        if(nprType==3u)
        {
            float4 screen=float4(_EndfieldOutlineCameraScreen.xy,1.0+_EndfieldOutlineCameraScreen.zw);
            float4 c0=float4(_EndfieldOpaqueOutlineView._m00,_EndfieldOpaqueOutlineView._m10,0,0);
            float4 c1=float4(_EndfieldOpaqueOutlineView._m01,_EndfieldOpaqueOutlineView._m11,0,0);
            float4 c2=float4(_EndfieldOpaqueOutlineView._m02,_EndfieldOpaqueOutlineView._m12,0,0);
            float2 normalView=EndfieldOutlineOpaqueRimNormalView(materialNormal,c0,c1,c2);
            float2 depthUV=EndfieldPunctualHairRimSampleUV(geometryFrame.expandedRasterUV,normalView,screen,light.npr.x);
            float rawDepth=_EndfieldOpaqueOutlineRimDepth.SampleLevel(sampler_PointClamp,depthUV,0);
            EndfieldOutlineOpaqueRim rim;
            // Original PS v0.w is used raw. The dedicated D3D11 raster probe
            // tests this input independently; no reciprocal conversion here.
            if(!EndfieldOutlineOpaqueRimEvaluate(rasterPosition.xy,_EndfieldOutlineCameraScreen.zw,screen,
                materialNormal,c0,c1,c2,_EndfieldOpaqueOutlineZBufferParams,rawDepth,rasterPosition.w,
                geometryFrame.cameraBackwardWS,light.direction,light.color,light.npr.x,light.npr.y,
                active,eligibility,main.originalPrelightRGB,main.alphaPremultiply,color,rim))return false;
            color=rim.accumulatedColor;continue;
        }
        float normalLight=dot(materialNormal,light.direction);
        if(nprType==0u)
        {
            float3 adjusted=EndfieldPunctualDefaultLightColor(light,normalLight,main.castShadow,false);
            float3 contribution=EndfieldEvaluatePunctualDefault(light,adjusted,main.illumination.diffuseColor,0.0.xxx,0.0,1.0);
            color=mad(contribution,main.alphaPremultiply,color);
        }
        else
        {
            float gate=EndfieldPunctualRampGate(light,normalLight);
            float3 contribution=EndfieldEvaluatePunctualRamp(light,main.nativeDiffuseColor,main.nativeShadowColor,0.0.xxx,gate,1.0);
            color=mad(contribution,main.alphaPremultiply,color);
        }
    }
    return all(isfinite(color));
}

float4 EndfieldOutlineOpaqueNativeFragment(float3 carrierWS,float3 rawVSNormalWS,
    float4 carrierMainClip,float2 uv,float4 rasterPosition)
{
    clip(EndfieldOutlineOpaqueInputsReady()?1.0:-1.0);
    clip(ENDFIELD_SAMPLE_NATIVE_TEXTURE2D(_HairBrowMask,sampler_LinearRepeat,uv).r-_HairBrowMaskThreshold);
    EndfieldOutlineAkeFrame geometryFrame;
    clip(EndfieldOutlineNativeFrame(carrierWS,rawVSNormalWS,carrierMainClip,rasterPosition,geometryFrame)?1.0:-1.0);
    float3 materialNormal;uint2 carrierPixel;
    clip(EndfieldOutlineTryMaterialNormal(carrierWS,materialNormal,carrierPixel)?1.0:-1.0);
    EndfieldOutlineArdeliaFrame frame=(EndfieldOutlineArdeliaFrame)0;
    frame.carrierWS=carrierWS;frame.sourceMaterialNormalWS=materialNormal;
    frame.cameraBackwardWS=geometryFrame.cameraBackwardWS;frame.viewWS=geometryFrame.viewWS;
    frame.hasSourceCarrier=geometryFrame.hasSourceCarrier;frame.hasSourceMaterialNormal=true;frame.hasSourceView=geometryFrame.hasSourceView;
    EndfieldOutlineArdeliaVisibility visibility;
    float2 opaqueRG=_EndfieldOpaqueOutlineRoleRG.Load(int3(carrierPixel,0));
    visibility.opaqueScreenSceneR=opaqueRG.r;visibility.opaqueScreenRoleG=opaqueRG.g;
    visibility.hasSourceOpaqueRoleG=visibility.hasSourceSceneR=true;
    EndfieldCharacterParams cp=EndfieldOutlineBoundCP();EndfieldIlluminationScene scene=EndfieldOutlineBoundScene();
    float4 baseSample=ENDFIELD_SAMPLE_NATIVE_TEXTURE2D(_BaseMap,sampler_LinearRepeat,uv);
    float4 prelight=EndfieldOutlinePrelight(baseSample,_BaseColor,_OutlineColorBrightness,
        _OutlineColorSaturation,_OutlineTintEnable,_OutlineTintColor);
    float2 rampUV=EndfieldOutlineArdeliaRampQuery(materialNormal,frame.cameraBackwardWS,cp,scene);
    float4 ramp=SAMPLE_TEXTURE2D_LOD(_DiffRampMap,sampler_LinearClamp,rampUV,0);
    EndfieldOutlineArdeliaMain main;
    clip(EndfieldOutlineArdeliaEvaluateMain(frame,cp,scene,visibility,prelight,ramp,
        _ShadowColorBrightness,_ShadowColorSaturation,_NativeAlphaPremultiply,main)?1.0:-1.0);
    float3 color=main.composedMain;
    clip(EndfieldOutlineOpaquePunctual(geometryFrame,materialNormal,rasterPosition,cp,main,color)?1.0:-1.0);
    color=EndfieldApplyIlluminationExposure(color,scene);
    float3 sourcePosition=mul(_EndfieldOverlayWorldToSource,float4(carrierWS,1)).xyz;
    EndfieldOutlineFogRGBNoVolume fog;
    clip(EndfieldOutlineFog(sourcePosition,fog)?1.0:-1.0);
    return float4(EndfieldOutlineFogRGBApply(color,fog),EndfieldOutlineFinalAlpha(prelight.a,0.0));
}
#endif
