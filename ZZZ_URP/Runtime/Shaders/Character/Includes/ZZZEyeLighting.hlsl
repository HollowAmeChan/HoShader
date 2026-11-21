#ifndef HOSHADER_ZZZ_EYE_LIGHTING_INCLUDED
#define HOSHADER_ZZZ_EYE_LIGHTING_INCLUDED

#include "ZZZFaceLighting.hlsl"

// Eye PS480 scene parameters, in their selected-program order cb0[171..186].
// Raw rows preserve the verified layout without inventing global producer semantics.
struct ZZZEyeFogParameters
{
    float4 row171, row172, row173, row174, row175, row176, row177, row178;
    float4 row179, row180, row181, row182, row183, row184, row185, row186;
    float weatherSaturation;
};

struct ZZZEyeFogResult { float3 transmission; float3 scattering; uint valid; };

ZZZEyeFogResult ZZZEvaluateEyeFog(float3 worldPosition, float3 cameraPosition,
    float3 mainLightDirection, float mainLightColorAlpha, ZZZEyeFogParameters p)
{
    ZZZEyeFogResult result;
    result.transmission = 1.0; result.scattering = 0.0; result.valid = 1u;
    bool heightLayer = p.row182.x + p.row182.y > 0.0;
    bool radialLayer = p.row175.w > 0.0 && p.row178.y > 0.0;
    if ((heightLayer && (!(abs(p.row182.z - p.row181.z) > 0.0)
        || !(abs(p.row180.z) > 0.0) || !(abs(p.row181.w - p.row180.w) > 0.0)))
        || (radialLayer && !(abs(2.0 * p.row178.y * p.row176.w) > 0.0)))
    {
        result.valid = 0u;
        return result; // Explicit diagnostic identity, never a native fallback claim.
    }
    float3 position = worldPosition;
    position.y = p.row182.w > 0.5 ? abs(position.y) : position.y;
    float3 direction = position - cameraPosition;
    float distance = length(direction);
    direction /= max(0.00999999978, distance);
    float phaseCosine = dot(direction, mainLightDirection);
    float fogDistance = min(p.row176.x, max(0.0, distance - p.row175.x));
    float verticalDistance = direction.y * fogDistance;
    bool skipExtinction = p.row177.x >= p.row178.x || p.row171.w < 9.99999975e-05;
    float heightScale = 5.0 / max(9.99999975e-05, p.row178.x - p.row177.x);
    float cameraExponent = (cameraPosition.y - p.row177.x) * heightScale;
    verticalDistance *= heightScale;
    float cameraDensity = exp2(-1.44269502 * cameraExponent);
    float integratedDensity = cameraDensity * (1.0 - exp2(-1.44269502 * verticalDistance)) / verticalDistance;
    integratedDensity = abs(verticalDistance) < 0.00999999978 ? cameraDensity : integratedDensity;
    float opticalDepth = 0.0500000007 * (p.row171.w * (-fogDistance * integratedDensity));
    float3 absorption = float3(p.row171.x, p.row172.x, p.row173.x);
    float3 transmission = min(1.0, exp2(1.44269502 * (absorption * opticalDepth)));
    transmission = skipExtinction ? 1.0 : transmission;
    float phaseRamp = saturate(0.0078125 * fogDistance);
    float anisotropySquared = p.row174.z * p.row174.z;
    float phaseDenominator = max(6.10351562e-05,
        (anisotropySquared + 1.0) - (phaseCosine * p.row174.z + phaseCosine * p.row174.z));
    phaseDenominator = 12.566371 * exp2(1.5 * log2(phaseDenominator));
    float phase = (1.0 - anisotropySquared) / phaseDenominator;
    float3 phaseColor = 0.5 * float3(p.row171.z, p.row172.z, p.row173.z) * phase;
    float3 baseScatter = 0.198943675 * float3(p.row171.y, p.row172.y, p.row173.y);
    float3 scattering = p.row172.w * (1.0 - transmission) * (phaseColor * phaseRamp + baseScatter);
    scattering *= mainLightColorAlpha;
    scattering *= 3.14159274;
    if (heightLayer)
    {
        float height = (position.y - p.row181.z) / (p.row182.z - p.row181.z);
        float blend = saturate((position.y - (p.row179.z - p.row180.z * 0.5)) / p.row180.z);
        float density = 0.0500000007 * (blend * (p.row182.x - p.row182.y) + p.row182.y);
        float segment = min(p.row180.w, max(0.0, distance - p.row179.w));
        float extinction = exp2(1.44269502 * ((-exp2(-1.44269502 * height) * density) * segment));
        extinction = min(1.0, extinction);
        float tail = saturate((distance - p.row180.w) / (p.row181.w - p.row180.w));
        extinction = tail * (1.0 - extinction) + extinction;
        float3 first = float3(p.row179.x, p.row180.x, p.row181.x);
        float3 second = float3(p.row179.y, p.row180.y, p.row181.y);
        float3 color = blend * (first - second) + second;
        scattering = scattering * extinction + color * (1.0 - extinction);
        transmission *= extinction;
    }
    if (radialLayer)
    {
        float3 center = float3(p.row175.y, p.row176.y, p.row177.y);
        float radiusBand = p.row178.y * (1.0 - p.row176.w);
        float reciprocalBand = 1.0 / (-radiusBand * 2.0 + p.row178.y + p.row178.y);
        float t = saturate((length(position - center) - radiusBand) * reciprocalBand);
        float smooth = t * t; smooth = 1.0 - (t * -2.0 + 3.0) * smooth;
        float radial = p.row175.w * smooth;
        transmission = radial * ((1.0 - p.row178.z) - transmission) + transmission;
        float3 radialColor = float3(p.row175.z, p.row176.z, p.row177.z);
        scattering = radial * (radialColor - scattering) + scattering;
    }
    if (p.row183.x >= 0.5)
    {
        float opacity = 1.0 - saturate(dot(transmission, float3(0.298999995, 0.587000012, 0.114)));
        opacity = saturate(p.row184.x - opacity);
        bool apply = 9.99999975e-05 < opacity;
        float height = saturate((position.y - p.row183.y) / max(9.99999975e-05, p.row184.y - p.row183.y));
        float heightWeight = exp2(max(0.00999999978, p.row186.x) * log2(1.0 - height));
        heightWeight = min(heightWeight, saturate(p.row185.y));
        float distanceWeight = 1.0 - exp2(1.44269502 * (-max(9.99999975e-05, p.row186.y) * distance));
        float amount = min(min(p.row185.x, heightWeight * distanceWeight), opacity);
        float remainder = min(1.0, 1.0 - amount);
        if (apply)
        {
            transmission *= remainder;
            scattering = scattering * remainder + float3(p.row183.z, p.row184.z, p.row185.z) * amount;
        }
    }
    result.transmission = transmission; result.scattering = scattering;
    return result;
}

