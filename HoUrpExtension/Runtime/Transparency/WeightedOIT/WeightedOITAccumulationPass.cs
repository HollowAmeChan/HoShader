using System.Collections.Generic;
using HoUrpExtension.Shadows;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.OIT
{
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

        private sealed class PassData
        {
            public RendererListHandle rendererList;
            public float weight;
            public float alphaClipThreshold;
            public bool canonicalActive;
            public Vector4 queueRange;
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
                    HoOITAccumulationBindings.SetAccumulationGlobals(context.cmd,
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
}
