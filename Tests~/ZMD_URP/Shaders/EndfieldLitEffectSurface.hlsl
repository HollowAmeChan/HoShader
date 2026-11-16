#ifndef ENDFIELD_LIT_EFFECT_SURFACE_INCLUDED
#define ENDFIELD_LIT_EFFECT_SURFACE_INCLUDED

// Independent surface/packing research helper. This is not a production
// lighting model: MRT0 contains emitted radiance and MRT4 contains albedo.
// The adapter supplies the seven ENDFIELD_LIT_SAMPLE_* operations below.
struct EndfieldLitEffectParameters
{
    float _NormalScale, _RoughnessMin, _RoughnessMax, _OcclusionStrength;
    float _TwoSidedNormal, _BaseUVSet, _BasePbrMapUVSet, _TAAUNormalBiasReverse;
    float _BaseTextureMapCount, _BaseColorTintCover, _Metallic, _BaseColorBrighterScale;
    float _AntiFlicker, _TaauMaskModeValue;
    float4 _BaseColor, _BaseColorMap_ST, _NormalMap_ST;
    float _ParallaxStrength;
    uint _ParallaxMarchNum;
    float _ParallaxTilling, _ParallaxAnimSpeed, _ParallaxAnimRandom;
    float _ParallaxMinBrightness, _ParallaxFresnelStrength, _ParallaxIgnorePostExposure;
    float _ParallaxMaskChannel, _ParallaxMapUVType, _ParallaxMaskByLayerBlend;
    float _ParallaxNoiseMapTilling, _ParallaxCharPos, _ParallaxBrightOuterRadius;
    float _ParallaxBrightInnerRadius, _ParallaxBrightStrength, _UseParallaxMask;
    float _ParallaxIntensity;
    float4 _ParallaxColor, _ParallaxColorDark;
    float _IgnorePostExposure, _AlbedoAffectEmissive, _EnableEmissiveAlbedo;
    float _EmissiveNoMapUseFresnel, _EmissiveFresnelBias, _EmissiveFresnelPower;
    float _EmissiveFresnelVertexG, _EmissiveFresnelUseVertexNormal;
    float4 _EmissiveColor, _EmissiveFresnelColor;
    float _EmissiveUVSet, _EmissiveType, _EmissiveRemap;
    float4 _EmissiveColorG, _EmissiveColorB, _EmissiveColorA;
    float4 _EmissiveSpeed, _EmissiveMap_ST;
};

struct EndfieldLitEffectFrame
{
    // Matrices retain the original raw float4 rows. World reconstruction is
    // mul(float4(ndc.xy, deviceZ, 1), inverseViewProjection).
    float4x4 inverseViewProjection;
    float4x4 view;
    float4 cameraPosition, screenSize, vfxParams0, vfxParams2;
    float globalMipBias, globalMipBiasPow2, exposureY, orthographic;
    float useSubsurfaceProfile, subsurfaceProfile;
};

struct EndfieldLitEffectInput
{
    float4 positionSS;
    float2 uv0, uv1;
    float3 vertexNormal;
    float4 tangent;
    float vertexColorG;
    float3 currentClipXYW, previousClipXYW;
    float3 objectTranslation;
    float4 lodFade, instanceEmissiveColor, instanceEmissiveAlbedo;
    float instanceEmissionDisable;
    bool frontFace;
};

struct EndfieldLitEffectSurface
{
    float3 baseColor, normalWS;
    float metallic, roughness, occlusion;
    float3 parallaxRadiance, emissiveRadiance;
    float parallaxMask;
};

struct EndfieldLitEffectGBuffer
{
    float4 emission : SV_Target0;
    float4 motionTaa : SV_Target1;
    float4 metallicAoProfile : SV_Target2;
    float4 normalRoughnessProfile : SV_Target3;
    float4 baseColor : SV_Target4;
};

float3 EndfieldLitEffectWorldPosition(EndfieldLitEffectInput i, EndfieldLitEffectFrame f)
{
    float2 ndc = mad(i.positionSS.xy * f.screenSize.zw, float2(2, -2), float2(-1, 1));
    float4 worldH = mul(float4(ndc, i.positionSS.z, 1), f.inverseViewProjection);
    return worldH.xyz / worldH.w;
}

