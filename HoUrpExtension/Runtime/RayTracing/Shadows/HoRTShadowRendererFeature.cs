using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.RTShadow
{
    [SupportedOnRenderer()]
    [DisallowMultipleRendererFeature(HoVolumeNames.RTShadow, volumeControlsActivation = true)]
    [Tooltip("按 Volume 计算逐灯光线追踪阴影。")]
    public sealed class HoRTShadowRendererFeature : ScriptableRendererFeature
    {
        [SerializeField] private HoRTShadowSettings settings = new();
        [SerializeField] private RayTracingShader shader;
        [SerializeField] private Shader visibilityMaterialShader;
        [SerializeField] private ComputeShader sigmaShader;
        [SerializeField] private ComputeShader[] sigmaPipelines;
        [SerializeField] private Shader debugShader;

        private HoRTShadowProducer producer;
        private HoRTShadowProducer Producer => producer ??= new HoRTShadowProducer(this);

        public HoRTShadowSettings Settings => settings;
        public HoRTShadowSettings LastEffectiveSettings => producer?.LastEffectiveSettings;
        public Camera LastCamera => producer?.LastCamera;
        public int VolumeOverrideCount => producer?.VolumeOverrideCount ?? 0;
        public IEnumerable<HoRTShadowLightInfo> LightOutputs => producer?.LightOutputs ?? Array.Empty<HoRTShadowLightInfo>();
        public IReadOnlyList<HoRTShadowProduct> UnavailableProducts => producer?.UnavailableProducts ?? Array.Empty<HoRTShadowProduct>();
        public string Status => producer?.Status ?? "未生产";
        internal int ScheduledLightCount => producer?.ScheduledLightCount ?? 0;

        public override void Create()
        {
#if UNITY_EDITOR
            HoRTShadowProducer.EnsureDefaults(this, ref shader, ref visibilityMaterialShader, ref sigmaShader,
                ref sigmaPipelines, ref debugShader);
#endif
            Producer.CreateStandalone(settings, shader, visibilityMaterialShader, sigmaShader, sigmaPipelines, debugShader);
        }

        public override void OnCameraPreCull(ScriptableRenderer renderer, in CameraData data) =>
            producer?.OnCameraPreCull(renderer, in data);

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data) =>
            producer?.AddRenderPasses(renderer, ref data);

        protected override void Dispose(bool disposing) => Producer.Dispose();
    }
}
