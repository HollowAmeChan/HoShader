#ifndef INCLUDED_HOSHADER_GEM_BIRP_TRANSPARENT_CORE
#define INCLUDED_HOSHADER_GEM_BIRP_TRANSPARENT_CORE

#define GEM_SAMPLE_MASK_TEXTURE(textureName, uv) UNITY_SAMPLE_TEX2D_SAMPLER(textureName, _OpacityMaskTex, uv)

struct GemPositionInputs
{
    float3 positionWS;
    float4 positionCS;
};

struct GemNormalInputs
{
    float3 normalWS;
    float3 tangentWS;
    float3 bitangentWS;
};

struct GemLight
{
    half3 direction;
    half3 color;
    half distanceAttenuation;
    half shadowAttenuation;
};

half3 GemSafeNormalize(float3 value)
{
    return normalize(value + 1e-8);
}

float GemOddNegativeScale()
{
    return unity_WorldTransformParams.w;
}

GemPositionInputs GemGetVertexPositionInputs(float3 positionOS)
{
    GemPositionInputs result;
    result.positionWS = mul(unity_ObjectToWorld, float4(positionOS, 1.0)).xyz;
    result.positionCS = UnityObjectToClipPos(float4(positionOS, 1.0));
    return result;
}

GemNormalInputs GemGetVertexNormalInputs(float3 normalOS, float4 tangentOS)
{
    GemNormalInputs result;
    result.normalWS = GemSafeNormalize(UnityObjectToWorldNormal(normalOS));
    result.tangentWS = GemSafeNormalize(mul((float3x3)unity_ObjectToWorld, tangentOS.xyz));
    result.bitangentWS = GemSafeNormalize(
        cross(result.normalWS, result.tangentWS) * tangentOS.w * GemOddNegativeScale());
    return result;
}

GemLight GemGetMainLight(float3 positionWS)
{
    GemLight result;
    bool directional = abs(_WorldSpaceLightPos0.w) < 0.5;
    float3 lightVector = directional
        ? _WorldSpaceLightPos0.xyz
        : (_WorldSpaceLightPos0.xyz - positionWS);
    result.direction = GemSafeNormalize(lightVector);
    result.color = _LightColor0.rgb;
    result.distanceAttenuation = 1.0h;
    result.shadowAttenuation = 1.0h;
    return result;
}

uint GemGetAdditionalLightsCount()
{
    #if defined(VERTEXLIGHT_ON)
        return 4u;
    #else
        return 0u;
    #endif
}

GemLight GemGetAdditionalLight(uint lightIndex, float3 positionWS)
{
    GemLight result = (GemLight)0;
    #if defined(VERTEXLIGHT_ON)
        float3 lightPosition = float3(
            unity_4LightPosX0[lightIndex],
            unity_4LightPosY0[lightIndex],
            unity_4LightPosZ0[lightIndex]);
        float3 lightVector = lightPosition - positionWS;
        float distanceSquared = max(dot(lightVector, lightVector), 0.0001);
        result.direction = GemSafeNormalize(lightVector);
        result.distanceAttenuation = rcp(1.0h + distanceSquared * unity_4LightAtten0[lightIndex]);
        result.color = unity_LightColor[lightIndex].rgb;
        result.shadowAttenuation = 1.0h;
    #endif
    return result;
}

half3 GemSampleEnvironmentReflection(float3 reflectionDirection, half perceptualRoughness, half occlusion)
{
    half reflectionMip = saturate(perceptualRoughness) * 6.0h;
    half4 encoded = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, reflectionDirection, reflectionMip);
    return DecodeHDR(encoded, unity_SpecCube0_HDR) * occlusion;
}

struct GemAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct GemVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 positionOS : TEXCOORD1;
    float3 normalWS : TEXCOORD2;
    float4 tangentWS : TEXCOORD3;
    float2 uv : TEXCOORD4;
    float4 grabPosition : TEXCOORD5;
    nointerpolation float3 facetAnchorOS : TEXCOORD6;
    nointerpolation float3 facetNormalOS : TEXCOORD7;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

struct GemMask
{
    half edges;
    half thickness;
};

struct GemSurface
{
    half3 baseColor;
    half3 normalWS;
    half3 viewDirWS;
    half alpha;
    half fresnel;
    half fieldMain;
    half fieldSecondary;
    half fieldMask;
    half edges;
    half thickness;
};

struct FieldGlow
{
    half3 field;
    half3 glow;
};

struct FiberRay
{
    float3 entryOS;
    float3 directionOS;
    float radius;
    float travelDistance;
    half coverage;
};

struct GemComponents
{
    half3 fieldGlow;
    half3 matCap;
    half3 dynamicFibers;
    half3 caustics;
    half3 fire;
};

struct GemRefractionProxy
{
    float3 directionWS;
    half tirSignal;
};

half GemClamp(half value, half minValue, half maxValue)
{
    return min(max(value, minValue), maxValue);
}

float2 GemRotate2(float2 value, float angle)
{
    float s = sin(angle);
    float c = cos(angle);
    return float2(value.x * c - value.y * s, value.x * s + value.y * c);
}

half3 GemSaturateColor(half3 color, half saturation)
{
    half luminance = dot(color, half3(0.2126h, 0.7152h, 0.0722h));
    return max(lerp(half3(luminance, luminance, luminance), color, max(saturation, 0.0h)), half3(0.0h, 0.0h, 0.0h));
}

half3 GemHueColor(half hue)
{
    half3 color = saturate(abs(frac(hue + half3(0.0h, 0.6666667h, 0.3333333h)) * 6.0h - 3.0h) - 1.0h);
    return color * color * (3.0h - 2.0h * color);
}

GemVaryings GemVert(GemAttributes input)
{
    GemVaryings output = (GemVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    GemPositionInputs positionInputs = GemGetVertexPositionInputs(input.positionOS.xyz);
    GemNormalInputs normalInputs = GemGetVertexNormalInputs(input.normalOS, input.tangentOS);
    output.positionCS = positionInputs.positionCS;
    output.positionWS = positionInputs.positionWS;
    output.positionOS = input.positionOS.xyz;
    output.normalWS = normalInputs.normalWS;
    output.tangentWS = float4(normalInputs.tangentWS, input.tangentOS.w * GemOddNegativeScale());
    output.uv = input.uv;
    output.grabPosition = ComputeGrabScreenPos(positionInputs.positionCS);
    output.facetAnchorOS = input.positionOS.xyz;
    output.facetNormalOS = input.normalOS;
    return output;
}

half4 GemSampleMain(GemVaryings input)
{
    float2 uv = input.uv * _MainTex_ST.xy + _MainTex_ST.zw;
    return tex2D(_MainTex, uv);
}

half GemSampleOpacityMask(GemVaryings input)
{
    float2 uv = input.uv * _OpacityMaskTex_ST.xy + _OpacityMaskTex_ST.zw;
    return UNITY_SAMPLE_TEX2D(_OpacityMaskTex, uv).r;
}

half3x3 GemTangentToWorld(GemVaryings input)
{
    half3 normalWS = normalize(input.normalWS);
    half3 tangentWS = normalize(input.tangentWS.xyz);
    half3 bitangentWS = normalize(cross(normalWS, tangentWS) * input.tangentWS.w);
    return half3x3(tangentWS, bitangentWS, normalWS);
}

half GemFresnel(half3 normalWS, half3 viewDirWS, half power)
{
    return pow(saturate(1.0h - dot(normalWS, viewDirWS)), max(power, 0.001h));
}

struct GemMaskCurve
{
    half power;
    half contrast;
    half offset;
};

half GemApplyMaskCurve(half value, GemMaskCurve curve)
{
    half shaped = saturate(value + curve.offset);
    shaped = pow(shaped, max(curve.power, 0.001h));
    return saturate((shaped - 0.5h) * curve.contrast + 0.5h);
}

half GemShapeMask(half value, half strength, half power, half contrast, half offset)
{
    GemMaskCurve curve;
    curve.power = power;
    curve.contrast = contrast;
    curve.offset = offset;
    return saturate(GemApplyMaskCurve(value, curve) * max(strength, 0.0h));
}

half3 GemApplyFacetNormal(GemVaryings input, half3 baseNormalWS);

half3 GemResolveNormalWS(GemVaryings input)
{
    half3 normalTS = UnpackScaleNormal(
        tex2D(_NormalMap, input.uv * _NormalMap_ST.xy + _NormalMap_ST.zw),
        _NormalStrength);
    half3 mapNormalWS = normalize(mul(normalTS, GemTangentToWorld(input)));
    half3 sphericalNormalWS = normalize(UnityObjectToWorldNormal(GemSafeNormalize(input.positionOS)));
    half3 normalWS = normalize(lerp(mapNormalWS, sphericalNormalWS, saturate(_SphericalNormalBlend)));
    #if defined(_GEM_FACET_NORMAL)
        normalWS = GemApplyFacetNormal(input, normalWS);
    #endif
    return normalWS;
}

float2 GemParallaxUVOffset(GemVaryings input, half3 viewDirWS, half parallaxScale)
{
    half3x3 tangentToWorld = GemTangentToWorld(input);
    half3 viewDirTS = mul(transpose(tangentToWorld), viewDirWS);
    float2 heightUV = input.uv * _ParallaxHeightTex_ST.xy + _ParallaxHeightTex_ST.zw;
    float height = GEM_SAMPLE_MASK_TEXTURE(_ParallaxHeightTex, heightUV).r;
    return viewDirTS.xy / max(abs(viewDirTS.z), 0.25h)
        * (height - 0.5h)
        * parallaxScale
        * _ParallaxStrength
        * 0.002;
}

#if defined(_GEM_FACET_NORMAL)
float3 GemFacetNormalHash3(float3 value)
{
    value = frac(value * float3(0.1031, 0.1030, 0.0973) + _FacetNormalSeed.xxx);
    value += dot(value, value.yzx + 33.33);
    return frac((value.xxy + value.yxx) * value.zyx);
}

float3 GemFacetNormalCellFeature(float3 cell)
{
    return lerp(0.12, 0.88, GemFacetNormalHash3(cell));
}

float3 GemFacetNormalCellDirection(float3 cell)
{
    float3 randomValue = GemFacetNormalHash3(cell + float3(17.1, 43.7, 91.3));
    return GemSafeNormalize(randomValue * 2.0 - 1.0);
}

half3 GemApplyFacetNormal(GemVaryings input, half3 baseNormalWS)
{
    half strength = GemClamp(_FacetNormalStrength, 0.0h, 1.0h);
    if (strength <= 0.0h)
    {
        return baseNormalWS;
    }

    float2 maskUV = input.uv * _FacetNormalStrengthMask_ST.xy + _FacetNormalStrengthMask_ST.zw;
    strength *= saturate(UNITY_SAMPLE_TEX2D_SAMPLER(
        _FacetNormalStrengthMask,
        _OpacityMaskTex,
        maskUV).r);
    if (strength <= 0.0h)
    {
        return baseNormalWS;
    }

    float3 scaledPosition = input.positionOS * max(_FacetNormalScale, 0.001);
    float3 baseCell = floor(scaledPosition);
    float nearestDistance = 1e8;
    float secondDistance = 1e8;
    float3 nearestCell = baseCell;
    float3 nearestFeature = scaledPosition;

    [unroll]
    for (int z = -1; z <= 1; z++)
    {
        [unroll]
        for (int y = -1; y <= 1; y++)
        {
            [unroll]
            for (int x = -1; x <= 1; x++)
            {
                float3 cell = baseCell + float3(x, y, z);
                float3 feature = cell + GemFacetNormalCellFeature(cell);
                float distanceSquared = dot(feature - scaledPosition, feature - scaledPosition);
                if (distanceSquared < nearestDistance)
                {
                    secondDistance = nearestDistance;
                    nearestDistance = distanceSquared;
                    nearestCell = cell;
                    nearestFeature = feature;
                }
                else if (distanceSquared < secondDistance)
                {
                    secondDistance = distanceSquared;
                }
            }
        }
    }

    half edgeGap = (half)(sqrt(max(secondDistance, 0.0)) - sqrt(max(nearestDistance, 0.0)));
    half edgeWidth = lerp(0.012h, 0.32h, saturate(_FacetNormalEdgeSoftness));
    half interiorMask = smoothstep(0.0h, edgeWidth, max(edgeGap, 0.0h));

    float3 baseNormalOS = GemSafeNormalize(mul((float3x3)unity_WorldToObject, baseNormalWS));
    float3 radialDirection = GemSafeNormalize(nearestFeature - scaledPosition);
    float3 randomDirection = GemFacetNormalCellDirection(nearestCell);
    float3 detailDirection = GemSafeNormalize(lerp(
        radialDirection,
        randomDirection,
        saturate(_FacetNormalRandomness)));
    float3 tangentDirection = detailDirection - baseNormalOS * dot(detailDirection, baseNormalOS);
    if (dot(tangentDirection, tangentDirection) <= 0.0001)
    {
        tangentDirection = GemSafeNormalize(cross(baseNormalOS, float3(0.0, 1.0, 0.0)));
        if (dot(tangentDirection, tangentDirection) <= 0.0001)
        {
            tangentDirection = GemSafeNormalize(cross(baseNormalOS, float3(1.0, 0.0, 0.0)));
        }
    }

    float3 detailNormalOS = GemSafeNormalize(
        baseNormalOS + tangentDirection * saturate(_FacetNormalDepth) * 1.5);
    float3 detailNormalWS = GemSafeNormalize(UnityObjectToWorldNormal(detailNormalOS));
    half blend = strength * interiorMask;
    return GemSafeNormalize(lerp(baseNormalWS, detailNormalWS, blend));
}
#endif

GemMask GemResolveMask(GemVaryings input, half3 viewDirWS)
{
    float2 parallaxOffset = GemParallaxUVOffset(input, viewDirWS, 4.0h);
    float2 edgeUV = (input.uv - parallaxOffset) * _EdgeMaskTex_ST.xy + _EdgeMaskTex_ST.zw;
    float2 thicknessUV = (input.uv - parallaxOffset) * _ThicknessMaskTex_ST.xy + _ThicknessMaskTex_ST.zw;
    half edgeMask = GEM_SAMPLE_MASK_TEXTURE(_EdgeMaskTex, edgeUV).r;
    half thicknessMask = GEM_SAMPLE_MASK_TEXTURE(_ThicknessMaskTex, thicknessUV).r;

    GemMask data;
    data.edges = GemShapeMask(edgeMask, _EdgeMaskStrength, _EdgeMaskPower, _EdgeMaskContrast, _EdgeMaskOffset);
    data.thickness = GemShapeMask(thicknessMask, _ThicknessMaskStrength, _ThicknessMaskPower, _ThicknessMaskContrast, _ThicknessMaskOffset);
    return data;
}

float3 GemObjectScale()
{
    return float3(
        length(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20)),
        length(float3(unity_ObjectToWorld._m01, unity_ObjectToWorld._m11, unity_ObjectToWorld._m21)),
        length(float3(unity_ObjectToWorld._m02, unity_ObjectToWorld._m12, unity_ObjectToWorld._m22)));
}

