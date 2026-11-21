#ifndef HOSHADER_ZZZ_BASE_COLOR_INCLUDED
#define HOSHADER_ZZZ_BASE_COLOR_INCLUDED

// Installed 3.3.0 Standard PS3665, Face PS1500 and Eye PS480.
// Overlay always uses primary UV0, independently of the diffuse UV selector.
float2 ZZZCharacterOverlayUV(float2 primaryUV, float overlayScale)
{
    return overlayScale * primaryUV;
}

float3 ZZZCharacterBaseColor(float3 diffuseSample, float3 tint, float3 overlaySample, float useOverlay)
{
    float3 tinted = diffuseSample * tint;
    float3 combined = max(tinted + overlaySample - 0.5, 0.0);
    return useOverlay > 0.5 ? combined : tinted;
}

// Reconstruction value interface only; not a native GPU struct or a texture producer.
#define ZZZ_BASE_COLOR_MISSING_OVERLAY 1u
struct ZZZCharacterOverlayInput
{
    uint available;
    float3 sample;
};

ZZZCharacterOverlayInput ZZZCreateUnavailableOverlay()
{
    ZZZCharacterOverlayInput input;
    input.available = 0u;
    input.sample = 0.0;
    return input;
}

struct ZZZCharacterBaseColorResult
{
    float3 color;
    uint missingInputs;
};

ZZZCharacterBaseColorResult ZZZEvaluateCharacterBaseColor(float3 diffuseSample, float3 tint,
    float useOverlay, ZZZCharacterOverlayInput overlay)
{
    ZZZCharacterBaseColorResult result;
    result.missingInputs = useOverlay > 0.5 && overlay.available == 0u ? ZZZ_BASE_COLOR_MISSING_OVERLAY : 0u;
    // An unavailable overlay keeps a diagnostic tinted input and reports it as incomplete.
    // A default or neutral sample must never silently qualify the missing producer.
    result.color = ZZZCharacterBaseColor(diffuseSample, tint, overlay.sample,
        result.missingInputs == 0u ? useOverlay : 0.0);
    return result;
}

#endif
