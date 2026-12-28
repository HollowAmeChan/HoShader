using System.Collections.Generic;
using HoUrpExtension.AttributeComposite;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.PostProcessing
{
    [DisallowMultipleRendererFeature(HoVolumeNames.Post, volumeControlsActivation = true)]
    [Tooltip("光追混合和可选的雾在透明物前执行，各阶段按 Volume 图层顺序执行。")]
    [ExecuteAlways]
    public sealed class HoPostRendererFeature : ScriptableRendererFeature, IHoPostProcessingProvider
    {
        [SerializeField]
        private HoPostSettings settings = new HoPostSettings();

        private readonly List<HoPostRuntimeLayer> runtimeLayers = new List<HoPostRuntimeLayer>();
        private readonly List<HoLightingMix> lighting = new();
        private readonly HoPostGradientRampCache ramps = new();
        private Material subjectMaskMaterial;
        private Shader subjectMaskShader;
        private bool warnedMissingSubjectMaskShader;
        private HoPostPass pass;
        private HoPostPass fogPass;
        private readonly List<HoPostRuntimeLayer> opaqueFog = new();
        private HoPostInputs fogInputs;
        [SerializeField]
        private Shader rtLightingShader;
        private Material rtLightingMaterial;
        private Shader cachedRTLightingShader;
        private HoLightingPass rtLightingPass;
        private HoPostReleasePass semanticBufferReleasePass;

        public HoPostSettings Settings => settings;

        private readonly HoPostMaterials materials = new();
        private readonly HashSet<string> semanticNames = new();
        private readonly List<HoACQueryDescriptor> queries = new();
        private HoPostInputs inputs;

        public bool ReplacesBuiltinPostProcessing(Camera camera)
        {
            if (!isActive || camera == null || settings == null ||
                (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView))
                return false;
            var volume = GetVolumeComponent();
            return HoVolumeActivation.IsEnabled(volume, volume?.ReplaceBuiltinPostProcessing);
        }

        public override void Create()
        {
            HoAttributeCompositeConsumerRegistry.EnsureInitialized();
            pass ??= new HoPostPass();
            fogPass ??= new HoPostPass();
            rtLightingPass ??= new HoLightingPass();
            semanticBufferReleasePass ??= new HoPostReleasePass();
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var camera = renderingData.cameraData.camera;
            CameraOutput.HoCameraOptics.EnqueueCurrent(renderer, renderingData.cameraData);
            var volume = GetVolumeComponent();
            ramps.PruneUnusedLayers(Time.frameCount);
            var playback = HoPostPlayback.Resolve(camera, volume);
            if (!ShouldRender(in renderingData, volume, playback))
            {
                HoAttributeCompositeConsumerRegistry.Remove(this, camera);
                if (camera.cameraType == CameraType.Game && (volume == null || !volume.IsActive())) materials.Trim(0);
                pass?.ReleaseCamera(camera);
                runtimeLayers.Clear();
                opaqueFog.Clear();
                lighting.Clear();
                return;
            }

            BuildRuntimeLayers(volume, camera, playback, renderingData.cameraData.cameraTargetDescriptor.msaaSamples <= 1);
            if (lighting.Count > 0)
            {
                EnsureRTLightingMaterial();
                if (rtLightingMaterial != null)
                {
                    rtLightingPass.Setup(rtLightingMaterial, lighting);
                    renderer.EnqueuePass(rtLightingPass);
                }
            }

            pass.PruneHistory(camera, runtimeLayers, inputs);
            bool preservePackedHdr = HoVolumeActivation.IsEnabled(volume, volume.PreservePackedHdr);
            if (opaqueFog.Count > 0)
            {
                fogPass.Setup(opaqueFog, fogInputs, settings, null, preservePackedHdr);
                fogPass.renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
                renderer.EnqueuePass(fogPass);
            }
            if (runtimeLayers.Count > 0)
            {
                Material subject = (inputs & HoPostInputs.Subject) != 0 ? EnsureSubjectMaskMaterial() : null;
                pass.Setup(runtimeLayers, inputs, settings, subject, preservePackedHdr);
                if ((inputs & HoPostInputs.Preview) != 0) pass.Enqueue(renderer, camera);
                else renderer.EnqueuePass(pass);
            }
            if (((inputs | fogInputs) & HoPostInputs.Scene) != 0) renderer.EnqueuePass(semanticBufferReleasePass);
        }

        protected override void Dispose(bool disposing)
        {
            HoAttributeCompositeConsumerRegistry.Remove(this);
            fogPass?.Dispose();
            fogPass = null;
            pass?.Dispose();
            pass = null;
            ramps.Dispose();
            rtLightingPass = null;
            semanticBufferReleasePass = null;
            materials.Dispose();
            CoreUtils.Destroy(subjectMaskMaterial);
            subjectMaskMaterial = null;
            subjectMaskShader = null;
            CoreUtils.Destroy(rtLightingMaterial);
            rtLightingMaterial = null;
            cachedRTLightingShader = null;
            runtimeLayers.Clear();
            opaqueFog.Clear();
            lighting.Clear();
        }

        private bool ShouldRender(in RenderingData renderingData, HoPostVolume volume, HoPostPlayback playback)
        {
            if (!isActive || settings == null || !HoVolumeActivation.IsEnabled(volume, volume?.Enable)) return false;
            // A checked layer can start at zero. Only the explicit camera binding may raise its intensity.
            if (playback == null && !volume.IsActive()) return false;
            var type = renderingData.cameraData.cameraType;
            return type == CameraType.Game || type == CameraType.SceneView && volume.ShowInSceneView.value;
        }

        private void BuildRuntimeLayers(HoPostVolume volume, Camera camera, HoPostPlayback playback, bool singleSample)
        {
            runtimeLayers.Clear();
            opaqueFog.Clear();
            lighting.Clear();
            queries.Clear();
            semanticNames.Clear();
            inputs = fogInputs = HoPostInputs.None;
            var samples = playback?.IndexLayers();
            var clock = playback?.Clock ?? default;
            int materialSlots = 0;
            foreach (var layer in volume.layers.value)
            {
                if (layer == null || !layer.CanRender || !HoPostCatalog.TryGet(layer.effect, out var definition)) continue;
                HoPostSample sample = samples?.ForLayer(layer) ?? default;
                if (!(sample.Intensity(layer) > 0))
                {
                    // Pulsing one effect should not rebuild every following material.
                    // Reserve its position without requesting a texture or creating a material.
                    if (sample.ControlsIntensity) materialSlots++;
                    continue;
                }
                if (definition.Stage == HoPostStage.BeforeTransparents && HoLightingMix.TryCreate(layer, out var mix))
                {
                    lighting.Add(mix);
                }
                else
                {
                    HoPostInputs? motion = null;
                    if (layer.effect == HoPostEffect.MotionBlur)
                    {
                        if (camera.cameraType != CameraType.Game) continue;
                        motion = HoPostMotion.Inputs(layer, sample);
                        if (motion == HoPostInputs.None)
                        {
                            if (sample.Bound) materialSlots++;
                            continue;
                        }
                    }
                    Material material = materials.Resolve(layer, definition, settings, materialSlots);
                    if (material == null) continue;
                    materialSlots++;
                    var item = new HoPostRuntimeLayer(layer, material,
                        layer.effect == HoPostEffect.GradientMap ? ramps.GetRamp(layer) : null, sample, clock, motion);
                    // Early fog consumes opaque depth. Keep masks on the complete coverage buffer,
                    // and never replace an MSAA color target before its depth attachment is resolved.
                    if (layer.fogBeforeTransparents && singleSample && !layer.NeedsMask &&
                        layer.effect is HoPostEffect.DepthFog or HoPostEffect.SphereFog)
                    {
                        opaqueFog.Add(item);
                        fogInputs |= item.inputs;
                    }
                    else
                    {
                        runtimeLayers.Add(item);
                        inputs |= item.inputs;
                    }
                }

                if (layer.NeedsMask)
                {
                    queries.Add(layer.ResolveMaskQuery());
                    if (layer.maskSource == HoACQueryKind.Semantic)
                        semanticNames.Add(layer.maskSemanticName ?? string.Empty);
                }
                else if ((definition.Inputs & HoPostInputs.Coverage) != 0)
                    queries.Add(HoACQueryDescriptor.Resolve(HoACQueryKind.TotalCoverage, null, 0, HoACMaskDomain.Screen));
            }

            HoACDemandResources resources = HoACDemandResources.None;
            if ((inputs & HoPostInputs.Outline) != 0) resources |= HoACDemandResources.Outline;
            if (((inputs | fogInputs) & HoPostInputs.Geometry) != 0) resources |= HoACDemandResources.Geometry;
            if ((inputs & HoPostInputs.FaceProtection) != 0) resources |= HoACDemandResources.Identity;
            materials.Trim(materialSlots);
            if (resources != HoACDemandResources.None || queries.Count > 0)
                HoAttributeCompositeConsumerRegistry.DeclareForCamera(camera, this, "Ho Post", queries, semanticNames, resources);
            else HoAttributeCompositeConsumerRegistry.Remove(this, camera);
        }

        private static HoPostVolume GetVolumeComponent()
        {
            VolumeStack stack = VolumeManager.instance != null ? VolumeManager.instance.stack : null;
            return stack != null ? stack.GetComponent<HoPostVolume>() : null;
        }

        private Material EnsureSubjectMaskMaterial()
        {
            Shader shader = settings.subjectMaskShader != null
                ? settings.subjectMaskShader
                : Shader.Find(SceneShaderIDs.SubjectMaskShaderName);

            if (subjectMaskMaterial != null && subjectMaskShader == shader)
            {
                return subjectMaskMaterial;
            }

            if (shader == null)
            {
                if (!warnedMissingSubjectMaskShader)
                {
                    warnedMissingSubjectMaskShader = true;
                    Debug.LogWarning($"SceneLayer Drop Shadow was skipped because shader '{SceneShaderIDs.SubjectMaskShaderName}' could not be found.");
                }

                return null;
            }

            CoreUtils.Destroy(subjectMaskMaterial);
            subjectMaskShader = shader;
            subjectMaskMaterial = CoreUtils.CreateEngineMaterial(shader);
            return subjectMaskMaterial;
        }

        private void EnsureRTLightingMaterial()
        {
            Shader shader = rtLightingShader != null
                ? rtLightingShader
                : Shader.Find(SceneShaderIDs.RTLightingShaderName);

            if (rtLightingMaterial != null && cachedRTLightingShader == shader)
            {
                return;
            }

            CoreUtils.Destroy(rtLightingMaterial);
            rtLightingMaterial = null;
            cachedRTLightingShader = shader;
            if (shader != null)
            {
                rtLightingMaterial = CoreUtils.CreateEngineMaterial(shader);
            }
        }
    }
}