void GemResolveVolumeSpace(GemVaryings input, half3 normalWS, half3 viewDirWS, out float3 position, out float3 normal, out float3 viewDirection)
{
    if (_VolumeSpace < 0.5)
    {
        position = input.positionWS;
        normal = normalWS;
        viewDirection = viewDirWS;
    }
    else
    {
        float3 localPosition = input.positionOS;
        if (_VolumeSpace > 1.5)
        {
            localPosition *= GemObjectScale();
        }
        position = localPosition;
        normal = mul((float3x3)unity_WorldToObject, normalWS);
        viewDirection = mul((float3x3)unity_WorldToObject, viewDirWS);
    }

    position += _VolumeOffset.xyz;
}

half GemRefractionSurfaceNoise(GemVaryings input, half3 viewDirWS)
{
    if (_UseSurfaceNoise == 0)
    {
        return 1.0h;
    }

    half3x3 tangentToWorld = GemTangentToWorld(input);
    half3 viewDirTS = mul(transpose(tangentToWorld), viewDirWS);
    float2 uv = input.uv * _SurfaceNoise_ST.xy + _SurfaceNoise_ST.zw;
    uv -= viewDirTS.xy / max(abs(viewDirTS.z), 0.25h) * _SurfaceNoiseParallax * 0.002;
    half noise = tex2D(_SurfaceNoise, uv * _SurfaceNoiseScale).r;
    return saturate(lerp(1.0h, noise, _SurfaceNoiseStrength));
}

half2 CrystalInternalField(GemVaryings input, GemSurface surface)
{
    if (_CrackStrength <= 0.0h && _CrackEmissionStrength <= 0.0h)
    {
        return half2(0.0h, 0.0h);
    }

    float3 position;
    float3 normal;
    float3 viewDirection;
    GemResolveVolumeSpace(input, surface.normalWS, surface.viewDirWS, position, normal, viewDirection);

    float surfaceNoise = max(GemRefractionSurfaceNoise(input, surface.viewDirWS), 0.001);
    float3 rayDir = GemSafeNormalize(-viewDirection);
    float eta = saturate(1.0 - (surfaceNoise / max(_InternalRayBend, 0.001)));
    float3 bentDir = refract(rayDir, GemSafeNormalize(normal), eta);
    if (dot(bentDir, bentDir) > 0.0001)
    {
        rayDir = GemSafeNormalize(bentDir);
    }

    half mainMask = 0.0h;
    half secondaryMask = 0.0h;
    float stepDistance = _StepLength * 0.125;

    [unroll]
    for (int i = 0; i < 8; i++)
    {
        float stepT = (i + 0.5) * 0.125;
        float3 samplePosition = position + rayDir * (stepDistance * (i + 1));
        float2 uvX = samplePosition.yz * _VolumeNoiseScale;
        float2 uvY = samplePosition.zx * _VolumeNoiseScale;
        float2 uvZ = samplePosition.xy * _VolumeNoiseScale;
        half mainNoise = UNITY_SAMPLE_TEX2D(_CrackMainTex, uvX).r
            * UNITY_SAMPLE_TEX2D(_CrackMainTex, uvY).r
            * UNITY_SAMPLE_TEX2D(_CrackMainTex, uvZ).r;
        #if defined(_GEM_INTERNAL_CRACKS_DETAIL)
            half secondaryNoise = UNITY_SAMPLE_TEX2D_SAMPLER(_CrackDetailTex, _CrackMainTex, uvX).r
                * UNITY_SAMPLE_TEX2D_SAMPLER(_CrackDetailTex, _CrackMainTex, uvY).r
                * UNITY_SAMPLE_TEX2D_SAMPLER(_CrackDetailTex, _CrackMainTex, uvZ).r;
        #endif

        half stepFade = saturate(1.0h - stepT * _FieldStepFade);
        half mainSample = pow(saturate(mainNoise), max(_VolumeMainPower, 0.001h)) * _VolumeMainMultiply * 1.45h;
        mainMask += saturate(pow(saturate(mainSample), _FieldMaskPower)) * stepFade;
        #if defined(_GEM_INTERNAL_CRACKS_DETAIL)
            half secondarySample = pow(saturate(secondaryNoise), max(_VolumeSecondaryPower, 0.001h)) * _VolumeSecondaryMultiply * 2.0h;
            secondaryMask += saturate(secondarySample) * stepFade;
        #endif
    }

    return saturate(half2(mainMask, secondaryMask));
}

half CrystalGlowMask(GemSurface surface)
{
    half volumeMask = saturate(surface.fieldMain + surface.fieldSecondary * _VolumeSecondaryIntersect);
    half thicknessMask = lerp(1.0h, surface.thickness, saturate(_GlowThicknessWeight));
    half edgeMask = surface.edges * max(_GlowEdgeWeight, 0.0h);
    half fresnelMask = surface.fresnel * saturate(_GlowFresnelWeight);
    half mask = saturate(pow(saturate(volumeMask), max(_FieldMaskPower, 0.001h)) * thicknessMask + edgeMask + fresnelMask);
    half contrast = max(_GlowContrast, 0.001h);
    return saturate((mask - 0.5h) * contrast + 0.5h);
}

FieldGlow CrystalResolveFieldGlow(GemVaryings input, GemSurface surface)
{
    FieldGlow result;
    result = (FieldGlow)0;

    half volumeMask = saturate(surface.fieldMain + surface.fieldSecondary * _VolumeSecondaryIntersect);
    half glowMask = CrystalGlowMask(surface);
    half3 ramp = tex2D(_GlowRamp, float2(glowMask, 0.5)).rgb * _GlowTint.rgb;

    half crackMask = GEM_SAMPLE_MASK_TEXTURE(
        _CrackStrengthMask,
        input.uv * _CrackStrengthMask_ST.xy + _CrackStrengthMask_ST.zw).r;
    half crackWeight = GemClamp(_CrackStrength, 0.0h, 4.0h) * saturate(crackMask);
    result.field = ramp * volumeMask * crackWeight;
    result.glow = ramp * glowMask * GemClamp(_CrackEmissionStrength, 0.0h, 8.0h) * saturate(crackMask);
    return result;
}

GemSurface GemResolveSurface(GemVaryings input, half4 mainTex)
{
    GemSurface surface = (GemSurface)0;
    surface.viewDirWS = GemSafeNormalize(_WorldSpaceCameraPos - input.positionWS);
    surface.normalWS = GemResolveNormalWS(input);
    surface.fresnel = GemFresnel(surface.normalWS, surface.viewDirWS, _FresnelPower);

    half4 baseTex = mainTex * _BaseColor;
    surface.baseColor = max(baseTex.rgb, half3(0.0h, 0.0h, 0.0h));
    surface.alpha = saturate(GemSampleOpacityMask(input));

    GemMask masks = GemResolveMask(input, surface.viewDirWS);
    half2 field = half2(0.0h, 0.0h);
    #if defined(_GEM_INTERNAL_CRACKS)
        field = CrystalInternalField(input, surface);
    #endif
    surface.fieldMain = field.x;
    surface.fieldSecondary = field.y;
    surface.fieldMask = saturate(field.x + field.y * _VolumeSecondaryIntersect);
    surface.edges = masks.edges;
    surface.thickness = masks.thickness;
    return surface;
}

