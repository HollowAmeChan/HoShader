using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.OIT
{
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
                    HoOITAccumulationBindings.ResetGlobals(context.cmd);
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
                    HoOITAccumulationBindings.ResetGlobals(context.cmd);
                });
            }
        }
    }
}