float3 EndfieldLitEffectViewDirection(float3 worldPosition, EndfieldLitEffectFrame f)
{
    float3 v = f.orthographic == 0 ? f.cameraPosition.xyz - worldPosition
        : float3(f.view[0].z, f.view[1].z, f.view[2].z);
    return v * rsqrt(max(dot(v, v), 1e-8));
}

float EndfieldLitEffectSmooth01(float t) { return t * t * mad(t, -2, 3); }

float3 EndfieldLitEffectParallax(EndfieldLitEffectInput i, EndfieldLitEffectParameters p,
    EndfieldLitEffectFrame f, float3 worldPosition, float3 viewDirection,
    float3 bitangent, float3 normalWS, float mask)
{
    if (!(mask > 0.01)) return 0;
    float3 tangentView = float3(dot(i.tangent.xyz, viewDirection),
        dot(bitangent, viewDirection), dot(i.vertexNormal, viewDirection));
    tangentView *= rsqrt(dot(tangentView, tangentView));
    float marchCount = min(float(p._ParallaxMarchNum), 20.0);
    float layerStep = 1.0 / marchCount;
    float2 ray = ((tangentView.xy / (tangentView.z + 0.42))
        / max(tangentView.z, 0.001)) * -p._ParallaxStrength;
    float2 rayStep = layerStep * ray;
    float2 uv = mad(p._ParallaxMapUVType, i.uv1 - i.uv0, i.uv0);
    // The source deliberately derives gradients from UV0, even when UV1 is
    // selected and independently of parallax/noise tiling.
    float2 dx = ddx_coarse(i.uv0) * f.globalMipBiasPow2;
    float2 dy = ddy_coarse(i.uv0) * f.globalMipBiasPow2;
    float2 offset = rayStep, previousOffset = 0;
    float height = 1.0 - layerStep, previousHeight = 1.0;
    float previousNoise = 0, currentNoise = 0;
    float stepIndex = 0;
    [loop] for (;;)
    {
        if (!(stepIndex < marchCount + 1.0))
        {
            currentNoise = previousNoise;
            break;
        }
        currentNoise = ENDFIELD_LIT_SAMPLE_NOISE(mad(uv, p._ParallaxNoiseMapTilling, offset), dx, dy).x;
        if (height < currentNoise) break;
        previousNoise = currentNoise;
        previousHeight = height;
        previousOffset = offset;
        height -= layerStep;
        offset = mad(ray, layerStep, offset);
        stepIndex += 1.0;
    }
    float intersection = (previousNoise - previousHeight)
        / (-previousHeight + (height + (previousNoise - currentNoise)));
    float2 hitUV = (uv + mad(rayStep, intersection, previousOffset)) * p._ParallaxTilling;
    float pattern = ENDFIELD_LIT_SAMPLE_PARALLAX(hitUV, f.globalMipBias).y;
    float fresnel = exp2(log2(max(saturate(dot(viewDirection, normalWS)), 0.001))
        * floor(p._ParallaxFresnelStrength)) * (mask * mask);
    float characterT = saturate((length(worldPosition - f.vfxParams0.xyz)
        - p._ParallaxBrightOuterRadius) / (p._ParallaxBrightInnerRadius - p._ParallaxBrightOuterRadius));
    float characterBrightness = p._ParallaxCharPos != 0
        ? EndfieldLitEffectSmooth01(characterT) * p._ParallaxBrightStrength : 0;
    float localT = saturate((length(worldPosition.xz - f.vfxParams2.xy) - f.vfxParams2.z)
        / -f.vfxParams2.z);
    float oneMinusMinimum = 1.0 - p._ParallaxMinBrightness;
    float phase = mad(f.vfxParams0.w * p._ParallaxAnimSpeed, 0.05,
        ((i.objectTranslation.y + i.objectTranslation.x) + i.objectTranslation.z) * p._ParallaxAnimRandom);
    // Preserve the source division; do not silently regularize the authored
    // singular MinBrightness=1 setting in an expression equivalence helper.
    float pulse = oneMinusMinimum * ((1.0 + p._ParallaxMinBrightness) / oneMinusMinimum + cos(phase));
    float brightness = mad(EndfieldLitEffectSmooth01(localT), f.vfxParams2.w,
        mad(pulse, 0.5, characterBrightness));
    float3 color = mad(pattern, p._ParallaxColor.rgb - p._ParallaxColorDark.rgb, p._ParallaxColorDark.rgb);
    float exposure = p._ParallaxIgnorePostExposure != 0 ? f.exposureY : 1;
    return exposure * min(max(brightness * (fresnel * color), 0), 1000) * p._ParallaxIntensity;
}

