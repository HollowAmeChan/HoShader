using System;
using System.Collections.Generic;
using HoUrpExtension.AttributeComposite;
using HoUrpExtension.RT;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.RTShadow
{
    internal sealed class HoRTShadowProducer : IDisposable
    {
        private readonly UnityEngine.Object requestOwner;
        private HoRTShadowSettings settings;
        private RayTracingShader shader;
        private Shader visibilityMaterialShader;
        private ComputeShader sigmaShader;
        private ComputeShader[] sigmaPipelines;
        private Shader debugShader;
        private Material debugMaterial;
        private HoRTShadowDebugPass debugPass;
        private ConsumerDebugPass consumerDebugPass;
        private HoRTShadowSettings lastEffective;
        public HoRTShadowSettings LastEffectiveSettings => lastEffective?.Copy();
        public Camera LastCamera => currentCamera;
        public int VolumeOverrideCount
        {
            get; private set;
        }
        public IEnumerable<HoRTShadowLightInfo> LightOutputs
        {
            get
            {
                foreach (var output in scheduled)
                    yield return new HoRTShadowLightInfo(output.light, HoRTLightIdentity.Get(output.light), output.slot,
                        output.width, output.height, output.reconstruction, output.sigma?.LastReset ?? false, output.sigma?.LastFrame ?? 0,
                        output.actualAngle, output.samples, output.receiverCount, output.sigma?.Estimates ?? 1);
            }
        }
        private readonly Dictionary<(ScriptableRenderer renderer, Camera camera, Light light), Output> outputs = new();
        private readonly List<(ScriptableRenderer renderer, Camera camera, Light light)> dead = new();
        private object profileKey; private bool registered;
        private long serial;
        public string Status { get; private set; } = "未生产";
        private readonly List<Output> scheduled = new();
        private readonly List<HoRTShadowProduct> rejected = new();
        private Camera currentCamera;
        private bool managed;
        private HoRTManagedViewPlanner managedPlanner;
        private Camera managedPlanCamera;
        private ScriptableRenderer managedPlanRenderer;
        private readonly List<(Light light, bool main, long id)> managedCandidates = new();
        private readonly List<PlannedLight> plannedLights = new();
        private int managedRequestedCount;
        private const int ManagedLightLimit = 4;

        private readonly struct PlannedLight
        {
            internal readonly Light light;
            internal readonly bool main;
            internal readonly HoRTShadowReconstruction reconstruction;
            internal readonly uint[] receiverMask;
            internal readonly int receiverCount;

            internal PlannedLight(Light light, bool main, HoRTShadowReconstruction reconstruction, uint[] receiverMask, int receiverCount)
            {
                this.light = light;
                this.main = main;
                this.reconstruction = reconstruction;
                this.receiverMask = receiverMask;
                this.receiverCount = receiverCount;
            }
        }

        public IReadOnlyList<HoRTShadowProduct> UnavailableProducts => rejected;
        internal int ScheduledLightCount => scheduled.Count;

        internal HoRTShadowProducer(UnityEngine.Object requestOwner)
        {
            this.requestOwner = requestOwner ?? throw new ArgumentNullException(nameof(requestOwner));
        }

#if UNITY_EDITOR
        internal static void EnsureDefaults(UnityEngine.Object owner, ref RayTracingShader rayShader, ref Shader hitShader,
            ref ComputeShader reconstruction, ref ComputeShader[] pipelines, ref Shader debug)
        {
            const string root = HoRTShaderAssets.Root + "Shadows/Shaders/";
            bool changed = HoRTShaderAssets.Load(ref rayShader, root + "HoRTShadow.raytrace");
            changed |= HoRTShaderAssets.Load(ref hitShader, HoRTShaderAssets.Root + "Scene/Shaders/HoRTVisibilityMaterial.shader");
            changed |= HoRTShaderAssets.Load(ref reconstruction, root + "HoRTShadowSigma.compute");
            changed |= HoRTShaderAssets.Load(ref debug, root + "HoRTShadowDebug.shader");
            changed |= HoRTShaderAssets.LoadSeries(ref pipelines, root + "NRD/HoRTShadowSigma", HoRTShadowSigmaManifest.Identifiers.Length);
            if (changed)
                UnityEditor.EditorUtility.SetDirty(owner);
        }
#endif

        internal void CreateStandalone(HoRTShadowSettings standaloneSettings, RayTracingShader rayShader, Shader hitShader,
            ComputeShader reconstructionShader, ComputeShader[] reconstructionPipelines, Shader diagnosticShader)
        {
            settings = standaloneSettings;
            shader = rayShader;
            visibilityMaterialShader = hitShader;
            sigmaShader = reconstructionShader;
            sigmaPipelines = reconstructionPipelines;
            debugShader = diagnosticShader;
            Create();
        }

        internal void ConfigureForManaged()
        {
            managed = true;
            if (profileKey == null)
                Create();
        }

        internal void ConfigureManagedShaders(RayTracingShader rayShader, Shader hitShader, ComputeShader reconstructionShader,
            ComputeShader[] reconstructionPipelines, Shader diagnosticShader)
        {
            if (rayShader != null)
                shader = rayShader;
            if (hitShader != null && hitShader != visibilityMaterialShader)
            {
                visibilityMaterialShader = hitShader;
                profileKey = new object();
                ReleaseOutputs();
            }
            if (reconstructionShader != null)
                sigmaShader = reconstructionShader;
            if (reconstructionPipelines != null && reconstructionPipelines.Length != 0)
                sigmaPipelines = reconstructionPipelines;
            if (diagnosticShader != null)
                debugShader = diagnosticShader;
        }

        internal void DisableCamera(ScriptableRenderer renderer, Camera camera)
        {
            scheduled.Clear();
            rejected.Clear();
            RetireUnscheduledOutputs(renderer, camera);
            Status = "当前相机未启用 RT 阴影";
        }

        private void RetireManagedOutputs()
        {
            ClearManagedPlan();
            ReleaseOutputs();
        }

        internal sealed class Output : IDisposable
        {
            internal readonly int width, height;
            internal readonly RTHandle raw;
            internal readonly GraphicsBuffer receivers;
            internal readonly HoRTShadowReconstruction reconstruction;
            internal readonly HoRTShadowSigmaContext sigma;
            internal RTHandle Visibility => sigma?.visibility ?? raw;
            internal HoRTView lastView;
            internal Light light; internal long renderSerial;
            internal int slot;
            internal float actualAngle;
            internal int samples, receiverCount;
            internal readonly HoRTShadowPass pass = new();
            private bool disposed;
            internal Output(int width, int height, HoRTShadowReconstruction reconstruction, ComputeShader[] pipelines, int estimates)
            {
                this.width = width;
                this.height = height;
                this.reconstruction = reconstruction;
                try
                {
                    if (reconstruction != HoRTShadowReconstruction.Raw)
                        sigma = new HoRTShadowSigmaContext(width, height, pipelines, estimates);
                    var descriptor = new RenderTextureDescriptor(width, height) { graphicsFormat = GraphicsFormat.R32G32B32A32_SFloat, depthBufferBits = 0, msaaSamples = 1, enableRandomWrite = true, dimension = TextureDimension.Tex2D };
                    raw = RTHandles.Alloc(descriptor, FilterMode.Point, TextureWrapMode.Clamp, name: "HoRTShadow Raw");
                    receivers = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 2048, sizeof(uint)) { name = "HoRTShadow receiver identities" };
                }
                catch { Dispose(); throw; }
            }
            public void Dispose()
            {
                if (disposed)
                    return;
                disposed = true;
                sigma?.Dispose();
                raw?.Release();
                receivers?.Dispose();
            }
            internal void ReleaseAfterUse()
            {
                lastView.ReleaseAfterUse(this);
            }
        }
        private void Create()
        {
            ReleaseOutputs();
            profileKey = new object();
            // Create can be called by a pass while the current graph is still
            // executing. Keep the diagnostic pass/material alive for that graph.
            debugPass ??= new HoRTShadowDebugPass();
            consumerDebugPass ??= new ConsumerDebugPass();
            if (!registered)
            {
                RenderPipelineManager.beginCameraRendering += ResetCamera;
                registered = true;
            }
        }
        private void ResetCamera(ScriptableRenderContext context, Camera camera)
        {
            foreach (var pair in outputs)
                if (pair.Key.camera == camera)
                    pair.Value.sigma?.CameraBegin(camera);
            scheduled.Clear();
            rejected.Clear();
            currentCamera = camera;
            if (managed)
                return;
            Shader.SetGlobalFloat("_HoRTShadowActive", 0);
            Shader.SetGlobalFloat("_HoRTShadowConsumerDebugMode", 0);
            Shader.SetGlobalTexture("_HoRTShadowRawTexture", Texture2D.blackTexture);
            Shader.SetGlobalTexture("_HoRTShadowVisibilityTexture", Texture2D.blackTexture);
            Shader.SetGlobalTexture("_HoRTShadowDepthTexture", Texture2D.blackTexture);
        }
        private static bool CameraSupported(CameraData data, HoRTShadowSettings effective) => effective.enabled && data.renderType == CameraRenderType.Base
            && (data.camera.cameraType == CameraType.Game || (effective.inSceneView && data.camera.cameraType == CameraType.SceneView));
        private HoRTShadowSettings ResolveSettings(out int overrides)
        {
            var stack = VolumeManager.instance != null ? VolumeManager.instance.stack : null;
            return HoRTShadowVolume.Resolve(settings, stack?.GetComponent<HoRTShadowVolume>(), out overrides);
        }
        internal void DeclareManagedShadows(ScriptableRenderer renderer, in CameraData data,
            HoRTShadowSettings effective, int overrides)
        {
            ClearManagedPlan();
            lastEffective = effective;
            VolumeOverrideCount = overrides;
            if (data.renderType != CameraRenderType.Base || !CameraTargetSupported(data))
            {
                Status = "RTShadow 当前相机不支持";
                return;
            }
            if (!CanTrace())
            {
                Status = "需要 D3D12 native RT 与阴影 Shader";
                return;
            }

            managedPlanner ??= PlanManagedRequest;
            if (!HoRTRendererFeature.DeclareShadows(renderer, data.camera, requestOwner, null, managedPlanner, out var managedReason))
                Status = "Ho-RT：" + managedReason;
        }

        internal void OnCameraPreCull(ScriptableRenderer renderer, in CameraData data)
        {
            var volume = VolumeManager.instance.stack?.GetComponent<HoRTShadowVolume>();
            if (!HoVolumeActivation.IsEnabled(volume, volume?.enable) || data.renderType != CameraRenderType.Base
                || (data.camera.cameraType != CameraType.Game && (data.camera.cameraType != CameraType.SceneView || !settings.inSceneView))
                || !HoRTScene.IsSupported || !SystemInfo.supportsRayTracing || shader == null || visibilityMaterialShader == null)
                return;
            // The standalone path declares its view before AddRenderPasses.
            // Resolve the same caster mask in both paths, including an explicit empty mask.
            var effective = HoRTShadowVolume.Resolve(settings, volume, out _);
            var hitShader = visibilityMaterialShader;
            if (!HoRTRendererFeature.DeclareShadows(renderer, data.camera, requestOwner, new HoRTViewRequest(effective.geometryLayers.value,
                effective.excludedRayMaterials, profileKey: profileKey, createProfile: () => new HoRTVisibilityMaterials(hitShader), geometryPolicy: HoRTGeometryPolicy.ShadowCasters), null, out var reason))
                Status = "Ho-RT：" + reason;
        }

        private void ClearManagedPlan()
        {
            managedPlanCamera = null;
            managedPlanRenderer = null;
            managedRequestedCount = 0;
            managedCandidates.Clear();
            plannedLights.Clear();
            lastEffective = null;
            VolumeOverrideCount = 0;
        }

        private bool CanTrace() => HoRTScene.IsSupported && SystemInfo.supportsRayTracing
            && shader != null && visibilityMaterialShader != null;

        private static bool CameraTargetSupported(CameraData data)
        {
            var descriptor = data.cameraTargetDescriptor;
            return descriptor.msaaSamples == 1 && descriptor.dimension == TextureDimension.Tex2D && !data.xr.enabled
                && data.camera.rect == new Rect(0, 0, 1, 1)
                && SystemInfo.IsFormatSupported(GraphicsFormat.R32G32B32A32_SFloat, GraphicsFormatUsage.LoadStore);
        }

        private HoRTViewRequest PlanManagedRequest(ref RenderingData data)
        {
            var cameraData = data.cameraData;
            managedPlanCamera = cameraData.camera;
            managedPlanRenderer = cameraData.renderer;
            if (!CameraSupported(cameraData, lastEffective))
            {
                Status = "RTShadow Volume 已关闭当前相机";
                return null;
            }

            int main = data.lightData.mainLightIndex;
            var visibleLights = data.lightData.visibleLights;
            var descriptor = cameraData.cameraTargetDescriptor;
            for (int index = 0; index < visibleLights.Length; index++)
            {
                var visible = visibleLights[index];
                var light = visible.light;
                if (light == null || !light.isActiveAndEnabled || light.shadows == LightShadows.None || light.shadowStrength <= 0
                    || (lastEffective.lightLayers.value & (1 << light.gameObject.layer)) == 0)
                    continue;

                bool isMain = index == main && visible.lightType == LightType.Directional;
                bool isLocal = visible.lightType == LightType.Point || visible.lightType == LightType.Spot;
                if (!(isMain && data.shadowData.supportsMainLightShadows)
                    && !(isLocal && data.shadowData.supportsAdditionalLightShadows))
                    continue;
                if (lastEffective.lightSelection == HoRTShadowLightSelection.Main && !isMain)
                    continue;
                if (lastEffective.lightSelection == HoRTShadowLightSelection.Declared && !IsDeclaredLight(light))
                    continue;

                managedCandidates.Add((light, isMain, HoRTLightIdentity.Get(light)));
            }

            // Native atlas allocation follows during graph recording. Rank the camera-visible
            // candidates independently and let the screen resolver match the actual raster slots.
            // Preserve existing allocations when adding support for projected spots.
            // Within each group keep the stable identity order, independent of visibility order.
            managedCandidates.Sort(static (a, b) =>
            {
                if (a.main != b.main) return a.main ? -1 : 1;
                bool projectedA = a.light.cookie != null;
                bool projectedB = b.light.cookie != null;
                if (projectedA != projectedB) return projectedA ? 1 : -1;
                return a.id.CompareTo(b.id);
            });
            managedRequestedCount = managedCandidates.Count;
            foreach (var candidate in managedCandidates)
            {
                Light light = candidate.light;
                bool isMain = candidate.main;

                if (!SupportsSource(light))
                {
                    RejectManagedLight(light, descriptor, HoRTShadowProductStatus.Unsupported,
                        "Realtime directional / delta point / delta spot only. Cookies require a spot. Restricted linking is unsupported.");
                    continue;
                }

                if (plannedLights.Count >= ManagedLightLimit)
                {
                    RejectManagedLight(light, descriptor, HoRTShadowProductStatus.BudgetExceeded,
                        "Managed shadow slots full. Use Declared to limit the candidate lights.");
                    continue;
                }

                var mode = isMain ? lastEffective.reconstruction : HoRTShadowReconstruction.Raw;
                if (mode != HoRTShadowReconstruction.Raw && (sigmaShader == null || sigmaPipelines == null
                    || sigmaPipelines.Length != 9 || Array.Exists(sigmaPipelines, item => item == null)))
                {
                    RejectManagedLight(light, descriptor, HoRTShadowProductStatus.Unsupported, "Complete SIGMA shader library missing", mode);
                    continue;
                }

                uint[] mask = HoRTShadowReceiver.Capture(out int receiverCount, light);
                if (receiverCount == 0)
                {
                    RejectManagedLight(light, descriptor, HoRTShadowProductStatus.NoReceivers, "No receiver declaration for this light");
                    continue;
                }

                plannedLights.Add(new PlannedLight(light, isMain, mode, mask, receiverCount));
            }
            managedCandidates.Clear();

            if (plannedLights.Count == 0)
            {
                Status = $"请求 {managedRequestedCount} 灯 / 生产 0 / 不可用 {rejected.Count}";
                return null;
            }

            var hitShader = visibilityMaterialShader;
            return new HoRTViewRequest(lastEffective.geometryLayers.value, lastEffective.excludedRayMaterials,
                profileKey: profileKey, createProfile: () => new HoRTVisibilityMaterials(hitShader), geometryPolicy: HoRTGeometryPolicy.ShadowCasters);
        }

        internal static bool SupportsSource(Light light)
        {
#if UNITY_EDITOR
            bool baked = light.lightmapBakeType == LightmapBakeType.Baked;
#else
            bool baked = light.bakingOutput.lightmapBakeType == LightmapBakeType.Baked;
#endif
            // A spot cookie changes irradiance at shading time. Its geometric
            // ray is still a segment to the point at the cone apex.
            return !baked && light.cullingMask == -1 &&
                (light.type == LightType.Spot ||
                (light.cookie == null && (light.type == LightType.Directional || light.type == LightType.Point)));
        }

        private static bool IsDeclaredLight(Light light)
        {
            foreach (var declaration in HoRTShadowLight.Active)
                if (declaration != null && declaration.isActiveAndEnabled && declaration.Light == light)
                    return true;
            return false;
        }

        private void RejectManagedLight(Light light, RenderTextureDescriptor descriptor, HoRTShadowProductStatus status,
            string reason, HoRTShadowReconstruction mode = HoRTShadowReconstruction.Raw)
        {
            rejected.Add(new HoRTShadowProduct(light, HoRTLightIdentity.Get(light), -1, ++serial, descriptor.width, descriptor.height,
                0, 0, 0, 0, mode, TextureHandle.nullHandle, TextureHandle.nullHandle, status, reason));
        }

        private void AddManagedRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            Camera camera = data.cameraData.camera;
            currentCamera = camera;
            scheduled.Clear();
            bool plannedForCamera = managedPlanCamera == camera && ReferenceEquals(managedPlanRenderer, renderer);
            if (plannedForCamera && plannedLights.Count != 0)
            {
                if (HoRTRendererFeature.TryAcquire(renderer, camera, requestOwner, out var view, out var reason))
                {
                    var descriptor = data.cameraData.cameraTargetDescriptor;
                    foreach (var plan in plannedLights)
                        ScheduleLight(renderer, camera, descriptor, view, lastEffective, plan.light, plan.main,
                            plan.reconstruction, plan.receiverMask, plan.receiverCount);
                    Status = $"请求 {managedRequestedCount} 灯 / 生产 {scheduled.Count} / 不可用 {rejected.Count}";
                }
                else
                    Status = "Ho-RT：" + reason;
            }

            RetireUnscheduledOutputs(renderer, camera);
            if (plannedForCamera && (scheduled.Count != 0 || rejected.Count != 0))
                EnqueueProducts(renderer, camera);
            if (plannedForCamera && lastEffective != null && CameraSupported(data.cameraData, lastEffective))
                EnqueueDebugPasses(renderer, data.cameraData);
            plannedLights.Clear();
        }
        internal void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            if (managed)
            {
                AddManagedRenderPasses(renderer, ref data);
                return;
            }

            if (HoRTRendererFeature.HasManagedShadows(renderer, data.cameraData.camera))
            {
                DisableCamera(renderer, data.cameraData.camera);
                Status = "当前相机的光追阴影由 Ho Shadows 托管";
                return;
            }

            lastEffective = ResolveSettings(out int overrides);
            VolumeOverrideCount = overrides;
            if (!lastEffective.enabled)
            {
                DisableCamera(renderer, data.cameraData.camera);
                return;
            }
            try
            {
                AddProductionPasses(renderer, ref data, lastEffective);
            }
            finally { EnqueueDebugPasses(renderer, data.cameraData); }
        }

        private void EnqueueDebugPasses(ScriptableRenderer renderer, CameraData data)
        {
            var camera = data.camera;
            bool show = camera.cameraType == CameraType.SceneView ? lastEffective.debugInSceneView
                : camera.cameraType == CameraType.Game && lastEffective.debugInGameView;
            if (!show || lastEffective.debugMode == HoRTShadowDebugMode.Off || data.renderType != CameraRenderType.Base)
                return;

            if (lastEffective.debugMode == HoRTShadowDebugMode.Consumption ||
                lastEffective.debugMode == HoRTShadowDebugMode.ForceLit ||
                lastEffective.debugMode == HoRTShadowDebugMode.ForceShadow)
            {
                if (managed)
                    return;
                consumerDebugPass.mode = (int)lastEffective.debugMode;
                renderer.EnqueuePass(consumerDebugPass);
                return;
            }

            if (debugMaterial == null && debugShader != null)
                debugMaterial = CoreUtils.CreateEngineMaterial(debugShader);
            if (debugMaterial == null)
                return;
            debugPass.Setup(debugMaterial, lastEffective);
            debugPass.Enqueue(renderer, camera);
        }
        private sealed class ConsumerDebugPass : ScriptableRenderPass
        {
            internal int mode;
            private sealed class Data
            {
                internal int mode;
            }
            internal ConsumerDebugPass()
            {
                renderPassEvent = RenderPassEvent.BeforeRenderingOpaques;
            }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                using var builder = graph.AddRasterRenderPass<Data>("Ho-RTShadow actual Ho consumer debug", out var passData);
                passData.mode = mode;
                builder.AllowGlobalStateModification(true);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (Data data, RasterGraphContext context) =>
                    context.cmd.SetGlobalFloat("_HoRTShadowConsumerDebugMode", data.mode));
            }
        }
        private void AddProductionPasses(ScriptableRenderer renderer, ref RenderingData data, HoRTShadowSettings settings)
        {
            scheduled.Clear();
            rejected.Clear();
            currentCamera = data.cameraData.camera;
            if (!CameraSupported(data.cameraData, settings))
            {
                Status = "当前相机未启用 RT 阴影";
                return;
            }
            if (!HoRTScene.IsSupported || !SystemInfo.supportsRayTracing || shader == null || visibilityMaterialShader == null)
            {
                Status = "需要 D3D12 native RT 与阴影 Shader";
                return;
            }
            if (!HoRTRendererFeature.TryAcquire(renderer, data.cameraData.camera, requestOwner, out var view, out var reason))
            {
                Status = "Ho-RT：" + reason;
                return;
            }
            int main = data.lightData.mainLightIndex;
            var light = main >= 0 && main < data.lightData.visibleLights.Length ? data.lightData.visibleLights[main].light : null;
            var descriptor = data.cameraData.cameraTargetDescriptor;
            if (descriptor.msaaSamples != 1 || descriptor.dimension != TextureDimension.Tex2D || data.cameraData.xr.enabled
                || data.cameraData.camera.rect != new Rect(0, 0, 1, 1) || !SystemInfo.IsFormatSupported(GraphicsFormat.R32G32B32A32_SFloat, GraphicsFormatUsage.LoadStore))
            {
                Status = "需要 Mono 全视口单采样和 32F UAV";
                return;
            }
            var requested = new List<Light>();
            if (settings.lightSelection == HoRTShadowLightSelection.Main)
            {
                if (light != null)
                    requested.Add(light);
            }
            else if (settings.lightSelection == HoRTShadowLightSelection.Declared)
            {
                foreach (var declaration in HoRTShadowLight.Active)
                    if (declaration != null && declaration.isActiveAndEnabled && declaration.Light != null && !requested.Contains(declaration.Light))
                        requested.Add(declaration.Light);
            }
            else
                foreach (var candidate in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.InstanceID))
                    requested.Add(candidate);
            requested.RemoveAll(item => !item.enabled || !item.gameObject.activeInHierarchy || (settings.lightLayers.value & (1 << item.gameObject.layer)) == 0);
            requested.Sort((a, b) => HoRTLightIdentity.Get(a).CompareTo(HoRTLightIdentity.Get(b)));
            var selected = new HashSet<Light>(requested);
            dead.Clear();
            foreach (var pair in outputs)
                if (pair.Key.camera == null || pair.Key.light == null || (ReferenceEquals(pair.Key.renderer, renderer) && pair.Key.camera == data.cameraData.camera && !selected.Contains(pair.Key.light)))
                    dead.Add(pair.Key);
            foreach (var key in dead)
            {
                outputs[key].ReleaseAfterUse();
                outputs.Remove(key);
            }
            foreach (var requestedLight in requested)
            {
                long id = HoRTLightIdentity.Get(requestedLight);
                if (!SupportsSource(requestedLight))
                {
                    rejected.Add(new HoRTShadowProduct(requestedLight, id, -1, ++serial, descriptor.width, descriptor.height, 0, 0, view.Scene.Lifetime, view.Scene.Revision, HoRTShadowReconstruction.Raw, TextureHandle.nullHandle, TextureHandle.nullHandle, HoRTShadowProductStatus.Unsupported, "Realtime directional / delta point / delta spot only. Cookies require a spot. Restricted linking is unsupported."));
                    continue;
                }
                var mask = HoRTShadowReceiver.Capture(out int receiverCount, requestedLight);
                if (receiverCount == 0)
                {
                    rejected.Add(new HoRTShadowProduct(requestedLight, id, -1, ++serial, descriptor.width, descriptor.height, 0, 0, view.Scene.Lifetime, view.Scene.Revision, HoRTShadowReconstruction.Raw, TextureHandle.nullHandle, TextureHandle.nullHandle, HoRTShadowProductStatus.NoReceivers, "No receiver declaration for this light"));
                    continue;
                }
                var mode = requestedLight.type == LightType.Directional ? settings.reconstruction : HoRTShadowReconstruction.Raw;
                if (mode != HoRTShadowReconstruction.Raw && (sigmaShader == null || sigmaPipelines == null || sigmaPipelines.Length != 9 || Array.Exists(sigmaPipelines, item => item == null)))
                {
                    rejected.Add(new HoRTShadowProduct(requestedLight, id, -1, ++serial, descriptor.width, descriptor.height, 0, 0, view.Scene.Lifetime, view.Scene.Revision, mode, TextureHandle.nullHandle, TextureHandle.nullHandle, HoRTShadowProductStatus.Unsupported, "Complete SIGMA shader library missing"));
                    continue;
                }
                bool isMain = requestedLight == light && requestedLight.type == LightType.Directional;
                ScheduleLight(renderer, data.cameraData.camera, descriptor, view, settings, requestedLight, isMain, mode, mask, receiverCount);
            }
            RetireUnscheduledOutputs(renderer, data.cameraData.camera);
            EnqueueProducts(renderer, data.cameraData.camera);
            Status = $"请求 {requested.Count} 灯 / 生产 {scheduled.Count} / 不可用 {rejected.Count}";
        }

        private void ScheduleLight(ScriptableRenderer renderer, Camera camera, RenderTextureDescriptor descriptor, HoRTView view,
            HoRTShadowSettings effective, Light light, bool isMain, HoRTShadowReconstruction mode, uint[] mask, int receiverCount)
        {
            var key = (renderer, camera, light);
            int estimates = mode == HoRTShadowReconstruction.SigmaSingleFrame ? Mathf.Clamp(effective.singleFrameEstimates, 1, 256) : 1;
            if (outputs.TryGetValue(key, out var output) && (output.width != descriptor.width || output.height != descriptor.height
                || output.reconstruction != mode || (output.sigma != null && output.sigma.Estimates != estimates)))
            {
                output.ReleaseAfterUse();
                outputs.Remove(key);
                output = null;
            }
            if (output == null)
            {
                output = new Output(descriptor.width, descriptor.height, mode, sigmaPipelines, estimates);
                // This output was born after beginCameraRendering. Consume the current cut once, before
                // the first sample, including reallocations driven by size or quality changes.
                output.sigma?.CameraBegin(camera);
                outputs.Add(key, output);
            }

            output.lastView = view;
            output.light = light;
            output.renderSerial = ++serial;
            output.receiverCount = receiverCount;
            output.slot = scheduled.Count;
            // Every enqueued pass needs this frame's inputs. Only the standalone
            // main light publishes the legacy global texture bindings.
            output.pass.Setup(output, view, shader, sigmaShader, mask, effective, light,
                isMain && !managed, managed, output.slot);
            scheduled.Add(output);
        }

        private void RetireUnscheduledOutputs(ScriptableRenderer renderer, Camera camera)
        {
            dead.Clear();
            foreach (var pair in outputs)
                if (pair.Key.camera == null || pair.Key.light == null || (ReferenceEquals(pair.Key.renderer, renderer)
                    && pair.Key.camera == camera && !scheduled.Contains(pair.Value)))
                    dead.Add(pair.Key);
            foreach (var key in dead)
            {
                outputs[key].ReleaseAfterUse();
                outputs.Remove(key);
            }
        }

        private void EnqueueProducts(ScriptableRenderer renderer, Camera camera)
        {
            if (scheduled.Count > 0)
                HoAttributeCompositeConsumerRegistry.DeclareForCamera(camera, requestOwner, "RTShadow primary material surface and identity",
                    Array.Empty<HoACQueryDescriptor>(), null, HoACDemandResources.MaterialSurface | HoACDemandResources.Identity | HoACDemandResources.HighPrecisionSurfaceNormal);
            // Metadata pass is separate so rejected products are observable even
            // when there is nothing to trace. No invalid product masquerades as V=1.
            var publish = new ProductPass();
            publish.camera = camera;
            publish.products = rejected.ToArray();
            renderer.EnqueuePass(publish);
            foreach (var output in scheduled)
                renderer.EnqueuePass(output.pass);
        }
        private sealed class ProductPass : ScriptableRenderPass
        {
            internal Camera camera; internal HoRTShadowProduct[] products;
            internal ProductPass()
            {
                renderPassEvent = RenderPassEvent.BeforeRenderingOpaques;
            }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.GetOrCreate<HoRTShadowRenderGraphResources>();
                resources.Camera = camera;
                foreach (var product in products)
                    resources.Add(product);
            }
        }
        private void ReleaseOutputs()
        {
            foreach (var output in outputs.Values)
                output.ReleaseAfterUse();
            outputs.Clear();
            scheduled.Clear();
            rejected.Clear();
            HoAttributeCompositeConsumerRegistry.Remove(requestOwner);
        }
        public void Dispose()
        {
            if (registered)
                RenderPipelineManager.beginCameraRendering -= ResetCamera;
            registered = false;
            ResetCamera(default, null);
            RetireManagedOutputs();
            CoreUtils.Destroy(debugMaterial);
            debugMaterial = null;
        }

    }
}
