using System.Collections.Generic;
using HoUrpExtension.AttributeComposite;
using HoUrpExtension.RT;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.PostProcessing
{
    /// <summary>
    /// Owns the camera-color consumption of RTDI/RTGI products. It is
    /// intentionally separate from both producers and from the late visual
    /// SceneLayer layer stack.
    /// </summary>
    internal sealed class HoLightingPass : ScriptableRenderPass
    {
        private static readonly int DirectDiffuseId = Shader.PropertyToID("_HoSPRTDirectDiffuse");
        private static readonly int DirectSpecularId = Shader.PropertyToID("_HoSPRTDirectSpecular");
        private static readonly int IndirectDiffuseId = Shader.PropertyToID("_HoSPRTIndirectDiffuse");
        private static readonly int BlendId = Shader.PropertyToID("_HoSPRTBlend");
        private static readonly int ComponentsId = Shader.PropertyToID("_HoSPRTComponents");
        private static readonly int TintId = Shader.PropertyToID("_HoSPRTTint");
        private static readonly int DepthRangeId = Shader.PropertyToID("_HoSPRTDepthRange");
        private static readonly int MaskQueryId = Shader.PropertyToID("_HoSPRTMaskQuery");
        private static readonly int CameraDepthId = Shader.PropertyToID("_CameraDepthTexture");

        private Material material;
        private List<HoLightingMix> layers;
        private static readonly ProfilingSampler Sampler = new("Ho Post RT lighting");

        private sealed class PassData
        {
            internal Material material;
            internal TextureHandle source;
            internal TextureHandle directDiffuse;
            internal TextureHandle directSpecular;
            internal TextureHandle indirectDiffuse;
            internal TextureHandle cameraDepth;
            internal HoRTPrimarySurfaceInputs primary;
            internal HoAttributeCompositeRenderGraphResources masks;
            internal HoLightingMix layer;
        }

        internal HoLightingPass()
        {
            renderPassEvent = HoPostEvents.RTLightingComposite;
            ConfigureInput(ScriptableRenderPassInput.Depth);
            requiresIntermediateTexture = true;
        }

        internal void Setup(Material material, List<HoLightingMix> layers)
        {
            this.material = material;
            this.layers = layers;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            if (resourceData.isActiveTargetBackBuffer ||
                !resourceData.activeColorTexture.IsValid() ||
                !resourceData.cameraDepthTexture.IsValid() ||
                material == null)
            {
                return;
            }

            HoLightingProducts products =
                frameData.GetOrCreate<HoLightingProducts>();
            if (!products.HasAnyProduct)
            {
                return;
            }

            foreach (var layer in layers)
            {
                if (layer.indirect ? !products.indirectEnabled : !products.directEnabled) continue;
                RecordLayer(renderGraph, frameData, resourceData, products, layer);
            }
        }

        private void RecordLayer(RenderGraph renderGraph, ContextContainer frameData,
            UniversalResourceData resourceData, HoLightingProducts products,
            HoLightingMix layer)
        {
            // Do not let a missing input turn an inverted exclusion into full-screen lighting.
            HoAttributeCompositeRenderGraphResources masks = null;
            if (layer.useMask)
            {
                masks = frameData.GetOrCreate<HoAttributeCompositeRenderGraphResources>();
                if (masks.DescribeMissingInput(layer.maskQuery) != null) return;
            }

            TextureHandle source = resourceData.activeColorTexture;
            TextureDesc descriptor = renderGraph.GetTextureDesc(source);
            descriptor.name = "_HoPostRTLightingColor";
            descriptor.depthBufferBits = 0;
            descriptor.clearBuffer = false;
            TextureHandle destination = renderGraph.CreateTexture(descriptor);

            using (IRasterRenderGraphBuilder builder =
                renderGraph.AddRasterRenderPass<PassData>(
                    "Ho Post RT lighting",
                    out PassData data,
                    Sampler))
            {
                data.material = material;
                data.source = source;
                data.directDiffuse = products.directEnabled
                    ? products.directDiffuse
                    : renderGraph.defaultResources.blackTexture;
                data.directSpecular = products.directEnabled
                    ? products.directSpecular
                    : renderGraph.defaultResources.blackTexture;
                data.indirectDiffuse = products.indirectEnabled
                    ? products.indirectDiffuse
                    : renderGraph.defaultResources.blackTexture;
                data.cameraDepth = resourceData.cameraDepthTexture;
                data.primary = HoRTPrimarySurfaceInputs.Read(renderGraph, frameData, builder);
                data.layer = layer;
                data.masks = masks;
                if (layer.useMask)
                    HoAttributeCompositeBindings.ReadQuery(builder, masks, layer.maskQuery);

                builder.UseTexture(data.source, AccessFlags.Read);
                builder.UseTexture(data.cameraDepth, AccessFlags.Read);
                builder.UseTexture(data.directDiffuse, AccessFlags.Read);
                builder.UseTexture(data.directSpecular, AccessFlags.Read);
                builder.UseTexture(data.indirectDiffuse, AccessFlags.Read);

                builder.SetRenderAttachment(destination, 0, AccessFlags.WriteAll);
                builder.AllowGlobalStateModification(true);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (PassData passData, RasterGraphContext context) =>
                {
                    passData.primary.Bind(context.cmd);
                    if (passData.layer.useMask)
                    {
                        HoAttributeCompositeBindings.BindQuery(context.cmd, passData.masks, passData.layer.maskQuery);
                        context.cmd.SetGlobalVector(MaskQueryId, passData.layer.maskQuery.ShaderValue);
                    }
                    context.cmd.SetGlobalTexture(DirectDiffuseId, passData.directDiffuse);
                    context.cmd.SetGlobalTexture(DirectSpecularId, passData.directSpecular);
                    context.cmd.SetGlobalTexture(IndirectDiffuseId, passData.indirectDiffuse);
                    context.cmd.SetGlobalTexture(CameraDepthId, passData.cameraDepth);
                    context.cmd.SetGlobalVector(BlendId, passData.layer.blend);
                    context.cmd.SetGlobalVector(ComponentsId, passData.layer.components);
                    context.cmd.SetGlobalVector(TintId, passData.layer.tint);
                    context.cmd.SetGlobalVector(DepthRangeId, passData.layer.depthRange);
                    Blitter.BlitTexture(
                        context.cmd,
                        passData.source,
                        new Vector4(1, 1, 0, 0),
                        passData.material,
                        0);
                });
            }

            resourceData.cameraColor = destination;
        }
    }
}
