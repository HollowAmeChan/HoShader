#ifndef HOSHADER_ENDFIELD_OVERLAY_CORE_INCLUDED
#define HOSHADER_ENDFIELD_OVERLAY_CORE_INCLUDED
#include "EndfieldPunctualAttenuation.hlsl"

// Source-global fog rows 71..87, explicitly published per current camera.
// No default fog, scattering texture, light bin or identity resource is invented.
float4 _EndfieldOverlayFog[17];
float4 _EndfieldOverlaySourceCamera, _EndfieldOverlaySourceCameraBackward;
float4 _EndfieldOverlayFrame; // source frame count, orthographic flag, reserved
float4x4 _EndfieldOverlayWorldToSource;
TEXTURE3D(_EndfieldOverlayScattering);

float EndfieldOverlayPunctualSuppression(float3 positionWS)
{
    float result = 0.0;
    if (_EndfieldPunctualState.x < .5) return result;
    // Explicit decoded publisher adapter: enumeration is its verified sorted
    // list, rather than a fabricated native XY/Z bit-mask producer.
    UNITY_LOOP for (uint index = 0u; index < (uint)_EndfieldPunctualState.y; ++index)
    {
        if (index >= ENDFIELD_MAX_PUNCTUAL_LIGHTS) break;
        uint offset = index * 8u;
        EndfieldPunctualPackedLight light;
        light.record0 = _EndfieldPunctualRecords[offset];
        light.record1 = _EndfieldPunctualRecords[offset+1];
        light.record2 = _EndfieldPunctualRecords[offset+2];
        light.record3 = _EndfieldPunctualRecords[offset+3];
        light.record3.w = asfloat((uint)_EndfieldPunctualMetadata[index].z);
        light.record4 = _EndfieldPunctualRecords[offset+4];
        light.record5 = _EndfieldPunctualRecords[offset+5];
        light.record6 = _EndfieldPunctualRecords[offset+6];
        light.record7 = _EndfieldPunctualRecords[offset+7];
        if (asuint(light.record3.w) != 4u) continue;
        EndfieldPunctualGeometry geometry = EndfieldResolvePunctualGeometry(light,
            positionWS,_EndfieldCharacterParams12.z,1.0);
        if (geometry.attenuation > 9.999999747378752e-5)
            result = saturate(mad(geometry.attenuation,light.record4.x,result));
    }
    return result;
}

// This local factor is consumed with Blend Zero SrcColor, One One.
// The second tint alpha and VFX attenuation are both present in original DXBC.
float4 EndfieldOverlayFactor(float4 baseSample, float suppression, float metadataW,
    float3 sourcePosition, float4 pixelPosition);
#include "EndfieldOverlayFog.hlsl"
float4 EndfieldOverlayFactor(float4 baseSample, float suppression, float metadataW,
    float3 sourcePosition, float4 pixelPosition)
{
    float3 color = mad(_UseGrayAsAlpha,1.0-baseSample.rgb,baseSample.rgb);
    float alpha = (1.0-suppression)
        * (mad(_UseGrayAsAlpha,baseSample.r-baseSample.a,baseSample.a)*_BaseColor.a);
    if (_OverlayDisableDrawUnderHair < .5 && metadataW == 1.0) alpha = 0.0;
    alpha = EndfieldOverlayFogAlpha(alpha,sourcePosition,pixelPosition);
    float adjustment = _EnableVFXColorAdjustment*_ColorAdjustmentColorBlend.a;
    float weight = (alpha*_BaseColor.a)
        * mad(1.0-_ColorAdjustmentColorBlend.a,_EnableVFXColorAdjustment,1.0-_EnableVFXColorAdjustment);
    float3 adjusted = mad(adjustment,mad(-color,_BaseColor.rgb,_ColorAdjustmentColorBlend.rgb),color*_BaseColor.rgb);
    return float4(mad(weight,adjusted-1.0,1.0),alpha);
}
#endif
