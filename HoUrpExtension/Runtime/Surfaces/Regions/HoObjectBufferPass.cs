using System.Collections.Generic;

using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using HoUrpExtension.AttributeComposite;

namespace HoUrpExtension.ObjectBuffer
{
    // Capture only the part identity and coverage. Named selections are evaluated
    // from the membership table and the visible identities in the query resolver.
    internal sealed class HoObjectBufferPass : ScriptableRenderPass
    {
        private static readonly ProfilingSampler ProfilingSampler = new("Ho-ObjectBuffer Output");
        private static readonly ProfilingSampler ResolveProfilingSampler = new("Ho-ObjectBuffer MSAA Resolve");

        private static readonly List<ShaderTagId> FallbackShaderTagIds = new List<ShaderTagId>
        {
            new ShaderTagId("SRPDefaultUnlit"),
            new ShaderTagId("UniversalForward"),
            new ShaderTagId("UniversalForwardOnly")
        };

        private static readonly List<ShaderTagId> IdShaderTagIds = new List<ShaderTagId>
        {
            HoObjectBufferShaderConstants.ShaderTagId
        };

        private const int FallbackPassLayers = 0;
        private const int FallbackPassMsaaUnorm = 1;
        private static readonly GlobalKeyword SampleKeyword = GlobalKeyword.Create("_HO_OBJECT_BUFFER_MSAA");
        private static readonly GlobalKeyword SelectionKeyword = GlobalKeyword.Create("_HO_OBJECT_BUFFER_SELECTION");

        /// <summary>override 材质看不到源材质的 alpha/cutout，所以 fallback 只碰不透明队列（与其它 fallback 同一取舍）。</summary>
        private const int FallbackMaxRenderQueue = (int)RenderQueue.AlphaTest - 1;

        private HoObjectBufferSettings settings;
        private Material fallbackMaterial;
        private Material resolveMaterial;
        private FilteringSettings fallbackFilteringSettings;
        private FilteringSettings idFilteringSettings;
        private bool fallbackFilteringEnabled;

        private sealed class IdPassData
        {
            public RendererListHandle fallbackRendererList;
            public RendererListHandle idRendererList;
            public bool drawFallback;
            public bool useMsaa;
            public float requestedSamples;
            public float actualSamples;
        }

        private sealed class ResolvePassData
        {
            public Material resolveMaterial;
            public int msaaSamples;
            public TextureHandle idMsaaTexture;
            public TextureHandle depthMsaaTexture;
        }