half3 CrystalMatCap(GemVaryings input, GemSurface surface)
{
    if (_MatCapStrength <= 0.0h)
    {
        return half3(0.0h, 0.0h, 0.0h);
    }

    half mask = GEM_SAMPLE_MASK_TEXTURE(
        _MatCapStrengthMask,
        input.uv * _MatCapStrengthMask_ST.xy + _MatCapStrengthMask_ST.zw).r;
    if (mask <= 0.0h)
    {
        return half3(0.0h, 0.0h, 0.0h);
    }

    float2 matcapUV = mul((float3x3)UNITY_MATRIX_V, normalize(surface.normalWS)).xy * 0.5 + 0.5;
    matcapUV = matcapUV * _MatCapTex_ST.xy + _MatCapTex_ST.zw;
    half3 matcap = tex2D(_MatCapTex, matcapUV).rgb * _MatCapColor.rgb;
    half edgeWeight = lerp(1.0h, surface.fresnel, saturate(_MatCapFresnel));
    return matcap * edgeWeight * saturate(mask);
}

half3 CrystalApplyMatCapBlend(half3 color, half3 matcap)
{
    half strength = GemClamp(_MatCapStrength, 0.0h, 4.0h);
    if (strength <= 0.0h)
    {
        return color;
    }

    half mode = floor(GemClamp(_MatCapBlendMode, 0.0h, 2.0h) + 0.5h);
    if (mode < 0.5h)
    {
        return color + matcap * strength;
    }

    half weight = saturate(strength);
    half3 blendColor = saturate(matcap);

    if (mode < 1.5h)
    {
        return color * lerp(half3(1.0h, 1.0h, 1.0h), blendColor, weight);
    }

    half3 base = saturate(color);
    half3 overflow = max(color - base, half3(0.0h, 0.0h, 0.0h));

    half3 screen = 1.0h - (1.0h - base) * (1.0h - blendColor);
    return overflow + lerp(base, screen, weight);
}

float2 GemSphereIntersection(float3 rayOrigin, float3 rayDirection, float radius)
{
    float b = dot(rayOrigin, rayDirection);
    float c = dot(rayOrigin, rayOrigin) - radius * radius;
    float h = b * b - c;

    if (h <= 0.0)
    {
        return float2(0.0, 0.0);
    }

    h = sqrt(h);
    return float2(-b - h, -b + h);
}

half FiberScale()
{
    return GemClamp(_FiberScale, 0.5h, 6.0h);
}

half FiberDepth()
{
    return GemClamp(_FiberDepth, 0.0h, 16.0h);
}

half FiberMode()
{
    return floor(GemClamp(_FiberMode, 0.0h, 2.0h) + 0.5h);
}

half FiberFlowSpeed()
{
    return GemClamp(_FiberFlowSpeed, 0.0h, 4.0h);
}

half FiberFlowStrength()
{
    return saturate(_FiberFlowStrength);
}

float FiberTime()
{
    return _Time.y * FiberFlowSpeed() + _FiberFlowPhase;
}

float2 FiberFoldParams(float baseFold, float baseOffset)
{
    half flowStrength = FiberFlowStrength();
    float time = FiberTime();
    float animatedFold = sin(time * 0.35432) * 0.7 + 1.5;
    float animatedOffset = -0.4 + sin(time * 0.2443) * 0.3;
    return float2(lerp(baseFold, animatedFold, flowStrength), lerp(baseOffset, animatedOffset, flowStrength));
}

float3 FiberAnimatePosition(float3 position, float stepT)
{
    half flowStrength = FiberFlowStrength();
    float time = FiberTime();
    float3 p = position;
    p.xy = GemRotate2(p.xy, sin(time * 0.177 + stepT * 2.1) * flowStrength * 0.45);
    p.yz = GemRotate2(p.yz, sin(time * 0.131 - stepT * 1.7) * flowStrength * 0.35);
    p += float3(
        sin(time * 0.35432 + position.y * 2.0 + stepT * 2.7),
        sin(time * 0.2443 + position.z * 2.3 - stepT * 2.1),
        sin(time * 0.193 + position.x * 1.7)
    ) * (0.18 * flowStrength);
    return p;
}

float3 FiberResolveSamplePosition(float3 sampleOS)
{
    float3 samplePosition = sampleOS;
    if (_FiberSpace < 0.5)
    {
        samplePosition = mul(unity_ObjectToWorld, float4(sampleOS, 1.0)).xyz;
    }
    else if (_FiberSpace > 1.5)
    {
        samplePosition *= GemObjectScale();
    }

    return samplePosition + _FiberOffset.xyz;
}

half FiberCoverage()
{
    return saturate(0.35h + FiberDepth() * 0.0625h);
}

half FiberShapeContrast()
{
    half contrast = GemClamp(_FiberSharpness, 0.25h, 8.0h);
    half slider = saturate((contrast - 0.25h) * 0.129032h);
    return lerp(0.55h, 1.85h, slider);
}

bool FiberBuildRay(GemVaryings input, GemSurface surface, out FiberRay ray)
{
    ray = (FiberRay)0;
    if (_FiberBrightness <= 0.0 || FiberDepth() <= 0.0h)
    {
        return false;
    }

    float3 cameraOS = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1.0)).xyz;
    float3 surfaceOS = input.positionOS;
    float3 rayDirectionOS = GemSafeNormalize(surfaceOS - cameraOS);
    float3 normalOS = GemSafeNormalize(mul((float3x3)unity_WorldToObject, surface.normalWS));
    normalOS = dot(normalOS, rayDirectionOS) > 0.0 ? -normalOS : normalOS;

    float surfaceNoise = max(GemRefractionSurfaceNoise(input, surface.viewDirWS), 0.001);
    float eta = saturate(1.0 - (surfaceNoise / max(_InternalRayBend, 0.001)));
    float3 refractedDirectionOS = refract(rayDirectionOS, normalOS, eta);
    if (dot(refractedDirectionOS, refractedDirectionOS) > 0.0001)
    {
        rayDirectionOS = GemSafeNormalize(refractedDirectionOS);
    }

    float radius = max(length(surfaceOS), 0.35);
    float3 entryOS = surfaceOS + rayDirectionOS * max(radius * 0.002, 0.001);
    float2 sphereHit = GemSphereIntersection(entryOS, rayDirectionOS, radius);

    ray.entryOS = entryOS;
    ray.directionOS = rayDirectionOS;
    ray.radius = radius;
    ray.coverage = FiberCoverage();
    ray.travelDistance = max(sphereHit.y, 0.0) * ray.coverage;
    return ray.travelDistance > 0.0001;
}

float FiberFractalDensity(float3 position)
{
    float2 foldParams = FiberFoldParams(0.7, -0.7);
    float3 p = position * FiberScale();
    float3 origin = p;
    float density = 0.0;

    [unroll]
    for (int i = 0; i < 6; i++)
    {
        p = foldParams.x * abs(p) / max(dot(p, p), 0.001) + foldParams.y;
        p.yz = float2(p.y * p.y - p.z * p.z, 2.0 * p.y * p.z);
        p = p.zxy;
        density += exp(-19.0 * abs(dot(p, origin)));
    }

    return saturate(density * 0.5);
}

float FiberMarbleDensity(float3 position)
{
    float3 p = position * FiberScale();
    float time = FiberTime();
    half flowStrength = FiberFlowStrength();
    float3 layerDir = normalize(float3(0.78, 0.34, 0.52));
    float3 crossDir = normalize(float3(-0.42, 0.86, 0.28));
    float lowWarp = sin(dot(p, float3(1.73, 2.11, 0.91)) + time * 0.31) * lerp(0.28, 0.85, flowStrength);
    float crossWarp = sin(dot(p, float3(-1.21, 0.73, 2.47)) - time * 0.23) * lerp(0.18, 0.55, flowStrength);
    float layer = dot(p, layerDir) + lowWarp + crossWarp * 0.55;
    float broad = 0.5 + 0.5 * sin(layer * 4.6);
    float fine = 0.5 + 0.5 * sin((layer + dot(p, crossDir) * 0.18) * 17.0 + broad * 2.4);
    float cloudy = 0.5 + 0.5 * sin(dot(p, float3(2.31, -1.17, 1.63)) * 3.1 + lowWarp * 2.0);
    float density = broad * 0.58 + fine * 0.27 + cloudy * 0.15;
    return saturate(smoothstep(0.18, 0.92, density));
}

float FiberVeinDensity(float3 position)
{
    float3 p = position * FiberScale();
    float folded = FiberFractalDensity(position * 0.75);
    float veinA = sin(dot(p, float3(7.13, 11.71, 5.41)) + folded * 4.0);
    float veinB = sin(dot(p.zxy, float3(13.31, 4.17, 8.69)) - folded * 2.5);
    float bands = 1.0 - abs(veinA * 0.65 + veinB * 0.35);
    return saturate(pow(saturate(bands), 3.0) * (0.45 + folded));
}

half FiberDensity(float3 normalizedSample, half mode)
{
    if (mode < 0.5h)
    {
        return FiberFractalDensity(normalizedSample);
    }

    if (mode < 1.5h)
    {
        return FiberMarbleDensity(normalizedSample);
    }

    return FiberVeinDensity(normalizedSample);
}

half FiberInsideMask(float3 normalizedSample, half coverage)
{
    float bodyMask = saturate(1.0 - dot(normalizedSample, normalizedSample) * 0.55);
    float shellFloor = saturate(0.22 + 0.78 * coverage);
    return saturate(max(bodyMask, shellFloor * 0.35));
}

half FiberVolumeDensity(float3 normalizedSample, float3 impuritySample, half coverage, half contrast, half mode)
{
    half densityGain = lerp(0.85h, 1.25h, coverage);
    half insideMask = FiberInsideMask(normalizedSample, coverage);
    half density = FiberDensity(impuritySample, mode);
    return pow(density * insideMask, contrast) * densityGain;
}

half FiberPhase(float3 normalizedSample, float stepT)
{
    float phaseA = sin(dot(normalizedSample, float3(11.31, 19.17, 7.73)) + stepT * 3.14159);
    float phaseB = sin(dot(normalizedSample.zxy, float3(17.41, 5.27, 13.83)) - stepT * 2.221);
    return saturate(0.5h + 0.25h * (phaseA + phaseB));
}

half3 FiberPaletteBase(half density, half phase)
{
    half variation = saturate(_FiberColorVariation);
    half paletteMask = saturate(phase * 0.55h + density * 0.45h);
    return max(lerp(_FiberMainColor.rgb, _FiberSecondaryColor.rgb, paletteMask * variation), half3(0.0h, 0.0h, 0.0h));
}

half3 FiberPaletteColor(half density, half phase)
{
    half variation = saturate(_FiberColorVariation);
    half3 paletteBase = FiberPaletteBase(density, phase);
    half3 densityProfile = half3(density * density, density, density * density * density);
    return paletteBase * lerp(half3(density, density, density), densityProfile, variation);
}

