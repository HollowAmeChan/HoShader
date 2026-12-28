using HoUrpExtension.SurfaceBuffer;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.GeometryBuffer
{
    [DisallowMultipleRendererFeature(HoVolumeNames.SurfaceBuffer, volumeControlsActivation = true)]
    [Tooltip("提供屏幕空间几何和按需材质数值。")]
    public sealed class HoGeometryBufferRendererFeature : ScriptableRendererFeature
    {
        /// <summary>
        /// Single-sample hardware depth from the current camera's Geometry Buffer.
        /// Call after its pass has recorded. Declare a read on the returned handle
        /// in this graph only. A disabled or later producer returns false.
        /// </summary>
        public static bool TryGetDepth(ContextContainer frameData, out TextureHandle depth)
        {
            depth = frameData.GetOrCreate<HoGeometryBufferRenderGraphResources>().depthTexture;
            return depth.IsValid();
        }

        [SerializeField]
        private HoGeometryBufferSettings settings = new HoGeometryBufferSettings();
        [SerializeField]
        private HoSurfaceBufferSettings surfaceSettings = new HoSurfaceBufferSettings();

        private readonly HoSurfaceBufferSettings runtimeSurfaceSettings = new HoSurfaceBufferSettings();
        private HoGeometryBufferSurface surface;
        private HoGeometryBufferPass outputPass;
        private HoGeometryBufferSkyPass skyPass;
        private HoGeometryBufferDebugPass debugPass;
        private Material skyCaptureMaterial;
        private Material debugMaterial;
        private Material resolveMaterial;
        private Shader skyCaptureShader;
        private Shader debugShader;
        private Shader resolveShader;
        private bool registeredCameraReset;
        private bool warnedMissingSkyCaptureShader;
        private bool warnedMissingDebugShader;
        private bool warnedMissingResolveShader;

        public HoGeometryBufferSettings Settings => settings;
        public HoSurfaceBufferSettings SurfaceSettings => surfaceSettings;

        public override void Create()
        {
            RegisterCameraReset();
            outputPass = new HoGeometryBufferPass();
            skyPass = new HoGeometryBufferSkyPass();

            debugPass = new HoGeometryBufferDebugPass();
            surface?.Dispose();
            surface = new HoGeometryBufferSurface(this);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var volume = GetVolumeComponent();
            if (!ShouldRender(in renderingData, volume))
            {
                HoGeometryBufferPass.ResetGlobalState();
                surface?.Enqueue(renderer, in renderingData, null, false);
                return;
            }

            HoSurfaceBufferSettings activeSurface = ResolveMaterialSurfaceSettings(volume);
            bool captureSky = HoVolumeActivation.IsEnabled(volume, volume.sky);
            HoGeometryBufferDebugMode debugMode = ResolveGeometryDebugMode(in renderingData, volume);
            bool shouldDebug = debugMode != HoGeometryBufferDebugMode.Off;
            EnsureMaterials(captureSky, shouldDebug);
            if (outputPass != null)
            {
                outputPass.Setup(settings, activeSurface, resolveMaterial);
                renderer.EnqueuePass(outputPass);
            }

            if (skyPass != null && captureSky && skyCaptureMaterial != null)
            {
                skyPass.Setup(settings, skyCaptureMaterial);
                renderer.EnqueuePass(skyPass);
            }

            bool geometryDebug = debugPass != null && shouldDebug && debugMaterial != null;
            if (geometryDebug)
            {
                debugPass.Setup(debugMaterial, debugMode, GetDebugDepthParams(volume));
                debugPass.Enqueue(renderer, renderingData.cameraData.camera);
            }

            surface?.Enqueue(renderer, in renderingData, activeSurface, !geometryDebug);
        }

        // Region Mask schedules material semantics with the same camera activation as numeric outputs.
        internal HoSurfaceBufferSettings ResolveMaterialSurfaceSettings() => ResolveMaterialSurfaceSettings(GetVolumeComponent());

        private HoSurfaceBufferSettings ResolveMaterialSurfaceSettings(HoSurfaceBufferVolume volume)
        {
            if (!isActive || settings == null || surfaceSettings == null ||
                !HoVolumeActivation.IsEnabled(volume, volume?.enable) ||
                !HoVolumeActivation.IsEnabled(volume, volume.materialSurface))
                return null;

            runtimeSurfaceSettings.CopyFrom(surfaceSettings);
            runtimeSurfaceSettings.alwaysProduce = HoVolumeActivation.IsEnabled(volume, volume.alwaysProduce);
            runtimeSurfaceSettings.debugMode = volume.debugMode.value;
            runtimeSurfaceSettings.debugInSceneView = volume.debugInSceneView.value;
            runtimeSurfaceSettings.debugInGameView = volume.debugInGameView.value;
            return runtimeSurfaceSettings;
        }

        private static HoSurfaceBufferVolume GetVolumeComponent()
        {
            return VolumeManager.instance?.stack?.GetComponent<HoSurfaceBufferVolume>();
        }

        protected override void Dispose(bool disposing)
        {
            UnregisterCameraReset();
            surface?.Dispose();
            surface = null;
            outputPass = null;
            skyPass = null;
            debugPass = null;
            CoreUtils.Destroy(skyCaptureMaterial);
            CoreUtils.Destroy(debugMaterial);
            CoreUtils.Destroy(resolveMaterial);
            skyCaptureMaterial = null;
            debugMaterial = null;
            resolveMaterial = null;
            skyCaptureShader = null;
            debugShader = null;
            resolveShader = null;
        }

        private void RegisterCameraReset()
        {
            if (registeredCameraReset)
            {
                return;
            }

            RenderPipelineManager.beginCameraRendering += ResetGeometryBufferState;
            registeredCameraReset = true;
        }

        private void UnregisterCameraReset()
        {
            if (!registeredCameraReset)
            {
                return;
            }

            RenderPipelineManager.beginCameraRendering -= ResetGeometryBufferState;
            registeredCameraReset = false;
        }

        private void ResetGeometryBufferState(ScriptableRenderContext context, Camera camera)
        {
            if (camera != null)
            {
                var scene = camera.cameraType == CameraType.SceneView
                    ? UnityEngine.SceneManagement.SceneManager.GetActiveScene()
                    : camera.gameObject.scene;
                HoGeometryMaterialPasses.EnsureSceneSynchronized(scene);
            }

            HoGeometryBufferPass.ResetGlobalState();
            surface?.ResetCameraState();
        }

        private bool ShouldRender(in RenderingData renderingData, HoSurfaceBufferVolume volume)
        {
            if (settings == null || !HoVolumeActivation.IsEnabled(volume, volume?.enable))
            {
                return false;
            }

            CameraType cameraType = renderingData.cameraData.cameraType;
            return cameraType == CameraType.Game || cameraType == CameraType.SceneView;
        }

        private static HoGeometryBufferDebugMode ResolveGeometryDebugMode(in RenderingData renderingData, HoSurfaceBufferVolume volume)
        {
            CameraType cameraType = renderingData.cameraData.cameraType;
            bool visible = (cameraType == CameraType.SceneView && volume.debugInSceneView.value)
                || (cameraType == CameraType.Game && volume.debugInGameView.value);
            return visible ? volume.geometryDebugMode.value : HoGeometryBufferDebugMode.Off;
        }

        private static Vector4 GetDebugDepthParams(HoSurfaceBufferVolume volume)
        {
            float near = Mathf.Max(0.0f, volume.debugDepthNear.value);
            float far = Mathf.Max(near + 0.0001f, volume.debugDepthFar.value);
            return new Vector4(near, far, 1.0f / (far - near), 0.0f);
        }

        private void EnsureMaterials(bool captureSky, bool includeDebug)
        {
            EnsureResolveMaterial();
            if (captureSky)
            {
                EnsureSkyCaptureMaterial();
            }

            if (includeDebug)
            {
                EnsureDebugMaterial();
            }
        }

        private void EnsureSkyCaptureMaterial()
        {
            Shader shader = settings != null && settings.skyCaptureShader != null
                ? settings.skyCaptureShader
                : Shader.Find(HoGeometryBufferShaderConstants.SkyCaptureShaderName);

            if (skyCaptureMaterial != null && skyCaptureShader == shader)
            {
                return;
            }

            CoreUtils.Destroy(skyCaptureMaterial);
            skyCaptureMaterial = null;
            skyCaptureShader = shader;
            if (shader == null)
            {
                if (!warnedMissingSkyCaptureShader)
                {
                    warnedMissingSkyCaptureShader = true;
                    Debug.LogWarning($"GeometryBuffer sky capture is unavailable because shader '{HoGeometryBufferShaderConstants.SkyCaptureShaderName}' could not be found.");
                }

                return;
            }

            skyCaptureMaterial = CoreUtils.CreateEngineMaterial(shader);
        }

        private void EnsureDebugMaterial()
        {
            Shader shader = settings != null && settings.debugShader != null
                ? settings.debugShader
                : Shader.Find(HoGeometryBufferShaderConstants.DebugShaderName);

            if (debugMaterial != null && debugShader == shader)
            {
                return;
            }

            CoreUtils.Destroy(debugMaterial);
            debugMaterial = null;
            debugShader = shader;
            if (shader == null)
            {
                if (!warnedMissingDebugShader)
                {
                    warnedMissingDebugShader = true;
                    Debug.LogWarning($"GeometryBuffer debug view is unavailable because shader '{HoGeometryBufferShaderConstants.DebugShaderName}' could not be found.");
                }

                return;
            }

            debugMaterial = CoreUtils.CreateEngineMaterial(shader);
        }

        private void EnsureResolveMaterial()
        {
            Shader shader = Shader.Find(HoGeometryBufferShaderConstants.ResolveShaderName);

            if (resolveMaterial != null && resolveShader == shader)
            {
                return;
            }

            CoreUtils.Destroy(resolveMaterial);
            resolveMaterial = null;
            resolveShader = shader;
            if (shader == null)
            {
                if (!warnedMissingResolveShader)
                {
                    warnedMissingResolveShader = true;
                    Debug.LogWarning($"GeometryBuffer MSAA resolve is unavailable because shader '{HoGeometryBufferShaderConstants.ResolveShaderName}' could not be found.");
                }

                return;
            }

            resolveMaterial = CoreUtils.CreateEngineMaterial(shader);
        }
    }
}