        private sealed class ResetPassData
        {
        }
        public void Setup(
            HoObjectBufferSettings settings,
            Material fallbackMaterial,
            Material resolveMaterial)
        {
            this.settings = settings;
            this.fallbackMaterial = fallbackMaterial;
            this.resolveMaterial = resolveMaterial;
            renderPassEvent = settings != null ? settings.passEvent : RenderPassEvent.BeforeRenderingOpaques;
            ConfigureInput(ScriptableRenderPassInput.None);
            ConfigureFiltering();
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (settings == null)
            {
                AddResetPass(renderGraph);
                return;
            }

            // 表内容变了才重建（部件/选择由注册表编译），并保证 GraphicsBuffer 已上传。
            HoObjectBufferRegistry.EnsureBuilt();

            UniversalRenderingData renderingData = frameData.Get<UniversalRenderingData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            UniversalLightData lightData = frameData.Get<UniversalLightData>();
            HoObjectBufferRenderGraphResources resources = frameData.GetOrCreate<HoObjectBufferRenderGraphResources>();

            RenderTextureDescriptor cameraDescriptor = cameraData.cameraTargetDescriptor;
            // 覆盖率独立于相机抗锯齿。平台支持时采用 4x。
            int msaaSamples = HoObjectBufferFormatUtility.GetSupportedSampleCount(cameraDescriptor, settings.RequestedSampleCount);
            bool useMsaa = msaaSamples > 1;

            if (msaaSamples != settings.RequestedSampleCount && msaaSamples != warnedSampleCount)
            {
                warnedSampleCount = msaaSamples;
                Debug.LogWarning(
                    $"[Ho-ObjectBuffer] 自建 MSAA 降级：请求 {settings.RequestedSampleCount}x，平台给到 {msaaSamples}x " +
                    "（覆盖率精度随之下调：1x 只有 0/1）。相机 AA 设置无关，这是平台/格式能力。");
            }

            TextureHandle id0Texture = renderGraph.CreateTexture(CreateTextureDesc(cameraDescriptor, HoObjectBufferFormatUtility.GetLayerGraphicsFormat(), HoObjectBufferShaderConstants.Id0TextureName));
            TextureHandle id1Texture = renderGraph.CreateTexture(CreateTextureDesc(cameraDescriptor, HoObjectBufferFormatUtility.GetLayerGraphicsFormat(), HoObjectBufferShaderConstants.Id1TextureName));
            TextureHandle coverageTexture = renderGraph.CreateTexture(CreateTextureDesc(cameraDescriptor, HoObjectBufferFormatUtility.GetLayerGraphicsFormat(), HoObjectBufferShaderConstants.CoverageTextureName));
            // depth 纹理走 UniversalRenderer 的辅助函数（与 GB 同一路径）：
            // 直接用 TextureDesc 造深度附件容易在 format/depthBufferBits 上写错。
            TextureHandle depthTexture = UniversalRenderer.CreateRenderGraphTexture(
                renderGraph,
                HoObjectBufferFormatUtility.CreateDepthDescriptor(cameraDescriptor, 1, false),
                HoObjectBufferShaderConstants.Id0TextureName + "Depth",
                true,
                FilterMode.Point,
                TextureWrapMode.Clamp);

            resources.id0Texture = id0Texture;
            resources.id1Texture = id1Texture;
            resources.coverageTexture = coverageTexture;

            TextureHandle idMsaaTexture = TextureHandle.nullHandle;
            TextureHandle depthMsaaTexture = TextureHandle.nullHandle;
            if (useMsaa)
            {
                idMsaaTexture = renderGraph.CreateTexture(CreateTextureDesc(cameraDescriptor, HoObjectBufferFormatUtility.SampleFormat, HoObjectBufferShaderConstants.Id0TextureName + "MSAA", msaaSamples));
                depthMsaaTexture = UniversalRenderer.CreateRenderGraphTexture(
                    renderGraph,
                    HoObjectBufferFormatUtility.CreateDepthDescriptor(cameraDescriptor, msaaSamples, true),
                    HoObjectBufferShaderConstants.Id0TextureName + "DepthMSAA",
                    true,
                    FilterMode.Point,
                    TextureWrapMode.Clamp);
            }

            resources.identitySampleTexture = useMsaa ? idMsaaTexture : id0Texture;
            resources.sampleDomain = new HoSemanticSampleDomain
            {
                cameraId = cameraData.camera.GetInstanceID(), frame = Time.frameCount,
                width = cameraDescriptor.width, height = cameraDescriptor.height,
                slices = cameraDescriptor.volumeDepth, dimension = cameraDescriptor.dimension,
                samples = msaaSamples, dynamicScale = cameraDescriptor.useDynamicScale,
                viewport = cameraData.camera.rect,
                view = cameraData.GetViewMatrix(), projection = cameraData.GetProjectionMatrix()
            };

            DrawingSettings fallbackDrawingSettings = RenderingUtils.CreateDrawingSettings(
                FallbackShaderTagIds,
                renderingData,
                cameraData,
                lightData,
                SortingCriteria.CommonOpaque);
            fallbackDrawingSettings.overrideMaterial = fallbackMaterial;
            fallbackDrawingSettings.overrideMaterialPassIndex = useMsaa ? FallbackPassMsaaUnorm : FallbackPassLayers;
            DrawingSettings idDrawingSettings = RenderingUtils.CreateDrawingSettings(
                IdShaderTagIds,
                renderingData,
                cameraData,
                lightData,
                SortingCriteria.CommonTransparent);

            using (var builder = renderGraph.AddRasterRenderPass<IdPassData>("Ho-Object-Buffer ID", out IdPassData passData, ProfilingSampler))
            {
                passData.drawFallback = settings.useFallbackMaterial && fallbackMaterial != null && fallbackFilteringEnabled;
                passData.fallbackRendererList = passData.drawFallback
                    ? renderGraph.CreateRendererList(new RendererListParams(renderingData.cullResults, fallbackDrawingSettings, fallbackFilteringSettings))
                    : default;
                // Alpha clipping belongs to the material at every sample count. Only the output layout changes.
                passData.idRendererList = renderGraph.CreateRendererList(
                    new RendererListParams(renderingData.cullResults, idDrawingSettings, idFilteringSettings));
                passData.useMsaa = useMsaa;
                passData.requestedSamples = settings.RequestedSampleCount;
                passData.actualSamples = msaaSamples;

                if (passData.fallbackRendererList.IsValid())
                {
                    builder.UseRendererList(passData.fallbackRendererList);
                }

                if (passData.idRendererList.IsValid())
                {
                    builder.UseRendererList(passData.idRendererList);
                }

                if (useMsaa)
                {
                    builder.SetRenderAttachment(idMsaaTexture, 0, AccessFlags.WriteAll);

                    builder.SetRenderAttachmentDepth(depthMsaaTexture, AccessFlags.WriteAll);
                }
                else
                {
                    builder.SetRenderAttachment(id0Texture, 0, AccessFlags.WriteAll);
                    builder.SetRenderAttachment(id1Texture, 1, AccessFlags.WriteAll);
                    builder.SetRenderAttachment(coverageTexture, 2, AccessFlags.WriteAll);

                    builder.SetRenderAttachmentDepth(depthTexture, AccessFlags.WriteAll);
                    builder.SetGlobalTextureAfterPass(id0Texture, HoObjectBufferShaderConstants.Id0TextureId);
                    builder.SetGlobalTextureAfterPass(id1Texture, HoObjectBufferShaderConstants.Id1TextureId);
                    builder.SetGlobalTextureAfterPass(coverageTexture, HoObjectBufferShaderConstants.CoverageTextureId);
                }

                builder.AllowGlobalStateModification(true);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (IdPassData data, RasterGraphContext context) =>
                {
                    // 自己清：附件用 WriteAll 时原生 pass 的 load action 是 DontCare（RG 不会替我们清），
                    // 而"没被任何 draw 覆盖的像素必须是 0"是这条通道的硬契约（0 = 背景）。
                    // GeometryBuffer 的输出 pass 也是这个写法，两边保持一致。
                    // 还必须清 stencil；材质 pass 会读写它，池化附件的旧 stencil 不能参与本相机身份判断。
                    context.cmd.ClearRenderTarget(RTClearFlags.All, Color.clear, 1.0f, 0);
                    context.cmd.SetGlobalFloat(HoObjectBufferShaderConstants.ActiveId, 1.0f);
                    // Ho material passes can also be used independently. This pass binds no selection MRT.
                    context.cmd.SetKeyword(SelectionKeyword, false);
                    context.cmd.SetKeyword(SampleKeyword, data.useMsaa);
                    context.cmd.SetGlobalFloat(HoObjectBufferShaderConstants.RequestedSamplesId, data.requestedSamples);
                    context.cmd.SetGlobalFloat(HoObjectBufferShaderConstants.ActualSamplesId, data.actualSamples);
                    if (data.drawFallback && data.fallbackRendererList.IsValid())
                    {
                        context.cmd.DrawRendererList(data.fallbackRendererList);
                    }

                    if (data.idRendererList.IsValid())
                    {
                        context.cmd.DrawRendererList(data.idRendererList);
                    }
                    context.cmd.SetKeyword(SampleKeyword, false);
                });
            }