half3 FiberMarblePaletteColor(half density, half phase)
{
    half variation = saturate(_FiberColorVariation);
    half band = pow(abs(cos(density * 4.712h + phase * 1.5h)), lerp(4.0h, 16.0h, variation));
    half colorMask = saturate(lerp(phase * 0.45h + density * 0.55h, band, variation));
    half3 tint = max(lerp(_FiberMainColor.rgb, _FiberSecondaryColor.rgb, colorMask), half3(0.0h, 0.0h, 0.0h));
    return tint * lerp(density, 1.0h, band) * (0.35h + band * 0.65h);
}

half3 FiberVeinPaletteColor(half density, half phase)
{
    half variation = saturate(_FiberColorVariation);
    half veinMask = pow(saturate(density), lerp(0.55h, 1.5h, variation));
    half3 tint = max(lerp(_FiberSecondaryColor.rgb, _FiberMainColor.rgb, saturate(phase * 0.35h + density * 0.65h)), half3(0.0h, 0.0h, 0.0h));
    return tint * veinMask;
}

half3 FiberSampleColor(half density, half phase, half mode)
{
    if (mode < 0.5h)
    {
        return FiberPaletteColor(density, phase);
    }

    if (mode < 1.5h)
    {
        return FiberMarblePaletteColor(density, phase);
    }

    return FiberVeinPaletteColor(density, phase);
}

half FiberPersistence(half mode)
{
    if (mode < 0.5h)
    {
        return 0.985h;
    }

    if (mode < 1.5h)
    {
        return 0.99h;
    }

    return 0.975h;
}

half FiberStepWeight(half density, half coverage, half mode)
{
    if (mode < 1.5h && mode >= 0.5h)
    {
        return lerp(0.035h, 0.06h, coverage);
    }

    if (mode >= 1.5h)
    {
        return density * lerp(0.065h, 0.105h, coverage);
    }

    return density * lerp(0.045h, 0.075h, coverage);
}

half3 CrystalDynamicFibers(GemVaryings input, GemSurface surface)
{
    half impurityStrength = saturate(_InclusionStrength);
    impurityStrength *= GEM_SAMPLE_MASK_TEXTURE(
        _InclusionStrengthMask,
        input.uv * _InclusionStrengthMask_ST.xy + _InclusionStrengthMask_ST.zw).r;
    if (impurityStrength <= 0.0h)
    {
        return half3(0.0h, 0.0h, 0.0h);
    }

    FiberRay ray;
    if (!FiberBuildRay(input, surface, ray))
    {
        return half3(0.0h, 0.0h, 0.0h);
    }

    half3 accumulated = half3(0.0h, 0.0h, 0.0h);
    half contrast = FiberShapeContrast();
    half mode = FiberMode();
    half persistence = FiberPersistence(mode);

    [unroll]
    for (int i = 0; i < 24; i++)
    {
        float stepT = (i + 0.5) * (1.0 / 24.0);
        float3 sampleOS = ray.entryOS + ray.directionOS * (ray.travelDistance * stepT);
        float3 normalizedSample = sampleOS / ray.radius;
        float3 fiberSample = FiberResolveSamplePosition(sampleOS) / ray.radius;
        float3 impuritySample = FiberAnimatePosition(fiberSample, stepT);
        half density = FiberVolumeDensity(normalizedSample, impuritySample, ray.coverage, contrast, mode);
        half phase = FiberPhase(impuritySample, stepT);
        half3 sampleColor = FiberSampleColor(density, phase, mode);
        accumulated = accumulated * persistence + sampleColor * FiberStepWeight(density, ray.coverage, mode);
    }

    half volumeMask = saturate(dot(accumulated, half3(0.2126h, 0.7152h, 0.0722h)));
    half fresnelWeight = saturate(lerp(1.0h, surface.fresnel + volumeMask, saturate(_FiberFresnel)));
    return accumulated * GemClamp(_FiberBrightness, 0.0h, 4.0h) * fresnelWeight * impurityStrength;
}

half3 GemApplyContrast(half3 color, half contrast)
{
    half safeContrast = max(contrast, 0.001h);
    return max((color - 0.5h) * safeContrast + 0.5h, half3(0.0h, 0.0h, 0.0h));
}

float2 GemGetScreenUV(GemVaryings input)
{
    return input.grabPosition.xy / max(input.grabPosition.w, 1e-5);
}

float2 GemClampScreenUV(float2 uv)
{
    float2 border = max(_GemBackgroundTexture_TexelSize.xy * 1.5, float2(1e-5, 1e-5));
    return clamp(uv, border, 1.0 - border);
}

float GemScreenOffsetValidity(float2 baseUV, float2 offset)
{
    float2 border = max(_GemBackgroundTexture_TexelSize.xy * 1.5, float2(1e-5, 1e-5));
    float2 safeMin = border;
    float2 safeMax = 1.0 - border;
    float2 room = lerp(baseUV - safeMin, safeMax - baseUV, step(0.0, offset));
    float2 requested = abs(offset);
    float2 axisValidity = saturate(room / max(requested, float2(1e-6, 1e-6)));
    axisValidity = max(axisValidity, 1.0 - step(float2(1e-6, 1e-6), requested));
    float validity = min(axisValidity.x, axisValidity.y);
    return validity * validity * (3.0 - 2.0 * validity);
}

float2 GemApplySafeScreenOffset(float2 baseUV, float2 offset, float validity)
{
    float2 border = max(_GemBackgroundTexture_TexelSize.xy * 1.5, float2(1e-5, 1e-5));
    return clamp(baseUV + offset * validity, border, 1.0 - border);
}

float2 GemResolveSafeScreenUV(float2 baseUV, float2 offset)
{
    return GemApplySafeScreenOffset(baseUV, offset, GemScreenOffsetValidity(baseUV, offset));
}

half3 GemSampleSceneColor(float2 uv)
{
    return tex2D(_GemBackgroundTexture, GemClampScreenUV(uv)).rgb;
}

GemRefractionProxy GemResolveRefractionProxy(GemVaryings input, GemSurface surface)
{
    GemRefractionProxy result = (GemRefractionProxy)0;
    result.directionWS = reflect(-surface.viewDirWS, surface.normalWS);
    result.tirSignal = 0.0h;

    float3 cameraOS = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1.0)).xyz;
    float3 incidentOS = GemSafeNormalize(input.positionOS - cameraOS);
    float3 normalOS = GemSafeNormalize(mul(surface.normalWS, (float3x3)unity_ObjectToWorld));
    normalOS = dot(normalOS, incidentOS) > 0.0 ? -normalOS : normalOS;

    float ior = max(_IOR, 1.001);
    float3 internalDirectionOS = refract(incidentOS, normalOS, rcp(ior));
    if (dot(internalDirectionOS, internalDirectionOS) <= 0.0001)
    {
        return result;
    }

    internalDirectionOS = GemSafeNormalize(internalDirectionOS);
    float radius = max(length(input.positionOS), 0.05);
    float epsilon = max(radius * 0.002, 0.0005);
    float3 entryOS = input.positionOS + internalDirectionOS * epsilon;
    float2 firstHit = GemSphereIntersection(entryOS, internalDirectionOS, radius);
    if (firstHit.y <= epsilon)
    {
        return result;
    }

    float3 exitPositionOS = entryOS + internalDirectionOS * firstHit.y;
    float3 exitNormalOS = GemSafeNormalize(exitPositionOS);
    float3 exitRefractionNormalOS = -exitNormalOS;
    float exitCosine = dot(exitRefractionNormalOS, internalDirectionOS);
    float exitDiscriminant = 1.0 - ior * ior * (1.0 - exitCosine * exitCosine);
    float criticalWidth = lerp(0.003, 0.15, saturate(_RefractionFallbackSoftness));
    result.tirSignal = (half)(1.0 - smoothstep(-criticalWidth, criticalWidth, exitDiscriminant));

    // Keep a continuous proxy direction on both sides of the critical angle.
    float3 directExitDirectionOS = ior * internalDirectionOS
        - (ior * exitCosine + sqrt(max(exitDiscriminant, 0.0))) * exitRefractionNormalOS;
    directExitDirectionOS = GemSafeNormalize(directExitDirectionOS);
    result.directionWS = GemSafeNormalize(mul((float3x3)unity_ObjectToWorld, directExitDirectionOS));
    if (result.tirSignal <= 0.0001h)
    {
        return result;
    }

    float3 reflectedDirectionOS = GemSafeNormalize(reflect(internalDirectionOS, exitRefractionNormalOS));
    float3 reflectedOriginOS = exitPositionOS + reflectedDirectionOS * epsilon;
    float2 secondHit = GemSphereIntersection(reflectedOriginOS, reflectedDirectionOS, radius);
    if (secondHit.y <= epsilon)
    {
        return result;
    }

    float3 secondExitPositionOS = reflectedOriginOS + reflectedDirectionOS * secondHit.y;
    float3 secondExitNormalOS = GemSafeNormalize(secondExitPositionOS);
    float3 secondExitDirectionOS = refract(reflectedDirectionOS, -secondExitNormalOS, ior);
    if (dot(secondExitDirectionOS, secondExitDirectionOS) <= 0.0001)
    {
        secondExitDirectionOS = reflect(reflectedDirectionOS, -secondExitNormalOS);
    }

    float3 proxyExitDirectionOS = GemSafeNormalize(lerp(
        directExitDirectionOS,
        GemSafeNormalize(secondExitDirectionOS),
        result.tirSignal));
    result.directionWS = GemSafeNormalize(mul((float3x3)unity_ObjectToWorld, proxyExitDirectionOS));
    return result;
}

#if defined(_GEM_REFRACTION_BLUR)
half3 GemSampleRefractionBlur(float2 centerUV)
{
    float2 pixelRadius = _GemBackgroundTexture_TexelSize.xy * max(_RefractionBlurRadius, 0.0h);
    half3 center = GemSampleSceneColor(centerUV);
    half3 blurred = center * 2.0h;
    blurred += GemSampleSceneColor(GemResolveSafeScreenUV(centerUV, float2(pixelRadius.x, 0.0)));
    blurred += GemSampleSceneColor(GemResolveSafeScreenUV(centerUV, float2(-pixelRadius.x, 0.0)));
    blurred += GemSampleSceneColor(GemResolveSafeScreenUV(centerUV, float2(0.0, pixelRadius.y)));
    blurred += GemSampleSceneColor(GemResolveSafeScreenUV(centerUV, float2(0.0, -pixelRadius.y)));
    blurred *= (1.0h / 6.0h);
    return lerp(center, blurred, saturate(_RefractionBlur));
}
#endif

