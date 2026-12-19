using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.GTAO
{
    [DisallowMultipleRendererFeature(HoVolumeNames.GTAO, volumeControlsActivation = true)]
    [Tooltip("生成屏幕空间环境遮蔽。")]
    public sealed class HoGTAORendererFeature : ScriptableRendererFeature
    {
        [SerializeField, InspectorName("Ho-GTAO 设置")]
        private HoGTAOSettings settings = new HoGTAOSettings();
        private readonly HoGTAOSettings runtimeSettings = new HoGTAOSettings();

        private HoGTAOPass pass;
        private HoGTAODebugPass debugPass;
        private HoGTAOPublishOnlyPass publishOnlyPass;
        private Material material;
        private Shader shader;
        private Material motionMaterial;
        private Shader motionShader;
        private Material debugMaterial;
        private readonly Dictionary<Camera, HoGTAOHistory> cameraHistories = new();
        private readonly List<Camera> destroyedCameras = new();
        private bool resetRegistered;

        public HoGTAOSettings Settings => settings;

        public override void Create()
        {
            pass = new HoGTAOPass();
            publishOnlyPass = new HoGTAOPublishOnlyPass();

            debugPass = new HoGTAODebugPass();
            if (!resetRegistered)
            {
                RenderPipelineManager.beginCameraRendering += ResetGlobalState;
                RenderPipelineManager.endCameraRendering += ResetGlobalState;
                resetRegistered = true;
            }
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            ReleaseDestroyedCameras();
            Camera camera = renderingData.cameraData.camera;
            if (camera == null) return;
            CameraType cameraType = renderingData.cameraData.cameraType;
            if (settings == null || (cameraType != CameraType.Game && cameraType != CameraType.SceneView))
            {
                ReleaseHistory(camera);
                return;
            }

            ResolveVolume();
            HoGTAOSettings activeSettings = runtimeSettings;
            if (!activeSettings.enabled || activeSettings.publishAOTextureOnly)
            {
                ReleaseHistory(camera);
                if (activeSettings.enabled)
                {
                    renderer.EnqueuePass(publishOnlyPass);
                    EnqueueDebug(renderer, ref renderingData, true, activeSettings);
                }
                return;
            }

            Shader currentShader = activeSettings.shader != null ? activeSettings.shader : Shader.Find(HoGTAOShaderConstants.ShaderName);
            if (currentShader == null)
            {
                ReleaseHistory(camera);
                return;
            }

            if (material == null || shader != currentShader)
            {
                CoreUtils.Destroy(material);
                shader = currentShader;
                material = CoreUtils.CreateEngineMaterial(shader);
            }

            Shader currentMotionShader = Shader.Find(HoGTAOShaderConstants.MotionShaderName);
            if (motionMaterial == null || motionShader != currentMotionShader)
            {
                CoreUtils.Destroy(motionMaterial);
                motionShader = currentMotionShader;
                motionMaterial = motionShader != null ? CoreUtils.CreateEngineMaterial(motionShader) : null;
            }

            if (!cameraHistories.TryGetValue(camera, out HoGTAOHistory cameraHistory))
            {
                cameraHistory = new HoGTAOHistory();
                cameraHistories.Add(camera, cameraHistory);
            }

            if (CameraOutput.HoCameraHistory.Changed(camera, ref cameraHistory.cutVersion))
                cameraHistory.Invalidate();
            pass.Setup(activeSettings, material, motionMaterial, cameraHistory);
            renderer.EnqueuePass(pass);
            EnqueueDebug(renderer, ref renderingData, false, activeSettings);
        }

        private void ReleaseHistory(Camera camera)
        {
            if (cameraHistories.Remove(camera, out var history)) history.Dispose();
        }

        private void ReleaseDestroyedCameras()
        {
            // A destroyed Unity object compares equal to null, but remains a valid dictionary key.
            foreach (var camera in cameraHistories.Keys)
                if (camera == null) destroyedCameras.Add(camera);
            foreach (var camera in destroyedCameras) ReleaseHistory(camera);
            destroyedCameras.Clear();
        }

        private void EnqueueDebug(ScriptableRenderer renderer, ref RenderingData renderingData, bool publishOnly, HoGTAOSettings settings)
        {
            CameraType cameraType = renderingData.cameraData.cameraType;
            bool debugEnabledForCamera = (publishOnly ? settings.debugMode == HoGTAODebugMode.AO : settings.debugMode != HoGTAODebugMode.Off)
                && ((cameraType == CameraType.SceneView && settings.debugInSceneView)
                    || (cameraType == CameraType.Game && settings.debugInGameView));
            if (debugEnabledForCamera && debugMaterial == null)
            {
                var debugShader = Shader.Find(HoGTAOShaderConstants.DebugShaderName);
                if (debugShader != null) debugMaterial = CoreUtils.CreateEngineMaterial(debugShader);
            }
            if (debugEnabledForCamera && debugMaterial != null)
            {
                debugPass.Setup(debugMaterial, settings.debugMode, settings.debugIntensity);
                debugPass.Enqueue(renderer, renderingData.cameraData.camera);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (!disposing)
            {
                return;
            }

            if (resetRegistered)
            {
                RenderPipelineManager.beginCameraRendering -= ResetGlobalState;
                RenderPipelineManager.endCameraRendering -= ResetGlobalState;
                resetRegistered = false;
                ResetGlobalState(default, null);
            }

            CoreUtils.Destroy(material);
            CoreUtils.Destroy(motionMaterial);
            CoreUtils.Destroy(debugMaterial);
            material = null;
            shader = null;
            motionMaterial = null;
            motionShader = null;
            debugMaterial = null;
            foreach (HoGTAOHistory cameraHistory in cameraHistories.Values)
            {
                cameraHistory.Dispose();
            }
            cameraHistories.Clear();
            pass = null;
            publishOnlyPass = null;

            debugPass = null;
        }

        private static void ResetGlobalState(ScriptableRenderContext context, Camera camera)
        {
            // RenderGraph unbinds published textures to black after execution. Their
            // availability must end with the camera too, before any external draw.
            HoAOGlobalState.Bind(context, Texture2D.whiteTexture, 0f, camera != null);
        }

        private void ResolveVolume()
        {
            HoGTAOSettings settings = runtimeSettings;
            settings.CopyFrom(this.settings);
            VolumeStack stack = VolumeManager.instance != null ? VolumeManager.instance.stack : null;
            HoGTAOVolume volume = stack != null ? stack.GetComponent<HoGTAOVolume>() : null;
            settings.enabled = HoVolumeActivation.IsEnabled(volume, volume?.enable);
            if (!settings.enabled)
                return;

            if (volume.publishAOTextureOnly.overrideState) settings.publishAOTextureOnly = volume.publishAOTextureOnly.value;
            if (volume.resolution.overrideState) settings.resolution = volume.resolution.value;
            if (volume.worldSpaceRadius.overrideState) settings.worldSpaceRadius = volume.worldSpaceRadius.value;
            if (volume.screenSpaceRadius.overrideState) settings.screenSpaceRadius = volume.screenSpaceRadius.value;
            if (volume.thickness.overrideState) settings.thickness = volume.thickness.value;
            if (volume.sliceCount.overrideState) settings.sliceCount = volume.sliceCount.value;
            if (volume.stepCount.overrideState) settings.stepCount = volume.stepCount.value;
            if (volume.useAttenuation.overrideState) settings.useAttenuation = volume.useAttenuation.value;
            if (volume.useLinearThickness.overrideState) settings.useLinearThickness = volume.useLinearThickness.value;
            if (volume.temporalFrameCount.overrideState) settings.temporalFrameCount = volume.temporalFrameCount.value;
            if (volume.temporalRejection.overrideState) settings.temporalRejection = volume.temporalRejection.value;
            if (volume.spatialFilter.overrideState) settings.spatialFilter = volume.spatialFilter.value;
            if (volume.filterRadius.overrideState) settings.filterRadius = volume.filterRadius.value;
            if (volume.filterAdaptivity.overrideState) settings.filterAdaptivity = volume.filterAdaptivity.value;
            if (volume.boxPassCount.overrideState) settings.boxPassCount = volume.boxPassCount.value;
            if (volume.debugMode.overrideState) settings.debugMode = volume.debugMode.value;
            if (volume.debugInSceneView.overrideState) settings.debugInSceneView = volume.debugInSceneView.value;
            if (volume.debugInGameView.overrideState) settings.debugInGameView = volume.debugInGameView.value;
            if (volume.debugIntensity.overrideState) settings.debugIntensity = volume.debugIntensity.value;
        }

    }
}
