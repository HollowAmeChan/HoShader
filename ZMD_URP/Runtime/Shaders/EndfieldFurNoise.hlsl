#ifndef HOSHADER_ENDFIELD_FUR_NOISE_INCLUDED
#define HOSHADER_ENDFIELD_FUR_NOISE_INCLUDED

// Ardelia PS 6c2a09200fc882b9: preserve the dp2/sincos/frc chain.
// Layer is the original mesh UV1.x, not a shell index regenerated in the PS.
float EndfieldFurNoiseJitter(float layer, float noiseStrength)
{
    precise float phase = dot(layer.xx, float2(12.989800453186035, 78.233001708984375));
    precise float wave = sin(phase);
    precise float hash = frac(wave * 43758.546875);
    precise float signedHash = mad(hash, 2.0, -1.0);
    precise float jitter = signedHash * noiseStrength;
    return jitter * 0.05000000074505806;
}

float2 EndfieldFurNoiseFlow(float2 authoredFlow, float layer,
    float directionEnable, float noiseStrength)
{
    return mad(directionEnable, authoredFlow, EndfieldFurNoiseJitter(layer, noiseStrength));
}

// The camera/light gate is constructed by the source main-light consumer.
// noiseSampleR is the SAME t14 sample used for coverage, never packed AO.
float EndfieldFurNoiseTT(float baseTT, float noiseSampleR,
    float cameraLightGate, float noiseStrength)
{
    precise float gate = cameraLightGate * noiseStrength;
    precise float inverseNoise = 1.0 - noiseSampleR;
    precise float t = saturate(inverseNoise * 1.4285714626312256);
    precise float cubic = mad(t, -2.0, 3.0);
    precise float weight = t * t;
    weight *= cubic;
    weight *= gate;
    return mad(weight, 1.1499999761581421 - baseTT, baseTT);
}

float EndfieldFurNoiseCameraLightGate(float3 lightDirection, float3 cameraBackward)
{
    float3 light = float3(lightDirection.x, 0.00006103515625, lightDirection.z);
    light *= rsqrt(dot(light, light));
    float2 camera = cameraBackward.xz * rsqrt(dot(cameraBackward.xz, cameraBackward.xz));
    return saturate(-dot(light.xz, camera));
}

float EndfieldFurNoiseMainNoL(float baseTT, float noiseSampleR, float noiseStrength,
    float layer, float3 normal, float3 lightDirection, float3 cameraBackward)
{
    float gate = EndfieldFurNoiseCameraLightGate(lightDirection, cameraBackward);
    float coefficient = EndfieldFurNoiseTT(baseTT, noiseSampleR, gate, noiseStrength);
    return clamp(mad(coefficient, layer, dot(normal, lightDirection)), -1.0, 1.0);
}
#endif
