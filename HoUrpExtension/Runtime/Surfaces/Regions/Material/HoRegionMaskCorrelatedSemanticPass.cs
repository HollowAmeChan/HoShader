using System.Collections.Generic;
using HoUrpExtension.SurfaceBuffer;
using HoUrpExtension.ObjectBuffer;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.AttributeComposite
{
    /// <summary>Producer-side sample association. Screen consumers receive single-sample W/V ordered by OB ranked owner.</summary>
    internal sealed class HoRegionMaskCorrelatedSemanticPass : ScriptableRenderPass
    {
        internal const string PassName = "HO_SURFACE_CORRELATED_V1";
        internal const string LightMode = "HoSurfaceCorrelatedV1";
        internal const string ReduceShader = "Hidden/HoUrpExtension/RegionMask/CorrelatedReduce";
        private static readonly ProfilingSampler Sampler = new("Ho Region Mask Material Association");
        private readonly List<Renderer> assigned = new List<Renderer>();
        private readonly List<Material> materials = new List<Material>();
        private readonly HashSet<Material> checkedMaterials = new HashSet<Material>();
        private HoSurfaceBufferSettings settings;
        private FilteringSettings filtering;
        private Material reduce;
        private static readonly ShaderTagId LightModeTag = new("LightMode");
        private static readonly ShaderTagId SingleSampleWriter = new("HoSurfaceSemantic");
#if UNITY_EDITOR
        internal string MissingInput
        {
            get; set;
        }
#endif

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        private void Fallback(string reason)
        {
#if UNITY_EDITOR
            MissingInput = reason;
#endif
        }

        private static readonly int IdentitySamplesId = Shader.PropertyToID("_HoCorrelatedIdentitySamples");
        private static readonly int SurfaceSamplesId = Shader.PropertyToID("_HoCorrelatedSurfaceSamples");
        private static readonly int Id0Id = Shader.PropertyToID("_HoCorrelatedId0");
        private static readonly int Id1Id = Shader.PropertyToID("_HoCorrelatedId1");
        private static readonly int ScaleBiasId = Shader.PropertyToID("_BlitScaleBias");
        private sealed class CaptureData
        {
            public RendererListHandle list;
        }
        private sealed class ReduceData
        {
            public TextureHandle identity, surface, id0, id1;
            public Material material;
            public int samples;
        }
        public void Setup(HoSurfaceBufferSettings active, FilteringSettings filter)
        {
            settings = active;
            filtering = filter;
            renderPassEvent = active.passEvent;
            ConfigureInput(ScriptableRenderPassInput.None);
        }
        public void Dispose()
        {
            CoreUtils.Destroy(reduce);
            reduce = null;
        }
        private bool WritersSupported()
        {
            checkedMaterials.Clear();
            foreach (HoObjectBufferGroup group in HoObjectBufferGroup.GetActiveGroups())
            {
                if (group == null)
                    continue;
                group.GetAssignedRenderers(assigned);
                foreach (Renderer renderer in assigned)
                {
                    if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                        (settings.layerMask.value & (1 << renderer.gameObject.layer)) == 0)
                        continue;
                    renderer.GetSharedMaterials(materials);
                    foreach (Material material in materials)
                    {
                        if (material == null || material.renderQueue < settings.minRenderQueue || material.renderQueue > settings.maxRenderQueue || !checkedMaterials.Add(material))
                            continue;

                        int correlatedPass = material.FindPass(PassName);
                        if (correlatedPass < 0 || !material.GetShaderPassEnabled(LightMode))
                        {
                            for (int i = 0; i < material.passCount; i++)
                            {
                                if (material.shader.FindPassTagValue(i, LightModeTag) != SingleSampleWriter)
                                    continue;
                                Fallback("有材质仅提供单采样区域，当前使用单采样结果。");
                                return false;
                            }
                            continue;
                        }
#if UNITY_EDITOR
                        // Cold asynchronous variants may draw a temporary fallback. Never label that capture exact.
                        if (!UnityEditor.ShaderUtil.IsPassCompiled(material, correlatedPass))
                        {
                            UnityEditor.ShaderUtil.CompilePass(material, correlatedPass, !UnityEditor.ShaderUtil.allowAsyncCompilation);
                            if (!UnityEditor.ShaderUtil.IsPassCompiled(material, correlatedPass))
                            {
                                Fallback("正在编译材质区域 Shader，暂时使用单采样结果。");
                                return false;
                            }
                        }
#endif
                    }
                }
            }
            return true;
        }
        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            UniversalCameraData camera = frame.Get<UniversalCameraData>();
            if (!HoAttributeCompositeConsumerRegistry.Freeze(camera.camera).NeedsCorrelatedSemantic)
                return;
            if (settings == null || !settings.enableSemanticLanes || !settings.enableCorrelatedSemantics)
                return;
            HoObjectBufferRenderGraphResources ob = frame.GetOrCreate<HoObjectBufferRenderGraphResources>();
            var descriptor = camera.cameraTargetDescriptor;
            if (!ob.HasRequiredTextures || !ob.identitySampleTexture.IsValid() || !ob.sampleDomain.IsValid)
            {
                Fallback("无法获取物体逐样本身份，请检查区域遮罩绘制顺序。");
                return;
            }
            if (descriptor.dimension != TextureDimension.Tex2D || descriptor.volumeDepth != 1 || descriptor.useDynamicScale || camera.camera.rect != new Rect(0, 0, 1, 1) ||
                (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11 && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D12) || SystemInfo.graphicsShaderLevel < 50)
            {
                Fallback("当前相机或设备不支持逐样本关联，使用单采样结果。");
                return;
            }
            HoSemanticSampleDomain domain = new HoSemanticSampleDomain
            {
                cameraId = camera.camera.GetInstanceID(),
                frame = Time.frameCount,
                width = descriptor.width,
                height = descriptor.height,
                slices = descriptor.volumeDepth,
                dimension = descriptor.dimension,
                dynamicScale = descriptor.useDynamicScale,
                samples = ob.sampleDomain.samples,
                view = camera.GetViewMatrix(),
                projection = camera.GetProjectionMatrix(),
                viewport = camera.camera.rect
            };
            if (!domain.Matches(ob.sampleDomain))
            {
                Fallback("物体与材质的采样位置不一致，使用单采样结果。");
                return;
            }
            var packetDescriptor = descriptor;
            packetDescriptor.graphicsFormat = GraphicsFormat.R8G8B8A8_UNorm;
            packetDescriptor.depthStencilFormat = GraphicsFormat.None;
            packetDescriptor.depthBufferBits = 0;
            packetDescriptor.msaaSamples = domain.samples;
            if (SystemInfo.GetRenderTextureSupportedMSAASampleCount(packetDescriptor) != domain.samples ||
                !SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat, GraphicsFormatUsage.Render) || SystemInfo.supportedRenderTargetCount < 3)
            {
                Fallback("逐样本关联需要支持对应的渲染纹理格式，使用单采样结果。");
                return;
            }
            // Material inspection can touch every assigned renderer. Only perform it after
            // the camera actually requests this data and its identity samples are usable.
            if (!WritersSupported())
                return;

            var output = frame.GetOrCreate<HoRegionMaskSemanticResources>();
            if (reduce == null)
            {
                Shader shader = Shader.Find(ReduceShader);
                if (shader == null || !shader.isSupported)
                {
                    Fallback("逐样本关联 Shader 不可用，使用单采样结果。");
                    return;
                }
                reduce = CoreUtils.CreateEngineMaterial(shader);
            }
            TextureHandle packet = graph.CreateTexture(new TextureDesc(domain.width, domain.height)
            {
                name = "_HoSurfaceCorrelatedSamples",
                format = GraphicsFormat.R8G8B8A8_UNorm,
                msaaSamples = (MSAASamples)domain.samples,
                bindTextureMS = domain.samples > 1,
                clearBuffer = true,
                clearColor = Color.clear,
                filterMode = FilterMode.Point
            });
            // Private depth: do not expose or alter OB's depth ownership.
            var depthDescriptor = descriptor;
            depthDescriptor.graphicsFormat = GraphicsFormat.None;
            depthDescriptor.depthStencilFormat = HoObjectBufferFormatUtility.GetDepthStencilFormat(descriptor);
            depthDescriptor.msaaSamples = domain.samples;
            depthDescriptor.bindMS = false;
            TextureHandle depth = UniversalRenderer.CreateRenderGraphTexture(graph, depthDescriptor, "_HoSurfaceCorrelatedDepth", true, FilterMode.Point, TextureWrapMode.Clamp);
            var drawing = RenderingUtils.CreateDrawingSettings(new ShaderTagId(LightMode), frame.Get<UniversalRenderingData>(), camera,
                frame.Get<UniversalLightData>(), SortingCriteria.CommonOpaque);
            using (var builder = graph.AddRasterRenderPass<CaptureData>("Ho Region Mask Correlated Capture", out var data, Sampler))
            {
                data.list = graph.CreateRendererList(new RendererListParams(frame.Get<UniversalRenderingData>().cullResults, drawing, filtering));
                builder.UseRendererList(data.list);
                builder.SetRenderAttachment(packet, 0, AccessFlags.WriteAll);
                HoAttributeCompositeBindings.ReadSurfaceSemantics(builder, frame.GetOrCreate<HoAttributeCompositeRenderGraphResources>());
                builder.SetRenderAttachmentDepth(depth, AccessFlags.WriteAll);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (CaptureData d, RasterGraphContext c) =>
                {
                    // WriteAll skips the graph's load clear. Pooled MSAA stencil must not retain another frame's material writes.
                    c.cmd.ClearRenderTarget(RTClearFlags.All, Color.clear, 1f, 0);
                    c.cmd.DrawRendererList(d.list);
                });
            }
            TextureHandle written = CreateAssociationTexture(graph, domain, "_HoSurfaceSemanticWrittenCoverage");
            TextureHandle weighted = CreateAssociationTexture(graph, domain, "_HoSurfaceSemanticWeightedCoverage");
            TextureHandle status = CreateAssociationTexture(graph, domain, "_HoSurfaceSemanticAssociationStatus", true);
            using (var builder = graph.AddRasterRenderPass<ReduceData>("Ho Region Mask Owner Association", out var data, Sampler))
            {
                data.identity = ob.identitySampleTexture;
                data.surface = packet;
                data.id0 = ob.id0Texture;
                data.id1 = ob.id1Texture;
                data.material = reduce;
                data.samples = domain.samples;
                builder.UseTexture(data.identity, AccessFlags.Read);
                builder.UseTexture(packet, AccessFlags.Read);
                builder.UseTexture(data.id0, AccessFlags.Read);
                builder.UseTexture(data.id1, AccessFlags.Read);
                builder.SetRenderAttachment(written, 0, AccessFlags.WriteAll);
                builder.SetRenderAttachment(weighted, 1, AccessFlags.WriteAll);
                builder.SetRenderAttachment(status, 2, AccessFlags.WriteAll);
                builder.AllowGlobalStateModification(true);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (ReduceData d, RasterGraphContext c) =>
                {
                    d.material.DisableKeyword("HO_CORRELATED_2");
                    d.material.DisableKeyword("HO_CORRELATED_4");
                    if (d.samples == 2)
                        d.material.EnableKeyword("HO_CORRELATED_2");
                    if (d.samples == 4)
                        d.material.EnableKeyword("HO_CORRELATED_4");
                    c.cmd.SetGlobalTexture(IdentitySamplesId, d.identity);
                    c.cmd.SetGlobalTexture(SurfaceSamplesId, d.surface);
                    c.cmd.SetGlobalTexture(Id0Id, d.id0);
                    c.cmd.SetGlobalTexture(Id1Id, d.id1);
                    c.cmd.SetGlobalVector(ScaleBiasId, new Vector4(1, 1, 0, 0));
                    c.cmd.DrawProcedural(Matrix4x4.identity, d.material, 0, MeshTopology.Triangles, 3, 1);
                });
            }
            output.semanticWrittenCoverageTexture = written;
            output.semanticWeightedCoverageTexture = weighted;
            output.semanticAssociationStatusTexture = status;
            output.semanticSampleDomain = domain;
        }
        private static TextureHandle CreateAssociationTexture(RenderGraph graph, HoSemanticSampleDomain d, string name, bool status = false) =>
            graph.CreateTexture(new TextureDesc(d.width, d.height)
            {
                name = name,
                format = status ? GraphicsFormat.R8G8B8A8_UNorm : GraphicsFormat.R16G16B16A16_SFloat,
                clearBuffer = true,
                clearColor = Color.clear,
                filterMode = FilterMode.Point
            });
    }
}
