using System.Collections.Generic;

using HoUrpExtension.GeometryBuffer;
using HoUrpExtension.AttributeComposite;
using HoUrpExtension.Debugging;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.PostProcessing
{
    internal sealed partial class HoPostPass : HoDebugRenderPass
    {
        private static readonly List<ShaderTagId> SubjectMaskShaderTagIds = new List<ShaderTagId>
        {
            new ShaderTagId("UniversalForward"),
            new ShaderTagId("UniversalForwardOnly"),
            new ShaderTagId("SRPDefaultUnlit")
        };

        private List<HoPostRuntimeLayer> runtimeLayers;
        private HoPostInputs inputs;
        private static readonly ProfilingSampler filterSampler = new("Ho Post");
        private HoPostSettings settings;
        private bool preservePackedHdr;
        private Material subjectMaskMaterial;
        private FilteringSettings subjectMaskFilteringSettings;

        private sealed class PassData
        {
            public TextureHandle source;
            public TextureHandle dofRadius;
            public DiscPair discs;
            public TextureHandle subjectMaskTexture;
            public TextureHandle outlineNormalDepthTexture;
            public TextureHandle outlineCoverageTexture;
            public TextureHandle cameraDepthTexture;
            public TextureHandle cameraNormalsTexture;
            public TextureHandle normalDepthTexture;
            public TextureHandle skyTexture;
            public HoPostLayer layer;
            public Material material;
            public int passIndex;
            public float dynamicFocusDistance;
            public bool useMaskTexture;
            public bool intrinsicCoverage;
            public HoAttributeCompositeRenderGraphResources acResources;
            public HoACQueryDescriptor maskQuery;
            public bool useNormalDepth;
            public bool useSkyTexture;
            public bool useSubjectMask;
            public bool useOutlineNormalDepth;
            public bool useOutlineCoverage;
            public bool useCameraDepth;
            public bool useCameraNormals;
            /// <summary>遮罩来源的 texel / 尺寸（xy = texel、zw = 尺寸）：给"按像素扩张 / 羽化"用。</summary>
            public Vector4 maskTexelSize;
        }

        private sealed class SubjectMaskPassData
        {
            public RendererListHandle rendererList;
        }

        private readonly ColorEffects colors = new();
        internal void PruneHistory(Camera camera, List<HoPostRuntimeLayer> activeLayers, HoPostInputs requested)
        {
            colors.Prune(camera, activeLayers);
            if ((requested & HoPostInputs.Motion) == 0 && camera) motionHistory.Remove(camera);
        }

        internal void ReleaseCamera(Camera camera)
        {
            colors.Prune(camera, null);
            if (camera) motionHistory.Remove(camera);
        }

        public void Setup(List<HoPostRuntimeLayer> layers, HoPostInputs inputs,
            HoPostSettings settings, Material subjectMaskMaterial, bool preservePackedHdr = false)
        {
            this.preservePackedHdr = preservePackedHdr;
            runtimeLayers = layers;
            this.inputs = inputs;
            this.settings = settings;
            this.subjectMaskMaterial = subjectMaskMaterial;
            if (subjectMaskMaterial != null) ConfigureSubjectMaskFiltering();
            renderPassEvent = HoPostEvents.Filters;
            requiresIntermediateTexture = true;
            // The stack reads activeColorTexture directly. It never samples _CameraOpaqueTexture.
            var requested = ScriptableRenderPassInput.None;
            if ((inputs & HoPostInputs.CameraDepth) != 0) requested |= ScriptableRenderPassInput.Depth;
            if ((inputs & HoPostInputs.CameraNormals) != 0) requested |= ScriptableRenderPassInput.Normal;
            if ((inputs & HoPostInputs.Motion) != 0) requested |= ScriptableRenderPassInput.Motion;
            ConfigureInput(requested);
        }

        public void Dispose() => colors.Dispose();

        // A handle is only meaningful in the graph that recorded its producer.
        // Resolve names against this stage's *actual* queue. Reject ambiguous keys
        // before recording, including a duplicate scheduled after the consumer.
        sealed class GlowInputs : ContextItem
        {
            internal readonly Dictionary<string, int> producers = new();
            internal readonly Dictionary<string, TextureHandle> images = new();
            public override void Reset() { producers.Clear(); images.Clear(); }
        }

        GlowInputs ResolveGlowInputs(ContextContainer frame)
        {
            GlowInputs state = null;
            foreach (var item in runtimeLayers)
            {
                if (string.IsNullOrEmpty(item.settings.preGlowKey)) continue;
                state = frame.GetOrCreate<GlowInputs>();
                state.Reset();
                break;
            }
            if (state == null) return null;
            foreach (var item in runtimeLayers)
            {
                var layer = item.settings;
                string key = layer.bindingKey;
                if (string.IsNullOrEmpty(key)) continue;
                if (!state.producers.TryAdd(key, layer.effect == HoPostEffect.Glow && !layer.PreviewMask ? 1 : 0))
                    state.producers[key] = 0;
            }
            return state;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resourceData = frameData.Get<UniversalResourceData>();
            if (resourceData.isActiveTargetBackBuffer || !resourceData.activeColorTexture.IsValid()) return;

            var source = resourceData.activeColorTexture;
            var cameraData = frameData.Get<UniversalCameraData>();
            var acResources = (inputs & (HoPostInputs.Coverage | HoPostInputs.FaceProtection)) == 0
                ? null : frameData.GetOrCreate<HoAttributeCompositeRenderGraphResources>();
            var geometry = (inputs & HoPostInputs.Geometry) == 0
                ? null : frameData.GetOrCreate<HoGeometryBufferRenderGraphResources>();
            bool useSubjectMask = subjectMaskMaterial != null;
            TextureHandle subjectMaskTexture = default;
            if (useSubjectMask)
            {
                TextureDesc subjectMaskDesc = renderGraph.GetTextureDesc(source);
                subjectMaskDesc.name = SceneShaderIDs.SubjectMaskTextureName;
                subjectMaskDesc.depthBufferBits = 0;
                subjectMaskDesc.clearBuffer = true;
                subjectMaskDesc.clearColor = Color.clear;
                GraphicsFormat subjectMaskFormat = GetSubjectMaskGraphicsFormat();
                if (subjectMaskFormat != GraphicsFormat.None)
                {
                    subjectMaskDesc.format = subjectMaskFormat;
                }

                subjectMaskTexture = renderGraph.CreateTexture(subjectMaskDesc);
                DrawingSettings subjectMaskDrawingSettings = RenderingUtils.CreateDrawingSettings(
                    SubjectMaskShaderTagIds,
                    frameData.Get<UniversalRenderingData>(),
                    cameraData,
                    frameData.Get<UniversalLightData>(),
                    SortingCriteria.CommonOpaque);
                subjectMaskDrawingSettings.overrideMaterial = subjectMaskMaterial;
                subjectMaskDrawingSettings.overrideMaterialPassIndex = 0;
                RendererListParams subjectMaskRendererListParams = new RendererListParams(
                    frameData.Get<UniversalRenderingData>().cullResults,
                    subjectMaskDrawingSettings,
                    subjectMaskFilteringSettings);

                using (var builder = renderGraph.AddRasterRenderPass<SubjectMaskPassData>(
                    "Ho Post Subject Mask",
                    out SubjectMaskPassData subjectMaskPassData,
                    filterSampler))
                {
                    subjectMaskPassData.rendererList = renderGraph.CreateRendererList(subjectMaskRendererListParams);
                    if (subjectMaskPassData.rendererList.IsValid())
                    {
                        builder.UseRendererList(subjectMaskPassData.rendererList);
                    }
                    builder.SetRenderAttachment(subjectMaskTexture, 0, AccessFlags.WriteAll);
                    if (resourceData.activeDepthTexture.IsValid())
                    {
                        builder.SetRenderAttachmentDepth(resourceData.activeDepthTexture, AccessFlags.Read);
                    }

                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc(static (SubjectMaskPassData data, RasterGraphContext context) =>
                    {
                        context.cmd.ClearRenderTarget(RTClearFlags.Color, Color.clear, 1.0f, 0);
                        if (data.rendererList.IsValid())
                        {
                            context.cmd.DrawRendererList(data.rendererList);
                        }
                    });
                }
            }

            var glowInputs = ResolveGlowInputs(frameData);
            TextureHandle beforeGlow = default;
            int writtenLayerCount = 0;
            bool capturedDebugMask = false;
            foreach (var scheduled in runtimeLayers)
            {
                var runtimeLayer = scheduled.ForGraph(frameData);
                // Preserve adjacency for old materials. An explicit reference never
                // silently falls through to an unrelated adjacent Glow.
                var layer = runtimeLayer.settings;
                TextureHandle lensSource = beforeGlow;
                if (!string.IsNullOrEmpty(layer.preGlowKey))
                    glowInputs.images.TryGetValue(layer.preGlowKey, out lensSource);
                beforeGlow = layer.effect == HoPostEffect.Glow && !layer.PreviewMask ? source : default;
                if (glowInputs != null && beforeGlow.IsValid() && !string.IsNullOrEmpty(layer.bindingKey) &&
                    glowInputs.producers.TryGetValue(layer.bindingKey, out var unique) && unique == 1)
                    glowInputs.images[layer.bindingKey] = beforeGlow;
                bool preview = runtimeLayer.Uses(HoPostInputs.Preview);
                if (preview && capturedDebugMask) continue;
                capturedDebugMask |= preview;

                if (runtimeLayer.settings.effect == HoPostEffect.MotionBlur)
                {
                    source = RecordMotionBlur(renderGraph, frameData, runtimeLayer, resourceData, acResources, source);
                    if (!preview) writtenLayerCount++;
                    continue;
                }

                bool outline = !preview && runtimeLayer.settings.effect == HoPostEffect.RegionOutline;
                if (outline && !CanDrawOutline(runtimeLayer, acResources)) continue;

                TextureHandle destination;
                if (preview) destination = CreateDebugTarget(renderGraph, frameData);
                else
                {
                    TextureDesc desc = renderGraph.GetTextureDesc(source);
                    desc.name = "_HoPostLayer";
                    desc.clearBuffer = false;
                    desc.depthBufferBits = DepthBits.None;
                    desc.msaaSamples = MSAASamples.None;
                    desc.bindTextureMS = false;
                    HoPostTextures.EnsureHdrTextureDesc(ref desc, preservePackedHdr);
                    destination = renderGraph.CreateTexture(desc);
                }
                if (!runtimeLayer.sceneInputs)
                {
                    source = colors.Record(renderGraph, source, destination, runtimeLayer, writtenLayerCount++, frameData, lensSource);
                    continue;
                }

                float focus = ResolveLayerFocusDistance(runtimeLayer.settings, cameraData.camera);
                var radius = RecordDofRadius(renderGraph, source, geometry, runtimeLayer, focus, cameraData);
                var discs = RecordDiscLayers(renderGraph, source, radius, runtimeLayer, focus);
                var sceneTarget = outline ? OutlineTarget(renderGraph, destination, GraphicsFormat.R8_UNorm, "_HoPostContourMask") : destination;
                using (var builder = renderGraph.AddRasterRenderPass<PassData>(
                    "Ho Post Scene Layer",
                    out PassData passData,
                    filterSampler))
                {
                    passData.source = source;
                    passData.subjectMaskTexture = subjectMaskTexture;
                    passData.layer = runtimeLayer.settings;
                    var effect = runtimeLayer.settings.effect;
                    passData.material = runtimeLayer.material;
                    passData.passIndex = HoPostCatalog.IsRTLightingEffect(effect) ? 0 : runtimeLayer.settings.passIndex;
                    passData.dynamicFocusDistance = focus;
                    passData.dofRadius = radius;
                    if (radius.IsValid())
                    {
                        builder.UseTexture(radius, AccessFlags.Read);
                        passData.passIndex = DofFilterPass;
                    }
                    passData.discs = discs;
                    if (discs.Valid)
                    {
                        builder.UseTexture(discs.far, AccessFlags.Read);
                        builder.UseTexture(discs.near, AccessFlags.Read);
                        passData.passIndex = DiscCompose;
                    }
                    passData.acResources = acResources;
                    passData.maskQuery = runtimeLayer.maskQuery;
                    bool coverage = runtimeLayer.Uses(HoPostInputs.Coverage);
                    passData.intrinsicCoverage = coverage && !runtimeLayer.settings.NeedsMask;
                    if (passData.intrinsicCoverage)
                        passData.maskQuery = HoACQueryDescriptor.Resolve(HoACQueryKind.TotalCoverage, null, 0, HoACMaskDomain.Screen);
                    passData.useMaskTexture = coverage && (passData.intrinsicCoverage
                        ? acResources.published && acResources.HasIdentityPool
                        : acResources.DescribeMissingInput(passData.maskQuery) == null);
                    passData.maskTexelSize = Vector4.zero;
                    if (coverage)
                    {
                        TextureHandle queryTexture = passData.maskQuery.NeedsSelection ? acResources.selectionTextures[0] :
                            passData.maskQuery.NeedsGeometry ? acResources.geometryNormalDepthTexture :
                            passData.maskQuery.NeedsOutline ? acResources.outlineNormalDepthTexture : acResources.identityCoverageTexture;
                        passData.maskTexelSize = ResolveMaskTexelSize(renderGraph, queryTexture.IsValid() ? queryTexture : source);
                    }

                    passData.normalDepthTexture = geometry?.normalDepthTexture ?? default;
                    passData.skyTexture = geometry?.skyTexture ?? default;
                    passData.outlineNormalDepthTexture = geometry?.outlineNormalDepthTexture ?? default;
                    passData.outlineCoverageTexture = geometry?.outlineCoverageTexture ?? default;
                    passData.useNormalDepth = runtimeLayer.Uses(HoPostInputs.Geometry) && effect != HoPostEffect.DropShadow
                        && passData.normalDepthTexture.IsValid();
                    passData.useSkyTexture = runtimeLayer.Uses(HoPostInputs.Sky) && passData.skyTexture.IsValid();
                    passData.useSubjectMask = runtimeLayer.Uses(HoPostInputs.Subject) && useSubjectMask;
                    passData.useOutlineNormalDepth = runtimeLayer.Uses(HoPostInputs.OutlineDepth) && passData.outlineNormalDepthTexture.IsValid();
                    passData.useOutlineCoverage = passData.useOutlineNormalDepth && passData.outlineCoverageTexture.IsValid();
                    bool needsCameraDepth = runtimeLayer.Uses(HoPostInputs.CameraDepth) && !passData.useSubjectMask &&
                        (!passData.useNormalDepth || effect == HoPostEffect.DepthFog && cameraData.camera.orthographic);
                    bool needsCameraNormals = runtimeLayer.Uses(HoPostInputs.CameraNormals) && !passData.useNormalDepth;
                    passData.cameraDepthTexture = needsCameraDepth ? resourceData.cameraDepthTexture : TextureHandle.nullHandle;
                    passData.cameraNormalsTexture = needsCameraNormals ? resourceData.cameraNormalsTexture : TextureHandle.nullHandle;
                    passData.useCameraDepth = passData.cameraDepthTexture.IsValid();
                    passData.useCameraNormals = passData.cameraNormalsTexture.IsValid();

                    builder.UseTexture(source, AccessFlags.Read);
                    if (passData.useMaskTexture)
                    {
                        HoAttributeCompositeBindings.ReadQuery(builder, acResources, passData.maskQuery, passData.intrinsicCoverage);
                    }

                    if (passData.useNormalDepth)
                    {
                        builder.UseTexture(passData.normalDepthTexture, AccessFlags.Read);
                    }

                    if (passData.useSkyTexture)
                    {
                        builder.UseTexture(passData.skyTexture, AccessFlags.Read);
                    }

                    if (passData.useSubjectMask)
                    {
                        builder.UseTexture(subjectMaskTexture, AccessFlags.Read);
                    }

                    if (passData.useOutlineNormalDepth)
                    {
                        builder.UseTexture(passData.outlineNormalDepthTexture, AccessFlags.Read);
                    }
                    if (passData.useOutlineCoverage)
                        builder.UseTexture(passData.outlineCoverageTexture, AccessFlags.Read);
                    if (passData.useCameraDepth)
                        builder.UseTexture(passData.cameraDepthTexture, AccessFlags.Read);
                    if (passData.useCameraNormals)
                        builder.UseTexture(passData.cameraNormalsTexture, AccessFlags.Read);

                    builder.SetRenderAttachment(sceneTarget, 0, AccessFlags.WriteAll);
                    builder.AllowGlobalStateModification(true);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                    {
                        if (HoPostCatalog.Get(data.layer.effect).Mask == HoPostMask.Coverage)
                        {
                            ColorEffects.ApplyLayerProperties(data.layer, data.material);
                            ApplyMaskProperties(data.layer, data.material);
                        }
                        else
                            ApplyLayerProperties(data.layer, data.material, data.dynamicFocusDistance);
                        data.material.SetVector(SceneShaderIDs.MaskQueryId, data.maskQuery.ShaderValue);
                        context.cmd.SetGlobalFloat(SceneShaderIDs.MaskValidId, data.useMaskTexture ? 1 : 0);
                        context.cmd.SetGlobalFloat(SceneShaderIDs.CoverageValidId,
                            data.acResources != null && data.acResources.published && data.acResources.HasIdentityPool ? 1 : 0);
                        if (data.useMaskTexture)
                            HoAttributeCompositeBindings.BindQuery(context.cmd, data.acResources, data.maskQuery, data.intrinsicCoverage);
                        context.cmd.SetGlobalVector(SceneShaderIDs.MaskTexelSizeId, data.maskTexelSize);
                        context.cmd.SetGlobalFloat(HoGeometryBufferShaderConstants.ValidId, data.useNormalDepth ? 1.0f : 0.0f);
                        context.cmd.SetGlobalFloat(SceneShaderIDs.OutlineDepthValidId, data.useOutlineNormalDepth ? 1 : 0);
                        context.cmd.SetGlobalFloat(HoGeometryBufferShaderConstants.OutlineCoverageTextureValidId, data.useOutlineCoverage ? 1 : 0);
                        context.cmd.SetGlobalFloat(SceneShaderIDs.CameraDepthValidId, data.useCameraDepth ? 1 : 0);
                        context.cmd.SetGlobalFloat(SceneShaderIDs.CameraNormalsValidId, data.useCameraNormals ? 1 : 0);
                        if (data.useOutlineCoverage)
                            context.cmd.SetGlobalTexture(HoGeometryBufferShaderConstants.OutlineCoverageTextureId, data.outlineCoverageTexture);
                        if (data.useCameraDepth)
                            context.cmd.SetGlobalTexture(SceneShaderIDs.CameraDepthTextureId, data.cameraDepthTexture);
                        if (data.useCameraNormals)
                            context.cmd.SetGlobalTexture(SceneShaderIDs.CameraNormalsTextureId, data.cameraNormalsTexture);
                        context.cmd.SetGlobalFloat(HoGeometryBufferShaderConstants.SkyTextureValidId, 0.0f);
                        context.cmd.SetGlobalFloat(SceneShaderIDs.SubjectMaskValidId, data.useSubjectMask ? 1.0f : 0.0f);
                        if (data.useSubjectMask)
                        {
                            context.cmd.SetGlobalTexture(SceneShaderIDs.SubjectMaskTextureId, data.subjectMaskTexture);
                        }

                        if (data.useNormalDepth)
                        {
                            context.cmd.SetGlobalTexture(HoGeometryBufferShaderConstants.NormalDepthTextureId, data.normalDepthTexture);
                        }

                        if (data.useOutlineNormalDepth)
                        {
                            context.cmd.SetGlobalTexture(HoGeometryBufferShaderConstants.OutlineNormalDepthTextureId, data.outlineNormalDepthTexture);
                        }

                        if ((data.layer.effect is HoPostEffect.EdgeLight or HoPostEffect.PostLighting) && !data.layer.PreviewMask && !data.useNormalDepth)
                            context.cmd.SetGlobalFloat(SceneShaderIDs.MaskValidId, 0);
                        if (data.layer.effect == HoPostEffect.SkyTyndall)
                        {
                            context.cmd.SetGlobalFloat(HoGeometryBufferShaderConstants.SkyTextureValidId, data.useSkyTexture ? 1 : 0);
                            if (data.useSkyTexture)
                                context.cmd.SetGlobalTexture(HoGeometryBufferShaderConstants.SkyTextureId, data.skyTexture);
                        }

                        if (data.dofRadius.IsValid())
                            context.cmd.SetGlobalTexture(DofRadiusId, data.dofRadius);
                        if (data.discs.Valid)
                        {
                            context.cmd.SetGlobalTexture(FarDiscId, data.discs.far);
                            context.cmd.SetGlobalTexture(NearDiscId, data.discs.near);
                        }
                        Blitter.BlitTexture(context.cmd, data.source, new Vector4(1, 1, 0, 0), data.material, data.passIndex);
                    });
                }

                if (outline) RecordRegionOutline(renderGraph, runtimeLayer.material, source, sceneTarget, destination);
                if (!runtimeLayer.settings.PreviewMask) source = destination;
                writtenLayerCount++;
            }

            glowInputs?.Reset();
            resourceData.cameraColor = source;
        }

        private static float ResolveBlurSampleStride(HoPostLayer layer)
        {
            if (layer == null ||
                layer.PreviewMask ||
                layer.passIndex != 0 ||
                layer.materialOverride != null ||
                layer.shaderOverride != null)
            {
                return 1.0f;
            }

            switch (layer.effect)
            {
                case HoPostEffect.SkyTyndall:
                case HoPostEffect.BokehZoomBlur:
                case HoPostEffect.DepthOfField:
                    if (layer.blurResolution == HoBlurResolution.Half) return 2.0f;
                    if (layer.blurResolution == HoBlurResolution.Quarter) return 4.0f;
                    return 1.0f;
                default:
                    return 1.0f;
            }
        }

        private static Vector4 ResolveMaskTexelSize(RenderGraph renderGraph, TextureHandle maskTexture)
        {
            if (!maskTexture.IsValid())
            {
                return Vector4.zero;
            }

            TextureDesc descriptor = renderGraph.GetTextureDesc(maskTexture);
            float width = Mathf.Max(1, descriptor.width);
            float height = Mathf.Max(1, descriptor.height);
            return new Vector4(1.0f / width, 1.0f / height, width, height);
        }

        private void ConfigureSubjectMaskFiltering()
        {
            int minQueue = settings != null ? settings.subjectMinRenderQueue : 0;
            int maxQueue = settings != null ? settings.subjectMaxRenderQueue : (int)RenderQueue.GeometryLast;
            if (maxQueue < minQueue)
            {
                maxQueue = minQueue;
            }

            RenderQueueRange renderQueueRange = new RenderQueueRange
            {
                lowerBound = minQueue,
                upperBound = maxQueue
            };

            int layerMask = settings != null ? settings.subjectLayerMask.value : -1;
            subjectMaskFilteringSettings = new FilteringSettings(renderQueueRange, layerMask);
        }

        private static GraphicsFormat GetSubjectMaskGraphicsFormat()
        {
            const GraphicsFormat preferredFormat = GraphicsFormat.R8_UNorm;
            return SystemInfo.IsFormatSupported(preferredFormat, GraphicsFormatUsage.Render)
                ? preferredFormat
                : GraphicsFormat.None;
        }

        private static void ApplyMaskProperties(HoPostLayer layer, Material material)
        {
            material.SetFloat(SceneShaderIDs.LayerMaskEnabledId, layer.MaskEnabled ? 1.0f : 0.0f);
            material.SetFloat(SceneShaderIDs.LayerMaskInvertId, layer.MaskInversion);
            material.SetFloat(SceneShaderIDs.LayerMaskDebugOutputId, layer.PreviewMask ? 1.0f : 0.0f);
        }

        private static void ApplyLayerProperties(HoPostLayer layer, Material material, float dynamicFocusDistance = -1.0f)
        {
            if (layer.materialOverride != null) material.CopyPropertiesFromMaterial(layer.materialOverride);
            material.SetFloat(SceneShaderIDs.IntensityId, layer.intensity);
            material.SetFloat(SceneShaderIDs.LayerBlendModeId, (float)layer.blendMode);
            material.SetColor(SceneShaderIDs.LayerColorId, layer.color);
            if (layer.effect is HoPostEffect.EdgeLight or HoPostEffect.SkyTyndall)
                material.SetVector(ColorShaderIDs.ExplicitValuesId, layer.explicitValues);
            float blurSampleStride = ResolveBlurSampleStride(layer);
            material.SetFloat(SceneShaderIDs.BlurSampleStrideId, blurSampleStride);
            material.SetFloat(SceneShaderIDs.LayerTextureEnabledId, layer.texture != null ? 1.0f : 0.0f);
            Vector4 parameters0 = layer.parameters0;
            Vector4 parameters1 = layer.parameters1;
            Vector4 parameters2 = layer.parameters2;
            Vector4 parameters3 = layer.parameters3;
            Vector4 parameters4 = layer.parameters4;
            Vector4 parameters5 = layer.parameters5;
            ClampFilterParameters(layer.effect, ref parameters0, ref parameters1, ref parameters2,
                ref parameters3, ref parameters4, ref parameters5);
            if (dynamicFocusDistance > 0.0f)
            {
                parameters0.y = dynamicFocusDistance;
            }

            material.SetVector(SceneShaderIDs.LayerParams0Id, parameters0);
            material.SetVector(SceneShaderIDs.LayerParams1Id, parameters1);
            material.SetVector(SceneShaderIDs.LayerParams2Id, parameters2);
            material.SetVector(SceneShaderIDs.LayerParams3Id, parameters3);
            material.SetVector(SceneShaderIDs.LayerParams4Id, parameters4);
            material.SetVector(SceneShaderIDs.LayerParams5Id, parameters5);
            if (layer.effect is HoPostEffect.DepthFog or HoPostEffect.DepthOfField)
                material.SetVector(ColorShaderIDs.LayerParams6Id, layer.parameters6);
            if (layer.effect == HoPostEffect.DepthOfField)
            {
                material.SetVector(ColorShaderIDs.LayerParams7Id, layer.parameters7);
                material.SetVector(ColorShaderIDs.LayerParams8Id, layer.parameters8);
            }
            ApplyMaskProperties(layer, material);
            material.SetFloat(SceneShaderIDs.SubjectMaskValidId, 0.0f);
            if (layer.texture != null)
            {
                material.SetTexture(SceneShaderIDs.LayerTextureId, layer.texture);
            }
        }

        private static void ClampFilterParameters(
            HoPostEffect effect,
            ref Vector4 parameters0,
            ref Vector4 parameters1,
            ref Vector4 parameters2,
            ref Vector4 parameters3,
            ref Vector4 parameters4,
            ref Vector4 parameters5)
        {
            switch (effect)
            {
                case HoPostEffect.SkyTyndall:
                    parameters1.w = Mathf.Clamp(Mathf.Round(parameters1.w), 0, 2);
                    parameters5.x = Mathf.Clamp(parameters5.x, 0.001f, 0.1f);
                    parameters5.y = Mathf.Clamp(parameters5.y, 0, 1.5f);
                    break;
                case HoPostEffect.BokehZoomBlur:
                    parameters0.x = Mathf.Clamp(Mathf.Round(parameters0.x), 0, 1);
                    parameters0.z = Mathf.Clamp(parameters0.z, 1, 180);
                    parameters0.w = Mathf.Clamp(parameters0.w, 1, 32);
                    parameters1.x = Mathf.Clamp(parameters1.x, 0, 0.65f);
                    parameters2.w = Mathf.Clamp(Mathf.Round(parameters2.w), 0, 2);
                    parameters3.x = Mathf.Clamp(parameters3.x, 0, 8);
                    parameters3.y = Mathf.Clamp(parameters3.y, 0, 2);
                    parameters3.z = Mathf.Clamp(parameters3.z, 0, 2);
                    parameters4.w = Mathf.Clamp(parameters4.w, 0, 0.5f);
                    break;
                case HoPostEffect.DepthOfField:
                    parameters0.x = Mathf.Clamp(Mathf.Round(parameters0.x), 0, 2);
                    parameters0.z = Mathf.Clamp(parameters0.z, 1, 180);
                    parameters0.w = Mathf.Clamp(parameters0.w, 1, 24);
                    parameters1.z = Mathf.Clamp(parameters1.z, 0, 48);
                    parameters1.w = parameters1.w > 0.5f ? 1 : 0;
                    parameters3.x = Mathf.Clamp(parameters3.x, 0, 8);
                    parameters3.y = Mathf.Clamp(parameters3.y, 0, 2);
                    parameters3.z = Mathf.Clamp(parameters3.z, 0, 2);
                    parameters4.x = parameters4.x > 0.5f ? 1 : 0;
                    parameters5.w = parameters5.w > 0.5f ? 1 : 0;
                    break;
            }
        }

        private static float ResolveLayerFocusDistance(HoPostLayer layer, Camera camera)
        {
            return layer != null && layer.effect == HoPostEffect.BokehZoomBlur
                ? ResolveBokehZoomFocusDistance(layer, camera)
                : ResolveDepthOfFieldFocusDistance(layer, camera);
        }

        // Keep this effect's configuration independent until the planned common lens input exists.
        private static float ResolveBokehZoomFocusDistance(HoPostLayer layer, Camera camera)
        {
            if (layer == null || camera == null || Mathf.RoundToInt(layer.parameters0.x) != 1)
                return -1.0f;
            Transform target = layer.bokehZoomFocusTarget;
            if (target == null && !string.IsNullOrEmpty(layer.bokehZoomFocusTargetPath))
            {
                GameObject found = GameObject.Find(layer.bokehZoomFocusTargetPath);
                if (found != null) target = found.transform;
            }
            if (target == null) return -1.0f; // Keep this layer's own fallback distance.
            Renderer renderer = target.GetComponentInChildren<Renderer>();
            Vector3 position = renderer != null ? renderer.bounds.center : target.position;
            return Mathf.Max(0.001f, Vector3.Dot(position - camera.transform.position, camera.transform.forward)
                + layer.bokehZoomFocusOffset);
        }

        private static float ResolveDepthOfFieldFocusDistance(HoPostLayer layer, Camera camera)
        {
            if (layer == null ||
                layer.effect != HoPostEffect.DepthOfField ||
                camera == null ||
                Mathf.RoundToInt(layer.parameters0.x) != 2)
            {
                return -1.0f;
            }

            Transform target = ResolveDepthOfFieldFocusTarget(layer);
            if (target == null)
            {
                return -1.0f;
            }

            Transform cameraTransform = camera.transform;
            Vector3 targetPosition = ResolveDepthOfFieldFocusTargetPosition(target);
            float distance = Vector3.Dot(targetPosition - cameraTransform.position, cameraTransform.forward);
            return Mathf.Max(0.001f, distance + layer.depthOfFieldFocusOffset);
        }

        private static Transform ResolveDepthOfFieldFocusTarget(HoPostLayer layer)
        {
            if (layer.depthOfFieldFocusTarget != null)
            {
                return layer.depthOfFieldFocusTarget;
            }

            if (string.IsNullOrEmpty(layer.depthOfFieldFocusTargetPath))
            {
                return null;
            }

            GameObject target = GameObject.Find(layer.depthOfFieldFocusTargetPath);
            return target != null ? target.transform : null;
        }

        private static Vector3 ResolveDepthOfFieldFocusTargetPosition(Transform target)
        {
            Renderer renderer = target.GetComponentInChildren<Renderer>();
            return renderer != null ? renderer.bounds.center : target.position;
        }
    }
}
