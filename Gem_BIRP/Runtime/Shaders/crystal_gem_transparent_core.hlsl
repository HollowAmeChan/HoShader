#ifndef INCLUDED_HOSHADER_GEM_BIRP_TRANSPARENT_CORE
#define INCLUDED_HOSHADER_GEM_BIRP_TRANSPARENT_CORE

#define GEM_SAMPLE_MASK_TEXTURE(textureName, uv) UNITY_SAMPLE_TEX2D_SAMPLER(textureName, _OpacityMaskTex, uv)

static const float GEM_NORMALIZE_EPSILON = 1e-8;
static const float GEM_VECTOR_EPSILON = 0.0001;
static const half GEM_PARAMETER_EPSILON = 0.001h;
static const half GEM_SIGNAL_EPSILON = 0.0001h;
static const float GEM_SCREEN_EPSILON = 1e-5;
static const float GEM_SCREEN_OFFSET_EPSILON = 1e-6;
static const half GEM_PI = 3.14159265h;
static const half GEM_TWO_PI = 6.2831853h;
static const half3 GEM_LUMINANCE_WEIGHTS = half3(0.2126h, 0.7152h, 0.0722h);
static const half GEM_ENVIRONMENT_MAX_MIP = 6.0h;

static const half GEM_OUTLINE_ALPHA_CUTOFF = 0.001h;
static const half GEM_OUTLINE_MIN_PROJECTED_NORMAL = 0.35h;
static const half GEM_OUTLINE_LIGHT_FLOOR = 0.35h;
static const float GEM_FACET_FEATURE_MIN = 0.12;
static const float GEM_FACET_FEATURE_MAX = 0.88;
static const half GEM_FACET_EDGE_MIN = 0.012h;
static const half GEM_FACET_EDGE_MAX = 0.32h;
static const half GEM_FACET_DEPTH_SCALE = 1.5h;

static const int GEM_FIELD_STEP_COUNT = 8;
static const float GEM_FIELD_STEP_SIZE = 0.125;
static const half GEM_FIELD_MAIN_GAIN = 1.45h;
static const half GEM_FIELD_DETAIL_GAIN = 2.0h;
static const int GEM_FIBER_FOLD_ITERATIONS = 6;
static const int GEM_FIBER_STEP_COUNT = 24;
static const float GEM_FIBER_STEP_SIZE = 1.0 / 24.0;
static const float GEM_FIBER_MIN_RADIUS = 0.35;
static const float GEM_FIBER_ENTRY_SCALE = 0.002;
static const float GEM_FIBER_MIN_ENTRY_OFFSET = 0.001;

static const float GEM_SCREEN_BORDER_TEXELS = 1.5;
static const half GEM_REFRACTION_OFFSET_SCALE = 1.35h;
static const half GEM_REFLECTION_FRESNEL_POWER = 0.31h;
static const int GEM_CAUSTICS_STEP_COUNT = 12;
static const float GEM_CAUSTICS_TRAVEL_DISTANCE = 0.82;
static const float GEM_CAUSTICS_ORIGIN_OFFSET = 0.012;
static const half GEM_CAUSTICS_NORMALIZATION = 4.8h;
static const half GEM_CAUSTICS_CENTER_WEIGHT = 0.35h;
static const half GEM_CAUSTICS_SLICE_BASE = 0.75h;
static const half GEM_CAUSTICS_SLICE_VARIATION = 0.25h;

static const int GEM_FIRE_MAX_BOUNCES = 4;
static const int GEM_FIRE_SPECTRAL_SAMPLE_COUNT = 3;
static const half GEM_FIRE_FACET_SIGNAL_GAIN = 1.2h;
static const half GEM_FIRE_FACET_NORMAL_BLEND = 0.82h;
static const half GEM_FIRE_INTERNAL_EDGE_OFFSET = 0.5h;
static const half GEM_FIRE_INTERNAL_EDGE_WEIGHT = 0.45h;
static const half GEM_FIRE_INTERNAL_EDGE_GAIN = 1.35h;
static const half GEM_FIRE_BOUNCE_STEP = 0.137h;
static const half GEM_FIRE_BOUNCE_SPECTRAL_STEP = 0.31h;
static const half GEM_FIRE_TRACE_NORMAL_BLEND = 0.55h;
static const float GEM_SPARKLE_CELL_JITTER = 0.82;

static const half GEM_FILL_TRANSITION_MAX = 0.22h;
static const half GEM_FILL_TRANSITION_MIN = 0.015h;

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
    return normalize(value + GEM_NORMALIZE_EPSILON);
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

half GemSampleMainShadow(float3 positionWS)
{
    #if defined(SHADOWS_SCREEN)
        #if defined(UNITY_NO_SCREENSPACE_SHADOWS)
            float4 shadowCoord = mul(unity_WorldToShadow[0], float4(positionWS, 1.0));
        #else
            float4 shadowCoord = ComputeScreenPos(UnityWorldToClipPos(positionWS));
        #endif
        return unitySampleShadow(shadowCoord);
    #else
        return 1.0h;
    #endif
}

half GemResolveShadowAttenuation(half rawShadow)
{
    return lerp(1.0h, saturate(rawShadow), saturate(_ShadowReceiveStrength));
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
    result.shadowAttenuation = GemSampleMainShadow(positionWS);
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
        float distanceSquared = max(dot(lightVector, lightVector), GEM_VECTOR_EPSILON);
        result.direction = GemSafeNormalize(lightVector);
        result.distanceAttenuation = rcp(1.0h + distanceSquared * unity_4LightAtten0[lightIndex]);
        result.color = unity_LightColor[lightIndex].rgb;
        result.shadowAttenuation = 1.0h;
    #endif
    return result;
}

half3 GemSampleEnvironmentReflection(float3 reflectionDirection, half perceptualRoughness, half occlusion)
{
    half reflectionMip = saturate(perceptualRoughness) * GEM_ENVIRONMENT_MAX_MIP;
    half4 encoded = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, reflectionDirection, reflectionMip);
    return DecodeHDR(encoded, unity_SpecCube0_HDR) * occlusion;
}

