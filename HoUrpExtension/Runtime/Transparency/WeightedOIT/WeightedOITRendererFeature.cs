using System.Collections.Generic;

using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using HoUrpExtension.Debugging;
using HoUrpExtension.Shadows;

namespace HoUrpExtension.OIT
{
    [DisallowMultipleRendererFeature(HoVolumeNames.WeightedOIT, volumeControlsActivation = true)]
    [Tooltip("使用 Volume 启用加权透明合成。")]
    public sealed class WeightedOITRendererFeature : ScriptableRendererFeature
    {

        [SerializeField]
        private WeightedOITSettings settings = new WeightedOITSettings();

        private WeightedOITClearPass clearPass;
        private WeightedOITAccumulationPass accumulationPass;
        private WeightedOITCompositePass compositePass;
        private Material compositeMaterial;
        private bool registeredCameraReset;

        public WeightedOITSettings Settings => settings;

        public override void Create()
        {
            RegisterCameraReset();
            clearPass = new WeightedOITClearPass();
            accumulationPass = new WeightedOITAccumulationPass();
            // The graph composite reads the current color and swaps in its result.
            // This requires a camera color texture even on otherwise direct-to-target cameras.
            compositePass = new WeightedOITCompositePass { requiresIntermediateTexture = true };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!ShouldRender(in renderingData))
            {
                return;
            }

            EnsureMaterial();
            if (compositeMaterial == null)
            {
                return;
            }

            clearPass.Setup(settings);
            accumulationPass.Setup(settings);
            compositePass.Setup(settings, compositeMaterial);

            renderer.EnqueuePass(clearPass);
            renderer.EnqueuePass(accumulationPass);
            renderer.EnqueuePass(compositePass);
        }

        protected override void Dispose(bool disposing)
        {
            UnregisterCameraReset();
            WeightedOITShaderConstants.ResetGlobals();
            CoreUtils.Destroy(compositeMaterial);
            clearPass = null;
            accumulationPass = null;
            compositePass = null;
            compositeMaterial = null;
        }

        private void RegisterCameraReset()
        {
            if (registeredCameraReset)
            {
                return;
            }

            RenderPipelineManager.beginCameraRendering += ResetOITState;
            registeredCameraReset = true;
        }

        private void UnregisterCameraReset()
        {
            if (!registeredCameraReset)
            {
                return;
            }

            RenderPipelineManager.beginCameraRendering -= ResetOITState;
            registeredCameraReset = false;
        }

        private static void ResetOITState(ScriptableRenderContext context, Camera camera)
        {
            WeightedOITShaderConstants.ResetGlobals();
        }

        private bool ShouldRender(in RenderingData renderingData)
        {
            var volume = VolumeManager.instance.stack?.GetComponent<HoWeightedOITVolume>();
            if (settings == null || !HoVolumeActivation.IsEnabled(volume, volume?.enable))
            {
                return false;
            }

            CameraType cameraType = renderingData.cameraData.cameraType;
            return cameraType == CameraType.Game || cameraType == CameraType.SceneView;
        }

