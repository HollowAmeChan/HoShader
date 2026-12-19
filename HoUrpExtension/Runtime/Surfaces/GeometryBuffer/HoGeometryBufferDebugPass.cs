using HoUrpExtension.Debugging;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.GeometryBuffer
{
    internal sealed class HoGeometryBufferDebugPass : HoDebugRenderPass
    {
        private static readonly ProfilingSampler ProfilingSampler = new("Ho-GeometryBuffer Debug");
        private Material debugMaterial;
        private HoGeometryBufferDebugMode debugMode;
        private Vector4 debugDepthParams;

        private sealed class PassData
        {
            public Vector2Int debugSize;
            public TextureHandle normalDepthTexture;
            public TextureHandle outlineNormalDepthTexture;
            public TextureHandle coverageTexture;
            public TextureHandle outlineCoverageTexture;
            public TextureHandle skyTexture;
            public Material debugMaterial;
            public HoGeometryBufferDebugMode debugMode;
            public Vector4 debugDepthParams;
            public bool useSkyTexture;
            public bool useCoverageTexture;
            public bool useOutlineCoverageTexture;
        }

        public void Setup(
            Material debugMaterial,
            HoGeometryBufferDebugMode debugMode,
            Vector4 debugDepthParams)
        {
            this.debugMaterial = debugMaterial;
            this.debugMode = debugMode;
            this.debugDepthParams = debugDepthParams;
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
            ConfigureInput(ScriptableRenderPassInput.None);
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (debugMode == HoGeometryBufferDebugMode.Off || debugMaterial == null)
            {
                return;
            }

            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            HoGeometryBufferRenderGraphResources geometryResources = frameData.GetOrCreate<HoGeometryBufferRenderGraphResources>();
            TextureHandle source = resourceData.activeColorTexture;
            if (!source.IsValid() || !geometryResources.normalDepthTexture.IsValid())
            {
                return;
            }

            TextureHandle destination = CreateDebugTarget(renderGraph, frameData);

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Ho-GeometryBuffer Debug", out PassData passData, ProfilingSampler))
            {
                passData.debugSize = DebugSize(renderGraph, destination);
                passData.normalDepthTexture = geometryResources.normalDepthTexture;
                passData.outlineNormalDepthTexture = geometryResources.outlineNormalDepthTexture;
                passData.coverageTexture = geometryResources.coverageTexture;
                passData.outlineCoverageTexture = geometryResources.outlineCoverageTexture;
                passData.skyTexture = geometryResources.skyTexture;
                passData.debugMaterial = debugMaterial;
                passData.debugMode = debugMode;
                passData.debugDepthParams = debugDepthParams;
                passData.useSkyTexture = geometryResources.skyTexture.IsValid();
                passData.useCoverageTexture = geometryResources.coverageTexture.IsValid();
                passData.useOutlineCoverageTexture = geometryResources.outlineCoverageTexture.IsValid();

                builder.UseTexture(passData.normalDepthTexture, AccessFlags.Read);
                if (passData.outlineNormalDepthTexture.IsValid())
                {
                    builder.UseTexture(passData.outlineNormalDepthTexture, AccessFlags.Read);
                }
                if (passData.useCoverageTexture)
                {
                    builder.UseTexture(passData.coverageTexture, AccessFlags.Read);
                }
                if (passData.useOutlineCoverageTexture)
                {
                    builder.UseTexture(passData.outlineCoverageTexture, AccessFlags.Read);
                }
                if (passData.useSkyTexture)
                {
                    builder.UseTexture(passData.skyTexture, AccessFlags.Read);
                }

                builder.SetRenderAttachment(destination, 0, AccessFlags.Write);
                builder.AllowGlobalStateModification(true);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                {
                    data.debugMaterial.SetFloat(HoGeometryBufferShaderConstants.DebugModeId, (float)data.debugMode);
                    data.debugMaterial.SetVector(HoGeometryBufferShaderConstants.DebugDepthParamsId, data.debugDepthParams);
                    context.cmd.SetGlobalTexture(HoGeometryBufferShaderConstants.NormalDepthTextureId, data.normalDepthTexture);
                    if (data.useCoverageTexture)
                    {
                        context.cmd.SetGlobalTexture(HoGeometryBufferShaderConstants.CoverageTextureId, data.coverageTexture);
                    }

                    context.cmd.SetGlobalFloat(HoGeometryBufferShaderConstants.CoverageTextureValidId, data.useCoverageTexture ? 1.0f : 0.0f);
                    if (data.outlineNormalDepthTexture.IsValid())
                    {
                        context.cmd.SetGlobalTexture(HoGeometryBufferShaderConstants.OutlineNormalDepthTextureId, data.outlineNormalDepthTexture);
                    }
                    if (data.useOutlineCoverageTexture)
                    {
                        context.cmd.SetGlobalTexture(HoGeometryBufferShaderConstants.OutlineCoverageTextureId, data.outlineCoverageTexture);
                    }

                    context.cmd.SetGlobalFloat(HoGeometryBufferShaderConstants.OutlineCoverageTextureValidId, data.useOutlineCoverageTexture ? 1.0f : 0.0f);
                    if (data.useSkyTexture)
                    {
                        context.cmd.SetGlobalTexture(HoGeometryBufferShaderConstants.SkyTextureId, data.skyTexture);
                    }

                    HoDebugGrid.Draw(context.cmd, data.debugMaterial, (int)data.debugMode, HoGeometryBufferShaderConstants.DebugModeId, HoGeometryBufferDebugViewInfo.Views, data.debugSize);
                });
            }

        }

    }
}
