#ifndef HOSHADER_ENDFIELD_LIGHTING_INCLUDED
#define HOSHADER_ENDFIELD_LIGHTING_INCLUDED
#include "EndfieldGeometry.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
half EndfieldPow5(half x) { half x2=x*x; return x2*x2*x; }
// 32x32x32 LUT in a 1024x32 strip, with explicit authoring convention controls.
half3 EndfieldSkinLookup(half3 linearColor)
{
    half3 c = saturate(LinearToSRGB(linearColor));
    if (_SkinLutLayout > 0.5h) c = c.brg;
    float slice = c.b * 31.0;
    float lo = floor(slice), hi = min(lo+1.0,31.0);
    float y = lerp(c.g,1.0-c.g,_SkinLutFlipY);
    float2 uv0 = float2((lo*32.0+c.r*31.0+0.5)/1024.0,(y*31.0+0.5)/32.0);
    float2 uv1 = float2((hi*32.0+c.r*31.0+0.5)/1024.0,uv0.y);
    return lerp(SAMPLE_TEXTURE2D_LOD(_SkinShadowLUT,sampler_LinearClamp,uv0,0).rgb,
        SAMPLE_TEXTURE2D_LOD(_SkinShadowLUT,sampler_LinearClamp,uv1,0).rgb,frac(slice));
}

