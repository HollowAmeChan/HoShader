using HoUrpExtension.PostProcessing;
using HoUrpExtension.AttributeComposite;
using HoUrpExtension.RT;
using HoUrpExtension.RTGI.NRD;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.RTGI
{
    [DisallowMultipleRendererFeature(HoVolumeNames.RTGI, volumeControlsActivation = true)]
    [Tooltip("按 Volume 计算实时全局光照。")]
    public sealed class HoRTGIRendererFeature : ScriptableRendererFeature
    {
        [SerializeField] private HoRTGISettings settings = new();
        [SerializeField] private ComputeShader shader;
        [SerializeField] private RayTracingShader rayShader;
        [SerializeField] private Shader secondaryMaterialShader;
        [SerializeField] private ComputeShader[] nrdShaders;
        private object sceneProfileKey;
        private System.Func<IHoRTMaterialProfile> createSceneProfile;
        private readonly HoRTCameraContexts<HoRTGIContext> contexts = new();
        private HoRTGIPass pass;
        private HoRTGIDebugPass debugPass;
        private Material debugMaterial;
        private bool registered;
        public HoRTGISettings Settings => settings;
        public string Status { get; private set; } = "未生产";
        internal HoRTGIContext ContextForCamera(Camera camera) => contexts.ForCamera(camera);
        internal HoRTView SceneViewForCamera(Camera camera) => contexts.ViewForCamera(camera);

        public override void Create()
        {
            DisposeResources();
#if UNITY_EDITOR
            const string root = HoRTShaderAssets.Root + "Indirect/Shaders/";
            bool changed = HoRTShaderAssets.Load(ref shader, root + "HoRTGI.compute");
            changed |= HoRTShaderAssets.Load(ref rayShader, root + "HoRTGI.raytrace");
            changed |= HoRTShaderAssets.Load(ref secondaryMaterialShader, root + "HoRTGISecondaryMaterial.shader");
            changed |= HoRTShaderAssets.LoadSeries(ref nrdShaders, root + "NRD/HoRTGINrd", HoRTGINrdManifest.Identifiers.Length);
            if (changed)
                UnityEditor.EditorUtility.SetDirty(this);
#endif
            sceneProfileKey = new object();
            var materialShader = secondaryMaterialShader;
            createSceneProfile = materialShader != null ? () => new HoRTGISecondaryMaterials(materialShader) : null;
            pass = new HoRTGIPass();
            debugPass = new HoRTGIDebugPass();
            if (!registered)
            {
                RenderPipelineManager.beginCameraRendering += ResetCamera;
                registered = true;
            }
        }
        private void ResetCamera(ScriptableRenderContext context, Camera camera)
        {
            Shader.SetGlobalFloat("_HoRTGIActive", 0);
            Shader.SetGlobalTexture("_HoRTGIDiffuseTexture", Texture2D.blackTexture);
            Shader.SetGlobalTexture("_HoRTGIRawDiffuseTexture", Texture2D.blackTexture);
            if (isActive)
                contexts.ReleaseDestroyedCameras();
            else
                contexts.Clear();
        }
        private HoRTGISettings ResolveSettings(HoRTGIVolume volume)
        {
            var active = new HoRTGISettings();
            active.CopyFrom(settings);
            active.enabled = HoVolumeActivation.IsEnabled(volume, volume?.enable);
            if (volume != null && volume.excludedRayMaterials.overrideState)
                active.excludedRayMaterials = volume.excludedRayMaterials.value ?? System.Array.Empty<Material>();
            return active;
        }
        private static bool DebugVisible(Camera camera, HoRTGIVolume volume) =>
            volume != null && volume.debugMode.value != HoRTGIDebugMode.Off &&
            (camera.cameraType == CameraType.SceneView ? volume.debugInSceneView.value : volume.debugInGameView.value);

        private bool Requested(Camera camera, HoRTGIVolume volume) =>
            !settings.onlyWhenUsed || DebugVisible(camera, volume) ||
            HoLightingMix.Requested(VolumeManager.instance.stack?.GetComponent<HoPostVolume>(), camera.cameraType, HoPostEffect.RTGI);

        public override void OnCameraPreCull(ScriptableRenderer renderer, in CameraData data)
        {
            var camera = data.camera;
            var volume = VolumeManager.instance.stack?.GetComponent<HoRTGIVolume>();
            var active = ResolveSettings(volume);
            if (!active.enabled || !Requested(camera, volume) || data.renderType != CameraRenderType.Base
                || (camera.cameraType != CameraType.Game && (camera.cameraType != CameraType.SceneView || !active.inSceneView)))
                return;
            if (!HoRTScene.IsSupported || !SystemInfo.supportsRayTracing || shader == null || rayShader == null || createSceneProfile == null)
                return;
            var request = new HoRTViewRequest(active.geometryLayers, active.excludedRayMaterials,
                profileKey: sceneProfileKey, createProfile: createSceneProfile);
            if (!HoRTRendererFeature.Declare(renderer, camera, this, request, out var reason))
                Status = "Ho-RT：" + reason;
        }
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            var camera = data.cameraData.camera;
            var volume = VolumeManager.instance.stack.GetComponent<HoRTGIVolume>();
            var active = ResolveSettings(volume);
            if (!active.enabled || data.cameraData.renderType != CameraRenderType.Base
                || (camera.cameraType != CameraType.Game && (camera.cameraType != CameraType.SceneView || !active.inSceneView)))
            {
                contexts.Release(camera);
                Status = active.enabled ? "当前相机未生产" : "未生产：Volume 未启用 RTGI";
                return;
            }
            if (!Requested(camera, volume))
            {
                contexts.Release(camera);
                Status = "按需跳过 RTGI，当前相机没有对应的混合图层或调试视图";
                return;
            }
            if (!HoRTScene.IsSupported || !SystemInfo.supportsRayTracing || shader == null || rayShader == null || createSceneProfile == null)
            {
                contexts.Release(camera);
                Status = "需要 D3D12 DXR / inline RT 与完整 GI Shader";
                return;
            }
            if (!HoRTRendererFeature.TryAcquire(renderer, camera, this, out var sceneView, out var reason))
            {
                contexts.Release(camera);
                Status = "Ho-RT：" + reason;
                return;
            }
            var scene = sceneView.Scene;
            var materials = (HoRTGISecondaryMaterials)sceneView.MaterialProfile;
            var format = GraphicsFormat.R16G16B16A16_SFloat;
            if (!SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.LoadStore))
                format = GraphicsFormat.R32G32B32A32_SFloat;
            if (!SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.LoadStore))
            {
                contexts.Release(camera);
                Status = "无 HDR UAV 格式";
                return;
            }
            var lights = sceneView.GetLights(active.lightLayers, HoRTLightOrder.InstanceId);
            int signature = lights.signature;
            var descriptor = data.cameraData.cameraTargetDescriptor;
            var captured = new HoRTGIFrameSettings(active);
            unchecked
            {
                signature = (signature * 397 ^ materials.Signature) * 397 ^ captured.signature;
            }
            var context = contexts.Acquire(camera, sceneView);
            if (CameraOutput.HoCameraHistory.Changed(camera, ref context.cutVersion))
            {
                context.historyValid = false;
                if (context.nrd != null)
                    context.nrd.historyValid = false;
            }
            context.Prepare(descriptor.width, descriptor.height, lights.count, format);
            context.PrepareEnvironment(captured.useEnvironment && captured.secondaryEnvironmentSamples > 0);
            bool denoise = volume != null && volume.denoise.overrideState ? volume.denoise.value : settings.denoise;
            context.PrepareDenoiser(denoise, nrdShaders);
            context.PrepareVisibility(scene.CutoutCount > 0);
            HoAttributeCompositeConsumerRegistry.DeclareForCamera(camera, this, "RTGI primary material surface", System.Array.Empty<HoACQueryDescriptor>(), null, HoACDemandResources.MaterialSurface | HoACDemandResources.HighPrecisionSurfaceNormal);
            pass.Setup(context, sceneView, shader, rayShader, captured, lights.values, lights.count, signature);
            renderer.EnqueuePass(pass);
            Status = $"一跳 diffuse GI：{lights.count} 灯 / {scene.InstanceCount} RT submesh / 排除 {lights.excluded} 灯、{materials.Rejections.Count} 命中材质、{scene.Rejections.Count} 几何项";
            if (denoise)
                Status += " / " + context.nrdStatus;
            if (scene.CutoutCount > 0)
                Status += " / 基础裁切 " + scene.CutoutCount;
            Status += " / RTGI product";
            if (DebugVisible(camera, volume))
            {
                if (debugMaterial == null)
                {
                    var found = Shader.Find("Hidden/HoUrpExtension/RTGI/Debug");
                    if (found != null)
                        debugMaterial = CoreUtils.CreateEngineMaterial(found);
                }
                if (debugMaterial != null)
                {
                    debugPass.Setup(volume.debugMode.value, debugMaterial, volume.debugExposure.value, volume.debugTonemap.value);
                    debugPass.Enqueue(renderer, data.cameraData.camera);
                }
            }
        }
        private void DisposeResources()
        {
            HoAttributeCompositeConsumerRegistry.Remove(this);
            contexts.Clear();
            createSceneProfile = null;
            sceneProfileKey = null;
            CoreUtils.Destroy(debugMaterial);
            debugMaterial = null;
        }
        protected override void Dispose(bool disposing)
        {
            if (registered)
                RenderPipelineManager.beginCameraRendering -= ResetCamera;
            registered = false;
            ResetCamera(default, null);
            DisposeResources();
        }

    }
}
