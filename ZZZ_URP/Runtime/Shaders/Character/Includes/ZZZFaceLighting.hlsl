#ifndef HOSHADER_ZZZ_FACE_LIGHTING_INCLUDED
#define HOSHADER_ZZZ_FACE_LIGHTING_INCLUDED

#include "ZZZFaceEyeSurface.hlsl"
#include "ZZZStandardLighting.hlsl"

// Installed Face VS60/PS1500 local equations. Every actor/global/head/shadow
// value is caller supplied. This include does not create or qualify a producer.
struct ZZZFaceAngleResult { float signedAngle; uint valid; };

ZZZFaceAngleResult ZZZFaceApproximateSignedAngle(float localZ, float localY)
{
    ZZZFaceAngleResult result;
    result.valid = max(abs(localZ), abs(localY)) > 0.0 ? 1u : 0u;
    result.signedAngle = 0.0;
    if (result.valid == 0u) return result;
    float ratio = min(abs(localZ), abs(localY)) / max(abs(localZ), abs(localY));
    float square = ratio * ratio;
    float polynomial = square * 0.0208350997 - 0.0851330012;
    polynomial = square * polynomial + 0.180141002;
    polynomial = square * polynomial - 0.330299497;
    polynomial = square * polynomial + 0.999866009;
    float angle = ratio * polynomial;
    float complement = angle * -2.0 + 1.57079637;
    angle += abs(localY) < abs(localZ) ? complement : 0.0;
    // DXBC literal 0xc0490fdb; the decompiler's -3.141593 text rounds to a
    // different float, so preserve the instruction's exact pi constant.
    angle += localY < -localY ? asfloat(0xc0490fdbu) : 0.0;
    bool reverse = max(-localZ, localY) >= -max(-localZ, localY)
        && min(-localZ, localY) < -min(-localZ, localY);
    angle = reverse ? -angle : angle;
    result.signedAngle = 0.318309873 * angle;
    return result;
}

ZZZFaceAngleResult ZZZFaceVertexLightAngle(float3 entityLightPosition, float3 middlePosition,
    float3 objectBasisX, float3 objectBasisY, float3 worldToObjectX,
    float3 worldToObjectY, float3 worldToObjectZ)
{
    ZZZFaceAngleResult unavailable; unavailable.signedAngle = 0.0; unavailable.valid = 0u;
    float3 direction = entityLightPosition - middlePosition;
    float lengthSquared = dot(direction, direction);
    if (!(lengthSquared > 0.0) || !(dot(objectBasisX, objectBasisX) > 0.0)
        || !(dot(objectBasisY, objectBasisY) > 0.0)) return unavailable;
    direction *= rsqrt(lengthSquared);
    float3 side = -objectBasisX * rsqrt(max(1.17549435e-38, dot(objectBasisX, objectBasisX)));
    float2 upXZ = objectBasisY.xz * rsqrt(max(1.17549435e-38, dot(objectBasisY, objectBasisY)));
    float adjustment = 0.5 * abs(dot(side, direction));
    direction.xz = adjustment * upXZ + direction.xz;
    lengthSquared = dot(direction, direction);
    if (!(lengthSquared > 0.0)) return unavailable;
    direction.xz *= rsqrt(lengthSquared);
    direction.y = 9.99999975e-06;
    direction *= rsqrt(dot(direction, direction));
    float3 local = worldToObjectY * direction.y;
    local = worldToObjectX * direction.x + local;
    local = worldToObjectZ * direction.z + local;
    lengthSquared = dot(local, local);
    if (!(lengthSquared > 0.0)) return unavailable;
    local *= rsqrt(lengthSquared);
    return ZZZFaceApproximateSignedAngle(local.z, local.y);
}

