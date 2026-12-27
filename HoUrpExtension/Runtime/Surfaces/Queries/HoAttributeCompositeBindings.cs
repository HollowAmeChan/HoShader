using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using HoUrpExtension.ObjectBuffer;

namespace HoUrpExtension.AttributeComposite
{
    internal static class HoAttributeCompositeBindings
    {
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

        public static void ReadQuery(IRasterRenderGraphBuilder builder, HoAttributeCompositeRenderGraphResources r,
            HoACQueryDescriptor query, bool intrinsicCoverage = false)
        {
            bool physical = query.Domain == HoACMaskDomain.Geometry && r.outlineInheritance;
            if (query.NeedsNamedSelection) ReadNamedSelections(builder, r);
            if (query.NeedsIdentity || intrinsicCoverage || query.NeedsSelection)
            {
                Read(builder, physical ? r.rawIdentityCoverageTexture : r.identityCoverageTexture);
                if (query.Kind == HoACQueryKind.Group || query.Kind == HoACQueryKind.Identity || query.NeedsNamedSelection)
                {
                    Read(builder, physical ? r.rawIdentityId0Texture : r.identityId0Texture);
                    Read(builder, physical ? r.rawIdentityId1Texture : r.identityId1Texture);
                }
            }
            if (query.NeedsSelection)
                foreach (TextureHandle texture in physical ? r.rawSelectionTextures : r.selectionTextures) Read(builder, texture);
            if (query.NeedsGeometry)
                Read(builder, r.geometryCoverageTexture.IsValid() ? r.geometryCoverageTexture : r.geometryNormalDepthTexture);
            if (query.NeedsOutline)
                Read(builder, r.outlineCoverageTexture.IsValid() ? r.outlineCoverageTexture : r.outlineNormalDepthTexture);
        }

        public static void Read(IRasterRenderGraphBuilder builder, TextureHandle texture)
        {
            if (texture.IsValid()) builder.UseTexture(texture, AccessFlags.Read);
        }

        internal static void ReadSurfaceSemantics(IRasterRenderGraphBuilder builder, HoAttributeCompositeRenderGraphResources resources)
        {
            if (resources.surfaceSemanticBindings.IsValid())
                builder.UseBuffer(resources.surfaceSemanticBindings, AccessFlags.Read);
        }

        internal static void BindLayer0Identity(RasterCommandBuffer cmd, TextureHandle texture) =>
            Bind(cmd, HoObjectBufferShaderConstants.Id0TextureId, texture);

        // Consumers evaluating many scopes in one draw need all ranked IDs and their weights.
        internal static void ReadIdentityPool(IRasterRenderGraphBuilder builder, HoAttributeCompositeRenderGraphResources r)
        {
            Read(builder, r.identityId0Texture);
            Read(builder, r.identityId1Texture);
            Read(builder, r.identityCoverageTexture);
        }

        internal static void BindIdentityPool(MaterialPropertyBlock properties, HoAttributeCompositeRenderGraphResources r)
        {
            properties.SetTexture(HoObjectBufferShaderConstants.Id0TextureId, (Texture)r.identityId0Texture);
            properties.SetTexture(HoObjectBufferShaderConstants.Id1TextureId, (Texture)r.identityId1Texture);
            properties.SetTexture(HoObjectBufferShaderConstants.CoverageTextureId, (Texture)r.identityCoverageTexture);
        }

        internal static void ReadNamedSelections(IRasterRenderGraphBuilder builder, HoAttributeCompositeRenderGraphResources resources)
        {
            if (resources.regionMembership.IsValid())
                builder.UseBuffer(resources.regionMembership, AccessFlags.Read);
        }

        // Only bind textures actually declared by this query. Flags and lane count are per-camera snapshots.
        public static void BindQuery(RasterCommandBuffer cmd, HoAttributeCompositeRenderGraphResources r,
            HoACQueryDescriptor query, bool intrinsicCoverage = false)
        {
            bool physical = query.Domain == HoACMaskDomain.Geometry && r.outlineInheritance;
            cmd.SetGlobalVector(HoAttributeCompositeShaderConstants.InputFlagsId, r.InputFlags);
            cmd.SetGlobalVector(HoAttributeCompositeShaderConstants.GeometryFlagsId, r.GeometryFlags);
            cmd.SetGlobalFloat(HoAttributeCompositeShaderConstants.InputsPublishedId, r.published ? 1 : 0);
            cmd.SetGlobalFloat(HoAttributeCompositeShaderConstants.LaneCountId, r.laneCount);
            if (query.NeedsIdentity || intrinsicCoverage || query.NeedsSelection)
            {
                Bind(cmd, HoObjectBufferShaderConstants.CoverageTextureId, physical ? r.rawIdentityCoverageTexture : r.identityCoverageTexture);
                if (query.Kind == HoACQueryKind.Group || query.Kind == HoACQueryKind.Identity || query.NeedsNamedSelection)
                {
                    Bind(cmd, HoObjectBufferShaderConstants.Id0TextureId, physical ? r.rawIdentityId0Texture : r.identityId0Texture);
                    Bind(cmd, HoObjectBufferShaderConstants.Id1TextureId, physical ? r.rawIdentityId1Texture : r.identityId1Texture);
                }
            }
            if (query.NeedsSelection)
                for (int i = 0; i < r.selectionTextures.Length; i++)
                    Bind(cmd, HoAttributeCompositeShaderConstants.SelectionTextureIds[i], physical ? r.rawSelectionTextures[i] : r.selectionTextures[i]);
            if (query.NeedsGeometry)
                Bind(cmd, r.geometryCoverageTexture.IsValid() ? HoAttributeCompositeShaderConstants.GeometryCoverageId :
                    HoAttributeCompositeShaderConstants.GeometryNormalDepthId,
                    r.geometryCoverageTexture.IsValid() ? r.geometryCoverageTexture : r.geometryNormalDepthTexture);
            if (query.NeedsOutline)
                Bind(cmd, r.outlineCoverageTexture.IsValid() ? HoAttributeCompositeShaderConstants.OutlineCoverageId :
                    HoAttributeCompositeShaderConstants.OutlineNormalDepthId,
                    r.outlineCoverageTexture.IsValid() ? r.outlineCoverageTexture : r.outlineNormalDepthTexture);
        }

        private static void Bind(RasterCommandBuffer cmd, int id, TextureHandle texture)
        {
            if (texture.IsValid()) cmd.SetGlobalTexture(id, texture);
        }
    }
}