struct GemAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float4 color : COLOR;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct GemShadowAttributes
{
    float4 vertex : POSITION;
    float3 normal : NORMAL;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct GemShadowVaryings
{
    V2F_SHADOW_CASTER;
    float2 uv : TEXCOORD1;
    UNITY_VERTEX_OUTPUT_STEREO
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

struct GemOutlineVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    float2 maskUV : TEXCOORD1;
    float3 positionWS : TEXCOORD2;
    float3 normalWS : TEXCOORD3;
    half widthMask : TEXCOORD4;
    UNITY_VERTEX_OUTPUT_STEREO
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
    half luminance = dot(color, GEM_LUMINANCE_WEIGHTS);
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

GemOutlineVaryings GemVertOutline(GemAttributes input)
{
    GemOutlineVaryings output = (GemOutlineVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    float3 positionWS = mul(unity_ObjectToWorld, float4(input.positionOS.xyz, 1.0)).xyz;
    GemNormalInputs normalInputs = GemGetVertexNormalInputs(input.normalOS, input.tangentOS);
    float3 surfaceNormalWS = normalInputs.normalWS;
    float3 outlineDirectionWS = surfaceNormalWS;
    float2 maskUV = input.uv * _OutlineMaskTex_ST.xy + _OutlineMaskTex_ST.zw;
    half widthMask = saturate(UNITY_SAMPLE_TEX2D_LOD(_OutlineMaskTex, maskUV, 0).r);
    if (_OutlineVertexColorMode > 0.5h && _OutlineVertexColorMode < 1.5h)
    {
        widthMask *= saturate(input.color.r);
    }
    else if (_OutlineVertexColorMode >= 1.5h)
    {
        float3 encodedDirection = input.color.rgb * 2.0 - 1.0;
        outlineDirectionWS = GemSafeNormalize(
            normalInputs.tangentWS * encodedDirection.x +
            normalInputs.bitangentWS * encodedDirection.y +
            normalInputs.normalWS * encodedDirection.z);
        widthMask *= saturate(input.color.a);
    }
    half viewNormal = abs(dot(outlineDirectionWS, GemSafeNormalize(_WorldSpaceCameraPos - positionWS)));
    half projectedNormal = sqrt(max(1.0h - viewNormal * viewNormal, 0.0h));
    half angleCorrection = lerp(
        1.0h,
        rcp(max(projectedNormal, GEM_OUTLINE_MIN_PROJECTED_NORMAL)),
        saturate(_OutlineAngleCorrection));
    positionWS += outlineDirectionWS * max(_OutlineWidth, 0.0h) * widthMask * angleCorrection;
    output.positionCS = UnityWorldToClipPos(positionWS);
    output.uv = input.uv;
    output.maskUV = maskUV;
    output.positionWS = positionWS;
    output.normalWS = surfaceNormalWS;
    output.widthMask = widthMask;
    return output;
}

half4 GemFragOutline(GemOutlineVaryings input) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
#if defined(_GEM_OUTLINE)
    half4 mainTex = tex2D(_MainTex, input.uv * _MainTex_ST.xy + _MainTex_ST.zw);
    half visibility = UNITY_SAMPLE_TEX2D(_OpacityMaskTex, input.uv * _OpacityMaskTex_ST.xy + _OpacityMaskTex_ST.zw).r;
    half alpha = saturate(_OutlineColor.a) * visibility * input.widthMask;
    clip(alpha - GEM_OUTLINE_ALPHA_CUTOFF);
    half3 mainColor = saturate(mainTex.rgb * _BaseColor.rgb);
    half3 color = lerp(_OutlineColor.rgb, _OutlineColor.rgb * mainColor, saturate(_OutlineMainColorMix));

    bool directional = abs(_WorldSpaceLightPos0.w) < 0.5h;
    float3 lightVector = directional
        ? _WorldSpaceLightPos0.xyz
        : (_WorldSpaceLightPos0.xyz - input.positionWS);
    half3 lightDirection = GemSafeNormalize(lightVector);
    half lightResponse = saturate(dot(input.normalWS, lightDirection));
    half lightFactor = lerp(
        1.0h,
        lerp(GEM_OUTLINE_LIGHT_FLOOR, 1.0h, lightResponse),
        saturate(_OutlineLightStrength));
    half3 lightColor = lerp(half3(1.0h, 1.0h, 1.0h), max(_LightColor0.rgb, half3(0.0h, 0.0h, 0.0h)), saturate(_OutlineLightColorMix));
    half shadow = GemResolveShadowAttenuation(GemSampleMainShadow(input.positionWS));
    color *= lightColor * lightFactor * lerp(1.0h, shadow, saturate(_OutlineShadowReceive));
    return half4(color * alpha, alpha);
#else
    return half4(0.0h, 0.0h, 0.0h, 0.0h);
#endif
}

GemShadowVaryings GemVertShadowCaster(GemShadowAttributes v)
{
    GemShadowVaryings o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    TRANSFER_SHADOW_CASTER_NORMALOFFSET(o);
    o.uv = v.uv * _OpacityMaskTex_ST.xy + _OpacityMaskTex_ST.zw;
    return o;
}

half4 GemFragShadowCaster(GemShadowVaryings input) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(_EnableShadowCaster - 0.5h);
    half visibility = UNITY_SAMPLE_TEX2D(_OpacityMaskTex, input.uv).r;
    clip(visibility - saturate(_ShadowCasterCutoff));
    SHADOW_CASTER_FRAGMENT(input)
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
    return pow(saturate(1.0h - dot(normalWS, viewDirWS)), max(power, GEM_PARAMETER_EPSILON));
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

#if defined(_GEM_FACET_NORMAL)
float3 GemFacetNormalHash3(float3 value)
{
    value = frac(value * float3(0.1031, 0.1030, 0.0973) + _FacetNormalSeed.xxx);
    value += dot(value, value.yzx + 33.33);
    return frac((value.xxy + value.yxx) * value.zyx);
}

float3 GemFacetNormalCellFeature(float3 cell)
{
    return lerp(GEM_FACET_FEATURE_MIN, GEM_FACET_FEATURE_MAX, GemFacetNormalHash3(cell));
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
    half edgeWidth = lerp(GEM_FACET_EDGE_MIN, GEM_FACET_EDGE_MAX, saturate(_FacetNormalEdgeSoftness));
    half interiorMask = smoothstep(0.0h, edgeWidth, max(edgeGap, 0.0h));

    float3 baseNormalOS = GemSafeNormalize(mul((float3x3)unity_WorldToObject, baseNormalWS));
    float3 radialDirection = GemSafeNormalize(nearestFeature - scaledPosition);
    float3 randomDirection = GemFacetNormalCellDirection(nearestCell);
    float3 detailDirection = GemSafeNormalize(lerp(
        radialDirection,
        randomDirection,
        saturate(_FacetNormalRandomness)));
    float3 tangentDirection = detailDirection - baseNormalOS * dot(detailDirection, baseNormalOS);
    if (dot(tangentDirection, tangentDirection) <= GEM_VECTOR_EPSILON)
    {
        tangentDirection = GemSafeNormalize(cross(baseNormalOS, float3(0.0, 1.0, 0.0)));
        if (dot(tangentDirection, tangentDirection) <= GEM_VECTOR_EPSILON)
        {
            tangentDirection = GemSafeNormalize(cross(baseNormalOS, float3(1.0, 0.0, 0.0)));
        }
    }

    float3 detailNormalOS = GemSafeNormalize(
        baseNormalOS + tangentDirection * saturate(_FacetNormalDepth) * GEM_FACET_DEPTH_SCALE);
    float3 detailNormalWS = GemSafeNormalize(UnityObjectToWorldNormal(detailNormalOS));
    half blend = strength * interiorMask;
    return GemSafeNormalize(lerp(baseNormalWS, detailNormalWS, blend));
}
#endif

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

    float3 stretch = max(abs(_VolumeStretch.xyz), float3(0.001, 0.001, 0.001));
    position /= stretch;
    normal = GemSafeNormalize(normal * stretch);
    viewDirection = GemSafeNormalize(viewDirection / stretch);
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
    if (dot(bentDir, bentDir) > GEM_VECTOR_EPSILON)
    {
        rayDir = GemSafeNormalize(bentDir);
    }

    half mainMask = 0.0h;
    half secondaryMask = 0.0h;
    float stepDistance = _StepLength * GEM_FIELD_STEP_SIZE;

    [unroll]
    for (int i = 0; i < GEM_FIELD_STEP_COUNT; i++)
    {
        float stepT = (i + 0.5) * GEM_FIELD_STEP_SIZE;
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
        half mainSample = pow(
            saturate(mainNoise),
            max(_VolumeMainPower, GEM_PARAMETER_EPSILON)) * _VolumeMainMultiply * GEM_FIELD_MAIN_GAIN;
        mainMask += saturate(pow(saturate(mainSample), _FieldShapePower)) * stepFade;
        #if defined(_GEM_INTERNAL_CRACKS_DETAIL)
            half secondarySample = saturate(secondaryNoise) * _VolumeSecondaryStrength * GEM_FIELD_DETAIL_GAIN;
            secondaryMask += saturate(secondarySample) * stepFade;
        #endif
    }

    return saturate(half2(mainMask, secondaryMask));
}

half CrystalGlowMask(GemSurface surface)
{
    half volumeMask = saturate(surface.fieldMain + surface.fieldSecondary);
    half edgeMask = max(_GlowEdgeWeight, 0.0h);
    half fresnelMask = surface.fresnel * saturate(_GlowFresnelWeight);
    half mask = saturate(pow(
        saturate(volumeMask),
        max(_GlowVolumePower, GEM_PARAMETER_EPSILON)) + edgeMask + fresnelMask);
    half contrast = max(_GlowContrast, GEM_PARAMETER_EPSILON);
    return saturate((mask - 0.5h) * contrast + 0.5h);
}

FieldGlow CrystalResolveFieldGlow(GemVaryings input, GemSurface surface)
{
    FieldGlow result;
    result = (FieldGlow)0;

    half volumeMask = saturate(surface.fieldMain + surface.fieldSecondary);
    half glowMask = CrystalGlowMask(surface);
    half threshold1 = saturate(_GlowThreshold1);
    half threshold2 = max(saturate(_GlowThreshold2), threshold1 + GEM_PARAMETER_EPSILON);
    half lowerSpan = max(threshold1, GEM_PARAMETER_EPSILON);
    half3 ramp = glowMask < threshold1
        ? lerp(_GlowColor0.rgb, _GlowColor1.rgb, saturate(glowMask / lowerSpan))
        : lerp(_GlowColor1.rgb, _GlowColor2.rgb, saturate(
            (glowMask - threshold1) / max(threshold2 - threshold1, GEM_PARAMETER_EPSILON)));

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

    half2 field = half2(0.0h, 0.0h);
    #if defined(_GEM_INTERNAL_CRACKS)
        field = CrystalInternalField(input, surface);
    #endif
    surface.fieldMain = field.x;
    surface.fieldSecondary = field.y;
    surface.fieldMask = saturate(field.x + field.y);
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
    return matcap * saturate(mask);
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

#if defined(_GEM_FLAKE)
float2 CrystalFlakeMatcapVector(half3 viewDirectionWS, half3 normalWS)
{
    // Match the source Flake's camera and world-up correction so the grid does not roll with the view.
    float3 viewNormal = mul(float4(normalWS, 1.0), UNITY_MATRIX_I_V).xyz;
    float3 viewBase = mul((float3x3)UNITY_MATRIX_V, viewDirectionWS)
        * float3(-1.0, -1.0, 1.0)
        + float3(0.0, 0.0, 1.0);
    float3 viewDetail = viewNormal * float3(-1.0, -1.0, 1.0);
    float denominator = abs(viewBase.z) > GEM_SCREEN_EPSILON
        ? viewBase.z
        : (viewBase.z < 0.0 ? -GEM_SCREEN_EPSILON : GEM_SCREEN_EPSILON);
    viewNormal = viewBase * dot(viewBase, viewDetail) / denominator - viewDetail;

    float2 viewTop = mul((float3x3)UNITY_MATRIX_V, float3(0.0, 1.0, 0.0)).xy;
    if (dot(viewTop, viewTop) > GEM_VECTOR_EPSILON)
    {
        viewTop = normalize(viewTop);
        float angle = sign(viewTop.x) * acos(clamp(viewTop.y, -1.0, 1.0));
        float sine = sin(angle);
        float cosine = cos(angle);
        viewNormal.xy = mul(viewNormal.xy, float2x2(cosine, sine, -sine, cosine));
    }

    return GemSafeNormalize(viewNormal).xy;
}

half3 CrystalApplyFacetFlake(
    GemVaryings input,
    GemSurface surface,
    half3 color,
    half isBackface)
{
    half strength = saturate(_FlakeStrength);
    if (strength <= GEM_SIGNAL_EPSILON)
    {
        return color;
    }

    half normalBlend = saturate(_FlakeNormalBlend);
    half3 geometryNormal = lerp(input.normalWS, -input.normalWS, saturate(isBackface));
    half3 flakeNormal = GemSafeNormalize(lerp(geometryNormal, surface.normalWS, normalBlend));
    float2 matcapVector = CrystalFlakeMatcapVector(surface.viewDirWS, flakeNormal);
    float size = rcp(max(lerp(_FlakeSizeFront, _FlakeSizeBack, saturate(isBackface)), 0.02));
    matcapVector *= size;

    float3 basePositionWS = mul(unity_ObjectToWorld, float4(0.0, 0.0, 0.0, 1.0)).xyz;
    float3 localViewDirection = GemSafeNormalize(mul(
        (float3x3)unity_WorldToObject,
        _WorldSpaceCameraPos - basePositionWS));
    float shear = saturate(_FlakeShear);
    float twinkle = max(_FlakeTwinkle, 0.0);
    float phaseA = dot(localViewDirection.xyz, localViewDirection.yzx) * twinkle;
    float phaseB = dot(localViewDirection.xyz, localViewDirection.zyx) * twinkle;

    float2 checkerA = step(0.5, frac(
        matcapVector.xy + matcapVector.yx * shear + phaseA));
    float2 mirroredVector = matcapVector * float2(1.0, -1.0);
    float2 checkerB = step(0.5, frac(
        mirroredVector.xy + mirroredVector.yx * shear + phaseB));
    half patternA = step(0.5, abs(checkerA.x - checkerA.y));
    half patternB = step(0.5, abs(checkerB.x - checkerB.y));

    half brighten = max(_FlakeBrighten, 0.0h);
    half darken = max(_FlakeDarken, 0.0h);
    half factor = lerp(darken, brighten, patternA)
        * lerp(darken, brighten, patternB);
    return color * lerp(1.0h, factor, strength);
}
#endif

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
    return floor(GemClamp(_FiberMode, 0.0h, 1.0h) + 0.5h);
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
    if (dot(refractedDirectionOS, refractedDirectionOS) > GEM_VECTOR_EPSILON)
    {
        rayDirectionOS = GemSafeNormalize(refractedDirectionOS);
    }

    float radius = max(length(surfaceOS), GEM_FIBER_MIN_RADIUS);
    float3 entryOS = surfaceOS + rayDirectionOS * max(
        radius * GEM_FIBER_ENTRY_SCALE,
        GEM_FIBER_MIN_ENTRY_OFFSET);
    float2 sphereHit = GemSphereIntersection(entryOS, rayDirectionOS, radius);

    ray.entryOS = entryOS;
    ray.directionOS = rayDirectionOS;
    ray.radius = radius;
    ray.coverage = FiberCoverage();
    ray.travelDistance = max(sphereHit.y, 0.0) * ray.coverage;
    return ray.travelDistance > GEM_VECTOR_EPSILON;
}

float FiberVeinWarpDensity(float3 position)
{
    float2 foldParams = FiberFoldParams(0.7, -0.7);
    float3 p = position * FiberScale();
    float3 origin = p;
    float density = 0.0;

    [unroll]
    for (int i = 0; i < GEM_FIBER_FOLD_ITERATIONS; i++)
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
    float folded = FiberVeinWarpDensity(position * 0.75);
    float veinA = sin(dot(p, float3(7.13, 11.71, 5.41)) + folded * 4.0);
    float veinB = sin(dot(p.zxy, float3(13.31, 4.17, 8.69)) - folded * 2.5);
    float bands = 1.0 - abs(veinA * 0.65 + veinB * 0.35);
    return saturate(pow(saturate(bands), 3.0) * (0.45 + folded));
}

half FiberDensity(float3 normalizedSample, half mode)
{
    if (mode < 0.5h)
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
        return FiberMarblePaletteColor(density, phase);
    }

