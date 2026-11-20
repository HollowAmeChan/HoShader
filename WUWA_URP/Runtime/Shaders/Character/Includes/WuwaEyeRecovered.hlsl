#ifndef HOSHADER_WUWA_EYE_RECOVERED_INCLUDED
#define HOSHADER_WUWA_EYE_RECOVERED_INCLUDED

#include "WuwaHairFaceRecovered.hlsl"
#include "WuwaNativeLighting.hlsl"

// Active preview path of PS 8d816b58e6790376, draw127. Caller declares
// _EyeSecondLightTex (native t0), _EyeHeightLightMap (t1), _MainTex (t2),
// _VariantMaskTex (t3), each with its sampler_<texture> sampler.
// These functions accept original native UVs. PNG sampling flips their Y once.
float2 WuwaEyeParallax(float2 nativeUV, float2 rayOffset, float layerCount)
{
    float2 delta = rayOffset / layerCount;
    float layerDelta = rcp(layerCount);
    float2 offset = 0.0;
    float layer = 1.0;
    float previousLayer = 1.0;
    float previousHeight = 1.0;
    float2 uvDx = ddx(nativeUV);
    float2 uvDy = ddy(nativeUV);
    uvDx.y = -uvDx.y;
    uvDy.y = -uvDy.y;
    int sampleCount = (int)floor(layerCount) + 2;
    [loop]
    for (int index = 0; index < sampleCount; ++index)
    {
        // Matched ASM sample_d uses float2 derivatives. The HLSL decompiler
        // incorrectly prints a scalar derivative for this instruction.
        float height = SAMPLE_TEXTURE2D_GRAD(_EyeHeightLightMap,
            sampler_EyeHeightLightMap, WuwaHairFaceTextureUV(nativeUV + offset),
            uvDx, uvDy).g;
        if (layer < height)
        {
            float crossing = (height - layer)
                / (previousLayer - previousHeight + height - layer);
            offset -= crossing * delta;
            break;
        }
        previousLayer = layer;
        previousHeight = height;
        layer -= layerDelta;
        offset += delta;
    }
    return nativeUV + offset;
}

float2 WuwaEyeSecondLightUV(float2 nativeUV, float vertexColorG,
    float4 materialCB[192])
{
    // The captured UseEyeScaleTransition=0 and LightShakPositionXY=0 remove
    // the time-dependent scale/jitter while retaining the static light atlas.
    float2 scale = (materialCB[43].xy - materialCB[44].xy) * materialCB[111].z;
    float2 position = lerp(materialCB[46].xy, materialCB[47].xy, vertexColorG)
        + materialCB[48].xy + float2(0.05, 0.0);
    float2 p = (nativeUV - position) / scale;
    float sine, cosine;
    sincos(materialCB[114].y, sine, cosine);
    return float2(cosine * p.x - sine * p.y, sine * p.x + cosine * p.y) + 0.5;
}

float WuwaEyeNativeShadow(float2 sdfUV, float mainAlpha, float3 nativeLightDir,
    float4 primitiveCB[64], float4 materialCB[192])
{
    float2 headLight = WuwaFaceNativeHeadLight(nativeLightDir, primitiveCB);
    float overrideAngle = primitiveCB[29].w;
    float overrideHalf = saturate(2.0 * WuwaHairFaceSignedFrac(floor(overrideAngle) * 0.5));
    float mirror = lerp(headLight.y <= 0.0 ? 1.0 : 0.0,
        overrideHalf, primitiveCB[30].x);
    float2 uv = float2(lerp(sdfUV.x, 1.0 - sdfUV.x, mirror), sdfUV.y);
    float2 pitchUV = float2(sdfUV.x,
        sdfUV.y * 0.5 + (materialCB[134].y >= 0.0 ? 0.0 : 0.5));
    uv = lerp(uv, pitchUV, materialCB[134].z >= 0.001 ? 1.0 : 0.0);
    float4 sdf = SAMPLE_TEXTURE2D(_VariantMaskTex, sampler_VariantMaskTex,
        WuwaHairFaceTextureUV(uv));
    float signedAngle = WuwaHairFaceSignedFrac(overrideAngle);
    float overrideThreshold = overrideHalf * (1.0 - 2.0 * signedAngle) + signedAngle;
    float threshold = lerp(0.5 * (1.0 - headLight.x),
        overrideThreshold, primitiveCB[30].x);
    float rawShadow = 0.25 * (sdf.r + sdf.a) + 0.5 * threshold;
    float sdfShadow = WuwaHairFaceSmooth(rawShadow,
        materialCB[135].x, materialCB[134].w);

    float alpha = min(materialCB[132].z, mainAlpha * materialCB[122].y);
    float alphaRatio = alpha / max(0.00999999978, alpha);
    float solid = 1.0 - (1.0 - alphaRatio) * materialCB[132].w;
    float alphaShadow = (clamp(alphaRatio, 0.899999976, 1.0) - 0.899999976)
        * 9.99999809;
    return solid * (0.5 + 0.5 * alphaShadow * sdfShadow);
}

