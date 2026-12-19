using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.CameraOutput
{
    /// <summary>Output is in camera color space, before final encoding and screen-space overlays.</summary>
    public enum HoCameraColorStage
    {
        Program, BeforePost
    }

    /// <summary>
    /// Single-view URP 17 RenderGraph output with one copy per (base camera, size, stage).
    /// Acquire / release on the main thread outside rendering. Does not start a camera.
    /// </summary>
    public static class HoCameraOutput
    {
        static readonly List<OutputPass> Streams = new();
        public static int StreamCount => Streams.Count;
        static bool hooked;

        public sealed class Lease : IDisposable
        {
            OutputPass stream;
            internal Lease(OutputPass value)
            {
                stream = value;
                ++value.Leases;
            }
            public Camera Source => stream?.Source;
            public RenderTexture Image => stream?.Image;
            public ulong Count => stream?.Copies ?? 0;
            public bool Ready => Count != 0 && Image && Image.IsCreated();
            public bool Unavailable => stream == null || !stream.Source || !stream.Image || stream.Failed;
            public int Consumers => stream?.Leases ?? 0;
            public void Dispose()
            {
                var old = stream;
                stream = null;
                if (old != null && --old.Leases == 0)
                    Remove(old);
            }
        }

        public static Lease Acquire(Camera camera, int width, int height, HoCameraColorStage stage = HoCameraColorStage.Program)
        {
            if (!camera || camera.stereoEnabled || width < 1 || height < 1 ||
                width > SystemInfo.maxTextureSize || height > SystemInfo.maxTextureSize ||
                (camera.targetTexture && camera.targetTexture.dimension != TextureDimension.Tex2D) ||
                (camera.TryGetComponent<UniversalAdditionalCameraData>(out var data) && data.renderType != CameraRenderType.Base))
                return null;
            Collect();
            foreach (var slot in Streams)
                if (slot.Source == camera && slot.Stage == stage && slot.Image.width == width && slot.Image.height == height)
                    return new Lease(slot);
            var pass = new OutputPass(camera, width, height, stage);
            if (!pass.Image || !pass.Image.IsCreated())
            {
                pass.Close();
                return null;
            }
            Streams.Add(pass);
            if (!hooked)
            {
                RenderPipelineManager.beginCameraRendering += Queue;
                HoCameraHistory.ClearRequested += Clear;
                Application.quitting += ReleaseAll;
#if UNITY_EDITOR
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += ReleaseAll;
                UnityEditor.EditorApplication.quitting += ReleaseAll;
                UnityEditor.EditorApplication.playModeStateChanged += PlayModeChanged;
#endif
                hooked = true;
            }
            return new Lease(pass);
        }

        public static void Clear(Camera camera)
        {
            if (!camera)
                return;
            foreach (var slot in Streams)
                if (slot.Source == camera)
                    slot.ClearImage();
        }

        /// <summary>Clean up even if a source GameObject was destroyed before its screen.</summary>
        public static void Collect()
        {
            for (int i = Streams.Count - 1; i >= 0; i--)
                if (!Streams[i].Source || !Streams[i].Image)
                    Remove(Streams[i]);
        }

        static void Queue(ScriptableRenderContext context, Camera camera)
        {
            Collect();
            if (!camera || camera.cameraType != CameraType.Game || !UniversalRenderPipeline.asset)
                return;
            camera.TryGetComponent<UniversalAdditionalCameraData>(out var data);
            bool overlay = data && data.renderType == CameraRenderType.Overlay;
            foreach (var slot in Streams)
            {
                if (overlay)
                {
                    if (!slot.Source.TryGetComponent<UniversalAdditionalCameraData>(out var baseData) ||
                        baseData.cameraStack == null || !baseData.cameraStack.Contains(camera))
                        continue;
                }
                else if (slot.Source != camera)
                    continue;
                var renderer = data ? data.scriptableRenderer : UniversalRenderPipeline.asset.scriptableRenderer;
                if (renderer != null)
                    renderer.EnqueuePass(slot);
            }
        }

        static void Remove(OutputPass slot)
        {
            if (!Streams.Remove(slot))
                return;
            slot.Close();
            if (Streams.Count != 0 || !hooked)
                return;
            RenderPipelineManager.beginCameraRendering -= Queue;
            HoCameraHistory.ClearRequested -= Clear;
            Application.quitting -= ReleaseAll;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= ReleaseAll;
            UnityEditor.EditorApplication.quitting -= ReleaseAll;
            UnityEditor.EditorApplication.playModeStateChanged -= PlayModeChanged;
#endif
            hooked = false;
        }

#if UNITY_EDITOR
        static void PlayModeChanged(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode)
                ReleaseAll();
        }
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ReleaseAll()
        {
            for (int i = Streams.Count - 1; i >= 0; --i)
                Remove(Streams[i]);
        }

        internal sealed class OutputPass : ScriptableRenderPass
        {
            internal Camera Source;
            internal readonly HoCameraColorStage Stage;
            internal RenderTexture Image;
            internal int Leases;
            internal ulong Copies;
            internal bool Failed;
            RTHandle output;
            Material blit;
            int passIndex;

            sealed class Data
            {
                internal OutputPass owner;
                internal TextureHandle source;
                internal TextureHandle destination;
            }

            internal OutputPass(Camera camera, int w, int h, HoCameraColorStage stage)
            {
                Source = camera;
                Stage = stage;
                requiresIntermediateTexture = true;
                renderPassEvent = stage == HoCameraColorStage.BeforePost
                    ? (RenderPassEvent)((int)RenderPassEvent.BeforeRenderingPostProcessing - 1)
                    : (RenderPassEvent)((int)RenderPassEvent.AfterRendering - 1);
                profilingSampler = new ProfilingSampler("Ho Camera Output");
                var format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)
                    ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.Default;
                Image = new RenderTexture(w, h, 0, format)
                {
                    name = "Ho Camera Output",
                    hideFlags = HideFlags.HideAndDontSave,
                    useMipMap = true,
                    autoGenerateMips = true,
                    filterMode = FilterMode.Trilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    useDynamicScale = false
                };
                if (Image.Create())
                {
                    output = RTHandles.Alloc(Image);
                    ClearImage();
                }
            }

            internal void ClearImage()
            {
                if (!Image)
                    return;
                var prior = RenderTexture.active;
                try
                {
                    RenderTexture.active = Image;
                    GL.Clear(false, true, Color.black);
                }
                finally { RenderTexture.active = prior; }
                Copies = 0;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                var camera = frameData.Get<UniversalCameraData>();
                if (!Source || !Image || output == null || !camera.resolveFinalTarget)
                    return;
                var root = camera.renderType == CameraRenderType.Overlay ? camera.baseCamera : camera.camera;
                if (root != Source)
                    return;
                var resources = frameData.Get<UniversalResourceData>();
                if (!blit)
                {
                    blit = Blitter.GetBlitMaterial(TextureDimension.Tex2D);
                    passIndex = blit ? blit.FindPass("Bilinear") : -1;
                }
                Failed = passIndex < 0 || Source.targetTexture == Image || camera.camera.stereoEnabled ||
                    resources.isActiveTargetBackBuffer || !resources.activeColorTexture.IsValid();
                if (Failed)
                    return;
                if (!Image.IsCreated() && !Image.Create())
                {
                    Failed = true;
                    return;
                }
                using var builder = graph.AddRasterRenderPass<Data>("Ho Camera Output", out var data, profilingSampler);
                data.owner = this;
                data.source = resources.activeColorTexture;
                data.destination = graph.ImportTexture(output);
                builder.UseTexture(data.source, AccessFlags.Read);
                builder.SetRenderAttachment(data.destination, 0, AccessFlags.WriteAll);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (Data pass, RasterGraphContext ctx) =>
                {
                    var slot = pass.owner;
                    Blitter.BlitTexture(ctx.cmd, pass.source, new Vector4(1, 1, 0, 0), slot.blit, slot.passIndex);
                    ++slot.Copies;
                });
            }

            internal void Close()
            {
                output?.Release();
                output = null;
                if (Image)
                {
                    Image.Release();
                    CoreUtils.Destroy(Image);
                }
                Image = null;
                Source = null;
                blit = null;
                Copies = 0;
            }
        }
    }
}