    return FiberVeinPaletteColor(density, phase);
}

half FiberPersistence(half mode)
{
    if (mode < 0.5h)
    {
        return 0.99h;
    }

    return 0.975h;
}

half FiberStepWeight(half density, half coverage, half mode)
{
    if (mode < 0.5h)
    {
        return lerp(0.035h, 0.06h, coverage);
    }

    return density * lerp(0.065h, 0.105h, coverage);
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
    for (int i = 0; i < GEM_FIBER_STEP_COUNT; i++)
    {
        float stepT = (i + 0.5) * GEM_FIBER_STEP_SIZE;
        float3 sampleOS = ray.entryOS + ray.directionOS * (ray.travelDistance * stepT);
        float3 normalizedSample = sampleOS / ray.radius;
        float3 fiberSample = FiberResolveSamplePosition(sampleOS) / ray.radius;
        float3 impuritySample = FiberAnimatePosition(fiberSample, stepT);
        half density = FiberVolumeDensity(normalizedSample, impuritySample, ray.coverage, contrast, mode);
        half phase = FiberPhase(impuritySample, stepT);
        half3 sampleColor = FiberSampleColor(density, phase, mode);
        accumulated = accumulated * persistence + sampleColor * FiberStepWeight(density, ray.coverage, mode);
    }

    half volumeMask = saturate(dot(accumulated, GEM_LUMINANCE_WEIGHTS));
    half fresnelWeight = saturate(lerp(1.0h, surface.fresnel + volumeMask, saturate(_FiberFresnel)));
    return accumulated * GemClamp(_FiberBrightness, 0.0h, 4.0h) * fresnelWeight * impurityStrength;
}

