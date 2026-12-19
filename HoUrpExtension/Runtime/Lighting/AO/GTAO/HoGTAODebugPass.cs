using HoUrpExtension.Debugging;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.GTAO
{
    internal sealed class HoGTAODebugPass : HoDebugRenderPass
    {
        private static readonly ProfilingSampler ProfilingSampler = new("Ho-GTAO Debug Output");

        private sealed class PassData
        {
            public Vector2Int debugSize;
            public TextureHandle[] views;
            public bool all;
            public Material material;
            public TextureHandle source;
            public TextureHandle cameraColor;
            public TextureHandle destination;
            public float displayIntensity;
            public float displayInvert;
            public float displayMode;
        }

        private Material material;
        private HoGTAODebugMode debugMode;
        private float debugIntensity = 3.672f;

        public void Setup(Material material, HoGTAODebugMode debugMode, float debugIntensity)
        {
            this.material = material;
            this.debugMode = debugMode;
            this.debugIntensity = Mathf.Clamp(debugIntensity, 0.1f, 8.0f);
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
            ConfigureInput(ScriptableRenderPassInput.Color);
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (material == null)
            {
                return;
            }

            HoGTAORenderGraphResources gtao = frameData.GetOrCreate<HoGTAORenderGraphResources>();
            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            TextureHandle cameraColor = resourceData.activeColorTexture;
            if (!gtao.HasAO || !cameraColor.IsValid())
            {
                return;
            }

            TextureHandle destination = CreateDebugTarget(renderGraph, frameData);

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Ho-GTAO Debug Output", out PassData data, ProfilingSampler))
            {
                data.material = material;
                data.debugSize = DebugSize(renderGraph, destination);
                data.views = (TextureHandle[])gtao.debugViews.Clone();
                data.all = debugMode == HoGTAODebugMode.All;
                data.source = gtao.aoTexture;
                data.cameraColor = cameraColor;
                data.destination = destination;
                // HTrace profile: Intensity=3.06, output exponent=Intensity*1.2.
                data.displayIntensity = (debugMode == HoGTAODebugMode.AO || debugMode == HoGTAODebugMode.All) ? debugIntensity : 1.0f;
                data.displayInvert = (debugMode == HoGTAODebugMode.AO || debugMode == HoGTAODebugMode.All) ? 1.0f : 0.0f;
                data.displayMode = (float)debugMode;
                builder.UseTexture(data.source, AccessFlags.Read);
                if (data.all) foreach (var view in data.views) if (view.IsValid()) builder.UseTexture(view, AccessFlags.Read);
                builder.UseTexture(data.cameraColor, AccessFlags.Read);
                builder.SetRenderAttachment(data.destination, 0, AccessFlags.Write);
                builder.AllowGlobalStateModification(true);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (PassData passData, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalFloat(HoGTAOShaderConstants.DebugIntensityId, passData.displayIntensity);
                    context.cmd.SetGlobalFloat(HoGTAOShaderConstants.DebugInvertId, passData.displayInvert);
                    context.cmd.SetGlobalFloat(HoGTAOShaderConstants.DebugViewModeId, passData.displayMode);
                    context.cmd.SetGlobalFloat("_HoGTAOAllDebugViews", passData.all ? 1 : 0);
                    if (passData.all)
                        for (int i = 0; i < passData.views.Length; i++)
                            if (passData.views[i].IsValid()) context.cmd.SetGlobalTexture("_HoGTAODebugView" + i, passData.views[i]);
                    context.cmd.SetGlobalTexture("_BlitTexture", passData.source);
                    HoDebugGrid.Draw(context.cmd, passData.material, (int)passData.displayMode, HoGTAOShaderConstants.DebugViewModeId,
                        HoGTAODebugViewInfo.Views, passData.debugSize);
                });
            }

        }
    }
}