EndfieldLitEffectSurface EndfieldLitEffectEvaluate(EndfieldLitEffectInput i,
    EndfieldLitEffectParameters p, EndfieldLitEffectFrame f, bool emissiveMap)
{
    EndfieldLitEffectSurface s = (EndfieldLitEffectSurface)0;
    float tangentSign = i.tangent.w > 0 ? 1.0 : -1.0;
    float3 bitangent = tangentSign * cross(i.vertexNormal, i.tangent.xyz);
    float2 uvDelta = i.uv1 - i.uv0;
    float2 baseUV = mad(mad(p._BaseUVSet, uvDelta, i.uv0), p._BaseColorMap_ST.xy, p._BaseColorMap_ST.zw);
    float2 pbrUV = mad(mad(p._BasePbrMapUVSet, uvDelta, i.uv0), p._NormalMap_ST.xy, p._NormalMap_ST.zw);
    float4 baseSample = ENDFIELD_LIT_SAMPLE_BASE(baseUV, f.globalMipBias);
    float4 normalSample = ENDFIELD_LIT_SAMPLE_NORMAL(pbrUV, f.globalMipBias + p._TAAUNormalBiasReverse);
    float4 mro = ENDFIELD_LIT_SAMPLE_MRO(pbrUV, f.globalMipBias);
    float2 normalXY = mad(float2(normalSample.x * normalSample.w, normalSample.y), 2, -1);
    float normalZ = max(sqrt(1.0 - min(dot(normalXY, normalXY), 1.0)), 1e-16);
    float3 mappedNormal = mad(i.vertexNormal, normalZ,
        mad(i.tangent.xyz, normalXY.x * p._NormalScale, bitangent * (normalXY.y * p._NormalScale)));
    float faceSign = i.frontFace ? 1.0 : (p._TwoSidedNormal > 0 ? -1.0 : 1.0);
    float3 faceNormal = mad(i.vertexNormal, normalZ * faceSign,
        mad(i.tangent.xyz, normalXY.x * p._NormalScale, bitangent * (normalXY.y * p._NormalScale)));
    s.normalWS = faceNormal * rsqrt(max(dot(faceNormal, faceNormal), 1.17549435e-38));
    float3 albedo = saturate((baseSample.rgb * p._BaseColor.rgb) * p._BaseColorBrighterScale);
    albedo = mad(p._BaseColorTintCover, p._BaseColor.rgb - albedo, albedo);
    s.baseColor = albedo;
    s.metallic = mad(saturate(p._BaseTextureMapCount - 1), p._Metallic - mro.x, mro.x);
    s.roughness = mad(mro.y, p._RoughnessMax - p._RoughnessMin, p._RoughnessMin);
    s.occlusion = mad(p._OcclusionStrength, mro.z - 1, 1);
    float3 worldPosition = EndfieldLitEffectWorldPosition(i, f);
    float3 viewDirection = EndfieldLitEffectViewDirection(worldPosition, f);
    if (p._UseParallaxMask != 0)
    {
        float maskSample = ENDFIELD_LIT_SAMPLE_MASK(i.uv1, f.globalMipBias).x;
        s.parallaxMask = mad(p._UseParallaxMask, maskSample - baseSample.a * p._BaseColor.a,
            baseSample.a * p._BaseColor.a);
    }
    else
    {
        float maskSample = mad(saturate(p._ParallaxMaskChannel - 1), mro.w - baseSample.w, baseSample.w);
        s.parallaxMask = mad(p._ParallaxMaskByLayerBlend, -maskSample, maskSample);
    }
    s.parallaxRadiance = EndfieldLitEffectParallax(i, p, f, worldPosition,
        viewDirection, bitangent, s.normalWS, s.parallaxMask);
    if (emissiveMap)
    {
        float2 emissiveUV = mad(p._EmissiveSpeed.xy, f.vfxParams0.w,
            mad(mad(p._EmissiveUVSet, uvDelta, i.uv0), p._EmissiveMap_ST.xy, p._EmissiveMap_ST.zw));
        float4 sample = ENDFIELD_LIT_SAMPLE_EMISSIVE(emissiveUV, f.globalMipBias);
        float3 mainColor = mad(i.instanceEmissiveColor.w,
            i.instanceEmissiveColor.rgb - p._EmissiveColor.rgb, p._EmissiveColor.rgb);
        float3 emit = mad(mainColor, sample.r,
            mad(p._EmissiveColorA.rgb, sample.a, mad(p._EmissiveColorG.rgb, sample.g,
                sample.b * p._EmissiveColorB.rgb)) * p._EmissiveType);
        float instanceMask = (sample.r >= 0.1 ? 1.0 : 0.0) * i.instanceEmissiveAlbedo.w;
        float3 albedoScale = mad(i.instanceEmissiveAlbedo.rgb,
            instanceMask * p._EnableEmissiveAlbedo, mad(-instanceMask, p._EnableEmissiveAlbedo, 1));
        s.baseColor = albedo * albedoScale;
        if (p._EmissiveNoMapUseFresnel > 0.5)
        {
            float3 n = mappedNormal * rsqrt(dot(mappedNormal, mappedNormal));
            n = mad(p._EmissiveFresnelUseVertexNormal, i.vertexNormal - n, n);
            float rim = (1.0 - exp2(log2(saturate(abs(dot(viewDirection, n))
                + p._EmissiveFresnelBias)) * p._EmissiveFresnelPower))
                * mad(p._EmissiveFresnelVertexG, i.vertexColorG - 1, 1);
            emit = mad(p._EmissiveFresnelColor.rgb, rim, emit);
        }
        float exposure = mad(f.exposureY, p._IgnorePostExposure, 1.0 - p._IgnorePostExposure);
        float3 albedoFactor = mad(p._AlbedoAffectEmissive, mad(-albedo, albedoScale, 1), s.baseColor);
        s.emissiveRadiance = (exposure * ((1.0 - i.instanceEmissionDisable) * (albedoFactor * emit))) * p._EmissiveRemap;
    }
    return s;
}