float3 ZZZFaceOutlineAlbedo(float3 rgb, float3 outlineColor)
{
    float4 p = rgb.g >= rgb.b ? float4(rgb.gb, 0.0, 0.666666687 - 1.0)
        : float4(rgb.bg, -1.0, 0.666666687);
    float4 q = rgb.r >= p.x ? float4(rgb.r, p.y, p.z, p.x)
        : float4(p.x, p.y, p.w, rgb.r);
    float chroma = q.x - min(q.w, q.y);
    float hue = q.z + (q.w - q.y) / (chroma * 6.0 + 9.99999975e-05);
    float saturation = chroma / (9.99999975e-05 + q.x);
    float valueScale = (1.0 + q.x - saturation) * -0.200000003 + 0.800000012;
    float value = valueScale * q.x;
    float3 wave = frac(abs(hue) + float3(1.0, 0.666666687, 0.333333343));
    wave = saturate(abs(wave * 6.0 - 3.0) - 1.0);
    return value * (saturation * (wave - 1.0) + 1.0) * outlineColor;
}

struct ZZZFaceNoseAlbedoResult { float3 factor; float3 albedo; };
ZZZFaceNoseAlbedoResult ZZZFaceNoseAlbedo(float3 tintedPostOverlay, float diffuseAlpha,
    float regionCode, float3 outline0, float3 outline1, float3 outline2,
    float3 normalizedView, float3 headRow0, float3 headRow1, float horizontal, float lookDown)
{
    float truncatedRegion = trunc(regionCode);
    float3 outline = truncatedRegion < 0.600000024 ? outline2
        : (truncatedRegion < 0.800000012 ? outline1 : outline0);
    float3 shaded = ZZZFaceOutlineAlbedo(tintedPostOverlay, outline);
    shaded = diffuseAlpha * (1.0 - shaded) + shaded;
    float selected = ZZZFaceNoseLineSelector(normalizedView, headRow0, headRow1,
        horizontal, lookDown, diffuseAlpha);
    ZZZFaceNoseAlbedoResult result;
    result.factor = selected * (shaded - 1.0) + 1.0;
    result.albedo = result.factor * tintedPostOverlay;
    return result;
}

struct ZZZFaceWeights
{
    float shallow, shallowFade, shadow, shadowFade, front, sss, white;
};

struct ZZZFacePreparedLight
{
    float3 direction;
    float3 color;
    float falloff;
    uint valid;
};

ZZZFacePreparedLight ZZZFacePrepareLight(float3 entityPosition, float entityRadius,
    float3 entityColor, float3 avatarColor, float3 worldPosition, float3 normalizedView,
    float materialAlpha, float4 gradientShape, float4 gradientColor)
{
    ZZZFacePreparedLight result;
    result.direction = 0.0; result.color = 0.0; result.falloff = 0.0; result.valid = 0u;
    float3 delta = entityPosition - worldPosition;
    float squaredDistance = dot(delta, delta);
    if (!(entityRadius * entityRadius > 0.0) || !(squaredDistance > 0.0)) return result;
    float reciprocalDistance = rsqrt(max(1.17549435e-38, squaredDistance));
    float entityWeight = max(0.0, 1.0 - squaredDistance / (entityRadius * entityRadius));
    float3 sourceColor = entityWeight * (entityColor - avatarColor) + avatarColor;
    result.falloff = entityWeight * (entityWeight - 1.0) + 1.0;
    result.direction = materialAlpha * (delta * reciprocalDistance - normalizedView) + normalizedView;
    result.color = materialAlpha * (sourceColor - 0.800000012) + 0.800000012;
    if (gradientShape.w != 0.0)
    {
        float coordinate = saturate(dot(gradientShape.xyz, worldPosition) - gradientShape.w);
        float3 product = gradientColor.rgb * result.color;
        float3 screen = -result.color * gradientColor.rgb + gradientColor.rgb + result.color;
        float3 target = gradientColor.a * screen + product;
        // PS397 adds alpha*screen to product; screen already excludes product.
        result.color = coordinate * (target - result.color) + result.color;
    }
    result.valid = 1u;
    return result;
}

