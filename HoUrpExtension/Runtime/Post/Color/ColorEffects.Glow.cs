using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace HoUrpExtension.PostProcessing
{
    internal sealed partial class ColorEffects
    {

        static readonly int GlowSourceId = Shader.PropertyToID("_BlitTexture");
        static readonly int GlowScaleBiasId = Shader.PropertyToID("_BlitScaleBias");

        private TextureHandle RecordGlowLayer(
            RenderGraph renderGraph,
            TextureHandle source,
            TextureHandle destination,
            HoPostRuntimeLayer runtimeLayer,
            int layerIndex)
        {
            TextureDesc sourceDesc = renderGraph.GetTextureDesc(source);
            HoPostLayer layer = runtimeLayer.settings;
            Material material = runtimeLayer.material;

            float radius = Mathf.Clamp(layer.parameters0.z, 0.0f, 12.0f);
            if (Mathf.RoundToInt(layer.parameters0.w) == 3 &&
                layer.materialOverride == null && layer.shaderOverride == null &&
                material.FindPass("Ho Glow Add") == 6 && sourceDesc.width > 0 && sourceDesc.height > 0)
                return RecordGlowPyramid(renderGraph, source, destination, material, layer, sourceDesc);
            int mode = Mathf.Clamp(Mathf.RoundToInt(layer.parameters0.w), 0, 2);
            int downScale = radius > 0.75f ? 2 : 1;
            int iterations = Mathf.Clamp(2 + Mathf.RoundToInt(radius * 1.25f), 2, 10);
            // On DX12 the old shared material left the final composite radius on every draw.
            // Preserve that visible footprint at zero stops. Freeze the actual step per draw
            // so animated spread and directional extent cannot overwrite each other.
            bool builtIn = layer.materialOverride == null && layer.shaderOverride == null;
            float spread = radius * (builtIn ? Mathf.Pow(2f, Mathf.Clamp(layer.parameters2.z, -3, 2)) : 1);

            TextureDesc glowDesc = sourceDesc;
            glowDesc.name = $"_HoPostGlow_{layerIndex}";
            glowDesc.width = Mathf.Max(1, sourceDesc.width / downScale);
            glowDesc.height = Mathf.Max(1, sourceDesc.height / downScale);
            glowDesc.clearBuffer = false;
            glowDesc.depthBufferBits = 0;
            HoPostTextures.EnsureHdrTextureDesc(ref glowDesc);

            TextureHandle glowA = renderGraph.CreateTexture(glowDesc);
            TextureHandle glowB = renderGraph.CreateTexture(glowDesc);
            TextureHandle current = AddGlowPass(renderGraph, source, glowA, material, 0, radius, runtimeLayer.settings, _profilingSampler, _passName);
            TextureHandle next = glowB;

            for (int i = 0; i < iterations; i++)
            {
                TextureHandle passSource = current;
                TextureHandle passDestination = next;
                current = AddGlowPass(renderGraph, passSource, passDestination, material, 1, spread, runtimeLayer.settings, _profilingSampler, _passName);
                next = passSource;
            }

            if (mode != 0)
            {
                TextureHandle passSource = current;
                TextureHandle passDestination = next;
                float angle = mode == 2 ? layer.parameters2.y : 0.0f;
                float extent = builtIn && mode == 2 && layer.parameters3.x > .5f
                    ? Mathf.Clamp(layer.parameters3.y, 0, 128) / downScale
                    : radius;
                current = AddGlowPass(renderGraph, passSource, passDestination, material, 2, extent, runtimeLayer.settings,
                    _profilingSampler, _passName, default, angle);
            }

            return AddGlowPass(renderGraph, source, destination, material, 3, radius, runtimeLayer.settings, _profilingSampler, _passName, current);
        }

        // Successive half-resolution levels. The fractional octave changes the
        // reconstruction footprint, so an animated diffusion can cross an octave.
        private TextureHandle RecordGlowPyramid(RenderGraph graph, TextureHandle source, TextureHandle destination,
            Material material, HoPostLayer layer, TextureDesc desc)
        {
            int w = Mathf.Max(1, desc.width / 2), h = Mathf.Max(1, desc.height / 2);
            float octaves = Mathf.Log(Mathf.Max(w, h), 2) + Mathf.Clamp(layer.parameters0.z, 0, 12) - 10;
            int maxLevels = Mathf.RoundToInt(layer.parameters2.w);
            int count = Mathf.Clamp(Mathf.FloorToInt(octaves), 1, maxLevels > 0 ? Mathf.Min(maxLevels, 12) : 12);
            float footprint = (.5f + Mathf.Repeat(octaves, 1)) * .5f *
                Mathf.Pow(2f, Mathf.Clamp(layer.parameters2.z, -3, 2));
            desc.clearBuffer = false;
            desc.depthBufferBits = DepthBits.None;
            desc.msaaSamples = MSAASamples.None;
            desc.bindTextureMS = false;
            desc.filterMode = FilterMode.Bilinear;
            // The pyramid needs non-negative RGB only. Keep the final source alpha in the full-size composite.
            const GraphicsFormat packed = GraphicsFormat.B10G11R11_UFloatPack32;
            if (SystemInfo.IsFormatSupported(packed, GraphicsFormatUsage.Render))
                desc.colorFormat = packed;
            else
                HoPostTextures.EnsureHdrTextureDesc(ref desc);

            System.Span<TextureHandle> mips = stackalloc TextureHandle[12];
            var low = source;
            int depth = 0;
            for (int i = 0; i < count; i++)
            {
                desc.width = w;
                desc.height = h;
                desc.name = "_HoPostGlowDown";
                var down = graph.CreateTexture(desc);
                low = AddGlowPass(graph, low, down, material, i == 0 ? 4 : 5, 1, layer, _profilingSampler, "Ho Post Down");
                mips[depth++] = low;
                if (w == 1 && h == 1) break;
                w = Mathf.Max(1, w / 2);
                h = Mathf.Max(1, h / 2);
            }
            for (int i = depth - 2; i >= 0; --i)
            {
                desc = graph.GetTextureDesc(mips[i]);
                desc.name = "_HoPostGlowUp";
                var up = graph.CreateTexture(desc);
                low = AddGlowPass(graph, low, up, material, 6, footprint, layer, _profilingSampler, "Ho Post Up", mips[i]);
            }
            return AddGlowPass(graph, source, destination, material, 3, 0, layer, _profilingSampler, _passName, low);
        }

        private TextureHandle AddGlowPass(
            RenderGraph renderGraph,
            TextureHandle source,
            TextureHandle destination,
            Material material,
            int passIndex,
            float radius,
            HoPostLayer layer,
            ProfilingSampler passProfilingSampler,
            string label,
            TextureHandle bloomTexture = default,
            float angle = 0.0f)
        {
            using (var builder = renderGraph.AddRasterRenderPass<PassData>($"{label} Glow", out PassData passData, passProfilingSampler))
            {
                passData.source = source;
                passData.originalTexture = source;
                passData.layer = layer;
                passData.material = material;
                passData.passIndex = Mathf.Max(0, passIndex);
                passData.radius = radius;
                passData.angle = angle;
                passData.bloomTexture = bloomTexture;

                builder.UseTexture(source, AccessFlags.Read);
                builder.SetRenderAttachment(destination, 0, AccessFlags.WriteAll);
                builder.AllowGlobalStateModification(true);
                builder.AllowPassCulling(false);

                if (bloomTexture.IsValid())
                {
                    builder.UseTexture(bloomTexture, AccessFlags.Read);
                    builder.SetGlobalTextureAfterPass(bloomTexture, ColorShaderIDs.BloomTexId);
                }

                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                {
                    ApplyLayerProperties(data.layer, data.material);
                    var block = context.renderGraphPool.GetTempMaterialPropertyBlock();
                    block.SetTexture(GlowSourceId, (Texture)data.source);
                    block.SetVector(GlowScaleBiasId, new Vector4(1, 1, 0, 0));
                    block.SetFloat(ColorShaderIDs.RadiusId, data.radius);
                    block.SetFloat(ColorShaderIDs.AngleId, data.angle);
                    if (data.bloomTexture.IsValid())
                    {
                        context.cmd.SetGlobalTexture(ColorShaderIDs.OriginalTexId, data.originalTexture);
                        context.cmd.SetGlobalTexture(ColorShaderIDs.BloomTexId, data.bloomTexture);
                    }

                    CoreUtils.DrawFullScreen(context.cmd, data.material, block, data.passIndex);
                });
            }

            return destination;
        }
    }
}
