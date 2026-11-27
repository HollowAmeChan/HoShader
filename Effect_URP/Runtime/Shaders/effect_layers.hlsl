#ifndef HO_EFFECT_LAYERS_INCLUDED
#define HO_EFFECT_LAYERS_INCLUDED
#include "effect_view.hlsl"
#include "effect_color_hsv.hlsl"
#include "effect_blend.hlsl"

float2 EffectRotate(float2 uv, float degrees)
{
    float sn, cs;
    sincos(radians(degrees), sn, cs);
    return float2(cs*uv.x-sn*uv.y, sn*uv.x+cs*uv.y);
}
float3 EffectInverseRotate(float3 p, float3 euler)
{
    p.xy = EffectRotate(p.xy, -euler.z);
    p.xz = EffectRotate(p.xz, euler.y);
    p.yz = EffectRotate(p.yz, -euler.x);
    return p;
}
struct EffectProjection
{
    float2 uvX, uvY, uvZ;
    float3 weights;
    float coverage;
};
float2 EffectTransformUV(float2 uv, float4 st, float2 scroll, float angle, float2 pivot)
{
    return EffectRotate(uv * st.xy - pivot, angle) + pivot + st.zw + scroll * _Time.y;
}
// The new mode scales around its pivot, so shrinking a stamp does not shift its centre.
// Orbit is expressed in unscaled MatCap UV units; self-spin cannot rotate the orbit.
float2 EffectTransformMatCapUV(float2 uv, float4 st, float2 scroll, float angle, float2 pivot,
    float4 orbit, float rotationSpeed)
{
    float sn, cs;
    sincos(radians(orbit.w + orbit.z * _Time.y),sn,cs);
    float2 offset = orbit.xy * float2(cs,sn);
    uv = EffectRotate(uv-pivot-offset,-angle-rotationSpeed*_Time.y);
    return uv * st.xy + pivot + st.zw + scroll * _Time.y;
}
#define EFFECT_MATCAP_PARAMS(P) P##MatCapBlendUV1.xy, float4(P##MatCapZRotCancel,P##MatCapPerspective,P##MatCapVRParallaxStrength,P##MatCapClamp), P##Orbit, P##RotationSpeed
void EffectProject(EffectSurface s, float mode, float space, float4 st,
    float2 scroll, float angle, float2 pivot, float aspect, float3 origin, float3 euler,
    float3 scale, float sharpness, float axis, float depth, float frontOnly,
    float2 matcapBlendUV1, float4 matcapControls, float4 orbit, float rotationSpeed, out EffectProjection o)
{
    o = (EffectProjection)0;
    o.weights = float3(1,0,0);
    o.coverage = 1;
    if(mode > 7.5 && mode < 8.5)
    {
        float2 matcap = EffectMatCapCoordinates(s,matcapBlendUV1,matcapControls.x,matcapControls.y,matcapControls.z)*0.5+0.5;
        o.uvX = EffectTransformMatCapUV(matcap,st,scroll,angle,pivot,orbit,rotationSpeed);
        o.uvY = o.uvX;
        o.uvZ = o.uvX;
        // Mask the stamp's finite footprint even though textures share a repeat sampler.
        float inside = step(max(abs(o.uvX.x-0.5),abs(o.uvX.y-0.5)),0.5);
        o.coverage = lerp(1,inside,saturate(matcapControls.w));
        return;
    }
    float2 uv = EffectUV(s, mode);
    if(mode > 3.5 && mode < 4.5)
    {
        // URP ComputeScreenPos is already in local eye coordinates.
        uv = s.screenPos.xy / max(s.screenPos.w, 0.00001);
        float eyeWidth = _ScreenParams.x;
        #if defined(UNITY_SINGLE_PASS_STEREO)
            eyeWidth *= unity_StereoScaleOffset[unity_StereoEyeIndex].x;
        #endif
        uv.x = lerp(uv.x, (uv.x-0.5) * eyeWidth / _ScreenParams.y + 0.5, aspect);
    }
    if(mode > 4.5 && mode < 7.5)
    {
        float3 p = space < 0.5 ? TransformWorldToObject(s.positionWS) : GetAbsolutePositionWS(s.positionWS);
        // World normal -> object normal uses transpose(objectToWorld), including nonuniform scale.
        float3 n = space < 0.5 ? normalize(mul(s.normalWS, (float3x3)GetObjectToWorldMatrix())) : s.normalWS;
        p = EffectInverseRotate(p-origin, euler) / max(abs(scale), 0.00001);
        n = EffectInverseRotate(n, euler);
        if(mode < 5.5)
        {
            o.weights = pow(abs(n), max(sharpness,1));
            o.weights /= max(dot(o.weights,1), 0.00001);
            o.uvX = EffectTransformUV(float2(p.z * (n.x < 0 ? -1 : 1),p.y)+0.5,st,scroll,angle,pivot);
            o.uvY = EffectTransformUV(float2(p.x * (n.y < 0 ? -1 : 1),p.z)+0.5,st,scroll,angle,pivot);
            o.uvZ = EffectTransformUV(float2(p.x * (n.z < 0 ? -1 : 1),p.y)+0.5,st,scroll,angle,pivot);
            return;
        }
        uv = axis < 0.5 ? p.xy : axis < 1.5 ? p.xz : p.yz;
        float planeDepth = axis < 0.5 ? p.z : axis < 1.5 ? p.y : p.x;
        float facing = axis < 0.5 ? n.z : axis < 1.5 ? n.y : n.x;
        uv += 0.5;
        if(mode > 6.5)
        {
            o.coverage = step(max(abs(uv.x-0.5),abs(uv.y-0.5)),0.5);
            // Depth is measured in chosen projection space, before size normalization.
            float axisScale = axis < 0.5 ? abs(scale.z) : axis < 1.5 ? abs(scale.y) : abs(scale.x);
            o.coverage *= step(abs(planeDepth)*axisScale, max(depth,0.00001)*0.5);
            o.coverage *= lerp(1,step(0.00001,facing),frontOnly);
        }
    }
    o.uvX = EffectTransformUV(uv,st,scroll,angle,pivot);
    o.uvY = o.uvX;
    o.uvZ = o.uvX;
    return;
}
#define EFFECT_PROJECTED(T, P) ((P).weights.y + (P).weights.z < 0.00001 ? EFFECT_SAMPLE(T,(P).uvX) : (EFFECT_SAMPLE(T,(P).uvX)*(P).weights.x + EFFECT_SAMPLE(T,(P).uvY)*(P).weights.y + EFFECT_SAMPLE(T,(P).uvZ)*(P).weights.z))

