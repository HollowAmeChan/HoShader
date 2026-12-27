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

        internal static bool ShouldCapture(ChangeFrameRateState state, Camera camera, in HoPostRuntimeLayer runtime)
        {
            int rate = GetChangeFrameRateTargetFrameRate(runtime.settings);
            var clock = runtime.clock;
            bool cut = CameraOutput.HoCameraHistory.Changed(camera, ref state.cutVersion);
            bool reset = !state.isValid || state.targetFrameRate != rate || !ReferenceEquals(state.epoch, clock.epoch);
            state.epoch = clock.epoch;
            state.targetFrameRate = rate;
            if (clock.Bound)
            {
                // A jump cannot reconstruct an upstream camera image. Capture the first
                // available frame in a new bucket or on rewind, never a future frame.
                double bucket = clock.Bucket(rate);
                bool capture = reset || cut || clock.seconds < state.lastSeconds || state.bucket != bucket;
                state.lastSeconds = clock.seconds;
                state.bucket = bucket;
                return capture;
            }
            double now = Time.realtimeSinceStartupAsDouble;
            if (!reset && now < state.nextUpdateTime) return false;
            state.nextUpdateTime = now + 1.0 / rate;
            return true;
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

            if (ShouldCapture(state, cameraData.camera, runtimeLayer))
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

                state.isValid = true;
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