struct EndfieldSurface
{
    half3 albedo, normal, diffuseNormal, tangent, view;
    half metallic, roughness, reflectivity, ao, alpha;
    float2 uv;
};
// Face SDF is evaluated in the animated head frame, never object/world fixed axes.
half EndfieldFaceSDF(float2 uv, half3 lightDirection)
{
    half3 f = SafeNormalize(_HeadForward.xyz);
    half3 r = SafeNormalize(_HeadRight.xyz);
    half3 u = SafeNormalize(_HeadUp.xyz);
    half3 projectedLight = lightDirection - u * dot(lightDirection,u);
    half3 planarLight = dot(projectedLight,projectedLight) > 0.0001h ? normalize(projectedLight) : f;
    half side = dot(planarLight, r);
    float2 sampleUV = float2(side < 0 ? 1.0 - uv.x : uv.x, uv.y);
    half2 fields = SAMPLE_TEXTURE2D_LOD(_SDFLightmap, sampler_SDFLightmap, sampleUV, 0).rg;
    half frontDot = dot(planarLight, f) * (_FaceSDFForwardSign > 0.5h ? -1.0h : 1.0h);
    half frontMask = 1.0h - smoothstep(frontDot - _FaceShadowSoftness,
        frontDot + _FaceShadowSoftness, 1.0h - fields.g);
    half backCoord = saturate(frontDot * 0.5h + 0.5h);
    half backMask = 1.0h - smoothstep(backCoord - _FaceShadowSoftness,
        min(backCoord + _FaceShadowSoftness, 1.0h), 1.0h - fields.r);
    half averageMask = smoothstep(
        acos(clamp(frontDot, -1.0h, 1.0h)) / PI + _FaceShadowOffset - _FaceShadowSoftness,
        acos(clamp(frontDot, -1.0h, 1.0h)) / PI + _FaceShadowOffset + _FaceShadowSoftness,
        (fields.r + fields.g) * 0.5h);
    half angle01 = abs(atan2(dot(planarLight, r), frontDot)) / PI;
    half gooCenter = angle01 + _FaceSDFGooCenter;
    half gooDenominator = 1.0h + pow(100000.0h,
        -3.0h * max(_FaceSDFGooSharpness, 0.05h) * ((fields.r + fields.g) * 0.5h - gooCenter));
    half gooMask = saturate(rcp(max(gooDenominator, 0.0001h)));
    half frontOrBack = step(0.0h, frontDot);
    half channelMask = lerp(backMask, frontMask, frontOrBack);
    if (_FaceSDFChannelMode > 1.5h) return gooMask;
    if (_FaceSDFChannelMode > 0.5h) return averageMask;
    return channelMask;
}
half3 EndfieldRamp(half grade)
{
    half3 result = lerp(_ShadowColor.rgb, 1.0h.xxx,
        smoothstep(_ShadowThreshold - _ShadowSoftness, _ShadowThreshold + _ShadowSoftness, grade));
    if (_UseDiffRamp > 0.5h)
    {
        half4 response = SAMPLE_TEXTURE2D_LOD(_DiffRampMap, sampler_LinearClamp, float2(saturate(grade), _RampRow), 0);
        // RGB is chromatic shade; alpha restores the unshaded material rather than becoming opacity.
        result = lerp(response.rgb,1.0h.xxx,response.a);
    }
    return result;
}
half3 EndfieldSpecular(EndfieldSurface s, Light light)
{
    half3 h = SafeNormalize(light.direction + s.view);
    half nl = saturate(dot(s.normal,light.direction));
    half nh = saturate(dot(s.normal,h));
    half nv = saturate(dot(s.normal,s.view));
    half lh = saturate(dot(light.direction,h));
    half rough = max(s.roughness, 0.08h);
    half a2 = max(rough * rough * rough * rough, 0.0001h);
    half d = nh * nh * (a2 - 1.0h) + 1.0h;
    half distribution = a2 / max(PI * d * d, 0.0001h);
    half k = (rough + 1.0h) * (rough + 1.0h) * 0.125h;
    half visibility = rcp(max((nv * (1.0h-k) + k) * (nl * (1.0h-k) + k) * 4.0h, 0.001h));
    half3 f0 = lerp(0.08h * s.reflectivity * _SpecColor.rgb, s.albedo, s.metallic);
    half3 fresnel = f0 + (1.0h-f0) * EndfieldPow5(1.0h-lh);
    half lobe = min(distribution * visibility * nl, 12.0h);
    half3 secondary = 0;
    if (_MaterialType > 2.5h && _MaterialType < 3.5h)
    {
        half4 stroke = SAMPLE_TEXTURE2D_LOD(_HairStrokeMap, sampler_HairStrokeMap, s.uv, 0);
        half strokeAniso = saturate(stroke.r * _HairStrokeScale);
        half strokeShift = (stroke.g * 2.0h - 1.0h) * _HairStrokeScale * 0.1h;
        half3 strand = SafeNormalize(s.tangent + s.normal * (_AnisoShift + _HairAnisoDirection * 0.1h));
        half th = dot(strand,h);
        half sinTH = sqrt(saturate(1.0h-th*th));
        half anisotropic = pow(sinTH, lerp(128.0h, 8.0h, rough))
            * smoothstep(-0.25h,0.5h,nl);
        half strandMask = SAMPLE_TEXTURE2D_LOD(_HairHighlightMap, sampler_HairHighlightMap, s.uv, 0).r;
        lobe += anisotropic * (1.0h + _HairHighlightStrength * strandMask)
            * saturate(_Anisotropy + strokeAniso * _HairAnisoIntensity);
        half3 secondStrand = SafeNormalize(s.tangent + s.normal * (_HairSecondShift + strokeShift));
        half secondTH = dot(secondStrand,h);
        half secondLobe = pow(sqrt(saturate(1.0h-secondTH*secondTH)),lerp(128.0h,8.0h,_HairSecondRoughness));
        secondary = secondLobe * _HairSecondStrength * _HairSecondColor.rgb * fresnel * smoothstep(-0.25h,0.5h,nl);
        if (_HairSpecularLUTStrength > 0.0h)
        {
            half2 lutUV = half2(saturate(sinTH), saturate(dot(s.normal, s.view)));
            half3 lut = SAMPLE_TEXTURE2D_LOD(_HairSpecularLUT, sampler_HairSpecularLUT, lutUV, 0).rgb;
            secondary += lut * _HairSpecularLUTStrength * fresnel * smoothstep(0.0h, 0.35h, nl);
        }
        if (_HairLineIntensity > 0.0h)
        {
            half lineMask = SAMPLE_TEXTURE2D_LOD(_HairLineMap, sampler_HairLineMap, TRANSFORM_TEX(s.uv,_HairLineMap), 0).r;
            half lineValue = pow(saturate(abs(dot(strand,h)) + _HairLineRange), max(_HairLineAmount, 1.0h));
            secondary += lineValue * lineMask * _HairLineIntensity * _SpecColor.rgb;
        }
    }
    half3 spec = (fresnel * lobe + secondary) * _SpecularStrength;
    if (_UseSpecRamp > 0.5h)
    {
        half3 ramp = SAMPLE_TEXTURE2D_LOD(_SpecRampMap, sampler_LinearClamp, float2(nh,rough), 0).rgb;
        spec *= lerp(1.0h.xxx,ramp,_SpecRampStrength);
    }
    return spec;
}
void EndfieldEvaluateLight(EndfieldSurface s, Light light, half externalShadow,
    out half3 diffuse, out half3 specular)
{
    half visibility = lerp(1.0h, light.shadowAttenuation, _ReceiveShadows) * externalShadow;
    half grade = saturate(dot(s.diffuseNormal,light.direction)*0.5h+0.5h);
    if (_MaterialType > 1.5h && _MaterialType < 2.5h)
    {
        half geometryWeight = SAMPLE_TEXTURE2D_LOD(_SDFMask,sampler_SDFMask,s.uv,0).g * _FaceGeometryBlend;
        grade = min(EndfieldFaceSDF(s.uv,light.direction),lerp(1.0h,grade,geometryWeight));
    }
    half3 radiance = light.color * light.distanceAttenuation * _DirectIntensity;
    half3 diffuseColor = s.albedo * EndfieldRamp(min(grade,visibility));
    if ((_MaterialType < 0.5h || (_MaterialType > 1.5h && _MaterialType < 2.5h)) && _SkinLutStrength > 0.0h)
    {
        half shade = smoothstep(_ShadowThreshold-_ShadowSoftness,_ShadowThreshold+_ShadowSoftness,min(grade,visibility));
        half3 skinShade = EndfieldSkinLookup(s.albedo);
        diffuseColor = lerp(diffuseColor,lerp(skinShade,s.albedo,shade),_SkinLutStrength);
    }
    diffuse = diffuseColor * (1.0h-s.metallic) * radiance;
    if ((_MaterialType < 0.5h || (_MaterialType > 1.5h && _MaterialType < 2.5h)) && _SkinSSSStrength > 0.0h)
    {
        half backLight = saturate(-dot(s.normal, light.direction));
        half viewFade = pow(1.0h - saturate(dot(s.normal, s.view)), 0.35h);
        half sss = pow(backLight, lerp(4.0h, 1.0h, saturate(_SkinSSSRange)))
            * _SkinSSSStrength * viewFade;
        diffuse += s.albedo * _SkinSSSColor.rgb * sss * radiance * 0.5h;
    }
    specular = EndfieldSpecular(s, light) * radiance * visibility;
}
half4 EndfieldFragment(EndfieldVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    EndfieldSurface s = (EndfieldSurface)0;
    s.view = GetWorldSpaceNormalizeViewDir(input.positionWS);
    s.tangent = SafeNormalize(input.tangentWS.xyz);
    s.uv = input.uv;
    if (_MaterialType > 3.5h && _MaterialType < 4.5h)
    {
        half3 n = NormalizeNormalPerPixel(input.normalWS);
        half3 b = cross(n,s.tangent)*input.tangentWS.w;
        half2 viewTS = half2(dot(s.view,s.tangent),dot(s.view,b));
        s.uv -= clamp(viewTS/max(abs(dot(s.view,n)),0.25h),-2.0h,2.0h) * _EyeParallax;
    }
    half4 base = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,s.uv) * _BaseColor;
    if (_AlphaClip > 0.5h) clip(base.a-_Cutoff);
    s.alpha = base.a;
    s.albedo = base.rgb;
    s.normal = EndfieldNormalWS(input,s.uv);
    half4 packed = SAMPLE_TEXTURE2D(_PackedMap,sampler_PackedMap,s.uv);
    s.metallic = saturate(_Metallic * lerp(1.0h,packed.r,_UsePackedMap));
    s.roughness = clamp(_Roughness * lerp(1.0h,1.0h-packed.a,_UsePackedMap),0.05h,1.0h);
    // Normal-variance filtering suppresses subpixel sparkle on patterned cloth.
    float variance = dot(ddx(s.normal),ddx(s.normal))+dot(ddy(s.normal),ddy(s.normal));
    s.roughness = sqrt(saturate(s.roughness*s.roughness + min(variance*0.2,0.25)));
    s.reflectivity = lerp(0.5h,packed.g,_UsePackedMap);
    s.ao = lerp(1.0h,lerp(1.0h,packed.b,_UsePackedMap),_OcclusionStrength);
    s.diffuseNormal = s.normal;
    if (_MaterialType > 2.5h && _MaterialType < 3.5h)
    {
        // HN stores the regular normal in RG and the soft normal in BA. Hair P.R is a blend mask.
        half2 xy = (SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,s.uv).ba*2.0h-1.0h)*_BumpScale;
        half3 softTS = half3(xy,sqrt(saturate(1.0h-dot(xy,xy))));
        half3 n = NormalizeNormalPerPixel(input.normalWS);
        half3 b = cross(n,s.tangent)*input.tangentWS.w;
        half3 softWS = NormalizeNormalPerPixel(TransformTangentToWorld(softTS,half3x3(s.tangent,b,n)));
        s.diffuseNormal = SafeNormalize(lerp(softWS,s.normal,lerp(1.0h,packed.r,_UsePackedMap)));
        s.metallic = 0;
    }
    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
    half externalShadow = 1.0h;
    half3 externalRim = 0, externalGI = 0;
    if (_EndfieldExternalFlags.x > 0.5 && _ExternalSelfShadow > 0)
        externalShadow *= lerp(1.0h,SAMPLE_TEXTURE2D_X(_EndfieldSelfShadowTexture,sampler_LinearClamp,screenUV).r,_ExternalSelfShadow);
    if (_EndfieldExternalFlags.z > 0.5 && _ExternalHairShadow > 0 && _MaterialType > 1.5h && _MaterialType < 2.5h)
        externalShadow *= lerp(1.0h,SAMPLE_TEXTURE2D_X(_EndfieldHairShadowTexture,sampler_LinearClamp,screenUV).r,_ExternalHairShadow);
    if (_EndfieldExternalFlags.y > 0.5 && _ExternalScreenRim > 0)
        externalRim = SAMPLE_TEXTURE2D_X(_EndfieldScreenRimTexture,sampler_LinearClamp,screenUV).rgb * _ExternalScreenRim;
    if (_EndfieldExternalFlags.w > 0.5 && _ExternalGI > 0)
        externalGI = SAMPLE_TEXTURE2D_X(_EndfieldGITexture,sampler_LinearClamp,screenUV).rgb * _ExternalGI;
    InputData inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
    inputData.normalWS = s.normal;
    inputData.viewDirectionWS = s.view;
    inputData.normalizedScreenSpaceUV = screenUV;
    inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN) && !defined(_SURFACE_TYPE_TRANSPARENT)
        inputData.shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
    #endif
    Light mainLight = GetMainLight(inputData.shadowCoord,input.positionWS,half4(1,1,1,1));
    half3 diffuse = 0, specular = 0;
    uint meshLayers = GetMeshRenderingLayer();
    #ifdef _LIGHT_LAYERS
    if (IsMatchingLightLayer(mainLight.layerMask,meshLayers))
    #endif
        EndfieldEvaluateLight(s,mainLight,externalShadow,diffuse,specular);
    // PerVertex URP assets still use per-pixel toon/specular evaluation to preserve material response.
    #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
        #if USE_CLUSTER_LIGHT_LOOP
        UNITY_LOOP for (uint lightIndex=0; lightIndex<min(URP_FP_DIRECTIONAL_LIGHTS_COUNT,MAX_VISIBLE_LIGHTS); lightIndex++)
        {
            CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
            Light light = GetAdditionalLight(lightIndex,input.positionWS,half4(1,1,1,1));
            #ifdef _LIGHT_LAYERS
            if (!IsMatchingLightLayer(light.layerMask,meshLayers)) continue;
            #endif
            half3 d,sp; EndfieldEvaluateLight(s,light,1,d,sp); diffuse+=d; specular+=sp;
        }
        #endif
        uint pixelLightCount = GetAdditionalLightsCount();
        LIGHT_LOOP_BEGIN(pixelLightCount)
            Light light = GetAdditionalLight(lightIndex,input.positionWS,half4(1,1,1,1));
            #ifdef _LIGHT_LAYERS
            if (!IsMatchingLightLayer(light.layerMask,meshLayers)) continue;
            #endif
            half3 d,sp; EndfieldEvaluateLight(s,light,1,d,sp); diffuse+=d; specular+=sp;
        LIGHT_LOOP_END
    #endif
    AmbientOcclusionFactor screenAO = GetScreenSpaceAmbientOcclusion(screenUV);
    diffuse *= screenAO.directAmbientOcclusion;
    half3 ambient = max(SampleSH(s.normal),0.0h) * _IndirectIntensity;
    half3 indirect = (ambient + externalGI) * s.albedo * (1.0h-s.metallic) * s.ao * screenAO.indirectAmbientOcclusion;
    half3 f0 = lerp(0.08h * s.reflectivity * _SpecColor.rgb,s.albedo,s.metallic);
    half fresnel = EndfieldPow5(1.0h-saturate(dot(s.normal,s.view)));
    indirect += GlossyEnvironmentReflection(reflect(-s.view,s.normal),input.positionWS,s.roughness,s.ao,screenUV)
        * lerp(f0,1.0h.xxx,fresnel) * _SpecularStrength;
    half3 emission = SAMPLE_TEXTURE2D(_EmissionMap,sampler_EmissionMap,s.uv).rgb * _EmissionColor.rgb * _EmissionStrength;
    half3 rim = _RimColor.rgb * pow(1.0h-saturate(dot(s.normal,s.view)),_RimPower) * _RimStrength;
    half3 color = diffuse + specular + indirect + emission + rim + externalRim;
    if (_MaterialType > 1.5h && _MaterialType < 2.5h && _FaceHighlightStrength > 0.0h)
    {
        half mask = SAMPLE_TEXTURE2D_LOD(_FaceHighlightMap,sampler_FaceHighlightMap,s.uv,0).r;
        half3 halfVector = SafeNormalize(mainLight.direction + s.view);
        half highlight = pow(saturate(dot(s.normal,halfVector)),1.0h/max(_FaceHighlightRange,0.001h));
        color += mask * highlight * _FaceHighlightStrength * _SpecColor.rgb;
    }
    if (_MaterialType > 3.5h && _MaterialType < 4.5h)
    {
        half3 vn = TransformWorldToViewDir(s.normal);
        half2 matcapUV = vn.xy * (0.5h * _EyeMatcapNormalScale) + 0.5h;
        color += SAMPLE_TEXTURE2D(_EyeMatcap,sampler_LinearClamp,matcapUV).rgb*_EyeMatcapStrength;
        half3 eyeHalf = SafeNormalize(mainLight.direction + s.view);
        half eyeHighlight = pow(saturate(dot(s.normal, eyeHalf)), 48.0h)
            * _EyeHighlightStrength;
        half eyeScatter = pow(1.0h - saturate(dot(s.normal, s.view)), 2.0h)
            * saturate(-dot(s.normal, mainLight.direction)) * _EyeScatteringStrength;
        color += _EyeHighlightColor.rgb * eyeHighlight + _EyeScatteringColor.rgb * eyeScatter;
    }
    if (_MaterialType < 1.5h && _MatcapStrength > 0.0h)
    {
        half3 reflection = reflect(-s.view, s.normal);
        half3 viewReflection = TransformWorldToViewDir(reflection);
        half2 matcapUV = saturate(viewReflection.xy * 0.5h + 0.5h);
        half3 matcap = SAMPLE_TEXTURE2D(_MatcapMap, sampler_MatcapMap, matcapUV).rgb * _MatcapColor.rgb;
        color += matcap * _MatcapStrength * (0.25h + 0.75h * saturate(dot(s.normal, s.view)));
        if (_Iridescence > 0.0h)
        {
            half phase = pow(1.0h - saturate(dot(s.normal, s.view)), max(_IridescencePower, 0.1h));
            half3 spectral = half3(phase, saturate(1.0h - abs(phase - 0.5h) * 2.0h), 1.0h - phase);
            color += spectral * _Iridescence * _MatcapStrength;
        }
    }
    if (_MaterialType > 4.5h) color = s.albedo;
    if (_DebugMode > 0.5h && _DebugMode < 1.5h) return half4(s.albedo,1);
    if (_DebugMode > 1.5h && _DebugMode < 2.5h) return half4(s.normal*0.5h+0.5h,1);
    if (_DebugMode > 2.5h && _DebugMode < 3.5h) return half4(packed.rgb,1);
    if (_DebugMode > 3.5h && _DebugMode < 4.5h) return half4(diffuse+indirect,1);
    if (_DebugMode > 4.5h && _DebugMode < 5.5h) return half4(specular,1);
    if (_DebugMode > 5.5h && _DebugMode < 6.5h) return half4(EndfieldFaceSDF(s.uv,mainLight.direction).xxx,1);
    if (_DebugMode > 6.5h && _DebugMode < 7.5h) return half4(s.ao.xxx,1);
    if (_DebugMode > 7.5h && _DebugMode < 8.5h) return half4(externalShadow,externalRim.r,externalGI.r,1);
    if (_DebugMode > 8.5h && _DebugMode < 9.5h) return half4(mainLight.shadowAttenuation.xxx,1);
    if (_DebugMode > 9.5h && _DebugMode < 10.5h) return half4(s.roughness.xxx,1);
    if (_DebugMode > 10.5h) return half4(EndfieldSkinLookup(s.albedo),1);
    return half4(MixFog(color,input.fog),_Surface > 0.5h ? s.alpha : 1.0h);
}
#endif