half3 CrystalRefractionEnabled(GemVaryings input, GemSurface surface, float2 screenUV)
{
    half3 facingNormalWS = dot(surface.normalWS, surface.viewDirWS) < 0.0h
        ? -surface.normalWS
        : surface.normalWS;
    float2 normalVS = mul((float3x3)UNITY_MATRIX_V, facingNormalWS).xy;
    half ndotv = saturate(dot(facingNormalWS, surface.viewDirWS));
    half refractionFresnel = pow(saturate(1.0h - ndotv), max(_RefractionFresnelPower, 0.001h));
    half thicknessWeight = lerp(0.65h, 1.35h, saturate(surface.thickness));
    half iorWeight = lerp(0.55h, 1.0h, saturate((_IOR - 1.0h) / 1.5h));
    float2 aspectCorrection = float2(
        _GemBackgroundTexture_TexelSize.x / max(_GemBackgroundTexture_TexelSize.y, 1e-6),
        1.0);
    float2 offset = normalVS
        * aspectCorrection
        * (_RefractionDistortion * refractionFresnel * thicknessWeight * iorWeight);
    float screenValidity = GemScreenOffsetValidity(screenUV, offset);
    float2 centerUV = GemApplySafeScreenOffset(screenUV, offset, screenValidity);
    half3 refracted = half3(0.0h, 0.0h, 0.0h);
    #if defined(_GEM_REFRACTION_BLUR)
        refracted = GemSampleRefractionBlur(centerUV);
    #elif defined(_GEM_REFRACTION_DISPERSION)
        half chromatic = GemClamp(_ChromaticAberration, -0.95h, 0.95h);
        float2 offsetR = offset * (1.0h - chromatic);
        float2 offsetB = offset * (1.0h + chromatic);
        float validityR = GemScreenOffsetValidity(screenUV, offsetR);
        float validityB = GemScreenOffsetValidity(screenUV, offsetB);
        float2 uvR = GemApplySafeScreenOffset(screenUV, offsetR, validityR);
        float2 uvB = GemApplySafeScreenOffset(screenUV, offsetB, validityB);
        screenValidity = min(screenValidity, min(validityR, validityB));
        half3 sampleR = GemSampleSceneColor(uvR);
        half3 sampleG = GemSampleSceneColor(centerUV);
        half3 sampleB = GemSampleSceneColor(uvB);
        refracted = half3(sampleR.r, sampleG.g, sampleB.b);
    #else
        refracted = GemSampleSceneColor(centerUV);
    #endif
    refracted *= max(_RefractionTint.rgb, half3(0.0h, 0.0h, 0.0h));
    refracted = GemApplyContrast(refracted, _RefractionContrast);
    half3 screenRefraction = refracted;

    half3 fallbackTint = max(_RefractionFallbackTint.rgb, half3(0.0h, 0.0h, 0.0h));
    half fallbackStrength = saturate(_RefractionFallbackStrength);
    half fallbackSoftness = saturate(_RefractionFallbackSoftness);
    half failureSignal = 0.0h;
    half fallbackWeight = 0.0h;
    half3 fallbackColor = half3(0.0h, 0.0h, 0.0h);
    GemRefractionProxy proxy = (GemRefractionProxy)0;
    half resolveFallback = fallbackStrength > 0.0001h ? 1.0h : 0.0h;
    #if defined(_GEM_REFRACTION_DEBUG)
        resolveFallback = 1.0h;
    #endif
    if (resolveFallback > 0.5h)
    {
        proxy = GemResolveRefractionProxy(input, surface);
        failureSignal = max(1.0h - (half)screenValidity, proxy.tirSignal);
        half responsePower = lerp(3.0h, 0.75h, fallbackSoftness);
        half curvedFailure = pow(saturate(failureSignal), max(responsePower, 0.001h));
        fallbackWeight = saturate(fallbackStrength * curvedFailure);
        half sampleFallback = fallbackWeight > 0.0001h ? 1.0h : 0.0h;
        #if defined(_GEM_REFRACTION_DEBUG)
            sampleFallback = 1.0h;
        #endif
        if (sampleFallback > 0.5h)
        {
            fallbackColor = GemSampleEnvironmentReflection(
                proxy.directionWS,
                saturate(_RefractionFallbackRoughness),
                1.0h) * fallbackTint;
        }
    }

    refracted = lerp(refracted, fallbackColor, fallbackWeight);
    half3 fallbackFloor = fallbackTint * saturate(_RefractionFallbackFloor);
    refracted += max(fallbackFloor - refracted, half3(0.0h, 0.0h, 0.0h)) * fallbackWeight;

    #if defined(_GEM_REFRACTION_DEBUG)
        half debugMode = floor(_RefractionDebugMode + 0.5h);
        if (debugMode < 1.5h)
        {
            return half3(1.0h - (half)screenValidity, (half)screenValidity, 0.0h);
        }
        if (debugMode < 2.5h)
        {
            return half3(proxy.tirSignal, 0.0h, proxy.tirSignal);
        }
        if (debugMode < 3.5h)
        {
            return half3(fallbackWeight, fallbackWeight, fallbackWeight);
        }
        if (debugMode < 4.5h)
        {
            return screenRefraction;
        }
        if (debugMode < 5.5h)
        {
            return fallbackColor;
        }
    #endif
    return refracted;
}

half3 CrystalRefraction(GemVaryings input, GemSurface surface)
{
    float2 screenUV = GemClampScreenUV(GemGetScreenUV(input));
    half3 color = GemSampleSceneColor(screenUV);
    half resolveRefraction = _EnableRefraction;
    #if defined(_GEM_REFRACTION_DEBUG)
        resolveRefraction = max(resolveRefraction, step(0.5h, _RefractionDebugMode));
    #endif
    if (resolveRefraction > 0.5h)
    {
        color = CrystalRefractionEnabled(input, surface, screenUV);
    }
    return color;
}

#if defined(_GEM_CAUSTICS)
half3 CrystalInternalCaustics(GemVaryings input, GemSurface surface)
{
    half mask = GEM_SAMPLE_MASK_TEXTURE(
        _CausticsStrengthMask,
        input.uv * _CausticsStrengthMask_ST.xy + _CausticsStrengthMask_ST.zw).r;
    half weight = GemClamp(_CausticsStrength, 0.0h, 8.0h) * saturate(mask);
    if (weight <= 0.0h)
    {
        return half3(0.0h, 0.0h, 0.0h);
    }

    float timeOffset = _Time.y * _CausticsFlowSpeed;
    float3 samplePosition = input.positionOS * max(_CausticsScale, 0.001h);
    half waveA = sin(dot(samplePosition, float3(1.0, 1.37, 0.73)) + timeOffset);
    half waveB = sin(dot(samplePosition, float3(-0.83, 0.61, 1.29)) - timeOffset * 0.73h);
    half waveC = cos(dot(samplePosition, float3(0.47, -1.11, 0.91)) + timeOffset * 0.41h);
    half ridge = 1.0h - saturate(abs(waveA - waveB) * 0.5h);
    half crossing = saturate(abs(waveA * waveB * waveC));
    half pattern = saturate(ridge * 0.68h + crossing * 0.32h);
    half threshold = saturate(_CausticsThreshold);
    pattern = saturate((pattern - threshold) / max(1.0h - threshold, 0.001h));
    pattern = pow(pattern, exp2(lerp(0.5h, 4.5h, saturate(_CausticsSharpness))));

    half thickness = lerp(1.0h, saturate(surface.thickness), saturate(_CausticsThicknessWeight));
    half centerWeight = lerp(1.0h, 1.0h - surface.fresnel, 0.35h);
    GemLight mainLight = GemGetMainLight(input.positionWS);
    half lightWeight = saturate(dot(surface.normalWS, mainLight.direction) * 0.5h + 0.5h);
    lightWeight = lerp(1.0h, lightWeight, saturate(_CausticsLightInfluence));
    half signal = saturate(pattern * thickness * centerWeight * lightWeight);

    half3 ramp = tex2D(_CausticsRamp, float2(signal, 0.5h)).rgb;
    half3 color = max(_CausticsColor.rgb, half3(0.0h, 0.0h, 0.0h));
    return ramp * color * signal * weight;
}
#endif

half3 CrystalReflection(GemVaryings input, GemSurface surface)
{
    half strength = GemClamp(_ReflectionStrength, 0.0h, 1.0h);
    if (strength <= 0.0h)
    {
        return half3(0.0h, 0.0h, 0.0h);
    }

    strength *= GEM_SAMPLE_MASK_TEXTURE(
        _ReflectionStrengthMask,
        input.uv * _ReflectionStrengthMask_ST.xy + _ReflectionStrengthMask_ST.zw).r;
    if (strength <= 0.0h)
    {
        return half3(0.0h, 0.0h, 0.0h);
    }

    half fresnelPower = GemClamp(_ReflectionFresnel, 0.05h, 4.0h);
    half fresnel = pow(saturate(surface.fresnel), fresnelPower);
    half3 reflectionDirection = reflect(-surface.viewDirWS, surface.normalWS);
    half perceptualRoughness = saturate(max(_ReflectionRoughness, 1.0h - _Smoothness));
    half3 reflection = GemSampleEnvironmentReflection(
        reflectionDirection,
        perceptualRoughness,
        1.0h);
    return reflection * max(_ReflectionTint.rgb, half3(0.0h, 0.0h, 0.0h)) * fresnel * strength;
}

half CrystalFireCommonWeight(GemVaryings input)
{
    half mask = GEM_SAMPLE_MASK_TEXTURE(
        _FireStrengthMask,
        input.uv * _FireStrengthMask_ST.xy + _FireStrengthMask_ST.zw).r;
    return GemClamp(_FireEmissionStrength, 0.0h, 32.0h) * saturate(mask);
}

half CrystalFireFacetWeight(GemVaryings input)
{
    return CrystalFireCommonWeight(input) * GemClamp(_FireFacetStrength, 0.0h, 8.0h);
}

half CrystalFireInternalWeight(GemVaryings input)
{
    return CrystalFireCommonWeight(input) * GemClamp(_FireInternalStrength, 0.0h, 8.0h);
}

half CrystalFireHighlightWeight(GemVaryings input)
{
    return CrystalFireCommonWeight(input) * GemClamp(_FireHighlightStrength, 0.0h, 8.0h);
}

half CrystalFireSparkleWeight(GemVaryings input)
{
    return CrystalFireCommonWeight(input) * GemClamp(_FireSparkleStrength, 0.0h, 8.0h);
}

float3 CrystalFireGeometricNormalWS(GemVaryings input)
{
    float3 geometricNormalWS = GemSafeNormalize(cross(ddy(input.positionWS), ddx(input.positionWS)));
    return dot(geometricNormalWS, input.normalWS) < 0.0
        ? -geometricNormalWS
        : geometricNormalWS;
}

half2 CrystalFireFacetRandom(GemVaryings input)
{
    float3 normalKey = floor(GemSafeNormalize(input.facetNormalOS) * 127.0 + 0.5);
    float3 anchorKey = floor(input.facetAnchorOS * 97.0 + 0.5);
    float4 facetKey = float4(normalKey + anchorKey * 0.37, dot(anchorKey, float3(0.17, 0.31, 0.53)));
    half gateSeed = frac(sin(dot(facetKey, float4(12.9898, 78.233, 37.719, 19.913))) * 43758.5453);
    half colorSeed = frac(sin(dot(facetKey, float4(39.346, 11.135, 83.155, 47.853))) * 24634.6345);
    return half2(gateSeed, colorSeed);
}