void EffectComposite(inout float4 result, float4 layer, float weight, float blend, float alphaMode)
{
    float coverage = saturate(weight * layer.a);
    result.rgb = lerp(result.rgb, ApplyLayerBlend(result.rgb, layer.rgb, blend), coverage);
    if(alphaMode > 0.5 && alphaMode < 1.5) result.a += (1-result.a) * coverage;
    if(alphaMode > 1.5) result.a *= lerp(1,layer.a,weight);
}


void EffectLayer1(EffectSurface s, inout float4 result)
{
    EffectProjection projection;
    EffectProject(s,_MainMapping,_MainSpace,_MainUV * float4(_MainTex_ST.xy,1,1) + float4(0,0,_MainTex_ST.zw),
        _MainScroll.xy,_MainRotation,_MainPivot.xy,_MainAspect,_MainPosition.xyz,
        _MainEuler.xyz,_MainScale.xyz,_MainSharpness,_MainAxis,_MainDecalDepth,_MainDecalFront,
        EFFECT_MATCAP_PARAMS(_Main),projection);
    float4 texel = EFFECT_PROJECTED(_MainTex,projection);
    float4 layer = texel * _Color;
    if(_MainColorMode > 0.5)
    {
        float range = max(abs(_MainRamp.y-_MainRamp.x),0.00001);
        float factor = saturate((dot(texel.rgb,float3(0.2126,0.7152,0.0722))-_MainRamp.x)/range);
        factor = pow(saturate(lerp(factor,1-factor,_MainRamp.z)),max(_MainRamp.w,0.0001));
        layer = lerp(_Color,_MainColorB,factor);
        layer.a *= texel.a;
    }
    layer.rgb = EffectAdjustLayerHSV(layer.rgb,_MainHue,_MainSaturation,_MainValue,_MainHueSpeed);
    float4 maskTex;
    if(_MainMaskMapping > 3.5)
    {
        EffectProjection maskProjection = projection;
        maskProjection.uvX = projection.uvX * _MainMaskUV.xy + _MainMaskUV.zw;
        maskProjection.uvY = projection.uvY * _MainMaskUV.xy + _MainMaskUV.zw;
        maskProjection.uvZ = projection.uvZ * _MainMaskUV.xy + _MainMaskUV.zw;
        maskTex = EFFECT_PROJECTED(_MainMask,maskProjection);
    }
    else maskTex = EFFECT_SAMPLE(_MainMask,EffectUV(s,_MainMaskMapping)*_MainMaskUV.xy+_MainMaskUV.zw);
    float mask = EffectChannel(maskTex,_MainMaskChannel);
    mask = lerp(mask,1-mask,_MainMaskInvert);
    // First colour establishes RGB without multiplying it by alpha twice.
    float3 neutral = _MainBlendBase.xxx;
    float strength = saturate(mask*_MainWeight*projection.coverage);
    result = float4(lerp(neutral,ApplyLayerBlend(neutral,layer.rgb,_MainBlend),strength),saturate(layer.a*strength));
}



