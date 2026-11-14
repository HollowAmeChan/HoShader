#ifndef HOSHADER_ENDFIELD_NATIVE_MAIN_COMPOSITION_INCLUDED
#define HOSHADER_ENDFIELD_NATIVE_MAIN_COMPOSITION_INCLUDED

// Selected dry material main diffuse + specular, including Face Highlight
// and Iris MatCap, BEFORE cubemap, independent rims/CP13 Eye additive,
// emission and punctual accumulation.
// This is a source material operation, independent of post-process grading.
float3 EndfieldNativeMainComposition(float3 mainColor)
{
    float luminance = dot(mainColor,
        float3(0.2126729041337967, 0.7151522040367126, 0.07217500358819962));
    float excess = clamp(luminance - 0.5, 0.0, 0.5);
    float saturation = mad(excess, excess, 1.0);
    return mad(saturation, mainColor - luminance, luminance);
}

// CustomTint branch ONLY. Original CustomTint explicitly assigns
// IV-active=0, irradiance RGB=(1,1,1), and IV luminance direction=(0,0,0).
// It is not valid to use this helper for Auto IV with an inferred white probe.
// Callers retain family-specific raw diffuse, normal and AO/G cut points;
// Eye has no AO/G gate and supplies one for both arguments.
float3 EndfieldNativeCustomTintDefaultRim(float3 nativeDiffuseColor,
    float3 materialNormal, float3 viewDirection, float3 mainLightDirection,
    float3 mainLightRadiance, float3 cameraBackward, float castShadow,
    float cp12X, float materialAO, float screenShadowG)
{
    float3 horizontalLight=float3(mainLightDirection.x,
        0.00006103515625,mainLightDirection.z);
    horizontalLight*=rsqrt(dot(horizontalLight,horizontalLight));
    float normalLight=dot(horizontalLight,materialNormal);
    float shape=saturate(castShadow*mad(-normalLight,
        mad(normalLight,0.5,-1.0),0.5));

    float2 horizontalCamera=cameraBackward.xz;
    horizontalCamera*=rsqrt(dot(horizontalCamera,horizontalCamera));
    float cameraLight=saturate(-dot(horizontalLight.xz,horizontalCamera));
    float inverseShadow=1.0-castShadow;
    float wrap=(1.0-cp12X)*mad(cameraLight,castShadow,inverseShadow);

    float viewValue=saturate((0.3999999761581421
        -abs(dot(viewDirection,materialNormal)))*5.000000476837158);
    float viewGate=(viewValue*viewValue)*mad(viewValue,-2.0,3.0);
    float diffuseLuminance=dot(nativeDiffuseColor,
        float3(0.2126729041337967,0.7151522040367126,0.07217500358819962));
    float darkValue=saturate((diffuseLuminance-0.10000000149011612)
        *-16.66666603088379);
    float darkGate=mad((darkValue*darkValue)*mad(darkValue,-2.0,3.0),
        castShadow,inverseShadow);
    float3 tint=mad(castShadow,mainLightRadiance-1.0,1.0);
    return (darkGate*(min(materialAO,screenShadowG)
        *(viewGate*(wrap*(shape*tint)))))
        *max(nativeDiffuseColor,0.15000000596046448);
}

#endif