half3 GemApplyContrast(half3 color, half contrast)
{
    half safeContrast = max(contrast, GEM_PARAMETER_EPSILON);
    return max((color - 0.5h) * safeContrast + 0.5h, half3(0.0h, 0.0h, 0.0h));
}

float2 GemGetScreenUV(GemVaryings input)
{
    return input.grabPosition.xy / max(input.grabPosition.w, GEM_SCREEN_EPSILON);
}

float2 GemClampScreenUV(float2 uv)
{
    float2 border = max(
        _GemBackgroundTexture_TexelSize.xy * GEM_SCREEN_BORDER_TEXELS,
        float2(GEM_SCREEN_EPSILON, GEM_SCREEN_EPSILON));
    return clamp(uv, border, 1.0 - border);
}

float GemScreenOffsetValidity(float2 baseUV, float2 offset)
{
    float2 border = max(
        _GemBackgroundTexture_TexelSize.xy * GEM_SCREEN_BORDER_TEXELS,
        float2(GEM_SCREEN_EPSILON, GEM_SCREEN_EPSILON));
    float2 safeMin = border;
    float2 safeMax = 1.0 - border;
    float2 room = lerp(baseUV - safeMin, safeMax - baseUV, step(0.0, offset));
    float2 requested = abs(offset);
    float2 axisValidity = saturate(room / max(
        requested,
        float2(GEM_SCREEN_OFFSET_EPSILON, GEM_SCREEN_OFFSET_EPSILON)));
    axisValidity = max(
        axisValidity,
        1.0 - step(float2(GEM_SCREEN_OFFSET_EPSILON, GEM_SCREEN_OFFSET_EPSILON), requested));
    float validity = min(axisValidity.x, axisValidity.y);
    return validity * validity * (3.0 - 2.0 * validity);
}