            if (useMsaa)
            {
                using (var builder = renderGraph.AddRasterRenderPass<ResolvePassData>("Ho-Object-Buffer MSAA Resolve", out ResolvePassData passData, ResolveProfilingSampler))
                {
                    passData.resolveMaterial = resolveMaterial;
                    passData.msaaSamples = msaaSamples;
                    passData.idMsaaTexture = idMsaaTexture;
                    passData.depthMsaaTexture = depthMsaaTexture;

                    builder.UseTexture(idMsaaTexture, AccessFlags.Read);
                    builder.UseTexture(depthMsaaTexture, AccessFlags.Read);

                    builder.SetRenderAttachment(id0Texture, 0, AccessFlags.WriteAll);
                    builder.SetRenderAttachment(id1Texture, 1, AccessFlags.WriteAll);
                    builder.SetRenderAttachment(coverageTexture, 2, AccessFlags.WriteAll);

                    builder.SetRenderAttachmentDepth(depthTexture, AccessFlags.WriteAll);
                    builder.SetGlobalTextureAfterPass(id0Texture, HoObjectBufferShaderConstants.Id0TextureId);
                    builder.SetGlobalTextureAfterPass(id1Texture, HoObjectBufferShaderConstants.Id1TextureId);
                    builder.SetGlobalTextureAfterPass(coverageTexture, HoObjectBufferShaderConstants.CoverageTextureId);

                    builder.AllowGlobalStateModification(true);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc(static (ResolvePassData data, RasterGraphContext context) =>
                    {
                        if (data.resolveMaterial == null)
                        {
                            return;
                        }

                        CoreUtils.SetKeyword(data.resolveMaterial, HoObjectBufferShaderConstants.Msaa2Keyword, data.msaaSamples <= 2);
                        CoreUtils.SetKeyword(data.resolveMaterial, HoObjectBufferShaderConstants.Msaa4Keyword, data.msaaSamples > 2);
                        context.cmd.SetGlobalTexture(HoObjectBufferShaderConstants.ResolveIdTextureMsId, data.idMsaaTexture);
                        context.cmd.SetGlobalTexture(HoObjectBufferShaderConstants.ResolveDepthTextureMsId, data.depthMsaaTexture);

                        context.cmd.SetGlobalFloat(HoObjectBufferShaderConstants.ActiveId, 1.0f);
                        context.cmd.ClearRenderTarget(RTClearFlags.All, Color.clear, 1.0f, 0);
                        context.cmd.DrawProcedural(Matrix4x4.identity, data.resolveMaterial, 0, MeshTopology.Triangles, 3, 1);
                    });
                }
            }

