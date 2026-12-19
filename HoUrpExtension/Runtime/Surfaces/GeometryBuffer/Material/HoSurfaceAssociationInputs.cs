using HoUrpExtension.GeometryBuffer;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace HoUrpExtension.SurfaceBuffer
{
    // A borrowed input bundle, not another texture producer. This checks depth agreement,
    // not primitive identity; coplanar overlap and unsupported GB geometry need separate policy.
    internal readonly struct HoSurfaceAssociationInputs
    {
        private static readonly int StateId = Shader.PropertyToID("_HoSurfaceAssociationState");
        private static readonly int SurfaceDepthId = Shader.PropertyToID("_HoSurfaceAssociationSurfaceDepth");
        private static readonly int WriterId = Shader.PropertyToID("_HoSurfaceAssociationWriter");
        private static readonly int GeometryDepthId = Shader.PropertyToID("_HoSurfaceAssociationGeometryDepth");
        private static readonly int GeometryId = Shader.PropertyToID("_HoSurfaceAssociationGeometry");
        private readonly TextureHandle surfaceDepth, writer, geometryDepth, geometry, fallback;
        private readonly Vector4 state;

        private HoSurfaceAssociationInputs(TextureHandle surfaceDepth, TextureHandle writer,
            TextureHandle geometryDepth, TextureHandle geometry, TextureHandle fallback, Vector4 state)
        {
            this.surfaceDepth = surfaceDepth;
            this.writer = writer;
            this.geometryDepth = geometryDepth;
            this.geometry = geometry;
            this.fallback = fallback;
            this.state = state;
        }

        internal static HoSurfaceAssociationInputs Read(RenderGraph graph, ContextContainer frame, IBaseRenderGraphBuilder builder)
        {
            var sb = frame.GetOrCreate<HoGeometryMaterialRenderGraphResources>();
            var gb = frame.GetOrCreate<HoGeometryBufferRenderGraphResources>();
            bool surfacePresent = sb.depthTexture.IsValid() && sb.emissionTexture.IsValid();
            bool geometryPresent = gb.depthTexture.IsValid() && gb.normalDepthTexture.IsValid();
            bool sameDomain = false;
            if (surfacePresent && geometryPresent)
            {
                var s = graph.GetTextureDesc(sb.depthTexture);
                var g = graph.GetTextureDesc(gb.depthTexture);
                sameDomain = gb.rasterSamples == 1 && s.width == g.width && s.height == g.height
                    && s.dimension == g.dimension && s.slices == g.slices;
            }
            if (surfacePresent)
            {
                builder.UseTexture(sb.depthTexture);
                builder.UseTexture(sb.emissionTexture);
            }
            if (geometryPresent)
            {
                builder.UseTexture(gb.depthTexture);
                builder.UseTexture(gb.normalDepthTexture);
            }
            if (!surfacePresent || !geometryPresent)
                builder.UseTexture(graph.defaultResources.blackTexture);
            return new HoSurfaceAssociationInputs(sb.depthTexture, sb.emissionTexture, gb.depthTexture, gb.normalDepthTexture, graph.defaultResources.blackTexture,
                new Vector4(surfacePresent ? 1 : 0, geometryPresent ? 1 : 0, sameDomain ? 1 : 0, 0));
        }

        internal void Bind(RasterCommandBuffer cmd)
        {
            cmd.SetGlobalVector(StateId, state);
            cmd.SetGlobalTexture(SurfaceDepthId, state.x > .5f ? surfaceDepth : fallback);
            cmd.SetGlobalTexture(WriterId, state.x > .5f ? writer : fallback);
            cmd.SetGlobalTexture(GeometryDepthId, state.y > .5f ? geometryDepth : fallback);
            cmd.SetGlobalTexture(GeometryId, state.y > .5f ? geometry : fallback);
        }

        internal void Bind(ComputeCommandBuffer cmd, ComputeShader shader, int kernel)
        {
            cmd.SetComputeVectorParam(shader, StateId, state);
            // Compute kernels require all declared texture slots, even when an early-out makes them unused.
            cmd.SetComputeTextureParam(shader, kernel, SurfaceDepthId, state.x > .5f ? surfaceDepth : fallback);
            cmd.SetComputeTextureParam(shader, kernel, WriterId, state.x > .5f ? writer : fallback);
            cmd.SetComputeTextureParam(shader, kernel, GeometryDepthId, state.y > .5f ? geometryDepth : fallback);
            cmd.SetComputeTextureParam(shader, kernel, GeometryId, state.y > .5f ? geometry : fallback);
        }

    }
}