float2 ZZZFaceResolveShadowInputs(float mainVisibility, float entityY,
    float actor16W, float actor32, float perObjectDelta, float perObjectEnabled,
    float receiveShadows, float avatarAlpha, float packedParams0W)
{
    float main = (entityY * (1.0 - actor16W) + actor16W) * mainVisibility;
    float actorWeight = saturate(actor32 * 2.0 - 1.0);
    float avatarWeight = avatarAlpha * actorWeight;
    float perObject = min(1.0, actorWeight * perObjectDelta + 1.0);
    perObject = perObjectEnabled > 0.5 ? perObject : 1.0;
    float combined = perObject * main;
    float first = combined * receiveShadows + (1.0 - receiveShadows);
    float second = combined * (receiveShadows * avatarWeight) + (-avatarWeight * receiveShadows + 1.0);
    float packed = saturate(2.5 * packedParams0W);
    second = (1.0 - packed) * second + packed;
    return float2(first, second);
}

ZZZFaceWeights ZZZFaceLightingWeights(ZZZFaceEyeLightmap map, float signedAngle,
    float smoothnessInput, float3 normalWS, float3 lightDirection,
    float actor28, float actor32, float actor52, float vertexReceiver,
    float entityY, float avatarAlpha, float stencilReceiver, float shadowX, float shadowBlend)
{
    float smoothness = saturate(2.5 * (map.lighting - 0.5));
    smoothness = smoothness * (0.0250000004 - smoothnessInput) + smoothnessInput;
    smoothness *= map.lighting <= 0.949999988 ? 1.0 : 0.0;
    smoothness *= map.lighting >= 0.400000006 ? 1.0 : 0.0;
    smoothness = max(9.99999975e-06, smoothness);
    float threshold = stencilReceiver > 0.5 ? 0.0 : map.threshold;
    float angle = stencilReceiver > 0.5 ? 1.0 : abs(signedAngle);
    threshold = threshold * 1.20000005 - 0.600000024;
    threshold /= smoothness * 4.0 + 1.0;
    float edge0 = 0.600000024 + threshold;
    float edge1 = edge0 - smoothness;
    float edge2 = -smoothness * 2.0 + edge0;
    float4 bands = saturate((angle - float4(edge0, edge1, edge1, edge2))
        * float4(-1.0, 1.0, -1.0, 1.0) / smoothness);
    float tail = saturate(8.0 * (angle - (edge2 - 0.125)));
    float3 face = float3(min(bands.x, bands.w), min(tail, bands.z), saturate(-8.0 * (angle - edge2)));
    float combinedShadow = entityY * (shadowX - shadowBlend) + shadowBlend;
    float unlitActor = saturate(combinedShadow * -2.0 + 1.0) * actor32;
    float faceShadow = unlitActor * actor52;
    float outside = -bands.y * faceShadow + bands.y;
    float actorMix = -unlitActor * actor52 + actor52;
    actorMix = entityY > 0.5 ? avatarAlpha * (actorMix - 1.0) + 1.0 : actorMix;
    float3 weightedFace = face * actorMix;
    float3 remainingFace = -weightedFace * actor28 + face;
    float faceSum = remainingFace.x + remainingFace.y;
    faceSum = faceSum + remainingFace.z;
    faceSum = bands.y * faceShadow + faceSum;
    float outsideReceiver = -outside * vertexReceiver + outside;
    ZZZStandardDiffuseRampWeights geometric = ZZZStandardDiffuseRamp(
        ZZZStandardCorrectedNdotL(normalWS, lightDirection, 1.0), smoothnessInput);
    float4 shadow = saturate(combinedShadow * float4(2, 2, -2, -2) + float4(0, -1, 1, 2));
    shadow.x = min(shadow.x, shadow.w);
    if (entityY > 0.5)
    {
        float contribution = avatarAlpha * actor32;
        float first = shadow.x * contribution;
        float second = shadow.y + shadow.z * (1.0 - contribution) + shadow.x * (1.0 - contribution);
        float firstRemainder = -first * actor28 + first;
        float secondRemainder = -second * actor28 + second;
        shadow.x = first * actor28;
        shadow.y = second * actor28;
        shadow.z = shadow.z * contribution + firstRemainder + secondRemainder;
    }
    else shadow.xz *= actor32;
    float remainder = 1.0 - geometric.lower.x;
    remainder -= geometric.lower.y;
    remainder -= geometric.lower.z;
    float shadowWeight = shadow.z * remainder + geometric.lower.z;
    float frontWeight = (geometric.upper.y + geometric.upper.z) * shadow.x
        + geometric.upper.x * (shadow.x + shadow.y);
    float sssWeight = geometric.upper.y * shadow.y;
    float whiteWeight = geometric.upper.z * shadow.y;
    float baselineShadowFade = vertexReceiver * geometric.lower.x;
    float baselineShadow = -geometric.lower.x * vertexReceiver + geometric.lower.x + geometric.lower.y;
    ZZZFaceWeights result;
    // PS asm450 overwrites r0.y with actor byte28 after asm444 applied actorMix.
    // The later asm540/542 multiply is actor28, not actorMix a second time.
    result.front = map.blend * (weightedFace.x * actor28 - frontWeight) + frontWeight;
    result.sss = map.blend * (weightedFace.y * actor28 - sssWeight) + sssWeight;
    result.white = map.blend * (weightedFace.z * actor28 - whiteWeight) + whiteWeight;
    result.shadowFade = map.blend * (outside * vertexReceiver - baselineShadowFade) + baselineShadowFade;
    result.shadow = map.blend * (outsideReceiver - baselineShadow) + baselineShadow;
    result.shallowFade = map.blend * (faceSum - shadowWeight) + shadowWeight;
    result.shallow = (1.0 - map.blend) * geometric.lower.w * (shadow.x + shadow.y);
    return result;
}

