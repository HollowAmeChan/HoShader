#ifndef HO_SHADOW_RESPONSE_INCLUDED
#define HO_SHADOW_RESPONSE_INCLUDED

// Contract copy: Cloth, Hair, Skin and Environment own identical implementations.
// RGBA stores the three lit weights and the first-band border weight. Thresholds
// and blur are authoring data baked into the texture, never runtime parameters.
TEXTURE2D(_ShadowResponseStrengthMask);
TEXTURE2D(_ShadowResponseReceiveMask);
TEXTURE2D(_ShadowResponseColorTex1);
TEXTURE2D(_ShadowResponseColorTex2);
TEXTURE2D(_ShadowResponseColorTex3);
TEXTURE2D(_ShadowResponseAOMap);
TEXTURE2D(_ShadowResponseAOMask);

float3 HoShadowResponseAO(SAMPLER(surfaceSampler), float2 uv, float realtimeAvailable, float rawRealtimeAO)
{
    float source = _ShadowResponseAOParams.x;
    if (source < 0.5) return 1.0;

    float mask = SAMPLE_TEXTURE2D(_ShadowResponseAOMask, surfaceSampler, uv).r;
    float3 visibility = 1.0;
    if (source < 1.5 || source > 2.5)
        visibility = lerp(1.0, SAMPLE_TEXTURE2D(_ShadowResponseAOMap, sampler_LinearRepeat, uv).rgb, mask);

    // Unavailable realtime AO stays neutral before remapping. Mixed AO applies
    // the shared mask independently to each source and multiplies the results.
    if (source > 1.5 && realtimeAvailable > 0.5)
    {
        float weight = source > 2.5 ? _ShadowResponseAOParams.y : 1.0;
        float contrast = _ShadowResponseAOParams.w > 0.0 ? _ShadowResponseAOParams.w : 1.0;
        float realtime = saturate((rawRealtimeAO - 0.5) * contrast + 0.5 - _ShadowResponseAOParams.z);
        visibility *= lerp(1.0, realtime, mask * weight);
    }
    return visibility;
}

float4 HoShadowResponseSample(TEXTURE2D_PARAM(rampTexture, rampSampler), float4 rampTexelSize, float coordinate)
{
    // Endpoint-baked samples: h=0 and h=1 address the first/last texel centres.
    float u = saturate(coordinate) * (1.0 - rampTexelSize.x) + 0.5 * rampTexelSize.x;
    return SAMPLE_TEXTURE2D_LOD(rampTexture, rampSampler, float2(u, 0.5), 0);
}