WuwaRecoveredToonData WuwaRecoverEyeSurface(float2 nativeUV, float2 sdfUV,
    float3 nativeTangentView, float vertexColorG, float3 nativeLightDir,
    float4 primitiveCB[64], float4 materialCB[192])
{
    WuwaRecoveredToonData result = (WuwaRecoveredToonData)0;
    float4 height = SAMPLE_TEXTURE2D(_EyeHeightLightMap,
        sampler_EyeHeightLightMap, WuwaHairFaceTextureUV(nativeUV));
    float2 highlightUV = (nativeUV - materialCB[52].xy) / materialCB[51].xy + 0.5;
    float highlight = SAMPLE_TEXTURE2D(_EyeHeightLightMap,
        sampler_EyeHeightLightMap, WuwaHairFaceTextureUV(highlightUV)).r;
    highlight *= WuwaHairFaceSmooth(1.0 - height.a, 0.0, materialCB[116].y);

    float3 viewOffset = lerp(float3(materialCB[57].x, materialCB[117].xy),
        materialCB[56].xyz, vertexColorG);
    float3 view = nativeTangentView + viewOffset;
    float2 rayOffset = -view.xy / view.z * (materialCB[116].w * (1.0 - height.g));
    float layerCount = min(1.0, abs(nativeTangentView.z)) * 4.0 + 4.0;
    float2 parallaxUV = WuwaEyeParallax(nativeUV, rayOffset, layerCount);
    float scaleWeight = WuwaNativeLightingSmooth((0.899999976 - height.g) * 1.42857146);
    float2 mainUV = (parallaxUV - 0.5)
        * lerp(1.0, materialCB[60].xy, scaleWeight) + 0.5;
    float4 main = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, WuwaHairFaceTextureUV(mainUV));
    float3 baseColor = main.rgb * materialCB[62].rgb
        + materialCB[54].rgb * highlight * materialCB[116].z;

    float2 shapeUV = nativeUV - (materialCB[48].xy + materialCB[118].yz);
    float2 rotatedShape = float2(dot(shapeUV, materialCB[63].xy),
        dot(shapeUV, materialCB[64].xy));
    rotatedShape *= (materialCB[65].xy + materialCB[66].xy) * materialCB[111].z;
    float radius = length(rotatedShape);
    float core = saturate(100000.0 * (1.0 - 2.0 * radius));
    float edge = saturate(1.88679242 * (1.0 - 1.53846157 * radius));
    edge = 1.0 - abs(2.0 * edge - 1.0);
    edge = WuwaHairFaceSmooth(edge, materialCB[121].z, materialCB[121].y);
    float3 procedural = lerp(baseColor + core, materialCB[68].rgb, edge);
    procedural = lerp(baseColor, procedural, materialCB[121].w);
    float2 second = SAMPLE_TEXTURE2D(_EyeSecondLightTex, sampler_EyeSecondLightTex,
        WuwaHairFaceTextureUV(WuwaEyeSecondLightUV(nativeUV, vertexColorG, materialCB))).rg;
    procedural = lerp(procedural, materialCB[70].rgb, second.r);
    procedural = lerp(procedural, materialCB[73].rgb, second.g);
    baseColor = lerp(procedural, baseColor, materialCB[114].w);

    result.baseColor = WuwaHairFaceDesaturate(baseColor, materialCB[123].z);
    result.subsurfaceColor = saturate(WuwaHairFaceDesaturate(materialCB[93].rgb,
        materialCB[123].z));
    result.materialShadow = WuwaEyeNativeShadow(sdfUV, main.a, nativeLightDir,
        primitiveCB, materialCB);
    // Captured cb5[74]/[80]/[81]/[41].rgb=0 and cb4[4].z=0 make MRT0 exactly 0.
    // Height light and procedural highlights belong in MRT3; do not add emission.
    result.emission = 0.0;
    result.rampUV = mainUV;
    return result;
}

#endif