struct ZZZFaceScenePalette
{
    float3 shallow, shallowFade, shadow, shadowFade, front, sss;
};

float3 ZZZFacePaletteLighting(ZZZFaceWeights weights, float3 shallow, float3 shadow,
    ZZZFaceScenePalette palette, float3 sourceLightColor, float actorFalloff,
    float actor32, float materialAlpha, float cameraDistance, float packedParams0W, float fadeByZ)
{
    shallow = ZZZStandardFadeShadowColor(shallow, cameraDistance, packedParams0W, fadeByZ);
    shadow = ZZZStandardFadeShadowColor(shadow, cameraDistance, packedParams0W, fadeByZ);
    float maximum = max(sourceLightColor.x, max(sourceLightColor.y, sourceLightColor.z));
    float reciprocal = maximum == 0.0 ? 0.0 : rcp(max(0.00999999978, maximum));
    float falloff = actor32 * (1.0 - actorFalloff) + actorFalloff;
    float3 light = sourceLightColor * falloff;
    float3 limited = light * (maximum > 1.0 ? reciprocal : 1.0);
    float3 shadowColor = shadow * palette.shadow * weights.shadow;
    shadowColor += shadow * palette.shadowFade * weights.shadowFade;
    shadowColor += shallow * palette.shallowFade * weights.shallowFade;
    shadowColor += shallow * palette.shallow * weights.shallow;
    // Native names do not follow these geometric weight labels: Face PS1500
    // asm610/611 and Eye PS480 asm506/507 pair FrontTint with the second
    // face/upper weight and SssTint with the first. Preserve the named inputs.
    float3 bright = palette.front * weights.sss;
    bright = palette.sss * weights.front + bright;
    bright += weights.white;
    float3 result = limited * shadowColor + light * bright;
    return materialAlpha * (result - sourceLightColor) + sourceLightColor;
}

float3 ZZZFaceExtraNoseLight(float3 lighting, float3 lightDirection, float3 normalizedView,
    float3 headRow1, float3 headRow2, float3 shallow0, float lightmapB, float shadowBlend)
{
    float2 light = float2(dot(headRow1, lightDirection), dot(headRow2, lightDirection));
    float lengthSquared = dot(light, light);
    // Raw source formula. Zero projection is undefined; use the explicit Try
    // wrapper when caller inputs have not established this precondition.
    light *= rsqrt(lengthSquared);
    float2 window = saturate((light.yy + float2(0.800000012, -0.800000012)) * float2(3.33333325, -5.00000048));
    float strength = light.x > 0.0 ? min(window.x, window.y) : 0.0;
    float maximum = max(lighting.x, max(lighting.y, lighting.z));
    float brightness = saturate(shadowBlend * maximum * 0.399999976 + 0.600000024);
    float view = saturate(-0.909090877 * (abs(dot(headRow2, normalizedView)) - 1.20000005));
    return lighting + strength * view * (shallow0 * lightmapB * brightness);
}