half3 CrystalFireProceduralColor(half hue, half colorVariation)
{
    half3 ramp = tex2D(_FireEmissionRamp, float2(hue, 0.5h)).rgb;
    half3 emissionColor = max(_FireEmissionColor.rgb, half3(0.0h, 0.0h, 0.0h));
    half3 proceduralColor = GemSaturateColor(GemHueColor(hue), _FireSaturation);
    proceduralColor /= max(max(proceduralColor.r, proceduralColor.g), max(proceduralColor.b, 0.001h));
    proceduralColor = lerp(half3(0.12h, 0.12h, 0.12h), proceduralColor, 0.88h);
    half proceduralLuminance = dot(proceduralColor, half3(0.2126h, 0.7152h, 0.0722h));
    proceduralColor = min(proceduralColor / max(proceduralLuminance, 0.35h), half3(2.5h, 2.5h, 2.5h));
    half3 facetColor = lerp(
        half3(1.0h, 1.0h, 1.0h),
        proceduralColor,
        saturate(colorVariation));
    return ramp * emissionColor * facetColor;
}

half3 CrystalFireFacetColor(half hue)
{
    return CrystalFireProceduralColor(hue, _FireFacetColorVariation);
}

half3 CrystalFireSpectralColor(half3 source, half strength)
{
    source = GemSaturateColor(max(source, half3(0.0h, 0.0h, 0.0h)), _FireSaturation);
    half activation = max(max(source.r, source.g), source.b);
    if (activation <= 0.0001h || strength <= 0.0h)
    {
        return half3(0.0h, 0.0h, 0.0h);
    }

    half spectralSum = max(source.r + source.g + source.b, 0.001h);
    half3 spectralRatio = source / spectralSum;
    half rampCoordinate = frac(dot(spectralRatio, half3(0.08h, 0.52h, 0.92h)) + _FireHueOffset);
    half3 ramp = tex2D(_FireEmissionRamp, float2(rampCoordinate, 0.5h)).rgb;
    half3 emissionColor = max(_FireEmissionColor.rgb, half3(0.0h, 0.0h, 0.0h));
    return ramp * emissionColor * source * strength;
}

half3 CrystalFireFacetEmission(GemVaryings input, GemSurface surface)
{
    half weight = CrystalFireFacetWeight(input);
    if (weight <= 0.0h)
    {
        return half3(0.0h, 0.0h, 0.0h);
    }

    float3 geometricNormalWS = CrystalFireGeometricNormalWS(input);
    half2 facetRandom = CrystalFireFacetRandom(input);
    half facetSeed = facetRandom.x;
    half threshold = saturate(_FireThreshold * 0.25h);
    half gateWidth = lerp(0.24h, 0.06h, saturate(_FireSharpness));
    half facetGate = saturate((facetSeed - threshold) / max(gateWidth, 0.001h));
    facetGate = facetGate * facetGate * (3.0h - 2.0h * facetGate);

    half directionPhase = facetSeed * 6.2831853h;
    float3 sparkleDirectionOS = GemSafeNormalize(float3(
        cos(directionPhase),
        sin(directionPhase * 1.37h),
        cos(directionPhase * 1.91h)));
    float3 sparkleDirectionWS = GemSafeNormalize(mul((float3x3)unity_ObjectToWorld, sparkleDirectionOS));
    float3 facetNormalWS = GemSafeNormalize(lerp(surface.normalWS, geometricNormalWS, 0.82h));
    float3 reflectedView = reflect(-surface.viewDirWS, facetNormalWS);
    half alignment = saturate(abs(dot(reflectedView, sparkleDirectionWS)));
    half sharpness = saturate(_FireSharpness);
    half broadLobe = pow(alignment, exp2(lerp(2.0h, 5.0h, sharpness))) * lerp(0.55h, 0.18h, sharpness);
    half needleLobe = pow(alignment, exp2(lerp(5.0h, 8.0h, sharpness)));
    half facetSignal = max(broadLobe, needleLobe) * facetGate;

    half edgeSignal = lerp(
        1.0h,
        saturate(surface.fresnel + surface.edges),
        saturate(_FireFresnelWeight * 0.5h));
    half thicknessSignal = lerp(0.8h, 1.2h, saturate(surface.thickness));
    half signal = saturate(facetSignal * edgeSignal * thicknessSignal);

    half hue = frac(facetRandom.y + saturate(_FireHueOffset));
    return CrystalFireFacetColor(hue) * signal * weight;
}

#if defined(_GEM_FIRE_INTERNAL)
half3 FireSpectralWeight(int spectralIndex)
{
    if (spectralIndex == 0)
    {
        return half3(1.0h, 0.08h, 0.0h);
    }

    if (spectralIndex == 1)
    {
        return half3(0.0h, 1.0h, 0.12h);
    }

    return half3(0.04h, 0.12h, 1.0h);
}

half FireSpectralOffset(int spectralIndex)
{
    return (half)spectralIndex - 1.0h;
}

half FireInternalFacetMask(GemSurface surface)
{
    half edgeMask = lerp(1.0h, saturate(surface.fresnel + surface.edges * 0.5h), 0.45h);
    half thicknessMask = lerp(0.75h, 1.35h, saturate(surface.thickness));
    return saturate(edgeMask * thicknessMask);
}

float3 FireFacetNormal(GemVaryings input, GemSurface surface, half spectralOffset)
{
    float3 geometricNormalWS = CrystalFireGeometricNormalWS(input);
    half2 facetRandom = CrystalFireFacetRandom(input);
    float3 tangentWS = GemSafeNormalize(input.tangentWS.xyz - geometricNormalWS * dot(input.tangentWS.xyz, geometricNormalWS));
    float3 bitangentWS = GemSafeNormalize(cross(geometricNormalWS, tangentWS) * input.tangentWS.w);
    half phase = facetRandom.x * 6.2831853h + spectralOffset * 1.37h;
    half perturbStrength = lerp(0.035h, 0.16h, saturate((_FireFacetScale - 1.0h) * (1.0h / 63.0h)));
    return GemSafeNormalize(
        lerp(surface.normalWS, geometricNormalWS, 0.72h) +
        tangentWS * cos(phase) * perturbStrength +
        bitangentWS * sin(phase) * perturbStrength);
}

float3 FireTraceDirection(GemVaryings input, GemSurface surface, half spectralOffset)
{
    float3 rayDir = -surface.viewDirWS;
    float3 normalWS = FireFacetNormal(input, surface, spectralOffset);
    half bounceCount = GemClamp(_FireBounces, 1.0h, 4.0h);

    [unroll]
    for (int i = 0; i < 4; i++)
    {
        half bounceT = (i + 1.0h) * 0.137h + spectralOffset * 0.31h;
        half bounceWeight = saturate(bounceCount - (half)i);
        float3 facetNormal = FireFacetNormal(input, surface, spectralOffset + bounceT);
        float3 reflected = GemSafeNormalize(reflect(rayDir, facetNormal));
        half bend = lerp(0.16h, 0.42h, saturate(surface.thickness * 0.7h + surface.fresnel * 0.3h));
        rayDir = GemSafeNormalize(lerp(rayDir, reflected, bend * bounceWeight));
        normalWS = GemSafeNormalize(lerp(normalWS, facetNormal, 0.55 * bounceWeight));
    }

    float3 exitDir = refract(rayDir, -normalWS, max(_IOR + spectralOffset * _FireDispersion, 1.001));
    if (dot(exitDir, exitDir) <= 0.0001)
    {
        exitDir = reflect(rayDir, -normalWS);
    }

    return GemSafeNormalize(exitDir);
}

half3 CrystalFireSampleInternalScene(float2 uv)
{
    float2 radius = _GemBackgroundTexture_TexelSize.xy * lerp(0.75h, 2.25h, saturate(_FireInternalSoftness));
    half3 color = GemSampleSceneColor(uv) * 4.0h;
    color += GemSampleSceneColor(GemResolveSafeScreenUV(uv, float2(radius.x, 0.0)));
    color += GemSampleSceneColor(GemResolveSafeScreenUV(uv, float2(-radius.x, 0.0)));
    color += GemSampleSceneColor(GemResolveSafeScreenUV(uv, float2(0.0, radius.y)));
    color += GemSampleSceneColor(GemResolveSafeScreenUV(uv, float2(0.0, -radius.y)));
    return color * 0.125h;
}

half FireInternalSmoothGate(half brightness)
{
    half threshold = max(_FireInternalThreshold, 0.0h);
    half softness = saturate(_FireInternalSoftness);
    half transitionWidth = max(fwidth(brightness) * lerp(1.5h, 3.5h, softness), lerp(0.01h, 0.16h, softness));
    return smoothstep(threshold - transitionWidth, threshold + transitionWidth, brightness);
}

half3 CrystalFireInternalEmission(GemVaryings input, GemSurface surface)
{
    half strength = CrystalFireInternalWeight(input);
    if (strength <= 0.0h)
    {
        return half3(0.0h, 0.0h, 0.0h);
    }

    half3 spectralColor = half3(0.0h, 0.0h, 0.0h);
    float2 screenUV = GemClampScreenUV(GemGetScreenUV(input));
    half envStrength = GemClamp(_FireEnvironmentStrength, 0.0h, 8.0h);
    half sceneStrength = GemClamp(_FireInternalSceneStrength, 0.0h, 2.0h);
    half facetMask = FireInternalFacetMask(surface);

    [unroll]
    for (int spectralIndex = 0; spectralIndex < 3; spectralIndex++)
    {
        half spectralOffset = FireSpectralOffset(spectralIndex);
        half3 spectralWeight = FireSpectralWeight(spectralIndex);
        float3 tracedDir = FireTraceDirection(input, surface, spectralOffset);
        half perceptualRoughness = lerp(0.03h, 0.16h, saturate(_FireInternalSoftness));
        half3 env = GemSampleEnvironmentReflection(tracedDir, perceptualRoughness, 1.0h);

        float2 screenOffset = mul((float3x3)UNITY_MATRIX_V, tracedDir).xy;
        float2 fireUV = GemResolveSafeScreenUV(
            screenUV,
            screenOffset * (_FireDispersion * spectralOffset) * 0.65h);
        half3 sceneFire = CrystalFireSampleInternalScene(fireUV);
        half3 source = env * envStrength + sceneFire * sceneStrength;
        half brightness = max(max(source.r, source.g), source.b);
        spectralColor += source * FireInternalSmoothGate(brightness) * spectralWeight * facetMask;
    }

    return CrystalFireSpectralColor(spectralColor * 0.6h, strength);
}
#endif

half FireHighlightResponse(half nDotH)
{
    half sharpness = saturate(_FireHighlightSharpness);
    half response = pow(saturate(nDotH), exp2(lerp(3.0h, 6.5h, sharpness)));
    half threshold = saturate(_FireHighlightThreshold);
    half transitionWidth = max(fwidth(response) * 2.0h, lerp(0.06h, 0.015h, sharpness));
    half gate = smoothstep(threshold - transitionWidth, threshold + transitionWidth, response);
    return response * gate;
}

half3 CrystalFireSampleHighlightLight(GemSurface surface, GemLight light, float3 facetNormal)
{
    half3 halfDir = GemSafeNormalize(light.direction + surface.viewDirWS);
    half response = FireHighlightResponse(saturate(dot(facetNormal, halfDir)));
    half fresnelBoost = lerp(
        1.0h,
        saturate(surface.fresnel + surface.edges),
        saturate(_FireHighlightFresnelWeight * 0.5h));
    return response * fresnelBoost * light.distanceAttenuation * light.color * GemClamp(_FireLightStrength, 0.0h, 8.0h);
}

