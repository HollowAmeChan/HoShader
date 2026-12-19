using HoUrpExtension.Debugging;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.ObjectBuffer
{
    /// <summary>
    /// 调试视图：把 CB 的通道画到相机颜色上（与其它 feature 的调试 pass 同形）。
    /// 没产出时 shader 会输出暗红，而不是静默黑屏——"没跑"和"全是背景"必须能分开。
    /// </summary>
    internal sealed class HoObjectBufferDebugPass : HoDebugRenderPass
    {
        private static readonly ProfilingSampler ProfilingSampler = new("Ho-ObjectBuffer Debug");

        private HoObjectBufferSettings settings;
        private Material debugMaterial;

        private sealed class PassData
        {
            public Vector2Int debugSize;
            public Material debugMaterial;
            public HoObjectBufferDebugMode debugMode;
            public TextureHandle id0Texture;
            public TextureHandle id1Texture;
            public TextureHandle coverageTexture;
        }

        public void Setup(
            HoObjectBufferSettings settings,
            Material debugMaterial)
        {
            this.settings = settings;
            this.debugMaterial = debugMaterial;
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
            ConfigureInput(ScriptableRenderPassInput.None);
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (settings == null || debugMaterial == null)
            {
                return;
            }

            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            HoObjectBufferRenderGraphResources resources = frameData.GetOrCreate<HoObjectBufferRenderGraphResources>();

            if (!resources.HasRequiredTextures)
            {
                return;
            }

            TextureHandle destination = CreateDebugTarget(renderGraph, frameData);

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Ho-Object-Buffer Debug", out PassData passData, ProfilingSampler))
            {
                passData.debugSize = DebugSize(renderGraph, destination);
                passData.debugMaterial = debugMaterial;
                passData.debugMode = settings.debugMode;
                passData.id0Texture = resources.id0Texture;
                passData.id1Texture = resources.id1Texture;
                passData.coverageTexture = resources.coverageTexture;

                builder.UseTexture(resources.id0Texture, AccessFlags.Read);
                builder.UseTexture(resources.id1Texture, AccessFlags.Read);
                builder.UseTexture(resources.coverageTexture, AccessFlags.Read);

                builder.SetRenderAttachment(destination, 0, AccessFlags.Write);
                builder.AllowGlobalStateModification(true);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                {
                    data.debugMaterial.SetFloat(HoObjectBufferShaderConstants.DebugModeId, (float)data.debugMode);
                    context.cmd.SetGlobalFloat(HoObjectBufferShaderConstants.ValidId, 1.0f);
                    context.cmd.SetGlobalTexture(HoObjectBufferShaderConstants.Id0TextureId, data.id0Texture);
                    context.cmd.SetGlobalTexture(HoObjectBufferShaderConstants.Id1TextureId, data.id1Texture);
                    context.cmd.SetGlobalTexture(HoObjectBufferShaderConstants.CoverageTextureId, data.coverageTexture);

                    HoDebugGrid.Draw(context.cmd, data.debugMaterial, (int)data.debugMode, HoObjectBufferShaderConstants.DebugModeId, HoObjectBufferDebugViewInfo.Views, data.debugSize);
                });
            }
        }

    }
}