float2 GemApplySafeScreenOffset(float2 baseUV, float2 offset, float validity)
{
    float2 border = max(
        _GemBackgroundTexture_TexelSize.xy * GEM_SCREEN_BORDER_TEXELS,
        float2(GEM_SCREEN_EPSILON, GEM_SCREEN_EPSILON));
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

half3 GemSampleRefractionColor(float2 centerUV, float2 refractionOffset)
{
    #if defined(_GEM_REFRACTION_DISPERSION)
        half chromatic = GemClamp(_ChromaticAberration, -0.95h, 0.95h);
        float2 splitOffset = refractionOffset * chromatic;
        half3 sampleR = GemSampleSceneColor(GemResolveSafeScreenUV(centerUV, -splitOffset));
        half3 sampleG = GemSampleSceneColor(centerUV);
        half3 sampleB = GemSampleSceneColor(GemResolveSafeScreenUV(centerUV, splitOffset));
        return half3(sampleR.r, sampleG.g, sampleB.b);
    #else
        return GemSampleSceneColor(centerUV);
    #endif
}

#if defined(_GEM_REFRACTION_BLUR)
half3 GemSampleRefractionBlur(float2 centerUV, float2 refractionOffset)
{
    float2 pixelRadius = _GemBackgroundTexture_TexelSize.xy * max(_RefractionBlurRadius, 0.0h);
    half3 center = GemSampleRefractionColor(centerUV, refractionOffset);
    half3 blurred = center * 2.0h;
    blurred += GemSampleRefractionColor(
        GemResolveSafeScreenUV(centerUV, float2(pixelRadius.x, 0.0)), refractionOffset);
    blurred += GemSampleRefractionColor(
        GemResolveSafeScreenUV(centerUV, float2(-pixelRadius.x, 0.0)), refractionOffset);
    blurred += GemSampleRefractionColor(
        GemResolveSafeScreenUV(centerUV, float2(0.0, pixelRadius.y)), refractionOffset);
    blurred += GemSampleRefractionColor(
        GemResolveSafeScreenUV(centerUV, float2(0.0, -pixelRadius.y)), refractionOffset);
    blurred *= (1.0h / 6.0h);
    return lerp(center, blurred, saturate(_RefractionBlur));
}
#endif

half3 CrystalRefraction(GemVaryings input, GemSurface surface, float2 screenUV)
{
    half3 facingNormalWS = dot(surface.normalWS, surface.viewDirWS) < 0.0h
        ? -surface.normalWS
        : surface.normalWS;
    float2 normalVS = mul((float3x3)UNITY_MATRIX_V, facingNormalWS).xy;
    half ndotv = saturate(dot(facingNormalWS, surface.viewDirWS));
    half refractionFresnel = pow(
        saturate(1.0h - ndotv),
        max(_RefractionFresnelPower, GEM_PARAMETER_EPSILON));
    half iorWeight = lerp(0.55h, 1.0h, saturate((_IOR - 1.0h) / 1.5h));
    float2 aspectCorrection = float2(
        _GemBackgroundTexture_TexelSize.x / max(
            _GemBackgroundTexture_TexelSize.y,
            GEM_SCREEN_OFFSET_EPSILON),
        1.0);
    float2 offset = normalVS
        * aspectCorrection
        * (_RefractionDistortion * refractionFresnel * GEM_REFRACTION_OFFSET_SCALE * iorWeight);
    float2 centerUV = GemResolveSafeScreenUV(screenUV, offset);
    half3 refracted = half3(0.0h, 0.0h, 0.0h);
    #if defined(_GEM_REFRACTION_BLUR)
        refracted = GemSampleRefractionBlur(centerUV, offset);
    #else
        refracted = GemSampleRefractionColor(centerUV, offset);
    #endif
    refracted *= max(_RefractionTint.rgb, half3(0.0h, 0.0h, 0.0h));
    refracted = GemApplyContrast(refracted, _RefractionContrast);
    return refracted;
}

#if defined(_GEM_CAUSTICS)
float CrystalCausticsHash31(float3 value)
{
    value = frac(value * float3(0.1031, 0.1030, 0.0973));
    value += dot(value, value.yzx + 33.33);
    return frac((value.x + value.y) * value.z);
}

float CrystalCausticsValueNoise3D(float3 position)
{
    float3 cell = floor(position);
    float3 local = frac(position);
    local = local * local * (3.0 - 2.0 * local);

    float n000 = CrystalCausticsHash31(cell + float3(0.0, 0.0, 0.0));
    float n100 = CrystalCausticsHash31(cell + float3(1.0, 0.0, 0.0));
    float n010 = CrystalCausticsHash31(cell + float3(0.0, 1.0, 0.0));
    float n110 = CrystalCausticsHash31(cell + float3(1.0, 1.0, 0.0));
    float n001 = CrystalCausticsHash31(cell + float3(0.0, 0.0, 1.0));
    float n101 = CrystalCausticsHash31(cell + float3(1.0, 0.0, 1.0));
    float n011 = CrystalCausticsHash31(cell + float3(0.0, 1.0, 1.0));
    float n111 = CrystalCausticsHash31(cell + float3(1.0, 1.0, 1.0));
    float nx00 = lerp(n000, n100, local.x);
    float nx10 = lerp(n010, n110, local.x);
    float nx01 = lerp(n001, n101, local.x);
    float nx11 = lerp(n011, n111, local.x);
    return lerp(lerp(nx00, nx10, local.y), lerp(nx01, nx11, local.y), local.z);
}

half CrystalCausticsRidge(float value, half sharpness)
{
    half ridge = 1.0h - abs(value * 2.0h - 1.0h);
    return pow(saturate(ridge), lerp(0.75h, 3.0h, sharpness));
}

half CrystalCausticsVolumeField(float3 position, float phase, half sharpness)
{
    float3 warpedPosition = position;
    warpedPosition += sin(position.yzx * float3(1.17, 1.43, 1.31) + phase) * 0.21;
    float lowFrequency = CrystalCausticsValueNoise3D(warpedPosition * 1.15 + phase * 0.07);
    float midFrequency = CrystalCausticsValueNoise3D(warpedPosition * 2.35 - phase * 0.11);
    float highFrequency = CrystalCausticsValueNoise3D(warpedPosition * 4.70 + phase * 0.17);
    half broadRidge = CrystalCausticsRidge(lowFrequency, sharpness);
    half filamentRidge = CrystalCausticsRidge(midFrequency, sharpness);
    half detailRidge = CrystalCausticsRidge(highFrequency, sharpness);
    return saturate(broadRidge * 0.52h + filamentRidge * 0.33h + detailRidge * 0.15h);
}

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
    float causticsScale = max(_CausticsScale, GEM_PARAMETER_EPSILON);
    float3 viewDirectionOS = GemSafeNormalize(mul((float3x3)unity_WorldToObject, surface.viewDirWS));
    float3 rayDirectionOS = GemSafeNormalize(-viewDirectionOS);
    float stepDistance = GEM_CAUSTICS_TRAVEL_DISTANCE / GEM_CAUSTICS_STEP_COUNT;
    float3 rayOriginOS = input.positionOS + rayDirectionOS * GEM_CAUSTICS_ORIGIN_OFFSET;
    half sharpness = saturate(_CausticsSharpness);
    half threshold = saturate(_CausticsThreshold);
    half accumulated = 0.0h;

    // Depth accumulation keeps the caustics inside the volume instead of on the surface.
    [unroll]
    for (int i = 0; i < GEM_CAUSTICS_STEP_COUNT; i++)
    {
        half depth = (i + 0.5h) / GEM_CAUSTICS_STEP_COUNT;
        float3 samplePosition = rayOriginOS + rayDirectionOS * (stepDistance * (i + 0.5));
        samplePosition *= causticsScale;
        samplePosition += float3(timeOffset * 0.17, -timeOffset * 0.13, timeOffset * 0.11);

        half field = CrystalCausticsVolumeField(samplePosition, timeOffset + depth * 3.7h, sharpness);
        half depthProfile = sin(depth * GEM_PI);
        half sliceVariation = GEM_CAUSTICS_SLICE_BASE
            + GEM_CAUSTICS_SLICE_VARIATION
            * sin(dot(samplePosition, float3(0.71, -0.53, 0.89)) + timeOffset * 0.31h);
        accumulated += field * depthProfile * sliceVariation;
    }

    half pattern = saturate(accumulated / GEM_CAUSTICS_NORMALIZATION);
    pattern = saturate((pattern - threshold) / max(1.0h - threshold, GEM_PARAMETER_EPSILON));

    half centerWeight = lerp(1.0h, 1.0h - surface.fresnel, GEM_CAUSTICS_CENTER_WEIGHT);
    GemLight mainLight = GemGetMainLight(input.positionWS);
    half lightWeight = saturate(dot(surface.normalWS, mainLight.direction) * 0.5h + 0.5h);
    lightWeight *= GemResolveShadowAttenuation(mainLight.shadowAttenuation);
    lightWeight = lerp(1.0h, lightWeight, saturate(_CausticsLightInfluence));
    half signal = saturate(pattern * centerWeight * lightWeight);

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

    half fresnel = pow(saturate(surface.fresnel), GEM_REFLECTION_FRESNEL_POWER);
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
    proceduralColor /= max(
        max(proceduralColor.r, proceduralColor.g),
        max(proceduralColor.b, GEM_PARAMETER_EPSILON));
    proceduralColor = lerp(half3(0.12h, 0.12h, 0.12h), proceduralColor, 0.88h);
    half proceduralLuminance = dot(proceduralColor, GEM_LUMINANCE_WEIGHTS);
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
    if (activation <= GEM_SIGNAL_EPSILON || strength <= 0.0h)
    {
        return half3(0.0h, 0.0h, 0.0h);
    }

    half spectralSum = max(source.r + source.g + source.b, GEM_PARAMETER_EPSILON);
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
    half facetGate = saturate((facetSeed - threshold) / max(gateWidth, GEM_PARAMETER_EPSILON));
    facetGate = facetGate * facetGate * (3.0h - 2.0h * facetGate);

    half directionPhase = facetSeed * GEM_TWO_PI;
    float3 sparkleDirectionOS = GemSafeNormalize(float3(
        cos(directionPhase),
        sin(directionPhase * 1.37h),
        cos(directionPhase * 1.91h)));
    float3 sparkleDirectionWS = GemSafeNormalize(mul((float3x3)unity_ObjectToWorld, sparkleDirectionOS));
    float3 facetNormalWS = GemSafeNormalize(lerp(
        surface.normalWS,
        geometricNormalWS,
        GEM_FIRE_FACET_NORMAL_BLEND));
    float3 reflectedView = reflect(-surface.viewDirWS, facetNormalWS);
    half alignment = saturate(abs(dot(reflectedView, sparkleDirectionWS)));
    half sharpness = saturate(_FireSharpness);
    half broadLobe = pow(alignment, exp2(lerp(2.0h, 5.0h, sharpness))) * lerp(0.55h, 0.18h, sharpness);
    half needleLobe = pow(alignment, exp2(lerp(5.0h, 8.0h, sharpness)));
    half facetSignal = max(broadLobe, needleLobe) * facetGate;

    half signal = saturate(facetSignal * GEM_FIRE_FACET_SIGNAL_GAIN);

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
    half edgeMask = lerp(
        1.0h,
        saturate(surface.fresnel + GEM_FIRE_INTERNAL_EDGE_OFFSET),
        GEM_FIRE_INTERNAL_EDGE_WEIGHT);
    return saturate(edgeMask * GEM_FIRE_INTERNAL_EDGE_GAIN);
}

