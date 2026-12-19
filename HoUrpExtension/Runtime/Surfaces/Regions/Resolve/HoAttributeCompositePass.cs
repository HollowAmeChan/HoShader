using HoUrpExtension.GeometryBuffer;
using HoUrpExtension.ObjectBuffer;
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
            public Material material;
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
            outlineIdentityPass.Dispose();
            HoAttributeCompositeBindings.ResetGlobalState();
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (settings == null || !settings.enabled || resolveMaterial == null)
            {
                return;
            }

            HoObjectBufferRenderGraphResources objectBufferResources = frameData.GetOrCreate<HoObjectBufferRenderGraphResources>();
            HoAttributeCompositeRenderGraphResources resources = frameData.GetOrCreate<HoAttributeCompositeRenderGraphResources>();
            var cameraData = frameData.Get<UniversalCameraData>();
            resources.demand = HoAttributeCompositeConsumerRegistry.Freeze(cameraData.camera);
            var semanticResources = frameData.GetOrCreate<HoRegionMaskSemanticResources>();
            HoGeometryBufferRenderGraphResources geometry = frameData.GetOrCreate<HoGeometryBufferRenderGraphResources>();
            PublishInputs(resources, objectBufferResources, semanticResources);
            resources.geometryCoverageTexture = geometry.coverageTexture;
            resources.geometryNormalDepthTexture = geometry.normalDepthTexture;
            resources.outlineCoverageTexture = geometry.outlineCoverageTexture;
            resources.outlineNormalDepthTexture = geometry.outlineNormalDepthTexture;
            resources.outlineOwnerTexture = geometry.outlineOwnerTexture;
            resources.rawIdentityId0Texture = objectBufferResources.id0Texture;
            resources.rawIdentityId1Texture = objectBufferResources.id1Texture;
            resources.rawIdentityCoverageTexture = objectBufferResources.coverageTexture;
            resources.published = true;
            bool textureArray = cameraData.cameraTargetDescriptor.dimension == TextureDimension.Tex2DArray;
            RecordInputPublication(renderGraph, resources, textureArray);
            if (!resources.demand.NeedsSelection || !objectBufferResources.HasRequiredTextures)
            {
                outlineIdentityPass.Record(renderGraph, cameraData, resources, objectBufferResources);
                return;
            }

            // Native material lanes refine object coverage according to each catalog entry.
            bool surfaceEnabled = semanticResources.HasSemanticLanes;

            TextureDesc descriptor = CreateSelectionTextureDesc(cameraData.cameraTargetDescriptor);

            var selectionTextures = resources.selectionTextures;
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
                passData.material = resolveMaterial;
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
                    context.cmd.SetGlobalVectorArray(HoAttributeCompositeShaderConstants.LaneTableId, Lanes);
                    context.cmd.SetGlobalFloat(HoAttributeCompositeShaderConstants.LaneCountId, HoSemanticSchema.ResolvedLaneCount);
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

            resources.laneCount = HoSemanticSchema.ResolvedLaneCount;
            outlineIdentityPass.Record(renderGraph, cameraData, resources, objectBufferResources);
        }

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

        // Numeric material textures remain on HoGeometryMaterialRenderGraphResources.
        // Only the optional region inputs are forwarded to query consumers.
        private static void PublishInputs(
            HoAttributeCompositeRenderGraphResources resources,
            HoObjectBufferRenderGraphResources objectBufferResources,
            HoRegionMaskSemanticResources semanticResources)
        {
            resources.identityId0Texture = objectBufferResources.id0Texture;
            resources.identityId1Texture = objectBufferResources.id1Texture;
            resources.identityCoverageTexture = objectBufferResources.coverageTexture;
            resources.semanticOwnerTexture = semanticResources.semanticOwnerTexture;
            for (int i = 0; i < resources.semanticLaneTextures.Length; i++)
                resources.semanticLaneTextures[i] = semanticResources.semanticLaneTextures[i];
            resources.semanticValid = semanticResources.HasSemanticLanes;
            resources.semanticWrittenCoverageTexture = semanticResources.semanticWrittenCoverageTexture;
            resources.semanticWeightedCoverageTexture = semanticResources.semanticWeightedCoverageTexture;
            resources.semanticAssociationStatusTexture = semanticResources.semanticAssociationStatusTexture;
            resources.correlatedSemantics = semanticResources.HasCorrelatedSemantics && semanticResources.semanticSampleDomain.Matches(objectBufferResources.sampleDomain);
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

        // Single immutable table shared by all renderers. A vector array avoids a per-renderer
        // GPU buffer and cannot leave another camera bound to a disposed renderer's resources.
        private static readonly Vector4[] Lanes = BuildLaneTable();

        private static Vector4[] BuildLaneTable()
        {
            var table = new Vector4[HoSemanticSchema.ResolvedLaneCount];
            foreach (var entry in HoSemanticSchema.Declarations)
            {
                table[entry.laneIndex] = new Vector4(entry.semanticId, entry.objectTagBit, (int)entry.sourceMode, 0);
            }
            return table;
        }
    }
}