        private void EnsureMaterial()
        {
            if (compositeMaterial != null)
            {
                return;
            }

            Shader shader = settings.compositeShader != null
                ? settings.compositeShader
                : Shader.Find(WeightedOITShaderConstants.CompositeShaderName);

            if (shader == null)
            {
                Debug.LogWarning($"Ho-WeightedOIT could not find composite shader '{WeightedOITShaderConstants.CompositeShaderName}'.");
                return;
            }

            compositeMaterial = CoreUtils.CreateEngineMaterial(shader);
        }
    }

    internal sealed class WeightedOITClearPass : ScriptableRenderPass
    {
        private WeightedOITSettings settings;

        public void Setup(WeightedOITSettings settings)
        {
            this.settings = settings;
            renderPassEvent = settings.accumulationPassEvent;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {

            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            WeightedOITRenderGraphResources oitResources = frameData.GetOrCreate<WeightedOITRenderGraphResources>();

            TextureDesc accumulationDesc = WeightedOITRenderGraphResources.CreateDescriptor(
                cameraData.cameraTargetDescriptor,
                settings,
                GraphicsFormat.R16G16B16A16_SFloat,
                WeightedOITShaderConstants.AccumulationTextureName,
                Color.clear);
            TextureDesc revealageDesc = WeightedOITRenderGraphResources.CreateDescriptor(
                cameraData.cameraTargetDescriptor,
                settings,
                GraphicsFormat.R8_UNorm,
                WeightedOITShaderConstants.RevealageTextureName,
                Color.white);

            TextureHandle accumulation = renderGraph.CreateTexture(accumulationDesc);
            TextureHandle revealage = renderGraph.CreateTexture(revealageDesc);
            oitResources.accumulationTexture = accumulation;
            oitResources.revealageTexture = revealage;
        }
    }

    internal sealed class WeightedOITAccumulationPass : ScriptableRenderPass
    {
        private static readonly ProfilingSampler ProfilingSampler = new("Ho-WeightedOIT Accumulation");
        private static readonly List<ShaderTagId> ShaderTagIds = new List<ShaderTagId>
        {
            WeightedOITShaderConstants.ShaderTagId
        };
        private WeightedOITSettings settings;
        private FilteringSettings filteringSettings;
        private RenderStateBlock renderStateBlock;

        private sealed class PassData
        {
            public RendererListHandle rendererList;
            public float weight;
            public float alphaClipThreshold;
            public bool canonicalActive;
            public Vector4 queueRange;
        }

        public WeightedOITAccumulationPass()
        {
            renderStateBlock = new RenderStateBlock(RenderStateMask.Nothing);
        }

        public void Setup(WeightedOITSettings settings)
        {
            this.settings = settings;
            RenderQueueRange renderQueueRange = new RenderQueueRange
            {
                lowerBound = settings.minRenderQueue,
                upperBound = settings.maxRenderQueue
            };
            filteringSettings = new FilteringSettings(renderQueueRange, settings.layerMask);
            renderPassEvent = settings.accumulationPassEvent;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {

            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            UniversalRenderingData renderingData = frameData.Get<UniversalRenderingData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            UniversalLightData lightData = frameData.Get<UniversalLightData>();
            WeightedOITRenderGraphResources oitResources = frameData.GetOrCreate<WeightedOITRenderGraphResources>();

            TextureHandle accumulation = oitResources.accumulationTexture;
            TextureHandle revealage = oitResources.revealageTexture;
            if (!accumulation.IsValid() || !revealage.IsValid())
            {
                return;
            }

            DrawingSettings drawingSettings = RenderingUtils.CreateDrawingSettings(
                ShaderTagIds,
                renderingData,
                cameraData,
                lightData,
                SortingCriteria.CommonTransparent);

            RendererListParams rendererListParams = new RendererListParams(
                renderingData.cullResults,
                drawingSettings,
                filteringSettings);
            RendererListHandle renderers = renderGraph.CreateRendererList(rendererListParams);
            if (!renderers.IsValid())
            {
                return;
            }

            TextureHandle depthTarget = resourceData.activeDepthTexture;
            bool hasDepthTarget = CanUseDepthTarget(renderGraph, accumulation, depthTarget, settings);
            bool canonicalActive = false;
            if (hasDepthTarget)
            {
                TextureDesc color = accumulation.GetDescriptor(renderGraph);
                TextureDesc depth = depthTarget.GetDescriptor(renderGraph);
                canonicalActive = CanActivateCanonical(cameraData.camera)
                    && !resourceData.isActiveTargetBackBuffer
                    && resourceData.activeColorTexture.IsValid()
                    && depth.depthBufferBits != DepthBits.None
                    && color.dimension == depth.dimension
                    && color.useDynamicScale == depth.useDynamicScale
                    && color.useDynamicScaleExplicit == depth.useDynamicScaleExplicit;
            }

            Vector4 queueRange = GetQueueRange();
            var shadowInputs = canonicalActive && frameData.Contains<HoWeightedOitShadowData>()
                ? frameData.Get<HoWeightedOitShadowData>().Record(renderGraph, frameData, filteringSettings,
                    settings.weight, settings.alphaClipThreshold, queueRange)
                : default;

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Ho-WeightedOIT Accumulation", out var passData, ProfilingSampler))
            {
                passData.rendererList = renderers;
                passData.weight = settings.weight;
                passData.alphaClipThreshold = settings.alphaClipThreshold;
                passData.queueRange = queueRange;
                passData.canonicalActive = canonicalActive;

                builder.UseRendererList(passData.rendererList);
                shadowInputs.DeclareReads(builder);

                builder.SetRenderAttachment(accumulation, 0, AccessFlags.ReadWrite);
                builder.SetRenderAttachment(revealage, 1, AccessFlags.ReadWrite);
                if (hasDepthTarget)
                {
                    builder.SetRenderAttachmentDepth(depthTarget, AccessFlags.Read);
                }

                builder.SetGlobalTextureAfterPass(accumulation, WeightedOITShaderConstants.AccumulationTextureId);
                builder.SetGlobalTextureAfterPass(revealage, WeightedOITShaderConstants.RevealageTextureId);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                {
                    WeightedOITShaderConstants.SetAccumulationGlobals(context.cmd,
                        data.canonicalActive, data.weight, data.alphaClipThreshold, data.queueRange);
                    context.cmd.DrawRendererList(data.rendererList);
                });
            }
            shadowInputs.Clear(renderGraph);
        }

        private bool CanActivateCanonical(Camera camera)
        {
            // The normal transparent pass must see the same camera's active flag.
            // A late accumulation or an early composite would submit both paths.
            return camera != null
                && (filteringSettings.layerMask & camera.cullingMask) == camera.cullingMask
                && settings.renderScale == WeightedOITRenderScale.Full
                && renderPassEvent >= RenderPassEvent.AfterRenderingOpaques
                && renderPassEvent <= RenderPassEvent.BeforeRenderingTransparents
                && settings.compositePassEvent > RenderPassEvent.BeforeRenderingTransparents;
        }

        private Vector4 GetQueueRange()
        {
            RenderQueueRange range = filteringSettings.renderQueueRange;
            return new Vector4(range.lowerBound, range.upperBound, 0.0f, 0.0f);
        }

        private static bool CanUseDepthTarget(RenderGraph renderGraph, TextureHandle colorTarget, TextureHandle depthTarget, WeightedOITSettings settings)
        {
            if (settings.renderScale != WeightedOITRenderScale.Full || !colorTarget.IsValid() || !depthTarget.IsValid())
            {
                return false;
            }

            TextureDesc colorDesc = colorTarget.GetDescriptor(renderGraph);
            TextureDesc depthDesc = depthTarget.GetDescriptor(renderGraph);
            return colorDesc.width == depthDesc.width &&
                   colorDesc.height == depthDesc.height &&
                   colorDesc.slices == depthDesc.slices &&
                   colorDesc.msaaSamples == depthDesc.msaaSamples;
        }
    }

    internal sealed class WeightedOITCompositePass : ScriptableRenderPass
    {
        private static readonly ProfilingSampler ProfilingSampler = new("Ho-WeightedOIT Composite");
        private Material compositeMaterial;

        private sealed class PassData
        {
            public TextureHandle source;
            public TextureHandle accumulationTexture;
            public TextureHandle revealageTexture;
            public Material compositeMaterial;
        }

        private sealed class ResetPassData
        {
        }

        public void Setup(
            WeightedOITSettings settings,
            Material compositeMaterial)
        {
            this.compositeMaterial = compositeMaterial;
            renderPassEvent = settings.compositePassEvent;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (compositeMaterial == null)
            {
                AddResetPass(renderGraph);
                return;
            }

            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            WeightedOITRenderGraphResources oitResources = frameData.GetOrCreate<WeightedOITRenderGraphResources>();
            TextureHandle source = resourceData.activeColorTexture;
            TextureHandle accumulation = oitResources.accumulationTexture;
            TextureHandle revealage = oitResources.revealageTexture;
            if (!source.IsValid() || !accumulation.IsValid() || !revealage.IsValid())
            {
                AddResetPass(renderGraph);
                return;
            }

            TextureDesc destinationDesc = renderGraph.GetTextureDesc(source);
            destinationDesc.name = "_HoExtOITCompositeColor";
            destinationDesc.clearBuffer = false;
            destinationDesc.depthBufferBits = 0;
            TextureHandle destination = renderGraph.CreateTexture(destinationDesc);

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Ho-WeightedOIT Composite", out var passData, ProfilingSampler))
            {
                passData.source = source;
                passData.accumulationTexture = accumulation;
                passData.revealageTexture = revealage;
                passData.compositeMaterial = compositeMaterial;

                builder.UseTexture(source, AccessFlags.Read);
                builder.UseTexture(accumulation, AccessFlags.Read);
                builder.UseTexture(revealage, AccessFlags.Read);
                builder.SetRenderAttachment(destination, 0, AccessFlags.WriteAll);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalTexture(WeightedOITShaderConstants.AccumulationTextureId, data.accumulationTexture);
                    context.cmd.SetGlobalTexture(WeightedOITShaderConstants.RevealageTextureId, data.revealageTexture);
                    Blitter.BlitTexture(context.cmd, data.source, new Vector4(1, 1, 0, 0), data.compositeMaterial, 0);
                    WeightedOITShaderConstants.ResetGlobals(context.cmd);
                });
            }

            resourceData.cameraColor = destination;
        }

        private static void AddResetPass(RenderGraph renderGraph)
        {
            using (var builder = renderGraph.AddRasterRenderPass<ResetPassData>("Ho-WeightedOIT Reset", out _, ProfilingSampler))
            {
                builder.AllowGlobalStateModification(true);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (ResetPassData data, RasterGraphContext context) =>
                {
                    WeightedOITShaderConstants.ResetGlobals(context.cmd);
                });
            }
        }
    }

    internal sealed class WeightedOITRenderGraphResources : ContextItem
    {
        public TextureHandle accumulationTexture = TextureHandle.nullHandle;
        public TextureHandle revealageTexture = TextureHandle.nullHandle;

        public override void Reset()
        {
            accumulationTexture = TextureHandle.nullHandle;
            revealageTexture = TextureHandle.nullHandle;
        }

        public static TextureDesc CreateDescriptor(
            RenderTextureDescriptor cameraTextureDescriptor,
            WeightedOITSettings settings,
            GraphicsFormat format,
            string name,
            Color clearColor)
        {
            int divisor = Mathf.Max(1, (int)settings.renderScale);
            TextureDesc descriptor = new TextureDesc(
                Mathf.Max(1, cameraTextureDescriptor.width / divisor),
                Mathf.Max(1, cameraTextureDescriptor.height / divisor));
            descriptor.name = name;
            descriptor.format = format;
            descriptor.dimension = cameraTextureDescriptor.dimension;
            descriptor.slices = cameraTextureDescriptor.volumeDepth;
            descriptor.depthBufferBits = 0;
            // Intentional, do not "unify" this with the single sample buffers the
            // screen space features use: at full resolution these targets are the
            // camera's own multi-sample attachments and must carry the same sample
            // count as the camera colour. The reduced-resolution branch cannot, so
            // it opts out. See Documentation~/架构边界/MSAA.md.
            descriptor.msaaSamples = divisor == 1
                ? (MSAASamples)cameraTextureDescriptor.msaaSamples
                : MSAASamples.None;
            descriptor.clearBuffer = true;
            descriptor.clearColor = clearColor;
            descriptor.filterMode = FilterMode.Bilinear;
            descriptor.wrapMode = TextureWrapMode.Clamp;
            descriptor.bindTextureMS = cameraTextureDescriptor.bindMS && divisor == 1;
            descriptor.useDynamicScale = cameraTextureDescriptor.useDynamicScale;
            descriptor.useDynamicScaleExplicit = cameraTextureDescriptor.useDynamicScaleExplicit;
            descriptor.vrUsage = cameraTextureDescriptor.vrUsage;
            return descriptor;
        }
    }

}