#if defined(_EFFECT_LAYER2)
void EffectLayer2(EffectSurface s, float2 viewUvOffset, inout float4 result)
{
    EffectProjection projection;
    EffectSurface layerSurface = s;
    layerSurface.uv01.xy += viewUvOffset;
    EffectProject(layerSurface,_Layer2Mapping,_Layer2Space,_Layer2UV,
        _Layer2Scroll.xy,_Layer2Rotation,_Layer2Pivot.xy,_Layer2Aspect,_Layer2Position.xyz,
        _Layer2Euler.xyz,_Layer2Scale.xyz,_Layer2Sharpness,_Layer2Axis,_Layer2DecalDepth,_Layer2DecalFront,
        EFFECT_MATCAP_PARAMS(_Layer2),projection);
    float4 texel = EFFECT_PROJECTED(_Layer2Tex,projection);
    float4 layer = texel * _Layer2Color;
    if(_Layer2ColorMode > 0.5)
    {
        float range = max(abs(_Layer2Ramp.y-_Layer2Ramp.x),0.00001);
        float factor = saturate((dot(texel.rgb,float3(0.2126,0.7152,0.0722))-_Layer2Ramp.x)/range);
        factor = pow(saturate(lerp(factor,1-factor,_Layer2Ramp.z)),max(_Layer2Ramp.w,0.0001));
        layer = lerp(_Layer2Color,_Layer2ColorB,factor);
        layer.a *= texel.a;
    }
    layer.rgb = EffectAdjustLayerHSV(layer.rgb,_Layer2Hue,_Layer2Saturation,_Layer2Value,_Layer2HueSpeed);
    float4 maskTex;
    if(_Layer2MaskMapping > 3.5)
    {
        EffectProjection maskProjection = projection;
        maskProjection.uvX = projection.uvX * _Layer2MaskUV.xy + _Layer2MaskUV.zw;
        maskProjection.uvY = projection.uvY * _Layer2MaskUV.xy + _Layer2MaskUV.zw;
        maskProjection.uvZ = projection.uvZ * _Layer2MaskUV.xy + _Layer2MaskUV.zw;
        maskTex = EFFECT_PROJECTED(_Layer2Mask,maskProjection);
    }
    else maskTex = EFFECT_SAMPLE(_Layer2Mask,EffectUV(s,_Layer2MaskMapping)*_Layer2MaskUV.xy+_Layer2MaskUV.zw);
    float mask = EffectChannel(maskTex,_Layer2MaskChannel);
    mask = lerp(mask,1-mask,_Layer2MaskInvert);
    EffectComposite(result,layer,_Layer2Weight*mask*projection.coverage,_Layer2Blend,_Layer2AlphaMode);
}
#endif