half3 CrystalFireHighlightEmission(GemVaryings input, GemSurface surface)
{
    half strength = CrystalFireHighlightWeight(input);
    if (strength <= 0.0h)
    {
        return half3(0.0h, 0.0h, 0.0h);
    }

    float3 geometricNormalWS = CrystalFireGeometricNormalWS(input);
    float3 facetNormalWS = GemSafeNormalize(lerp(surface.normalWS, geometricNormalWS, 0.78h));
    half3 lightFire = CrystalFireSampleHighlightLight(surface, GemGetMainLight(input.positionWS), facetNormalWS);

    #if defined(_ADDITIONAL_LIGHTS)
    uint pixelLightCount = GemGetAdditionalLightsCount();
    for (uint lightIndex = 0u; lightIndex < pixelLightCount; ++lightIndex)
    {
        lightFire += CrystalFireSampleHighlightLight(
            surface,
            GemGetAdditionalLight(lightIndex, input.positionWS),
            facetNormalWS);
    }
    #endif

    half2 facetRandom = CrystalFireFacetRandom(input);
    half hue = frac(facetRandom.y + _FireHueOffset);
    return lightFire * CrystalFireFacetColor(hue) * strength;
}

// Voronoi cells add crisp polygon silhouettes while preserving the old directional response.
float FireSparkleHash21(float2 value)
{
    float3 hashValue = frac(float3(value.xyx) * float3(0.1031, 0.1030, 0.0973));
    hashValue += dot(hashValue, hashValue.yzx + 33.33);
    return frac((hashValue.x + hashValue.y) * hashValue.z);
}

float2 FireSparkleHash22(float2 value)
{
    float3 hashValue = frac(float3(value.xyx) * float3(0.1031, 0.1030, 0.0973));
    hashValue += dot(hashValue, hashValue.yzx + 33.33);
    return frac((hashValue.xx + hashValue.yz) * hashValue.zy);
}

float2 FireSparkleVoronoiCell(float2 uv, float projectionSeed)
{
    float2 baseCell = floor(uv);
    float2 localPosition = frac(uv);
    float nearestDistance = 1e8;
    float secondDistance = 1e8;
    float2 nearestCell = baseCell;

    [unroll]
    for (int y = -1; y <= 1; y++)
    {
        [unroll]
        for (int x = -1; x <= 1; x++)
        {
            float2 neighbor = float2(x, y);
            float2 cell = baseCell + neighbor;
            float2 featurePoint = lerp(
                float2(0.5, 0.5),
                FireSparkleHash22(cell + projectionSeed),
                0.82);
            float2 offset = neighbor + featurePoint - localPosition;
            float distanceSquared = dot(offset, offset);
            if (distanceSquared < nearestDistance)
            {
                secondDistance = nearestDistance;
                nearestDistance = distanceSquared;
                nearestCell = cell;
            }
            else if (distanceSquared < secondDistance)
            {
                secondDistance = distanceSquared;
            }
        }
    }

    float borderDistance = max((sqrt(secondDistance) - sqrt(nearestDistance)) * 0.5, 0.0);
    float cellSeed = FireSparkleHash21(nearestCell + float2(projectionSeed, projectionSeed * 1.731));
    return float2(borderDistance, cellSeed);
}

half2 CrystalFireSparklePolygonData(GemVaryings input)
{
    float3 position = input.positionOS * max(_FireSparkleScale, 2.0h);
    float3 normalOS = GemSafeNormalize(mul((float3x3)unity_WorldToObject, input.normalWS));
    float3 normalWeight = abs(normalOS);
    float2 projectedPosition;
    float projectionSeed;

    if (normalWeight.x >= normalWeight.y && normalWeight.x >= normalWeight.z)
    {
        projectedPosition = position.yz;
        projectionSeed = normalOS.x >= 0.0 ? 17.17 : 53.31;
    }
    else if (normalWeight.y >= normalWeight.z)
    {
        projectedPosition = position.zx;
        projectionSeed = normalOS.y >= 0.0 ? 41.73 : 11.89;
    }
    else
    {
        projectedPosition = position.xy;
        projectionSeed = normalOS.z >= 0.0 ? 73.11 : 29.47;
    }

    return FireSparkleVoronoiCell(projectedPosition, projectionSeed);
}

half3 CrystalFireSparkleEmission(GemVaryings input, GemSurface surface)
{
    half strength = CrystalFireSparkleWeight(input);
    if (strength <= 0.0h)
    {
        return half3(0.0h, 0.0h, 0.0h);
    }

    half density = saturate(_FireSparkleDensity);
    if (density <= 0.0001h)
    {
        return half3(0.0h, 0.0h, 0.0h);
    }

    half2 polygonData = CrystalFireSparklePolygonData(input);
    half polygonInset = max(_FireSparklePolygonInset, 0.0h);
    half polygonWidth = max(fwidth(polygonData.x) * 1.5h, max(_FireSparklePolygonSoftness, 0.0005h));
    half polygonInterior = smoothstep(
        max(polygonInset - polygonWidth, 0.0h),
        polygonInset + polygonWidth,
        polygonData.x);
    half polygonGate = step(1.0h - density, polygonData.y);

    float3 geometricNormalWS = CrystalFireGeometricNormalWS(input);
    half2 facetRandom = CrystalFireFacetRandom(input);
    half phase = facetRandom.y * 6.2831853h;
    float3 sparkleDirectionOS = GemSafeNormalize(float3(
        cos(phase),
        sin(phase * 1.31h),
        cos(phase * 1.73h)));
    float3 sparkleDirectionWS = GemSafeNormalize(mul((float3x3)unity_ObjectToWorld, sparkleDirectionOS));
    float3 reflectedView = reflect(-surface.viewDirWS, geometricNormalWS);
    half alignment = saturate(abs(dot(reflectedView, sparkleDirectionWS)));
    half angularSize = saturate(_FireSparkleAngularSize);
    half response = pow(alignment, exp2(lerp(7.0h, 4.0h, angularSize)));
    half responseWidth = max(fwidth(response) * 2.5h, lerp(0.025h, 0.08h, angularSize));
    half directionalShape = response * smoothstep(
        0.24h - responseWidth,
        0.24h + responseWidth,
        response);

    half pulse = 0.65h + 0.35h * sin(_Time.y * max(_FireSparkleSpeed, 0.0h) + phase * 1.57h);
    half animated = lerp(1.0h, pulse, saturate(_FireScintillation));
    half hue = frac(facetRandom.y + _FireHueOffset + 0.08h);
    half3 color = CrystalFireProceduralColor(hue, _FireSparkleColorVariation);
    return color * directionalShape * polygonInterior * polygonGate * animated * strength;
}

half3 CrystalHighlight(GemVaryings input, GemSurface surface)
{
    if (_HighlightStrength <= 0.0 || _HighlightSharpness <= 0.0)
    {
        return half3(0.0h, 0.0h, 0.0h);
    }

    half sharpness = saturate(_HighlightSharpness);
    half specPower = exp2(lerp(4.0h, 8.0h, sharpness));
    half3 color = half3(0.0h, 0.0h, 0.0h);
    half3 highlightColor = max(_HighlightColor.rgb, half3(0.0h, 0.0h, 0.0h));
    half strength = GemClamp(_HighlightStrength, 0.0h, 8.0h);
    strength *= GEM_SAMPLE_MASK_TEXTURE(
        _HighlightStrengthMask,
        input.uv * _HighlightStrengthMask_ST.xy + _HighlightStrengthMask_ST.zw).r;
    if (strength <= 0.0h)
    {
        return half3(0.0h, 0.0h, 0.0h);
    }
    GemLight mainLight = GemGetMainLight(input.positionWS);

    half3 halfDir = GemSafeNormalize(mainLight.direction + surface.viewDirWS);
    half nDotH = saturate(dot(surface.normalWS, halfDir));
    color += pow(nDotH, specPower) * sharpness * mainLight.distanceAttenuation * mainLight.color * highlightColor * strength;

    #if defined(_ADDITIONAL_LIGHTS)
    uint pixelLightCount = GemGetAdditionalLightsCount();
    for (uint lightIndex = 0u; lightIndex < pixelLightCount; ++lightIndex)
    {
        GemLight light = GemGetAdditionalLight(lightIndex, input.positionWS);
        half3 lightHalfDir = GemSafeNormalize(light.direction + surface.viewDirWS);
        half lightNdotH = saturate(dot(surface.normalWS, lightHalfDir));
        color += pow(lightNdotH, specPower) * sharpness * light.distanceAttenuation * light.color * highlightColor * strength;
    }
    #endif

    return color;
}

half3 GemGetSkyLightDirection(float3 positionWS)
{
    GemLight mainLight = GemGetMainLight(positionWS);
    half3 mainDirection = mainLight.direction * dot(max(mainLight.color, half3(0.0h, 0.0h, 0.0h)), half3(0.333333h, 0.333333h, 0.333333h));
    half3 shDirection = (unity_SHAr.xyz + unity_SHAg.xyz + unity_SHAb.xyz) * 0.333333h;
    shDirection.y = abs(shDirection.y);

    half3 direction = mainDirection + shDirection;
    if (dot(direction, direction) <= 0.0001h)
    {
        direction = half3(0.0h, 1.0h, 0.0h);
    }
    return GemSafeNormalize(direction);
}

// Rotate the fill around the view-facing axis. The normalized control spans
// one complete turn, so the fill stays on a camera-facing orbit.
half3 CrystalGemStableFillDirection(GemVaryings input, GemSurface surface, half viewRotation)
{
    half3 skyDirection = GemGetSkyLightDirection(input.positionWS);
    half3 baseDirection = GemSafeNormalize(-skyDirection);
    half3 rotationAxis = GemSafeNormalize(UNITY_MATRIX_I_V._m02_m12_m22);
    half angle = saturate(viewRotation) * 6.28318530718h;
    half sine = sin(angle);
    half cosine = cos(angle);
    half3 rotatedDirection = baseDirection * cosine
        + cross(rotationAxis, baseDirection) * sine
        + rotationAxis * dot(rotationAxis, baseDirection) * (1.0h - cosine);
    return GemSafeNormalize(rotatedDirection);
}

half3 CrystalGemFillLightContribution(
    GemSurface surface,
    half3 responseDirection,
    half strength,
    half3 color,
    half threshold,
    half sharpness)
{
    strength = saturate(strength);
    if (strength <= 0.0001h)
    {
        return half3(0.0h, 0.0h, 0.0h);
    }

    half normalResponse = saturate(dot(surface.normalWS, responseDirection) * 0.5h + 0.5h);
    threshold = saturate(threshold);
    half transition = max(
        fwidth(normalResponse) * 2.0h,
        lerp(0.22h, 0.015h, saturate(sharpness)));
    half signal = smoothstep(threshold - transition, threshold + transition, normalResponse);
    half3 fillColor = max(color, half3(0.0h, 0.0h, 0.0h));
    // Fill lights are additive art-direction layers. Do not multiply by the
    // gem base color, otherwise a tinted or dark gem suppresses the fill hue.
    return fillColor * signal * strength;
}

