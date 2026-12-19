using UnityEngine;
using UnityEngine.Rendering;

namespace HoUrpExtension.RTDI
{
    internal readonly struct HoRTDIViewSettings
    {
        internal readonly bool enabled, denoise, useEnvironment;
        internal readonly float environmentIntensity;
        internal readonly bool temporal, spatial;
        internal readonly HoRTDILocalSampling localSampling;
        internal readonly HoRTDIFinalSampling finalSampling;
        internal readonly int initialSamples, maxHistory, spatialSamples, environmentSamples, environmentBrdfSamples;
        internal readonly float spatialRadius;
        internal HoRTDIViewSettings(HoRTDISettings source, HoRTDIVolume volume)
        {
            enabled = HoVolumeActivation.IsEnabled(volume, volume?.enable);
            denoise = Select(volume?.denoise, source.denoise);
            useEnvironment = Select(volume?.useEnvironment, source.useEnvironment);
            environmentIntensity = SafeGain(Select(volume?.environmentIntensity, source.environmentIntensity));
            localSampling = Select(volume?.localSampling, source.localSampling);
            finalSampling = Select(volume?.finalSampling, source.finalSampling);
            initialSamples = Mathf.Clamp(Select(volume?.initialSamples, source.initialSamples), 1, 32);
            temporal = Select(volume?.temporal, source.temporal);
            maxHistory = Mathf.Clamp(Select(volume?.maxHistory, source.maxHistory), 1, 32);
            spatial = Select(volume?.spatial, source.spatial);
            spatialSamples = Mathf.Clamp(Select(volume?.spatialSamples, source.spatialSamples), 1, 16);
            float radius = Select(volume?.spatialRadius, source.spatialRadius);
            spatialRadius = float.IsFinite(radius) ? Mathf.Clamp(radius, 1, 32) : 16;
            environmentSamples = Mathf.Clamp(Select(volume?.environmentSamples, source.environmentSamples), 1, 32);
            environmentBrdfSamples = Mathf.Clamp(Select(volume?.environmentBrdfSamples, source.environmentBrdfSamples), 0, 32);
        }
        private static T Select<T>(VolumeParameter<T> parameter, T fallback) => parameter != null && parameter.overrideState ? parameter.value : fallback;
        private static float SafeGain(float value) => float.IsFinite(value) ? Mathf.Max(0, value) : 0;
    }
}