float3 FireFacetNormal(GemVaryings input, GemSurface surface, half spectralOffset)
{
    float3 geometricNormalWS = CrystalFireGeometricNormalWS(input);
    half2 facetRandom = CrystalFireFacetRandom(input);
    float3 tangentWS = GemSafeNormalize(input.tangentWS.xyz - geometricNormalWS * dot(input.tangentWS.xyz, geometricNormalWS));
    float3 bitangentWS = GemSafeNormalize(cross(geometricNormalWS, tangentWS) * input.tangentWS.w);
    half phase = facetRandom.x * GEM_TWO_PI + spectralOffset * 1.37h;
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
    half bounceCount = GemClamp(_FireBounces, 1.0h, (half)GEM_FIRE_MAX_BOUNCES);

    [unroll]
    for (int i = 0; i < GEM_FIRE_MAX_BOUNCES; i++)
    {
        half bounceT = (i + 1.0h) * GEM_FIRE_BOUNCE_STEP
            + spectralOffset * GEM_FIRE_BOUNCE_SPECTRAL_STEP;
        half bounceWeight = saturate(bounceCount - (half)i);
        float3 facetNormal = FireFacetNormal(input, surface, spectralOffset + bounceT);
        float3 reflected = GemSafeNormalize(reflect(rayDir, facetNormal));
        half bend = lerp(0.16h, 0.42h, saturate(0.7h + surface.fresnel * 0.3h));
        rayDir = GemSafeNormalize(lerp(rayDir, reflected, bend * bounceWeight));
        normalWS = GemSafeNormalize(lerp(
            normalWS,
            facetNormal,
            GEM_FIRE_TRACE_NORMAL_BLEND * bounceWeight));
    }

    float3 exitDir = refract(rayDir, -normalWS, max(_IOR + spectralOffset * _FireDispersion, 1.001));
    if (dot(exitDir, exitDir) <= GEM_VECTOR_EPSILON)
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
    for (int spectralIndex = 0; spectralIndex < GEM_FIRE_SPECTRAL_SAMPLE_COUNT; spectralIndex++)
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
    half attenuation = light.distanceAttenuation * GemResolveShadowAttenuation(light.shadowAttenuation);
    return response * attenuation * light.color * GemClamp(_FireLightStrength, 0.0h, 8.0h);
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

// Voronoi cells provide stable polygon silhouettes for the directional sparkle gate.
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
                GEM_SPARKLE_CELL_JITTER);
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
    if (density <= GEM_SIGNAL_EPSILON)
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
    half phase = facetRandom.y * GEM_TWO_PI;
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
    half mainAttenuation = mainLight.distanceAttenuation
        * GemResolveShadowAttenuation(mainLight.shadowAttenuation);
    color += pow(nDotH, specPower) * sharpness * mainAttenuation * mainLight.color * highlightColor * strength;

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
    if (dot(direction, direction) <= GEM_SIGNAL_EPSILON)
    {
        direction = half3(0.0h, 1.0h, 0.0h);
    }
    return GemSafeNormalize(direction);
}