float3 ZZZEyeFinalizeFogColor(float3 straightColor, ZZZEyeFogResult fog, float weatherSaturation)
{
    float3 color = straightColor * fog.transmission + fog.scattering;
    float luminance = dot(color, float3(0.212672904, 0.715152204, 0.0721750036));
    float3 adjusted = weatherSaturation * (color - luminance) + luminance;
    return weatherSaturation < 0.999000013 ? adjusted : color;
}

// Reconstruction contract flags, not the original actor buffer or shader flags.
#define ZZZ_EYE_BASE_COLOR_AVAILABLE 1u
#define ZZZ_EYE_VERTEX_LOOKUP_AVAILABLE 2u
#define ZZZ_EYE_FACE_SURFACE_AVAILABLE 4u
#define ZZZ_EYE_ACTOR_AVAILABLE 8u
#define ZZZ_EYE_SHADOW_AVAILABLE 16u
#define ZZZ_EYE_PALETTE_AVAILABLE 32u
#define ZZZ_EYE_AMBIENT_AVAILABLE 64u
#define ZZZ_EYE_ADDITIONAL_AVAILABLE 128u
#define ZZZ_EYE_FOG_AVAILABLE 256u
#define ZZZ_EYE_GLOBALS_AVAILABLE 512u
#define ZZZ_EYE_REQUIRED 1023u
#define ZZZ_EYE_INVALID_DOMAIN 1024u

struct ZZZEyeMaterialInputs
{
    float4 diagnosticDiffuse;
    float4 tintedPostOverlayDiffuse; // RGB tinted; A is original MainTex.a, not Color.a.
    float4 interpolatedVertexLookup; // VS integer Load: RGB*2, A unchanged, then interpolate.
    ZZZFaceEyeLightmap lightmap;
    float signedLightAngle;
    float vertexReceiver;
    float3 interpolatedNormal;
    float3 positionWS;
    float materialColorAlpha;
    float smoothness;
    float3 shallowColor, shadowColor;
    float fadeByZ, receiveShadows;
    float2 decolorizationContrast;
    float overrideAmount;
    float4 overrideColor;
};
struct ZZZEyeCompositionSources
{
    uint availableMask;
    float3 cameraPosition;
    float3 actorPosition;
    float actorRadius;
    float3 actorColor;
    float actor16W, actor28, actor32, actor52;
    float3 actorAmbientOther;
    float4 avatarColor;
    float entityY, packedParams0W;
    float4 gradientShape, gradientColor;
    ZZZFaceScenePalette palette;
    float3 characterAmbient, vertexAdditionalLight;
    float2 tonemapRange;
    float blackCanvas, mainShadowsOn, sampledMainVisibility, perObjectDelta, perObjectEnabled;
    float3 fogMainLightDirection;
    float fogMainLightColorAlpha;
    ZZZEyeFogParameters fog;
};
struct ZZZEyeMaterialResult
{
    float4 target0, target1, target2, target3;
    float3 albedo, composedLight, straightColor;
    uint missingInputs;
};