half3 CrystalGemStableFillLight(GemVaryings input, GemSurface surface)
{
    return CrystalGemFillLightContribution(
        surface,
        CrystalGemStableFillDirection(input, surface, _FillLightViewRotation),
        _FillLightStrength,
        _FillLightColor.rgb,
        _FillLightThreshold,
        _FillLightSharpness);
}

half3 CrystalGemSecondaryFillLight(GemVaryings input, GemSurface surface)
{
    return CrystalGemFillLightContribution(
        surface,
        CrystalGemStableFillDirection(input, surface, _FillLight2ViewRotation),
        _FillLight2Strength,
        _FillLight2Color.rgb,
        _FillLight2Threshold,
        _FillLight2Sharpness);
}

GemComponents CrystalGemResolveComponents(GemVaryings input, GemSurface surface)
{
    GemComponents components = (GemComponents)0;
    #if defined(_GEM_INTERNAL_CRACKS)
        FieldGlow fieldGlow = CrystalResolveFieldGlow(input, surface);
        components.fieldGlow = max(fieldGlow.field + fieldGlow.glow, half3(0.0h, 0.0h, 0.0h));
    #endif
    #if defined(_GEM_MATCAP)
        components.matCap = max(CrystalMatCap(input, surface), half3(0.0h, 0.0h, 0.0h));
    #endif
    #if defined(_GEM_INCLUSIONS)
        components.dynamicFibers = max(CrystalDynamicFibers(input, surface), half3(0.0h, 0.0h, 0.0h));
    #endif
    #if defined(_GEM_CAUSTICS)
        components.caustics = max(CrystalInternalCaustics(input, surface), half3(0.0h, 0.0h, 0.0h));
    #endif
    #if defined(_GEM_FIRE_EMISSION)
        components.fire = max(CrystalFireFacetEmission(input, surface), half3(0.0h, 0.0h, 0.0h));
        components.fire += max(CrystalFireHighlightEmission(input, surface), half3(0.0h, 0.0h, 0.0h));
        components.fire += max(CrystalFireSparkleEmission(input, surface), half3(0.0h, 0.0h, 0.0h));
        #if defined(_GEM_FIRE_INTERNAL)
            components.fire += max(CrystalFireInternalEmission(input, surface), half3(0.0h, 0.0h, 0.0h));
        #endif
    #endif
    return components;
}

half3 CrystalGemTransmission(GemVaryings input, GemSurface surface)
{
    half3 color = CrystalRefraction(input, surface);
    #if defined(_GEM_REFRACTION_DEBUG)
        if (_RefractionDebugMode > 0.5h)
        {
            return max(color, half3(0.0h, 0.0h, 0.0h));
        }
    #endif
    if (_EnableRefraction > 0.5h)
    {
        color = lerp(color, color * surface.baseColor, saturate(_BaseTintStrength));
    }
    return max(color, half3(0.0h, 0.0h, 0.0h));
}

half3 CrystalGemTransparent(
    GemVaryings input,
    GemSurface surface,
    GemComponents components,
    half3 transmission)
{
    half3 color = transmission;
    #if defined(_GEM_MATCAP)
        color = CrystalApplyMatCapBlend(color, components.matCap);
    #endif
    #if defined(_GEM_INTERNAL_CRACKS)
        color += components.fieldGlow;
    #endif
    #if defined(_GEM_INCLUSIONS)
        color += components.dynamicFibers;
    #endif
    #if defined(_GEM_CAUSTICS)
        color += components.caustics;
    #endif
    color += CrystalGemStableFillLight(input, surface);
    color += CrystalGemSecondaryFillLight(input, surface);
    color += CrystalReflection(input, surface);
    #if defined(_GEM_FIRE_EMISSION)
        color += components.fire;
    #endif
    color += CrystalHighlight(input, surface);
    return max(color, half3(0.0h, 0.0h, 0.0h));
}

half3 CrystalGemBackfaceAdditive(GemVaryings input, GemSurface surface)
{
    half3 color = half3(0.0h, 0.0h, 0.0h);
    #if defined(_GEM_INTERNAL_CRACKS)
        FieldGlow fieldGlow = CrystalResolveFieldGlow(input, surface);
        color += max(fieldGlow.field + fieldGlow.glow, half3(0.0h, 0.0h, 0.0h));
    #endif
    #if defined(_GEM_MATCAP)
        half matCapWeight = saturate(_BackfaceMatCapStrength) * GemClamp(_MatCapStrength, 0.0h, 4.0h);
        color += max(CrystalMatCap(input, surface), half3(0.0h, 0.0h, 0.0h)) * matCapWeight;
    #endif
    #if defined(_GEM_INCLUSIONS)
        color += max(CrystalDynamicFibers(input, surface), half3(0.0h, 0.0h, 0.0h));
    #endif
    #if defined(_GEM_CAUSTICS)
        color += max(CrystalInternalCaustics(input, surface), half3(0.0h, 0.0h, 0.0h));
    #endif
    #if defined(_GEM_FIRE_EMISSION) && defined(_GEM_FIRE_INTERNAL)
        color += max(CrystalFireInternalEmission(input, surface), half3(0.0h, 0.0h, 0.0h));
    #endif
    color += CrystalReflection(input, surface) * saturate(_BackfaceReflectionStrength);
    color += CrystalHighlight(input, surface) * saturate(_BackfaceHighlightStrength);
    #if defined(_GEM_FIRE_EMISSION)
        // Keep the high-frequency sparkle on the front layer; the back layer
        // receives the broad facet and highlight fire as structural support.
        color += max(CrystalFireFacetEmission(input, surface), half3(0.0h, 0.0h, 0.0h)) * saturate(_BackfaceFireStrength);
        color += max(CrystalFireHighlightEmission(input, surface), half3(0.0h, 0.0h, 0.0h)) * saturate(_BackfaceFireStrength);
    #endif
    color += CrystalGemStableFillLight(input, surface) * saturate(_BackfaceFillStrength);
    color += CrystalGemSecondaryFillLight(input, surface) * saturate(_BackfaceFill2Strength);
    return color;
}

half3 CrystalGemBackfaceTransmission(GemVaryings input, GemSurface surface)
{
    float2 screenUV = GemClampScreenUV(GemGetScreenUV(input));
    half3 background = GemSampleSceneColor(screenUV);
    half3 refracted = CrystalGemTransmission(input, surface);
    float3 reflectionDirection = reflect(-surface.viewDirWS, surface.normalWS);
    half roughness = saturate(_BackfaceRoughness);
    half3 environment = GemSampleEnvironmentReflection(reflectionDirection, roughness, 1.0h);
    half3 tint = max(_BackfaceColor.rgb, half3(0.0h, 0.0h, 0.0h));
    half facing = saturate(dot(surface.normalWS, surface.viewDirWS));
    half facetResponse = lerp(0.45h, 1.15h, smoothstep(0.05h, 0.95h, facing));
    half3 bodySupport = max(surface.baseColor, half3(0.0h, 0.0h, 0.0h)) * tint * facetResponse;
    half3 support = lerp(background * tint, environment * tint, roughness * 0.45h);
    support = lerp(support, bodySupport, lerp(0.12h, 0.35h, roughness));
    half3 transmission = lerp(support, refracted, saturate(_BackfaceTransmission));
    return max(transmission, half3(0.0h, 0.0h, 0.0h));
}

half4 GemFragFrontfaceCore(GemVaryings input)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    half4 mainTex = GemSampleMain(input);
    GemSurface surface = GemResolveSurface(input, mainTex);

    // _Opacity is a visibility mask for hiding mesh regions, not the glass blend amount.
    half visibility = saturate(surface.alpha * _Opacity);
    if (visibility <= 0.0001h)
    {
        discard;
    }

    half3 transmission = CrystalGemTransmission(input, surface);
    #if defined(_GEM_REFRACTION_DEBUG)
        if (_RefractionDebugMode > 0.5h)
        {
            return half4(transmission, 1.0h);
        }
    #endif

    half opticalBlend = saturate(_OpticalBlend);
    GemComponents components = CrystalGemResolveComponents(input, surface);
    half3 outputColor = CrystalGemTransparent(input, surface, components, transmission);

    half3 additiveColor = max(outputColor - transmission, half3(0.0h, 0.0h, 0.0h));
    half blendAlpha = opticalBlend * visibility;
    if (_DoubleSidedMode > 0.5h)
    {
        half separation = saturate(_FrontBackSeparation);
        // Separation changes how much the front layer covers the back layer,
        // while opticalBlend remains the single control for overall opacity.
        half frontCoverage = lerp(0.35h, 1.0h, separation);
        blendAlpha = saturate(blendAlpha * frontCoverage);
    }

    half debugMode = floor(_DoubleSidedDebug + 0.5h);
    if (debugMode > 1.5h && debugMode < 2.5h)
    {
        discard;
    }
    if (debugMode > 2.5h && debugMode < 3.5h)
    {
        half diagnosticAlpha = visibility * 0.35h;
        return half4(half3(0.05h, 0.65h, 1.0h) * diagnosticAlpha, diagnosticAlpha);
    }

    half3 premultipliedColor = transmission * blendAlpha
        + additiveColor * visibility;
    return half4(premultipliedColor, blendAlpha);
}

half4 GemFragBackface(GemVaryings input) : SV_Target
{
    if (_DoubleSidedMode <= 0.5h)
    {
        discard;
    }

    #if defined(_GEM_REFRACTION_DEBUG)
        if (_RefractionDebugMode > 0.5h)
        {
            discard;
        }
    #endif

    half debugMode = floor(_DoubleSidedDebug + 0.5h);
    if (debugMode > 0.5h && debugMode < 1.5h)
    {
        discard;
    }

    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    half4 mainTex = GemSampleMain(input);
    GemSurface surface = GemResolveSurface(input, mainTex);
    surface.normalWS = -surface.normalWS;
    surface.fresnel = GemFresnel(surface.normalWS, surface.viewDirWS, _FresnelPower);

    half visibility = saturate(surface.alpha * _Opacity);
    if (visibility <= 0.0001h)
    {
        discard;
    }

    if (debugMode > 2.5h && debugMode < 3.5h)
    {
        half diagnosticAlpha = visibility * 0.85h;
        return half4(half3(1.0h, 0.08h, 0.45h) * diagnosticAlpha, diagnosticAlpha);
    }

    half strength = saturate(_BackfaceStrength);
    if (strength <= 0.0001h)
    {
        discard;
    }

    half blendAlpha = saturate(_OpticalBlend) * visibility * strength;
    half3 transmission = CrystalGemBackfaceTransmission(input, surface);
    half3 additiveColor = CrystalGemBackfaceAdditive(input, surface);
    half3 tint = max(_BackfaceColor.rgb, half3(0.0h, 0.0h, 0.0h));
    half3 premultipliedColor = transmission * blendAlpha
        + additiveColor * tint * visibility * strength;
    return half4(premultipliedColor, blendAlpha);
}

half4 GemFragFrontface(GemVaryings input, bool isFront : SV_IsFrontFace) : SV_Target
{
    if (_DoubleSidedMode > 0.5h)
    {
        if (!isFront)
        {
            discard;
        }
    }
    else if ((_Cull > 1.5h && !isFront) || (_Cull > 0.5h && _Cull < 1.5h && isFront))
    {
        discard;
    }

    return GemFragFrontfaceCore(input);
}

#endif