#if defined(_EFFECT_LAYER3)
void EffectLayer3(EffectSurface s, inout float4 result)
{
    EffectProjection projection;
    EffectProject(s,_Layer3Mapping,_Layer3Space,_Layer3UV,
        _Layer3Scroll.xy,_Layer3Rotation,_Layer3Pivot.xy,_Layer3Aspect,_Layer3Position.xyz,
        _Layer3Euler.xyz,_Layer3Scale.xyz,_Layer3Sharpness,_Layer3Axis,_Layer3DecalDepth,_Layer3DecalFront,
        EFFECT_MATCAP_PARAMS(_Layer3),projection);
    float4 texel = EFFECT_PROJECTED(_Layer3Tex,projection);
    float4 layer = texel * _Layer3Color;
    if(_Layer3ColorMode > 0.5)
    {
        float range = max(abs(_Layer3Ramp.y-_Layer3Ramp.x),0.00001);
        float factor = saturate((dot(texel.rgb,float3(0.2126,0.7152,0.0722))-_Layer3Ramp.x)/range);
        factor = pow(saturate(lerp(factor,1-factor,_Layer3Ramp.z)),max(_Layer3Ramp.w,0.0001));
        layer = lerp(_Layer3Color,_Layer3ColorB,factor);
        layer.a *= texel.a;
    }
    layer.rgb = EffectAdjustLayerHSV(layer.rgb,_Layer3Hue,_Layer3Saturation,_Layer3Value,_Layer3HueSpeed);
    float4 maskTex;
    if(_Layer3MaskMapping > 3.5)
    {
        EffectProjection maskProjection = projection;
        maskProjection.uvX = projection.uvX * _Layer3MaskUV.xy + _Layer3MaskUV.zw;
        maskProjection.uvY = projection.uvY * _Layer3MaskUV.xy + _Layer3MaskUV.zw;
        maskProjection.uvZ = projection.uvZ * _Layer3MaskUV.xy + _Layer3MaskUV.zw;
        maskTex = EFFECT_PROJECTED(_Layer3Mask,maskProjection);
    }
    else maskTex = EFFECT_SAMPLE(_Layer3Mask,EffectUV(s,_Layer3MaskMapping)*_Layer3MaskUV.xy+_Layer3MaskUV.zw);
    float mask = EffectChannel(maskTex,_Layer3MaskChannel);
    mask = lerp(mask,1-mask,_Layer3MaskInvert);
    EffectComposite(result,layer,_Layer3Weight*mask*projection.coverage,_Layer3Blend,_Layer3AlphaMode);
}
#endif


#if defined(_EFFECT_LAYER4)
void EffectLayer4(EffectSurface s, inout float4 result)
{
    EffectProjection projection;
    EffectProject(s,_Layer4Mapping,_Layer4Space,_Layer4UV,
        _Layer4Scroll.xy,_Layer4Rotation,_Layer4Pivot.xy,_Layer4Aspect,_Layer4Position.xyz,
        _Layer4Euler.xyz,_Layer4Scale.xyz,_Layer4Sharpness,_Layer4Axis,_Layer4DecalDepth,_Layer4DecalFront,
        EFFECT_MATCAP_PARAMS(_Layer4),projection);
    float4 texel = EFFECT_PROJECTED(_Layer4Tex,projection);
    float4 layer = texel * _Layer4Color;
    if(_Layer4ColorMode > 0.5)
    {
        float range = max(abs(_Layer4Ramp.y-_Layer4Ramp.x),0.00001);
        float factor = saturate((dot(texel.rgb,float3(0.2126,0.7152,0.0722))-_Layer4Ramp.x)/range);
        factor = pow(saturate(lerp(factor,1-factor,_Layer4Ramp.z)),max(_Layer4Ramp.w,0.0001));
        layer = lerp(_Layer4Color,_Layer4ColorB,factor);
        layer.a *= texel.a;
    }
    layer.rgb = EffectAdjustLayerHSV(layer.rgb,_Layer4Hue,_Layer4Saturation,_Layer4Value,_Layer4HueSpeed);
    float4 maskTex;
    if(_Layer4MaskMapping > 3.5)
    {
        EffectProjection maskProjection = projection;
        maskProjection.uvX = projection.uvX * _Layer4MaskUV.xy + _Layer4MaskUV.zw;
        maskProjection.uvY = projection.uvY * _Layer4MaskUV.xy + _Layer4MaskUV.zw;
        maskProjection.uvZ = projection.uvZ * _Layer4MaskUV.xy + _Layer4MaskUV.zw;
        maskTex = EFFECT_PROJECTED(_Layer4Mask,maskProjection);
    }
    else maskTex = EFFECT_SAMPLE(_Layer4Mask,EffectUV(s,_Layer4MaskMapping)*_Layer4MaskUV.xy+_Layer4MaskUV.zw);
    float mask = EffectChannel(maskTex,_Layer4MaskChannel);
    mask = lerp(mask,1-mask,_Layer4MaskInvert);
    EffectComposite(result,layer,_Layer4Weight*mask*projection.coverage,_Layer4Blend,_Layer4AlphaMode);
}
#endif