float3 HoShadowResponseEvaluate(TEXTURE2D_PARAM(rampTexture, rampSampler), float4 rampTexelSize,
    SAMPLER(surfaceSampler), float2 uv, float3 albedo, float3 originalN, float3 mappedN,
    float3 lightDirection, float visibility, float3 aoVisibility, float3 lightColor, float3 indLightColor,
    float faceSign)
{
    float3 directColor = albedo * lightColor;
    // Disabled imported shadows still use the source's unshaded main diffuse.
    if (_ShadowResponseEnabled < 0.5) return directColor;

    // Interpolated normals intentionally remain unnormalised, matching the
    // source's independent normal-map strengths for all three response lanes.
    float3 h;
    h.x = saturate(dot(lightDirection, lerp(originalN, mappedN, _ShadowResponseNormal.x)) * 0.5 + 0.5);
    h.y = saturate(dot(lightDirection, lerp(originalN, mappedN, _ShadowResponseNormal.y)) * 0.5 + 0.5);
    h.z = saturate(dot(lightDirection, lerp(originalN, mappedN, _ShadowResponseNormal.z)) * 0.5 + 0.5);

    float4 mask = SAMPLE_TEXTURE2D(_ShadowResponseStrengthMask, sampler_LinearRepeat, uv);
    float maskType = _ShadowResponseMaskParams.x;
    if (maskType > 1.5)
    {
        float3 faceRight = mul((float3x3)GetObjectToWorldMatrix(), float3(-1, 0, 0));
        float sdf = dot(lightDirection.xz, faceRight.xz) < 0.0 ? mask.g : mask.r;
        float3 faceForward = mul((float3x3)GetObjectToWorldMatrix(), float3(0, 0, 1));
        faceForward.y *= _ShadowResponseMaskParams.z;
        float3 faceLight = lightDirection;
        faceLight.y *= _ShadowResponseMaskParams.z;
        faceForward = dot(faceForward, faceForward) == 0.0 ? 0.0 : normalize(faceForward);
        faceLight = dot(faceLight, faceLight) == 0.0 ? 0.0 : normalize(faceLight);
        float sdfCoordinate = saturate(dot(faceLight, faceForward) * 0.5 + sdf * 0.5 + 0.25);
        h = lerp(sdfCoordinate.xxx, h, mask.b);
        mask.r = mask.a;
    }

    float receiveMask = SAMPLE_TEXTURE2D(_ShadowResponseReceiveMask, surfaceSampler, uv).r;
    h *= lerp(1.0, saturate(visibility), _ShadowResponseReceive.xyz * receiveMask);
    h *= lerp(1.0, aoVisibility, _ShadowResponseMaskParams.w);

    float4 first = HoShadowResponseSample(TEXTURE2D_ARGS(rampTexture, rampSampler), rampTexelSize, h.x);
    float4 weights = float4(first.r,
        HoShadowResponseSample(TEXTURE2D_ARGS(rampTexture, rampSampler), rampTexelSize, h.y).g,
        HoShadowResponseSample(TEXTURE2D_ARGS(rampTexture, rampSampler), rampTexelSize, h.z).b, first.a);
    weights *= faceSign < 0.0 ? 1.0 - _ShadowResponseParams.w : 1.0;

    float strength = _ShadowResponseParams.x;
#if defined(UNITY_COLORSPACE_GAMMA)
    strength = SRGBToLinear(strength.xxx).r;
#endif
    if (maskType > 0.5 && maskType < 1.5)
    {
        float3 flatNormal = normalize(mul((float3x3)GetObjectToWorldMatrix(), float3(0, 0.25, 1)));
        float flat = saturate((dot(flatNormal, lightDirection) + _ShadowResponseMaskParams.y)
            / _ShadowResponseMaskParams.z);
        flat *= lerp(1.0, saturate(visibility), _ShadowResponseReceive.x);
        weights = lerp(flat.xxxx, weights, mask.r);
    }
    else
        strength *= mask.r;
    weights.r = lerp(1.0, weights.r, strength);

    float4 color1 = SAMPLE_TEXTURE2D(_ShadowResponseColorTex1, surfaceSampler, uv);
    float4 color2 = SAMPLE_TEXTURE2D(_ShadowResponseColorTex2, surfaceSampler, uv);
    float4 color3 = SAMPLE_TEXTURE2D(_ShadowResponseColorTex3, surfaceSampler, uv);
    float3 shade1 = lerp(albedo, color1.rgb, color1.a) * _ShadowResponseColor1.rgb;
    float3 shade2 = lerp(albedo, color2.rgb, color2.a) * _ShadowResponseColor2.rgb;
    float3 shade3 = lerp(albedo, color3.rgb, color3.a) * _ShadowResponseColor3.rgb;
    float3 indirectColor = lerp(shade1, shade2, _ShadowResponseColor2.a * (1.0 - weights.g));
    indirectColor = lerp(indirectColor, shade3, _ShadowResponseColor3.a * (1.0 - weights.b));
    indirectColor = lerp(indirectColor, indirectColor * albedo, _ShadowResponseParams.y) * lightColor;
    // Each family supplies its current GI. The legacy Toon SH/APV decomposition
    // is deliberately not reintroduced by this material-response compatibility.
    indirectColor = lerp(indirectColor, albedo, saturate(indLightColor * _ShadowResponseParams.z));
    indirectColor = min(indirectColor, directColor);
    indirectColor = lerp(indirectColor, directColor, weights.a * _ShadowResponseBorderColor.rgb);
    return lerp(indirectColor, directColor, weights.r);
}

#endif
