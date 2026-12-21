using HoUrpExtension.PostProcessing;
using System;
using HoUrpExtension.AttributeComposite;
using HoUrpExtension.Debugging;
using HoUrpExtension.RT;
using HoUrpExtension.RTDI.NRD;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.RTDI
{
    [DisallowMultipleRendererFeature(HoVolumeNames.RTDI, volumeControlsActivation = true)]
    [Tooltip("按 Volume 计算实时直接光照。")]
    public sealed class HoRTDIRendererFeature : ScriptableRendererFeature
    {
        [SerializeField] private HoRTDISettings settings = new HoRTDISettings();
        [SerializeField] private ComputeShader shader;
        [SerializeField] private RayTracingShader finalVisibilityShader;
        [SerializeField] private Shader visibilityMaterialShader;
        [SerializeField] private ComputeShader[] nrdShaders;
        [SerializeField] private Shader debugShader;
        [SerializeField] private Shader debugOverlayShader;
        private object sceneProfileKey;
        private Func<IHoRTMaterialProfile> createSceneProfile;
        private readonly HoRTCameraContexts<HoRTDIContext> contexts = new();
        private HoRTDIPass pass;
        private HoRTDIDebugPass debugPass;
        private Material debugMaterial;
        private bool registered;
        public HoRTDISettings Settings => settings;
        private string status = "未生产";
        private HoRTDIContext statusContext;
        public string Status
        {
            get
            {
                // The graph resolves the actual sample count after the sky becomes available.
                string result = statusContext?.auxiliaryCDF != null ? status + " / 三最终样本" : status;
                return statusContext?.nrdStatus is string denoiser ? result + " / " + denoiser : result;
            }
        }
        internal HoRTDIContext LastContext => contexts.Last;
        internal HoRTDIContext ContextForCamera(Camera camera) => contexts.ForCamera(camera);
        internal HoRTView SceneViewForCamera(Camera camera) => contexts.ViewForCamera(camera);
        public override void Create()
        {
            DisposeResources();
            pass = new HoRTDIPass();
            debugPass = new HoRTDIDebugPass();
#if UNITY_EDITOR
            EnsureEditorShaderReferences();
#endif
            bool alpha = SystemInfo.supportsRayTracing && finalVisibilityShader != null && visibilityMaterialShader != null;
            // A Create changes the material-profile identity, not scene ownership.
            // The host retains the old profile until its recorded GPU uses retire.
            sceneProfileKey = new object();
            var materialShader = visibilityMaterialShader;
            createSceneProfile = alpha ? () => new HoRTVisibilityMaterials(materialShader, "_HoRTDICutout") : null;
            if (!registered)
            {
                RenderPipelineManager.beginCameraRendering += ResetCamera;
                registered = true;
            }
        }
#if UNITY_EDITOR
        // Repair missing references without resetting the runtime context or
        // replacing assigned shader overrides. SaveAssets persists the subasset.
        internal void EnsureEditorShaderReferences()
        {
            const string root = HoRTShaderAssets.Root + "Direct/Shaders/";
            bool changed = HoRTShaderAssets.Load(ref shader, root + "HoRTDI.compute");
            changed |= HoRTShaderAssets.Load(ref finalVisibilityShader, root + "HoRTDIFinalVisibility.raytrace");
            changed |= HoRTShaderAssets.Load(ref visibilityMaterialShader, root + "HoRTDIVisibilityMaterial.shader");
            changed |= HoRTShaderAssets.Load(ref debugShader, root + "HoRTDIDebug.shader");
            changed |= HoRTShaderAssets.Load(ref debugOverlayShader,
                "Packages/com.hoshader.urp-extension/Runtime/Preview/Resources/HoUrpExtension/HoDebugGridOverlay.shader");
            changed |= HoRTShaderAssets.LoadSeries(ref nrdShaders, root + "NRD/HoRTDINrd", HoRTDINrdManifest.Identifiers.Length);
            if (changed)
                UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
        private void ResetCamera(ScriptableRenderContext context, Camera camera)
        {
            Shader.SetGlobalFloat("_HoRTDIActive", 0);
            Shader.SetGlobalTexture("_HoRTDIDiffuseTexture", Texture2D.blackTexture);
            Shader.SetGlobalTexture("_HoRTDISpecularTexture", Texture2D.blackTexture);
            Shader.SetGlobalTexture("_HoRTDIRawDiffuseTexture", Texture2D.blackTexture);
            Shader.SetGlobalTexture("_HoRTDIRawSpecularTexture", Texture2D.blackTexture);
            if (isActive)
                contexts.ReleaseDestroyedCameras();
            else
                contexts.Clear();
        }
        private static bool DebugVisible(Camera camera, HoRTDIVolume volume) =>
            volume != null && volume.debugMode.value != HoRTDIDebugMode.Off &&
            (camera.cameraType == CameraType.SceneView ? volume.debugInSceneView.value : volume.debugInGameView.value);

        private bool Requested(Camera camera, HoRTDIVolume volume) =>
            !settings.onlyWhenUsed || DebugVisible(camera, volume) ||
            HoLightingMix.Requested(VolumeManager.instance.stack?.GetComponent<HoPostVolume>(), camera.cameraType, HoPostEffect.RTDI);

        public override void OnCameraPreCull(ScriptableRenderer renderer, in CameraData data)
        {
            var camera = data.camera;
            var volume = VolumeManager.instance.stack?.GetComponent<HoRTDIVolume>();
            if (!HoVolumeActivation.IsEnabled(volume, volume?.enable) || !Requested(camera, volume) || data.renderType != CameraRenderType.Base
                || (camera.cameraType != CameraType.Game && (camera.cameraType != CameraType.SceneView || !settings.inSceneView)))
                return;
            if (!HoRTScene.IsSupported || shader == null)
                return;
            var request = new HoRTViewRequest(settings.geometryLayers.value, settings.excludedRayMaterials,
                profileKey: sceneProfileKey, createProfile: createSceneProfile);
            if (!HoRTRendererFeature.Declare(renderer, camera, this, request, out var reason))
            {
                statusContext = null;
                status = "Ho-RT：" + reason;
            }
        }
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            statusContext = null;
            var camera = data.cameraData.camera;
            var volume = VolumeManager.instance.stack.GetComponent<HoRTDIVolume>();
            var viewSettings = new HoRTDIViewSettings(settings, volume);
            if (!viewSettings.enabled || data.cameraData.renderType != CameraRenderType.Base
                || (camera.cameraType != CameraType.Game && (camera.cameraType != CameraType.SceneView || !settings.inSceneView)))
            {
                contexts.Release(camera);
                status = viewSettings.enabled ? "当前相机未生产" : "未生产：Volume 未启用 RTDI";
                return;
            }
            if (!Requested(camera, volume))
            {
                contexts.Release(camera);
                status = "按需跳过 RTDI，当前相机没有对应的混合图层或调试视图";
                return;
            }
            if (!HoRTScene.IsSupported || shader == null)
            {
                contexts.Release(camera);
                status = "需要 D3D12 inline RT 与 Compute Shader";
                return;
            }
            if (!HoRTRendererFeature.TryAcquire(renderer, camera, this, out var sceneView, out var sceneReason))
            {
                contexts.Release(camera);
                status = "Ho-RT：" + sceneReason;
                return;
            }
            var scene = sceneView.Scene;
            var format = GraphicsFormat.R16G16B16A16_SFloat;
            if (!SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.LoadStore))
                format = GraphicsFormat.R32G32B32A32_SFloat;
            if (!SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.LoadStore))
            {
                contexts.Release(camera);
                status = "无 HDR UAV 格式";
                return;
            }
            var lights = sceneView.GetLights(settings.lightLayers.value, HoRTLightOrder.LocalThenDirectional);
            int signature = viewSettings.initialSamples.GetHashCode() ^ settings.rayBias.GetHashCode()
                ^ ((int)viewSettings.localSampling * 397) ^ ((int)viewSettings.finalSampling * 457)
                ^ sceneView.MaterialSignature;
            var context = contexts.Acquire(camera, sceneView);
            if (CameraOutput.HoCameraHistory.Changed(camera, ref context.cutVersion))
            {
                context.historyValid = false;
                context.nrdHistoryValid = false;
            }
            var descriptor = data.cameraData.cameraTargetDescriptor;
            context.Prepare(descriptor.width, descriptor.height, lights.count, format);
            context.PrepareFinalVisibility(scene.CutoutCount > 0);
            context.PreparePower(lights.localCount, viewSettings.localSampling == HoRTDILocalSampling.Power);
            HoAttributeCompositeConsumerRegistry.DeclareForCamera(camera, this, "RTDI primary material surface", System.Array.Empty<HoACQueryDescriptor>(), null, HoACDemandResources.MaterialSurface | HoACDemandResources.HighPrecisionSurfaceNormal);
            pass.Setup(context, sceneView, shader, finalVisibilityShader, nrdShaders, settings, viewSettings,
                lights.values, lights.keys, lights.count, lights.localCount, signature);
            renderer.EnqueuePass(pass);
            status = $"RTXDI DI：{(context.powerSampling ? "功率" : "均匀")} / {lights.localCount} 局部 / {lights.count - lights.localCount} 方向灯 / {scene.InstanceCount} RT submesh / 排除 {lights.excluded} 灯、{scene.Rejections.Count} 几何项";
            status += " / RTDI product";
            statusContext = context;
            if (DebugVisible(camera, volume))
            {
                if (debugMaterial == null && debugShader != null)
                    debugMaterial = CoreUtils.CreateEngineMaterial(debugShader);
                HoDebugGrid.EnsureOverlay(debugOverlayShader);
                if (debugMaterial != null)
                {
                    debugPass.Setup(volume.debugMode.value, debugMaterial);
                    debugPass.Enqueue(renderer, data.cameraData.camera);
                }
            }
        }
        private void DisposeResources()
        {
            statusContext = null;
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