EndfieldLitEffectGBuffer EndfieldLitEffectPackGBuffer(EndfieldLitEffectSurface s,
    EndfieldLitEffectInput i, EndfieldLitEffectParameters p, EndfieldLitEffectFrame f)
{
    EndfieldLitEffectGBuffer o;
    o.emission = float4(s.parallaxRadiance + s.emissiveRadiance, 0.5);
    float2 delta = i.currentClipXYW.xy / max(i.currentClipXYW.z, 1e-8)
        - i.previousClipXYW.xy / max(i.previousClipXYW.z, 1e-8);
    float2 motion = mad(sqrt(sqrt(abs(delta * float2(0.5, -0.5))))
        * sign(delta * float2(1, -1)), 0.5, 0.5);
    float reset = max(i.lodFade.z, i.lodFade.y) > 0.10000002384185791 ? 1.0 : 0.0;
    float mode = mad(reset, 0.7 - p._TaauMaskModeValue, p._TaauMaskModeValue);
    o.motionTaa = float4(mad(reset, 0.5 - motion, motion), mode > 0 ? 1 : p._AntiFlicker, mode);
    uint profile = uint(f.useSubsurfaceProfile > 0.5 ? f.subsurfaceProfile : 0);
    o.metallicAoProfile = float4(s.metallic, s.occlusion, 0, float(profile >> 2u) * (1.0 / 3.0));
    float3 n = s.normalWS * rsqrt(dot(s.normalWS, s.normalWS));
    float2 oct = n.xz / dot(abs(n), float3(1, 1, 1));
    float2 octSign = float2(oct.x >= 0 ? 1 : -1, oct.y >= 0 ? 1 : -1);
    if (n.y <= 0) oct = octSign * (1.0 - abs(oct.yx));
    o.normalRoughnessProfile = float4(mad(oct, 0.5, 0.5), s.roughness, float(profile & 3u) * (1.0 / 3.0));
    o.baseColor = float4(s.baseColor, 0);
    return o;
}

// Future adapters consume Surface through a separately audited deferred-light
// contract. Original VAT vertex animation is also a separate input adapter;
// neither capability is inferred from a passing pixel-surface comparison.
#endif
