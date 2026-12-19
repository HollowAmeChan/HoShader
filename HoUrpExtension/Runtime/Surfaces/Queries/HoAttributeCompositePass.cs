using System.Collections.Generic;
using HoUrpExtension.ObjectBuffer;
using HoUrpExtension.SurfaceBuffer;
using HoUrpExtension.GeometryBuffer;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.AttributeComposite
{
    /// <summary>
    /// 发布三轴输入引用与本相机可用性；有 OB 时执行像素级 object/surface SemanticResolve。
    /// GB 几何/描边查询不依赖 OB，也不复制已有纹理。
    /// </summary>
    internal sealed class HoAttributeCompositePass : ScriptableRenderPass
    {
        private static readonly ProfilingSampler ProfilingSampler = new("Ho Region Mask Screen Resolve");

        private HoAttributeCompositeSettings settings;
        private Material resolveMaterial;
        private ComputeBuffer laneBuffer;
        private bool catalogUploaded;
        private readonly HoAttributeCompositeOutlineIdentityPass outlineIdentityPass = new HoAttributeCompositeOutlineIdentityPass();

        private sealed class PublishPassData
        {
            public Vector4 inputFlags;
            public Vector4 geometryFlags;
            public bool outlineInheritance;
            public TextureHandle neutralSelection;
        }

        private sealed class ResolvePassData
        {
            public TextureHandle identityId0Texture;
            public TextureHandle identityId1Texture;
            public TextureHandle identityCoverageTexture;
            public TextureHandle[] selectionTextures;
            public Material material;
            public int laneCount;
            public Vector4 inputFlags;

            /// <summary>SB 的语义 lane（单采样）：有的话每条 lane 按 catalog 的 sourceMode 与它合成。</summary>
            public bool surfaceEnabled;
            public TextureHandle surfaceOwnerTexture;
            public TextureHandle[] surfaceLaneTextures;
            public bool correlated;
            public TextureHandle writtenCoverage, weightedCoverage, associationStatus;
        }

        public void Setup(HoAttributeCompositeSettings settings, Material resolveMaterial)
        {
            this.settings = settings;
            this.resolveMaterial = resolveMaterial;
            renderPassEvent = settings != null ? settings.passEvent : RenderPassEvent.BeforeRenderingOpaques;
            ConfigureInput(ScriptableRenderPassInput.None);
        }

        public void Dispose()
        {
            laneBuffer?.Release();
            laneBuffer = null;
            catalogUploaded = false;
            outlineIdentityPass.Dispose();
            ResetGlobalState();
        }

        /// <summary>Clear camera-local availability before a camera can consume the bindings.</summary>
        internal static void ResetGlobalState()
        {
            HoACSurfacePublicationPass.ResetGlobalState();
            Shader.SetGlobalFloat(HoAttributeCompositeShaderConstants.ActiveId, 0.0f);
            Shader.SetGlobalFloat(HoAttributeCompositeShaderConstants.LaneCountId, 0.0f);
            Shader.SetGlobalFloat(HoAttributeCompositeShaderConstants.InputsPublishedId, 0);
            Shader.SetGlobalVector(HoAttributeCompositeShaderConstants.InputFlagsId, Vector4.zero);
            Shader.SetGlobalFloat(HoAttributeCompositeShaderConstants.PrecisionActiveId, 0);
            Shader.SetGlobalFloat(HoAttributeCompositeShaderConstants.OutlineInheritanceActiveId,0);
            Shader.SetGlobalTexture(HoAttributeCompositeShaderConstants.OutlineOwnerId,Texture2D.blackTexture);
            Shader.SetGlobalFloat(HoAttributeCompositeShaderConstants.RawInputsAvailableId,0);
            foreach (int textureId in HoAttributeCompositeShaderConstants.RawIdentityIds)
                Shader.SetGlobalTexture(textureId,Texture2D.blackTexture);
            foreach (int textureId in HoAttributeCompositeShaderConstants.RawSelectionIds)
                Shader.SetGlobalTexture(textureId,Texture2D.blackTexture);
            foreach (int textureId in HoAttributeCompositeShaderConstants.SelectionTextureIds)
                Shader.SetGlobalTexture(textureId, Texture2D.blackTexture);
        }

        // ------------------------------------------------------------------ RenderGraph 路径

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (settings == null || !settings.enabled || resolveMaterial == null)
            {
                return;
            }

            HoObjectBufferRenderGraphResources objectBufferResources = frameData.GetOrCreate<HoObjectBufferRenderGraphResources>();
            HoAttributeCompositeRenderGraphResources resources = frameData.GetOrCreate<HoAttributeCompositeRenderGraphResources>();
            resources.demand = HoAttributeCompositeConsumerRegistry.Freeze(frameData.Get<UniversalCameraData>().camera);
            HoGeometryMaterialRenderGraphResources surfaceResources = frameData.GetOrCreate<HoGeometryMaterialRenderGraphResources>();
            var semanticResources = frameData.GetOrCreate<HoRegionMaskSemanticResources>();
            HoGeometryBufferRenderGraphResources geometry = frameData.GetOrCreate<HoGeometryBufferRenderGraphResources>();
            PublishResources(resources, System.Array.Empty<TextureHandle>(), 0, objectBufferResources, surfaceResources, semanticResources);
            resources.geometryCoverageTexture = geometry.coverageTexture;
            resources.geometryNormalDepthTexture = geometry.normalDepthTexture;
            resources.outlineCoverageTexture = geometry.outlineCoverageTexture;
            resources.outlineNormalDepthTexture = geometry.outlineNormalDepthTexture;
            resources.outlineOwnerTexture = geometry.outlineOwnerTexture;
            resources.rawIdentityId0Texture = objectBufferResources.id0Texture;
            resources.rawIdentityId1Texture = objectBufferResources.id1Texture;
            resources.rawIdentityCoverageTexture = objectBufferResources.coverageTexture;
            resources.published = true;
            bool textureArray = frameData.Get<UniversalCameraData>().cameraTargetDescriptor.dimension == TextureDimension.Tex2DArray;
            RecordInputPublication(renderGraph, resources, textureArray);
            PublishProduction(resources);
            if (!resources.demand.NeedsSelection || !objectBufferResources.HasRequiredTextures)
            {
                outlineIdentityPass.Record(renderGraph,frameData.Get<UniversalCameraData>(),resources,objectBufferResources);
                PublishProduction(resources);
                // 没有身份池就没有语义可解压：不产出、不报错（OB 自己的诊断会说为什么没有）。
                return;
            }

            // Native material lanes refine object coverage according to each catalog entry.
            bool surfaceEnabled = semanticResources.HasSemanticLanes;

            int laneCount = Mathf.Min(HoSemanticSchema.LaneCount, HoSemanticSchema.ResolvedLaneCount);
            if (laneCount <= 0)
            {
                return;
            }

            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            TextureDesc descriptor = CreateSelectionTextureDesc(cameraData.cameraTargetDescriptor);

            var selectionTextures = new TextureHandle[HoAttributeCompositeShaderConstants.SelectionTexturesPerResolve];
            for (int i = 0; i < selectionTextures.Length; i++)
            {
                descriptor.name = string.Format(HoAttributeCompositeShaderConstants.SelectionTextureFormat, i);
                selectionTextures[i] = renderGraph.CreateTexture(descriptor);
            }

            using (var builder = renderGraph.AddRasterRenderPass<ResolvePassData>("Ho Region Mask Selection Resolve", out ResolvePassData passData, ProfilingSampler))
            {
                passData.identityId0Texture = objectBufferResources.id0Texture;
                passData.identityId1Texture = objectBufferResources.id1Texture;
                passData.identityCoverageTexture = objectBufferResources.coverageTexture;
                passData.selectionTextures = selectionTextures;
                passData.material = resolveMaterial;
                passData.laneCount = laneCount;
                passData.inputFlags = new Vector4(resources.HasIdentityPool ? 1 : 0, 1, resources.HasGeometry ? 1 : 0, resources.HasOutline ? 1 : 0);
                passData.surfaceEnabled = surfaceEnabled;
                passData.surfaceOwnerTexture = semanticResources.semanticOwnerTexture;
                passData.surfaceLaneTextures = semanticResources.semanticLaneTextures;
                passData.correlated = semanticResources.HasCorrelatedSemantics && semanticResources.semanticSampleDomain.Matches(objectBufferResources.sampleDomain);
                passData.writtenCoverage = semanticResources.semanticWrittenCoverageTexture;
                passData.weightedCoverage = semanticResources.semanticWeightedCoverageTexture;
                passData.associationStatus = semanticResources.semanticAssociationStatusTexture;
                if (passData.correlated)
                {
                    builder.UseTexture(passData.writtenCoverage, AccessFlags.Read);
                    builder.UseTexture(passData.weightedCoverage, AccessFlags.Read);
                    builder.UseTexture(passData.associationStatus, AccessFlags.Read);
                }

                builder.UseTexture(passData.identityId0Texture, AccessFlags.Read);
                builder.UseTexture(passData.identityId1Texture, AccessFlags.Read);
                builder.UseTexture(passData.identityCoverageTexture, AccessFlags.Read);
                HoAttributeCompositeBindings.ReadSurfaceSemantics(builder, resources);
                if (surfaceEnabled)
                {
                    // 合成真的要读这几张：依赖显式声明，别靠全局名"看着像有"。
                    builder.UseTexture(passData.surfaceOwnerTexture, AccessFlags.Read);
                    for (int i = 0; i < passData.surfaceLaneTextures.Length; i++)
                    {
                        builder.UseTexture(passData.surfaceLaneTextures[i], AccessFlags.Read);
                    }
                }

                for (int i = 0; i < selectionTextures.Length; i++)
                {
                    builder.SetRenderAttachment(selectionTextures[i], i, AccessFlags.WriteAll);
                }

                builder.AllowGlobalStateModification(true);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (ResolvePassData data, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalTexture(HoObjectBufferShaderConstants.Id0TextureId, data.identityId0Texture);
                    context.cmd.SetGlobalTexture(HoObjectBufferShaderConstants.Id1TextureId, data.identityId1Texture);
                    context.cmd.SetGlobalTexture(HoObjectBufferShaderConstants.CoverageTextureId, data.identityCoverageTexture);
                    context.cmd.SetGlobalFloat(HoAttributeCompositeShaderConstants.LaneCountId, data.laneCount);
                    context.cmd.SetGlobalFloat(HoAttributeCompositeShaderConstants.ActiveId, 1.0f);
                    context.cmd.SetGlobalVector(HoAttributeCompositeShaderConstants.InputFlagsId, data.inputFlags);
                    SetSurfaceKeywords(data.material, data.surfaceEnabled);
                    if (data.correlated) data.material.EnableKeyword("_HO_CORRELATED_SEMANTIC");
                    else data.material.DisableKeyword("_HO_CORRELATED_SEMANTIC");
                    context.cmd.SetGlobalFloat(HoAttributeCompositeShaderConstants.PrecisionActiveId, data.correlated ? 1 : 0);
                    if (data.correlated)
                    {
                        context.cmd.SetGlobalTexture(HoAttributeCompositeShaderConstants.WrittenCoverageId, data.writtenCoverage);
                        context.cmd.SetGlobalTexture(HoAttributeCompositeShaderConstants.WeightedCoverageId, data.weightedCoverage);
                        context.cmd.SetGlobalTexture(HoAttributeCompositeShaderConstants.AssociationStatusId, data.associationStatus);
                    }
                    if (data.surfaceEnabled)
                    {
                        context.cmd.SetGlobalTexture(HoRegionMaskSemanticShaderConstants.SemanticOwnerTextureId, data.surfaceOwnerTexture);
                        for (int i = 0; i < data.surfaceLaneTextures.Length; i++)
                        {
                            context.cmd.SetGlobalTexture(HoRegionMaskSemanticShaderConstants.GetSemanticLaneTextureId(i), data.surfaceLaneTextures[i]);
                        }
                    }

                    Blitter.BlitTexture(context.cmd, data.identityId0Texture, new Vector4(1, 1, 0, 0), data.material, 0);
                });
            }

            PublishResources(resources, selectionTextures, laneCount, objectBufferResources, surfaceResources, semanticResources);
            outlineIdentityPass.Record(renderGraph,cameraData,resources,objectBufferResources);
            PublishProduction(resources);
        }

        private static void PublishProduction(HoAttributeCompositeRenderGraphResources r) =>
            HoAttributeCompositeProductionDiagnostics.Publish(r.demand, r.HasSelectionPool ? 4 : 0,
                r.HasSurfaceSemantics ? 5 : 0, r.HasCorrelatedSemantics ? 3 : 0, r.HasSurfaceAttributes ? 6 : 0,
                r.outlineInheritance ? 3 : 0, r.outlineInheritance && r.HasSelectionPool ? 4 : 0);

        private static void RecordInputPublication(RenderGraph graph, HoAttributeCompositeRenderGraphResources r, bool textureArray)
        {
            using (var builder = graph.AddRasterRenderPass<PublishPassData>("Ho Region Mask Publish Screen Inputs", out var data, ProfilingSampler))
            {
                data.inputFlags = r.InputFlags;
                data.geometryFlags = r.GeometryFlags;
                data.outlineInheritance = r.HasIdentityPool && r.outlineOwnerTexture.IsValid();
                // Standalone reflections may render before TextureXR's first-frame initialization.
                // The ordinary 2D default is initialized by the graph itself and is sufficient for 2D cameras.
                data.neutralSelection = textureArray ? graph.defaultResources.blackTextureXR : graph.defaultResources.blackTexture;
                builder.UseTexture(data.neutralSelection, AccessFlags.Read);
                Publish(builder, r.geometryCoverageTexture, HoAttributeCompositeShaderConstants.GeometryCoverageId);
                Publish(builder, r.geometryNormalDepthTexture, HoAttributeCompositeShaderConstants.GeometryNormalDepthId);
                Publish(builder, r.outlineCoverageTexture, HoAttributeCompositeShaderConstants.OutlineCoverageId);
                Publish(builder, r.outlineNormalDepthTexture, HoAttributeCompositeShaderConstants.OutlineNormalDepthId);
                Publish(builder, r.outlineOwnerTexture, HoAttributeCompositeShaderConstants.OutlineOwnerId);
                builder.AllowGlobalStateModification(true);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (PublishPassData d, RasterGraphContext c) =>
                {
                    c.cmd.SetGlobalVector(HoAttributeCompositeShaderConstants.InputFlagsId, d.inputFlags);
                    c.cmd.SetGlobalVector(HoAttributeCompositeShaderConstants.GeometryFlagsId, d.geometryFlags);
                    c.cmd.SetGlobalFloat(HoAttributeCompositeShaderConstants.InputsPublishedId, 1);
                    c.cmd.SetGlobalFloat(HoAttributeCompositeShaderConstants.ActiveId, 0);
                    c.cmd.SetGlobalFloat(HoAttributeCompositeShaderConstants.LaneCountId, 0);
                    c.cmd.SetGlobalFloat(HoAttributeCompositeShaderConstants.PrecisionActiveId, 0);
                    c.cmd.SetGlobalFloat(HoAttributeCompositeShaderConstants.RawInputsAvailableId,0);
                    c.cmd.SetGlobalFloat(HoAttributeCompositeShaderConstants.OutlineInheritanceActiveId,d.outlineInheritance ? 1 : 0);
                    foreach (int textureId in HoAttributeCompositeShaderConstants.SelectionTextureIds)
                        c.cmd.SetGlobalTexture(textureId, d.neutralSelection);
                });
            }
        }

        private static void Publish(IRasterRenderGraphBuilder builder, TextureHandle texture, int id)
        {
            if (!texture.IsValid()) return;
            builder.UseTexture(texture, AccessFlags.Read);
            builder.SetGlobalTextureAfterPass(texture, id);
        }

        /// <summary>把 Selection 池与身份池 / SB 数值面的引用一起发布（AC 架构 §0.1：句柄是引用，依赖各自声明）。</summary>
        private static void PublishResources(
            HoAttributeCompositeRenderGraphResources resources,
            TextureHandle[] selectionTextures,
            int laneCount,
            HoObjectBufferRenderGraphResources objectBufferResources,
            HoGeometryMaterialRenderGraphResources surfaceResources, HoRegionMaskSemanticResources semanticResources)
        {
            for (int i = 0; i < resources.selectionTextures.Length; i++)
            {
                resources.selectionTextures[i] = i < selectionTextures.Length ? selectionTextures[i] : TextureHandle.nullHandle;
            }

            resources.laneCount = laneCount;
            resources.identityId0Texture = objectBufferResources.id0Texture;
            resources.identityId1Texture = objectBufferResources.id1Texture;
            resources.identityCoverageTexture = objectBufferResources.coverageTexture;
            // `HoAC_Attribute` 的来源：SB 的数值面（Classification + owner）。语义 lane 关掉也照样发布 ——
            // 属性合成与语义 lane 是两条独立的通路。
            resources.surfaceClassificationTexture = surfaceResources.classificationTexture;
            resources.surfaceMaterialTexture = surfaceResources.materialTexture;
            resources.surfaceReflectionTexture = surfaceResources.reflectionTexture;
            resources.surfaceOwnerTexture = surfaceResources.ownerTexture;
            resources.surfaceValid = surfaceResources.HasRequiredTextures;
            resources.semanticOwnerTexture = semanticResources.semanticOwnerTexture;
            for (int i = 0; i < resources.semanticLaneTextures.Length; i++)
                resources.semanticLaneTextures[i] = semanticResources.semanticLaneTextures[i];
            resources.semanticValid = semanticResources.HasSemanticLanes;
            resources.semanticWrittenCoverageTexture = semanticResources.semanticWrittenCoverageTexture;
            resources.semanticWeightedCoverageTexture = semanticResources.semanticWeightedCoverageTexture;
            resources.semanticAssociationStatusTexture = semanticResources.semanticAssociationStatusTexture;
            resources.correlatedSemantics = semanticResources.HasCorrelatedSemantics && semanticResources.semanticSampleDomain.Matches(objectBufferResources.sampleDomain);
            resources.semanticPrecisionStatus = semanticResources.semanticPrecisionStatus;
        }

        /// <summary>
        /// 语义合成的变体开关：关掉 = **纯物体位**（没有 SB 语义 lane 时）。
        /// 单采样，所以只有一个关键字（采样数不再需要告诉 shader）。
        /// </summary>
        private static void SetSurfaceKeywords(Material material, bool surfaceEnabled)
        {
            if (material == null)
            {
                return;
            }

            if (surfaceEnabled)
            {
                material.EnableKeyword(HoAttributeCompositeShaderConstants.SurfaceKeyword);
            }
            else
            {
                material.DisableKeyword(HoAttributeCompositeShaderConstants.SurfaceKeyword);
            }
        }

        private static TextureDesc CreateSelectionTextureDesc(RenderTextureDescriptor cameraTextureDescriptor)
        {
            var descriptor = new TextureDesc(cameraTextureDescriptor.width, cameraTextureDescriptor.height)
            {
                format = GraphicsFormat.R8G8B8A8_UNorm,
                dimension = cameraTextureDescriptor.dimension,
                slices = cameraTextureDescriptor.volumeDepth,
                depthBufferBits = 0,
                msaaSamples = MSAASamples.None,
                clearBuffer = true,
                clearColor = Color.clear,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                bindTextureMS = false,
                useDynamicScale = cameraTextureDescriptor.useDynamicScale,
                useDynamicScaleExplicit = cameraTextureDescriptor.useDynamicScaleExplicit,
                vrUsage = cameraTextureDescriptor.vrUsage
            };
            return descriptor;
        }

        /// <summary>
        /// runtime catalog → GPU（AC 架构 §5：像素纹理每帧生产，catalog 只在变脏时重建）。
        /// 表很小（每条 16 B × ≤16），重建时上传一次即可；**按 LaneIndex 落位**，
        /// 不是按声明顺序 —— lane 是传输位，声明顺序不保证等于 lane 号。
        /// </summary>
        internal void UploadLaneCatalogIfNeeded()
        {
            if (catalogUploaded)
            {
                return;
            }

            IReadOnlyList<HoSemanticEntry> declarations = HoSemanticSchema.Declarations;
            int laneCount = 0;
            for (int i = 0; i < declarations.Count; i++)
            {
                laneCount = Mathf.Max(laneCount, declarations[i].laneIndex + 1);
            }

            laneCount = Mathf.Min(laneCount, HoSemanticSchema.MaxLanes);
            if (laneCount <= 0)
            {
                return;
            }

            if (laneBuffer == null || laneBuffer.count != laneCount)
            {
                laneBuffer?.Release();
                laneBuffer = new ComputeBuffer(laneCount, 16, ComputeBufferType.Structured);
            }

            var lanes = new uint[laneCount * 4];
            for (int i = 0; i < declarations.Count; i++)
            {
                HoSemanticEntry entry = declarations[i];
                if (entry.laneIndex < 0 || entry.laneIndex >= laneCount)
                {
                    continue;
                }

                int offset = entry.laneIndex * 4;
                lanes[offset + 0] = (uint)Mathf.Clamp(entry.semanticId, 0, 255);
                lanes[offset + 1] = (uint)Mathf.Clamp(entry.objectTagBit, 0, 31);
                lanes[offset + 2] = (uint)entry.sourceMode;
                lanes[offset + 3] = 0u;
            }

            laneBuffer.SetData(lanes);
            Shader.SetGlobalBuffer(HoAttributeCompositeShaderConstants.LaneBufferId, laneBuffer);
            Shader.SetGlobalFloat(HoAttributeCompositeShaderConstants.LaneCountId, laneCount);
            catalogUploaded = true;
        }
    }
}
