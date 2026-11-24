#ifndef HOSHADER_ENDFIELD_OUTLINE_MATERIAL_NORMAL_INCLUDED
#define HOSHADER_ENDFIELD_OUTLINE_MATERIAL_NORMAL_INCLUDED

// Original Ardelia Outline94 PS75576a00d3d97fdf lines108..132. This kernel
// neither supplies a normal nor rotates an already preview-world normal.
float3 EndfieldOutlineMaterialNormalClipXYW(float3 carrierWS,float4x4 producerVP)
{
    precise float3 clip=carrierWS.y*float3(producerVP._m01,producerVP._m11,producerVP._m31);
    clip=mad(float3(producerVP._m00,producerVP._m10,producerVP._m30),carrierWS.x,clip);
    clip=mad(float3(producerVP._m02,producerVP._m12,producerVP._m32),carrierWS.z,clip);
    return clip+float3(producerVP._m03,producerVP._m13,producerVP._m33);
}

bool EndfieldOutlineMaterialNormalCoordinates(float3 carrierWS,float4x4 producerVP,
    float4 screen,float2 jitterUV,out float2 uv,out uint2 pixel)
{
    uv=0;pixel=0;
    precise float3 clip=EndfieldOutlineMaterialNormalClipXYW(carrierWS,producerVP);
    if(!all(isfinite(clip))||clip.z<=0.0||!all(isfinite(screen))||any(screen.xy<=0.0))return false;
    // Preserve source W*jitter, MAD(-amount,(2,-2),clip), divide, half-MAD,
    // then1-Y order. Do not algebraically move jitter subtraction after MAD.
    precise float2 amount=clip.zz*jitterUV;
    precise float2 raster=mad(-amount,float2(2,-2),clip.xy);
    precise float2 ndc=raster/clip.zz;
    precise float2 normalized=mad(ndc,0.5,0.5);
    uv=float2(normalized.x,1.0-normalized.y);
    precise float2 pixels=uv*screen.xy;
    // Source PS had no bounds check. This extra live-adapter rejection keeps
    // unknown/background/OOB data unavailable rather than clamping/faking it.
    if(!all(isfinite(uv))||any(uv<0.0)||any(uv>=1.0)||any(pixels<0.0)||any(pixels>=screen.xy))return false;
    pixel=(uint2)pixels; // Source118 ftou: truncate positive coordinates.
    return true;
}

bool EndfieldOutlineMaterialNormalDecodeXZY(float2 encodedRG,out float3 normalWS)
{
    precise float2 encoded=mad(encodedRG,2.0,-1.0);
    precise float y=1.0-dot(abs(encoded),float2(1,1));
    precise float2 signs=float2(encoded.x>=0.0?1.0:-1.0,encoded.y>=0.0?1.0:-1.0);
    precise float2 folded=signs*(1.0-abs(encoded.yx));
    precise float2 xz=y<0.0?folded:encoded;
    normalWS=float3(xz.x,y,xz.y);
    normalWS*=rsqrt(dot(normalWS,normalWS));
    return all(isfinite(normalWS));
}

#if !defined(ENDFIELD_OUTLINE_MATERIAL_NORMAL_PURE_KERNEL_ONLY)
float4 _EndfieldOutlineMaterialNormalState; // valid,previewWS,noTAA-source-kind,reserved
float4 _EndfieldOutlineMaterialNormalScreen,_EndfieldOutlineMaterialNormalJitterUV,_EndfieldOutlineMaterialNormalOwner;
float4x4 _EndfieldOutlineMaterialNormalRasterVP;
Texture2D<float4> _EndfieldOutlineMaterialNormalTexture;
Texture2D<float> _EndfieldOutlineMaterialNormalCoverage;

// Dedicated NativePreGB VS uses this projection on its unexpanded carrier.
// Producer bind owns full viewport and this VP before any actual draw; thus
// the consumer Frame records the projection which actually rasterized it.
bool EndfieldNativePreGBOwnedRasterPosition(float3 carrierWS,out float4 positionCS)
{
    positionCS=0;
    if(_EndfieldOutlineMaterialNormalState.x!=1.0)return false;
    positionCS=mul(_EndfieldOutlineMaterialNormalRasterVP,float4(carrierWS,1));
    return all(isfinite(positionCS));
}

bool EndfieldOutlineTryMaterialNormal(float3 carrierWS,out float3 normalWS,out uint2 pixel)
{
    normalWS=0;pixel=0;
    if(any(_EndfieldOutlineMaterialNormalState.xyz!=1.0))return false;
    float2 uv;
    if(!EndfieldOutlineMaterialNormalCoordinates(carrierWS,_EndfieldOutlineMaterialNormalRasterVP,
        _EndfieldOutlineMaterialNormalScreen,_EndfieldOutlineMaterialNormalJitterUV.xy,uv,pixel))return false;
    if(_EndfieldOutlineMaterialNormalCoverage.Load(int3(pixel,0))<0.5)return false;
    // Source120 consumes exactly ONE normal RG Load. BA/type metadata are
    // preserved by the producer and ignored by this source Outline program.
    float2 rg=_EndfieldOutlineMaterialNormalTexture.Load(int3(pixel,0)).rg;
    // This attachment is already previewWS. Do NOT SourceToPreview it again.
    return EndfieldOutlineMaterialNormalDecodeXZY(rg,normalWS);
}
bool EndfieldOutlineTryMaterialNormal(float3 carrierWS,out float3 normalWS)
{
    uint2 pixel;
    return EndfieldOutlineTryMaterialNormal(carrierWS,normalWS,pixel);
}
#endif
#endif