// Rotate the fill through one full turn around the camera-facing axis.
half3 CrystalGemStableFillDirection(GemVaryings input, GemSurface surface, half viewRotation)
{
    half3 skyDirection = GemGetSkyLightDirection(input.positionWS);
    half3 baseDirection = GemSafeNormalize(-skyDirection);
    half3 rotationAxis = GemSafeNormalize(UNITY_MATRIX_I_V._m02_m12_m22);
    half angle = saturate(viewRotation) * GEM_TWO_PI;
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
    if (strength <= GEM_SIGNAL_EPSILON)
    {
        return half3(0.0h, 0.0h, 0.0h);
    }

    half normalResponse = saturate(dot(surface.normalWS, responseDirection) * 0.5h + 0.5h);
    threshold = saturate(threshold);
    half transition = max(
        fwidth(normalResponse) * 2.0h,
        lerp(GEM_FILL_TRANSITION_MAX, GEM_FILL_TRANSITION_MIN, saturate(sharpness)));
    half signal = smoothstep(threshold - transition, threshold + transition, normalResponse);
    half3 fillColor = max(color, half3(0.0h, 0.0h, 0.0h));
    // Keep the additive fill independent from the gem tint.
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

half3 CrystalGemBodyLighting(GemVaryings input, GemSurface surface)
{
    half bodyStrength = saturate(_BodyLightingStrength);
    if (bodyStrength <= GEM_SIGNAL_EPSILON)
    {
        return half3(1.0h, 1.0h, 1.0h);
    }

    GemLight mainLight = GemGetMainLight(input.positionWS);
    half nDotL = saturate(dot(surface.normalWS, mainLight.direction));
    half mainShadow = GemResolveShadowAttenuation(mainLight.shadowAttenuation);
    half3 lighting = max(_BodyAmbientStrength, 0.0h).xxx;
    lighting += max(mainLight.color, half3(0.0h, 0.0h, 0.0h))
        * nDotL * mainLight.distanceAttenuation * mainShadow;

    #if defined(VERTEXLIGHT_ON)
    uint pixelLightCount = GemGetAdditionalLightsCount();
    for (uint lightIndex = 0u; lightIndex < pixelLightCount; ++lightIndex)
    {
        GemLight light = GemGetAdditionalLight(lightIndex, input.positionWS);
        half lightNdotL = saturate(dot(surface.normalWS, light.direction));
        lighting += max(light.color, half3(0.0h, 0.0h, 0.0h))
            * lightNdotL * light.distanceAttenuation;
    }
    #endif

    return lerp(
        half3(1.0h, 1.0h, 1.0h),
        saturate(lighting),
        bodyStrength);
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
    #if defined(_GEM_REFRACTION)
        float2 screenUV = GemClampScreenUV(GemGetScreenUV(input));
        half3 color = CrystalRefraction(input, surface, screenUV);
        color = lerp(color, color * surface.baseColor, saturate(_BaseTintStrength));
        return max(color, half3(0.0h, 0.0h, 0.0h));
    #else
        return max(surface.baseColor, half3(0.0h, 0.0h, 0.0h));
    #endif
}

half3 CrystalGemTransparent(
    GemVaryings input,
    GemSurface surface,
    GemComponents components,
    half3 transmission,
    half isBackface)
{
    half3 color = transmission * CrystalGemBodyLighting(input, surface);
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
    #if defined(_GEM_FLAKE)
        color = CrystalApplyFacetFlake(input, surface, color, isBackface);
    #endif
    #if defined(_GEM_FIRE_EMISSION)
        color += components.fire;
    #endif
    color += CrystalHighlight(input, surface);
    return max(color, half3(0.0h, 0.0h, 0.0h));
}

half3 CrystalGemBackfaceColor(GemVaryings input, GemSurface surface)
{
    GemComponents components = CrystalGemResolveComponents(input, surface);
    half3 response = CrystalGemTransparent(input, surface, components, surface.baseColor, 1.0h);
    return saturate(GemApplyContrast(saturate(response), _BackfaceContrast));
}

half3 GemSoftLight(half3 baseColor, half3 blendColor)
{
    baseColor = saturate(baseColor);
    blendColor = saturate(blendColor);
    half3 dark = baseColor
        - (1.0h - 2.0h * blendColor) * baseColor * (1.0h - baseColor);
    half3 light = baseColor
        + (2.0h * blendColor - 1.0h) * (sqrt(baseColor) - baseColor);
    return saturate(lerp(dark, light, step(0.5h, blendColor)));
}

half4 GemFragFrontfaceCore(GemVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    half4 mainTex = GemSampleMain(input);
    GemSurface surface = GemResolveSurface(input, mainTex);

    half visibility = surface.alpha;
    if (visibility <= GEM_SIGNAL_EPSILON)
    {
        discard;
    }

    half3 transmission = CrystalGemTransmission(input, surface);
    GemComponents components = CrystalGemResolveComponents(input, surface);
    half3 outputColor = CrystalGemTransparent(input, surface, components, transmission, 0.0h);

    half3 additiveColor = max(outputColor - transmission, half3(0.0h, 0.0h, 0.0h));
    half blendAlpha = visibility;

    half3 premultipliedColor = transmission * blendAlpha
        + additiveColor * visibility;
    return half4(premultipliedColor, blendAlpha);
}

half4 GemFragBackface(GemVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    half4 mainTex = GemSampleMain(input);
    GemSurface surface = GemResolveSurface(input, mainTex);
    surface.normalWS = -surface.normalWS;
    surface.fresnel = GemFresnel(surface.normalWS, surface.viewDirWS, _FresnelPower);

    half visibility = surface.alpha;
    if (visibility <= GEM_SIGNAL_EPSILON)
    {
        discard;
    }

    half preview = step(0.5h, _BackfacePreview);
    half strength = saturate(_BackfaceStrength);
    if (strength <= GEM_SIGNAL_EPSILON && preview < 0.5h)
    {
        discard;
    }

    half3 backfaceColor = CrystalGemBackfaceColor(input, surface);
    if (preview > 0.5h)
    {
        return half4(backfaceColor, 1.0h);
    }

    float2 screenUV = GemClampScreenUV(GemGetScreenUV(input));
    half3 frontColor = max(tex2D(_GrabTexture, screenUV).rgb, half3(0.0h, 0.0h, 0.0h));
    half rawFrontPeak = max(max(frontColor.r, frontColor.g), max(frontColor.b, 0.0h));
    half frontPeak = max(rawFrontPeak, GEM_SIGNAL_EPSILON);
    half3 normalizedFront = saturate(frontColor / frontPeak);
    half3 softLightColor = GemSoftLight(normalizedFront, backfaceColor) * frontPeak;
    half blendWeight = visibility * strength;
    half3 blendedColor = lerp(frontColor, softLightColor, blendWeight);
    // Keep a black or unavailable GrabPass from erasing the backface input.
    half hasFrontColor = step(GEM_SIGNAL_EPSILON, rawFrontPeak);
    half3 fallbackColor = lerp(frontColor, backfaceColor, blendWeight);
    half3 color = lerp(fallbackColor, blendedColor, hasFrontColor);
    return half4(color, 1.0h);
}

#endif