#if defined(_EFFECT_LAYER5)
void EffectLayer5(EffectSurface s, inout float4 result)
{
    EffectProjection projection;
    EffectProject(s,_Layer5Mapping,_Layer5Space,_Layer5UV,
        _Layer5Scroll.xy,_Layer5Rotation,_Layer5Pivot.xy,_Layer5Aspect,_Layer5Position.xyz,
        _Layer5Euler.xyz,_Layer5Scale.xyz,_Layer5Sharpness,_Layer5Axis,_Layer5DecalDepth,_Layer5DecalFront,
        EFFECT_MATCAP_PARAMS(_Layer5),projection);
    float4 texel = EFFECT_PROJECTED(_Layer5Tex,projection);
    float4 layer = texel * _Layer5Color;
    if(_Layer5ColorMode > 0.5)
    {
        float range = max(abs(_Layer5Ramp.y-_Layer5Ramp.x),0.00001);
        float factor = saturate((dot(texel.rgb,float3(0.2126,0.7152,0.0722))-_Layer5Ramp.x)/range);
        factor = pow(saturate(lerp(factor,1-factor,_Layer5Ramp.z)),max(_Layer5Ramp.w,0.0001));
        layer = lerp(_Layer5Color,_Layer5ColorB,factor);
        layer.a *= texel.a;
    }
    layer.rgb = EffectAdjustLayerHSV(layer.rgb,_Layer5Hue,_Layer5Saturation,_Layer5Value,_Layer5HueSpeed);
    float4 maskTex;
    if(_Layer5MaskMapping > 3.5)
    {
        EffectProjection maskProjection = projection;
        maskProjection.uvX = projection.uvX * _Layer5MaskUV.xy + _Layer5MaskUV.zw;
        maskProjection.uvY = projection.uvY * _Layer5MaskUV.xy + _Layer5MaskUV.zw;
        maskProjection.uvZ = projection.uvZ * _Layer5MaskUV.xy + _Layer5MaskUV.zw;
        maskTex = EFFECT_PROJECTED(_Layer5Mask,maskProjection);
    }
    else maskTex = EFFECT_SAMPLE(_Layer5Mask,EffectUV(s,_Layer5MaskMapping)*_Layer5MaskUV.xy+_Layer5MaskUV.zw);
    float mask = EffectChannel(maskTex,_Layer5MaskChannel);
    mask = lerp(mask,1-mask,_Layer5MaskInvert);
    EffectComposite(result,layer,_Layer5Weight*mask*projection.coverage,_Layer5Blend,_Layer5AlphaMode);
}
#endif

float4 EffectEvaluateLayers(EffectSurface s, float2 layer2ViewUvOffset)
{
    float4 result = 0;
    EffectLayer1(s,result);
    #if defined(_EFFECT_LAYER2)
        if(_Layer2Weight > 0) EffectLayer2(s, layer2ViewUvOffset, result);
    #endif
    #if defined(_EFFECT_LAYER3)
        if(_Layer3Weight > 0) EffectLayer3(s,result);
    #endif
    #if defined(_EFFECT_LAYER4)
        if(_Layer4Weight > 0) EffectLayer4(s,result);
    #endif
    #if defined(_EFFECT_LAYER5)
        if(_Layer5Weight > 0) EffectLayer5(s,result);
    #endif
    result.a *= _Opacity;
    return result;
}
void EffectClip(float alpha)
{
    if(_RenderMode > 0.5 && _RenderMode < 1.5) clip(alpha-_Cutoff);
}
float4 EffectEvaluateLayers(EffectSurface s)
{
    return EffectEvaluateLayers(s, 0.0);
}

#endif