struct ZZZFaceExtraNoseLightResult
{
    float3 color;
    uint valid;
};

ZZZFaceExtraNoseLightResult ZZZTryFaceExtraNoseLight(float3 lighting, float3 lightDirection,
    float3 normalizedView, float3 headRow1, float3 headRow2, float3 shallow0,
    float lightmapB, float shadowBlend)
{
    float2 projected = float2(dot(headRow1, lightDirection), dot(headRow2, lightDirection));
    ZZZFaceExtraNoseLightResult result;
    result.valid = dot(projected, projected) > 0.0 ? 1u : 0u;
    result.color = lighting; // Diagnostic fallback is always accompanied by valid=0.
    if (result.valid != 0u)
        result.color = ZZZFaceExtraNoseLight(lighting, lightDirection, normalizedView,
            headRow1, headRow2, shallow0, lightmapB, shadowBlend);
    return result;
}

float3 ZZZFaceAlbedoResponse(float3 albedo, float3 unmodifiedDiffuse, float3 noseFactor,
    float3 lightDirection, float3 normalizedNormal, float3 interpolatedNormal, bool skinBranch)
{
    float exponent = dot(albedo, float3(0.289999992, 0.600000024, 0.109999999)) * 0.287499994 + 1.4375;
    float ndotl = dot(normalizedNormal, lightDirection);
    float interpolatedNdotL = dot(lightDirection, interpolatedNormal);
    float blend = saturate(-3.0 * (interpolatedNdotL - ndotl) + 1.0);
    float twice = blend + blend;
    blend = min(1.0, twice * sqrt(blend));
    float halfNdotL = ndotl * 0.5 + 0.5;
    float clampedNdotL = saturate(ndotl);
    blend = (halfNdotL * blend - clampedNdotL) * 0.5 + clampedNdotL;
    float maximum = max(albedo.x, max(albedo.y, albedo.z));
    float3 boundedAlbedo = maximum > 1.0 ? albedo / maximum : albedo;
    exponent = blend * (1.0 - exponent) + exponent;
    float3 powered = exp2(log2(boundedAlbedo) * exponent);
    float3 average = (-unmodifiedDiffuse * noseFactor + powered) * 0.5 + albedo;
    float3 response = saturate(interpolatedNdotL) * (powered - average) + average;
    return skinBranch ? albedo : response;
}

struct ZZZFaceFinalColor { float3 color; float auxiliary; };
ZZZFaceFinalColor ZZZFaceComposeColor(float3 lighting, float3 albedoResponse,
    float3 ambient, float3 additional, float3 indirect, float2 tonemap,
    float decolorization, float contrast, float4 overrideColor, float overrideWeight)
{
    float3 diffuse = 0.959999979 * albedoResponse;
    float luminance = dot(ambient + lighting + additional, float3(0.212672904, 0.715152204, 0.0721750036));
    float range = tonemap.y - tonemap.x;
    float reciprocal = 1.0 / range;
    float mapped = -range * rcp(luminance * reciprocal + (-tonemap.x * reciprocal + 1.0)) + tonemap.y;
    mapped = luminance < tonemap.x ? luminance : mapped;
    float scale = mapped / (9.99999975e-05 + luminance);
    float3 result = diffuse * (lighting * scale) + (additional * scale) * diffuse;
    result = indirect * (albedoResponse * scale) + result;
    float gray = dot(result, float3(0.298999995, 0.587000012, 0.114));
    result = decolorization * (result - gray) + gray;
    result = max(0.0, contrast * (result - 0.5) + 0.5);
    float overrideAmount = overrideWeight * overrideColor.a;
    ZZZFaceFinalColor output;
    output.color = overrideAmount * (overrideColor.rgb - result) + result;
    float auxiliary = contrast * max(0.0, contrast * -0.5 + 0.5);
    auxiliary = max(0.0, auxiliary * (1.0 - overrideAmount));
    output.auxiliary = min(1.0, 0.200000003 * sqrt(auxiliary));
    return output;
}

#endif