            using (var builder = renderGraph.AddRasterRenderPass<ResetPassData>("Ho-Object-Buffer Valid", out _, ProfilingSampler))
            {
                builder.AllowGlobalStateModification(true);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (ResetPassData data, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalFloat(HoObjectBufferShaderConstants.ValidId, 1.0f);
                    context.cmd.SetGlobalFloat(HoObjectBufferShaderConstants.PartCountId, HoObjectBufferRegistry.PartRowCount);
                    context.cmd.SetGlobalFloat(HoObjectBufferShaderConstants.SelectionCountId, HoObjectBufferRegistry.SelectionCount);
                });
            }
        }

        public static void ResetGlobalState()
        {
            Shader.SetGlobalFloat(HoObjectBufferShaderConstants.ActiveId, 0.0f);
            Shader.SetGlobalFloat(HoObjectBufferShaderConstants.ValidId, 0.0f);
            Shader.SetGlobalTexture(HoObjectBufferShaderConstants.Id0TextureId, Texture2D.blackTexture);
            Shader.SetGlobalTexture(HoObjectBufferShaderConstants.Id1TextureId, Texture2D.blackTexture);
            Shader.SetGlobalTexture(HoObjectBufferShaderConstants.CoverageTextureId, Texture2D.blackTexture);
        }

        private static int warnedSampleCount;

        private void ConfigureFiltering()
        {
            int minQueue = settings != null ? settings.minRenderQueue : 0;
            int maxQueue = settings != null ? settings.maxRenderQueue : (int)RenderQueue.Overlay - 1;
            if (maxQueue < minQueue)
            {
                maxQueue = minQueue;
            }

            var idRenderQueueRange = new RenderQueueRange { lowerBound = minQueue, upperBound = maxQueue };
            int layerMask = settings != null ? settings.layerMask.value : -1;
            idFilteringSettings = new FilteringSettings(idRenderQueueRange, layerMask);

            int fallbackMaxQueue = Mathf.Min(maxQueue, FallbackMaxRenderQueue);
            fallbackFilteringEnabled = fallbackMaxQueue >= minQueue;
            var fallbackRenderQueueRange = new RenderQueueRange
            {
                lowerBound = minQueue,
                upperBound = fallbackFilteringEnabled ? fallbackMaxQueue : minQueue
            };
            fallbackFilteringSettings = new FilteringSettings(fallbackRenderQueueRange, fallbackFilteringEnabled ? layerMask : 0);
        }

        private static TextureDesc CreateTextureDesc(RenderTextureDescriptor cameraTextureDescriptor, GraphicsFormat format, string name, int samples = 1)
        {
            var descriptor = new TextureDesc(Mathf.Max(1, cameraTextureDescriptor.width), Mathf.Max(1, cameraTextureDescriptor.height))
            {
                name = name,
                format = format != GraphicsFormat.None ? format : cameraTextureDescriptor.graphicsFormat,
                dimension = cameraTextureDescriptor.dimension,
                slices = cameraTextureDescriptor.volumeDepth,
                depthBufferBits = 0,
                msaaSamples = samples > 1 ? (MSAASamples)samples : MSAASamples.None,
                clearBuffer = true,
                clearColor = Color.clear,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                bindTextureMS = samples > 1,
                useDynamicScale = cameraTextureDescriptor.useDynamicScale,
                useDynamicScaleExplicit = cameraTextureDescriptor.useDynamicScaleExplicit,
                vrUsage = cameraTextureDescriptor.vrUsage
            };
            return descriptor;
        }

        private static void AddResetPass(RenderGraph renderGraph)
        {
            using (var builder = renderGraph.AddRasterRenderPass<ResetPassData>("Ho-Object-Buffer Reset", out _, ProfilingSampler))
            {
                builder.AllowGlobalStateModification(true);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (ResetPassData data, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalFloat(HoObjectBufferShaderConstants.ActiveId, 0.0f);
                    context.cmd.SetGlobalFloat(HoObjectBufferShaderConstants.ValidId, 0.0f);
                });
            }
        }
    }
}
