using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.PostProcessing
{
    internal sealed partial class ColorEffects
    {
        private static int GetChangeFrameRateTargetFrameRate(HoPostLayer layer)
        {
            float value = layer.parameters0.x > 0.0f ? layer.parameters0.x : 12.0f;
            return Mathf.Clamp(Mathf.RoundToInt(value), 1, 60);
        }

        internal ChangeFrameRateState GetChangeFrameRateState(Camera camera, string layerId, RenderTextureDescriptor descriptor)
        {
            if (!changeFrameRateStates.TryGetValue((camera, layerId), out ChangeFrameRateState state))
            {
                state = new ChangeFrameRateState();
                changeFrameRateStates.Add((camera, layerId), state);
            }

            descriptor.depthBufferBits = 0;
            descriptor.depthStencilFormat = GraphicsFormat.None;
            descriptor.msaaSamples = 1;
            HoPostTextures.EnsureHdrDescriptor(ref descriptor);

            // History survives graph execution and belongs to this camera and layer.
            // Allocate only on creation or resize, independent of the transient URP pool.
            descriptor.bindMS = false;
            descriptor.memoryless = RenderTextureMemoryless.None;
            if (state.frozenTexture == null || !state.descriptor.Equals(descriptor))
            {
                state.Release();
                state.descriptor = descriptor;
                state.frozenTexture = RTHandles.Alloc(descriptor, FilterMode.Bilinear, TextureWrapMode.Clamp,
                    name: $"_HoPostHeld_{camera.GetInstanceID()}_{layerId}");
            }
            return state;
        }

        private static bool ShouldRefreshChangeFrameRateState(ChangeFrameRateState state, HoPostLayer layer, out int targetFrameRate, out double now)
        {
            targetFrameRate = GetChangeFrameRateTargetFrameRate(layer);
            now = Time.realtimeSinceStartupAsDouble;
            if (state.targetFrameRate != targetFrameRate)
            {
                state.targetFrameRate = targetFrameRate;
                state.nextUpdateTime = 0.0;
                state.isValid = false;
            }

            return !state.isValid || now >= state.nextUpdateTime;
        }

        private static void MarkChangeFrameRateStateRefreshed(ChangeFrameRateState state, int targetFrameRate, double now)
        {
            state.isValid = true;
            state.nextUpdateTime = now + (1.0 / Mathf.Max(1, targetFrameRate));
        }

        private TextureHandle RecordChangeFrameRateLayer(
            RenderGraph renderGraph,
            TextureHandle source,
            TextureHandle destination,
            HoPostRuntimeLayer runtimeLayer,
            int layerIndex,
            UniversalCameraData cameraData)
        {
            ChangeFrameRateState state = GetChangeFrameRateState(cameraData.camera, runtimeLayer.settings.Id, cameraData.cameraTargetDescriptor);
            TextureHandle frozenFrameTexture = renderGraph.ImportTexture(state.frozenTexture);

            if (ShouldRefreshChangeFrameRateState(state, runtimeLayer.settings, out int targetFrameRate, out double now))
            {
                using (var builder = renderGraph.AddRasterRenderPass<PassData>($"{_passName} Change Frame Rate Capture", out PassData passData, _profilingSampler))
                {
                    passData.source = source;
                    passData.layer = runtimeLayer.settings;
                    passData.material = runtimeLayer.material;
                    passData.passIndex = 0;

                    builder.UseTexture(source, AccessFlags.Read);
                    builder.SetRenderAttachment(frozenFrameTexture, 0, AccessFlags.WriteAll);
                    builder.AllowGlobalStateModification(true);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                    {
                        ApplyLayerProperties(data.layer, data.material);
                        Blitter.BlitTexture(context.cmd, data.source, new Vector4(1, 1, 0, 0), data.material, data.passIndex);
                    });
                }

                MarkChangeFrameRateStateRefreshed(state, targetFrameRate, now);
            }

            using (var builder = renderGraph.AddRasterRenderPass<PassData>($"{_passName} Change Frame Rate", out PassData passData, _profilingSampler))
            {
                passData.source = source;
                passData.frozenFrameTexture = frozenFrameTexture;
                passData.layer = runtimeLayer.settings;
                passData.material = runtimeLayer.material;
                passData.passIndex = 1;

                builder.UseTexture(source, AccessFlags.Read);
                builder.UseTexture(frozenFrameTexture, AccessFlags.Read);
                builder.SetRenderAttachment(destination, 0, AccessFlags.WriteAll);
                builder.AllowGlobalStateModification(true);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                {
                    ApplyLayerProperties(data.layer, data.material);
                    context.cmd.SetGlobalTexture(ColorShaderIDs.FrozenFrameTexId, data.frozenFrameTexture);
                    Blitter.BlitTexture(context.cmd, data.source, new Vector4(1, 1, 0, 0), data.material, data.passIndex);
                });
            }

            return destination;
        }

    }
}