// The out-parameter body makes every diagnostic field's definition explicit at
// each early exit. FXC warns X4000 for the equivalent multi-return large struct
// function even when all fields are assigned; keep one public aggregate return.
void ZZZEvaluateEyeMaterialInto(ZZZEyeMaterialInputs material, ZZZEyeCompositionSources sources,
    out ZZZEyeMaterialResult result)
{
    result.albedo = 0.0; result.composedLight = 0.0; result.straightColor = 0.0;
    result.target1 = 0.0; result.target2 = 0.0; result.target3 = float4(0.5, 0.5, 0.5, 1.0);
    result.missingInputs = ZZZ_EYE_REQUIRED & ~sources.availableMask;
    result.target0 = float4(material.diagnosticDiffuse.rgb * material.diagnosticDiffuse.a, material.diagnosticDiffuse.a);
    if (result.missingInputs != 0u) return;
    float3 viewDelta = sources.cameraPosition - material.positionWS;
    float viewSquared = dot(viewDelta, viewDelta);
    float normalSquared = dot(material.interpolatedNormal, material.interpolatedNormal);
    if (!(viewSquared > 0.0) || !(normalSquared > 0.0) || !(abs(sources.tonemapRange.y - sources.tonemapRange.x) > 0.0))
    { result.missingInputs = ZZZ_EYE_INVALID_DOMAIN; return; }
    float3 view = viewDelta * rsqrt(viewSquared);
    float3 normal = ZZZFaceEyeGeometricNormal(material.interpolatedNormal);
    float4 base = ZZZApplyEyeLookup(material.tintedPostOverlayDiffuse, material.interpolatedVertexLookup);
    // Eye's log2 -> positive exponent -> exp2 chain preserves zero channels.
    // Reject negative logarithm inputs; black LUT/diffuse channels are valid.
    if (any(base.rgb < 0.0)) { result.missingInputs = ZZZ_EYE_INVALID_DOMAIN; return; }
    ZZZFacePreparedLight light = ZZZFacePrepareLight(sources.actorPosition, sources.actorRadius,
        sources.actorColor, sources.avatarColor.rgb, material.positionWS, view,
        material.materialColorAlpha, sources.gradientShape, sources.gradientColor);
    if (light.valid == 0u) { result.missingInputs = ZZZ_EYE_INVALID_DOMAIN; return; }
    float2 shadow = 1.0;
    if (sources.mainShadowsOn > 0.5)
        shadow = ZZZFaceResolveShadowInputs(sources.sampledMainVisibility, sources.entityY,
            sources.actor16W, sources.actor32, sources.perObjectDelta, sources.perObjectEnabled,
            material.receiveShadows, sources.avatarColor.a, sources.packedParams0W);
    ZZZFaceWeights weights = ZZZFaceLightingWeights(material.lightmap, material.signedLightAngle,
        material.smoothness, normal, light.direction, sources.actor28, sources.actor32, sources.actor52,
        material.vertexReceiver, sources.entityY, sources.avatarColor.a, 0.0, shadow.x, shadow.y);
    result.composedLight = ZZZFacePaletteLighting(weights, material.shallowColor, material.shadowColor,
        sources.palette, light.color, light.falloff, sources.actor32, material.materialColorAlpha,
        sqrt(viewSquared), sources.packedParams0W, material.fadeByZ);
    result.albedo = ZZZFaceAlbedoResponse(base.rgb, material.tintedPostOverlayDiffuse.rgb,
        material.interpolatedVertexLookup.rgb, light.direction, normal, material.interpolatedNormal, false);
    float3 indirect = sources.blackCanvas > 0.5 ? 0.0500000007.xxx : sources.actorAmbientOther;
    ZZZFaceFinalColor lit = ZZZFaceComposeColor(result.composedLight, result.albedo,
        sources.characterAmbient, sources.vertexAdditionalLight, indirect, sources.tonemapRange,
        material.decolorizationContrast.x, material.decolorizationContrast.y, material.overrideColor, material.overrideAmount);
    ZZZEyeFogResult fog = ZZZEvaluateEyeFog(material.positionWS, sources.cameraPosition,
        sources.fogMainLightDirection, sources.fogMainLightColorAlpha, sources.fog);
    if (fog.valid == 0u) { result.missingInputs = ZZZ_EYE_INVALID_DOMAIN; return; }
    result.straightColor = ZZZEyeFinalizeFogColor(lit.color, fog, sources.fog.weatherSaturation);
    // Eye PS asm754/755: premultiplication happens after the entire fog/weather chain.
    result.target0 = float4(result.straightColor * base.a, base.a);
}

ZZZEyeMaterialResult ZZZEvaluateEyeMaterial(ZZZEyeMaterialInputs material, ZZZEyeCompositionSources sources)
{
    ZZZEyeMaterialResult result;
    ZZZEvaluateEyeMaterialInto(material, sources, result);
    return result;
}

#endif
