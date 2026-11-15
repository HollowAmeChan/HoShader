using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Connects the existing original DoF graph to this camera's live
    /// post-transparent HDR/depth. The profile's temporal reset branch is always
    /// selected; placeholder history/motion are never presented as game inputs.
    /// Add after EndfieldTransparentDepthRendererFeature and disable URP DoF.</summary>
    public sealed class EndfieldCameraNativeDepthOfFieldRendererFeature : ScriptableRendererFeature
    {
        [Serializable] public sealed class Settings
        {
            public ComputeShader cocDownsample, verticalNear, horizontalNear, seededNear, farComposition;
            public Shader copyShader;
        }
        public Settings settings = new Settings();
        public int LastExecutedCameraInstanceId { get; private set; }
        public int LastExecutedFrame { get; private set; } = -1;
        public int LastDispatchCount { get; private set; }
        public string LastStatus { get; private set; } = "Not rendered.";
        public int ActiveCameraStateCount => states.Count;
        readonly Dictionary<int, CameraState> states = new Dictionary<int, CameraState>();
        NativePass pass;

        public override void Create()
        {
            EndfieldCameraCapabilityResourceRetirement.Initialize();
            DisposeStates();
            if (settings == null) settings = new Settings();
            pass = new NativePass(this);
        }
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            PruneDestroyedCameras();
            Camera camera = renderingData.cameraData.camera;
            if (camera == null || camera.cameraType != CameraType.Game || renderingData.cameraData.renderType != CameraRenderType.Base) return;
            var source = camera.GetComponent<EndfieldCameraNativeDepthOfField>();
            if (source == null || !source.isActiveAndEnabled || !source.visualEnabled) return;
            if (settings.copyShader == null || settings.cocDownsample == null || settings.verticalNear == null || settings.horizontalNear == null
                || settings.seededNear == null || settings.farComposition == null)
            { LastStatus = source.LastStatus = "Assign all five original DoF compute modules and camera copy shader."; return; }
            renderer.EnqueuePass(pass);
        }
        protected override void Dispose(bool disposing) { DisposeStates(); }
        internal void RetireAllCameraStates() { DisposeStates(); }
        void PruneDestroyedCameras()
        {
            List<int> stale = null;
            foreach (var pair in states) if (pair.Value.camera == null) { if (stale == null) stale = new List<int>(); stale.Add(pair.Key); }
            if (stale == null) return;
            foreach (int id in stale) { var state = states[id]; states.Remove(id); Retire(state); }
        }
        void DisposeStates() { foreach (var state in states.Values) Retire(state); states.Clear(); }
        static void Retire(CameraState state)
        { if (state != null) EndfieldCameraCapabilityResourceRetirement.Retire(state, state.depth, state.hasGraphReferences); }

        sealed class CameraState : IDisposable
        {
            public readonly int width, height;
            public readonly Camera camera;
            public readonly byte[] profile;
            public readonly EndfieldNativeDepthOfFieldGraph graph;
            public readonly EndfieldNativeDepthOfFieldGraph.Inputs inputs;
            public readonly RenderTexture depth, scene, resetMotion, resetHistoryScene, resetHistoryCoC;
            public readonly RTHandle sceneHandle, depthHandle, outputHandle;
            public readonly Material copy;
            public bool hasGraphReferences;
            public readonly List<RTHandle> imports = new List<RTHandle>();
            readonly List<RenderTexture> owned = new List<RenderTexture>();
            readonly HashSet<Texture> wrapped = new HashSet<Texture>();
            bool disposed;
            public CameraState(Camera camera, Settings settings, byte[] profile160, int w, int h, EndfieldNativeDepthOfFieldGraph.Stage[] stages)
            {
                this.camera = camera; width = w; height = h; profile = (byte[])profile160.Clone();
                try
                {
                    copy = CoreUtils.CreateEngineMaterial(settings.copyShader);
                    depth = Target(w, h, GraphicsFormat.R32G32B32A32_SFloat, FilterMode.Point, "Live DoF raw depth");
                    scene = Target(w, h, GraphicsFormat.B10G11R11_UFloatPack32, FilterMode.Trilinear, "Live DoF HDR input");
                    resetMotion = Target(w, h, GraphicsFormat.R32G32B32A32_SFloat, FilterMode.Point, "DoF reset-only unused motion");
                    resetHistoryScene = Target(w / 2, h / 2, GraphicsFormat.B10G11R11_UFloatPack32, FilterMode.Point, "DoF reset-only unused history scene");
                    resetHistoryCoC = Target(w / 2, h / 2, GraphicsFormat.R16_SFloat, FilterMode.Point, "DoF reset-only unused history CoC");
                    graph = new EndfieldNativeDepthOfFieldGraph(new[] { settings.cocDownsample, settings.verticalNear,
                        settings.horizontalNear, settings.seededNear, settings.farComposition }, stages,
                        EndfieldNativeDepthOfFieldGraph.SamplerPolicy.PointClamp);
                    inputs = new EndfieldNativeDepthOfFieldGraph.Inputs { depth = depth, waterDepth = depth, scene = scene,
                        motion = resetMotion, previousDownScene = resetHistoryScene, previousDownCoC = resetHistoryCoC };
                    graph.Validate(inputs);
                    sceneHandle = Wrap(scene); depthHandle = Wrap(depth);
                    Wrap(resetMotion); Wrap(resetHistoryScene); Wrap(resetHistoryCoC);
                    int[] counts = { 1, 2, 1, 1, 3, 1, 1, 1, 2, 1, 1 };
                    for (int n = 0; n < 11; n++) for (int slot = 0; slot < counts[n]; slot++) Wrap(graph.GetOutput(107 + n, slot));
                    outputHandle = Find(graph.Output);
                }
                catch { Dispose(); throw; }
            }
            RTHandle Find(Texture texture)
            { foreach (RTHandle h in imports) if (ReferenceEquals(h.rt, texture)) return h; throw new InvalidOperationException("Missing DoF target wrapper."); }
            RTHandle Wrap(RenderTexture texture)
            {
                if (!wrapped.Add(texture)) return Find(texture);
                var handle = RTHandles.Alloc(texture, false); imports.Add(handle); return handle;
            }
            RenderTexture Target(int w, int h, GraphicsFormat format, FilterMode filter, string name)
            {
                var d = new RenderTextureDescriptor(w, h) { graphicsFormat = format, depthStencilFormat = GraphicsFormat.None,
                    msaaSamples = 1, volumeDepth = 1, dimension = TextureDimension.Tex2D, mipCount = 1,
                    useMipMap = false, autoGenerateMips = false, sRGB = false };
                var rt = new RenderTexture(d) { name = name, hideFlags = HideFlags.HideAndDontSave,
                    filterMode = filter, wrapMode = TextureWrapMode.Clamp, anisoLevel = 0, mipMapBias = 0 };
                owned.Add(rt); if (!rt.Create() || rt.graphicsFormat != format) throw new NotSupportedException("Required native DoF input format unavailable: " + format);
                return rt;
            }
            public void Dispose()
            {
                if (disposed) return; disposed = true;
                foreach (var wrapper in imports) wrapper?.Release(); imports.Clear();
                graph?.Dispose();
                CoreUtils.Destroy(copy);
                foreach (var target in owned) if (target != null) { target.Release(); CoreUtils.Destroy(target); }
                owned.Clear();
            }
        }

        sealed class NativePass : ScriptableRenderPass
        {
            readonly EndfieldCameraNativeDepthOfFieldRendererFeature owner;
            sealed class Data
            {
                public EndfieldCameraNativeDepthOfFieldRendererFeature owner;
                public EndfieldCameraNativeDepthOfField source;
                public CameraState state;
                public EndfieldNativeDepthOfFieldGraph.Stage[] stages;
                public TextureHandle color, depth;
                public int camera, frame;
                public bool aligned;
            }
            public NativePass(EndfieldCameraNativeDepthOfFieldRendererFeature owner)
            {
                this.owner = owner; requiresIntermediateTexture = true;
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }
            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var cameraData = frameData.Get<UniversalCameraData>();
                Camera camera = cameraData.camera;
                var source = camera != null ? camera.GetComponent<EndfieldCameraNativeDepthOfField>() : null;
                var resources = frameData.Get<UniversalResourceData>();
                if (source == null || !source.isActiveAndEnabled || !source.visualEnabled) return;
                try
                {
                    if (cameraData.renderType != CameraRenderType.Base || camera.cameraType != CameraType.Game || camera.orthographic
                        || cameraData.xr != null && cameraData.xr.enabled || camera.rect != new Rect(0, 0, 1, 1)
                        || cameraData.cameraTargetDescriptor.msaaSamples != 1 || resources.isActiveTargetBackBuffer
                        || !resources.activeColorTexture.IsValid() || !resources.cameraDepthTexture.IsValid())
                        throw new NotSupportedException("Native camera DoF requires a perspective non-XR non-MSAA full-viewport base camera with intermediate HDR and resolved depth.");
                    byte[] profile = source.capturedProfile160 != null ? source.capturedProfile160.bytes : null;
                    if (profile == null || profile.Length != 160) throw new ArgumentException("An original 160-byte DoF profile is required.");
                    int w = cameraData.cameraTargetDescriptor.width, h = cameraData.cameraTargetDescriptor.height;
                    bool align = w % 64 != 0 || h % 64 != 0;
                    if (align && !source.allowAlignedResolutionAdapter) throw new NotSupportedException("Native DoF dimensions must be divisible by64; explicitly opt in to aligned-resolution resampling.");
                    if (align) { w = (w + 63) / 64 * 64; h = (h + 63) / 64 * 64; }
                    Vector2? farRange = null;
                    if (source.adaptFarRangeToSubject)
                    {
                        if (source.subject == null) throw new ArgumentException("The explicit far-focus adapter requires the displayed character root.");
                        float end = camera.nearClipPlane;
                        Vector3 f = camera.transform.forward, p = camera.transform.position;
                        foreach (var r in source.subject.GetComponentsInChildren<Renderer>(true))
                        {
                            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                            Bounds b = r.bounds; Vector3 e = b.extents;
                            end = Mathf.Max(end, Vector3.Dot(b.center - p, f) + Mathf.Abs(f.x) * e.x + Mathf.Abs(f.y) * e.y + Mathf.Abs(f.z) * e.z);
                        }
                        end += Mathf.Max(0, source.subjectSharpPadding);
                        farRange = new Vector2(end, end + Mathf.Max(.1f, source.farTransitionLength));
                    }
                    var stages = BuildStages(camera, profile, w, h, farRange);
                    int id = camera.GetInstanceID();
                    if (!owner.states.TryGetValue(id, out var state) || state.camera != camera || state.width != w || state.height != h || !Equal(state.profile, profile))
                    {
                        var replacement = new CameraState(camera, owner.settings, profile, w, h, stages);
                        var previous = state; state = replacement; owner.states[id] = replacement;
                        Retire(previous);
                    }
                    var imported = new Dictionary<RTHandle, TextureHandle>();
                    foreach (var wrapper in state.imports) imported.Add(wrapper, renderGraph.ImportTexture(wrapper));
                    var output = imported[state.outputHandle];
                    state.hasGraphReferences = true;
                    EndfieldCameraCapabilityResourceRetirement.TrackGraphUse();
                    using (var builder = renderGraph.AddUnsafePass<Data>("Endfield live camera original DoF107–117 (temporal reset)", out var data))
                    {
                        data.owner = owner; data.source = source; data.state = state; data.stages = stages;
                        data.color = resources.activeColorTexture; data.depth = resources.cameraDepthTexture;
                        data.camera = id; data.frame = Time.frameCount; data.aligned = align;
                        builder.UseTexture(data.color, AccessFlags.Read); builder.UseTexture(data.depth, AccessFlags.Read);
                        foreach (var target in imported.Values) builder.UseTexture(target, AccessFlags.ReadWrite);
                        builder.AllowGlobalStateModification(true); builder.AllowPassCulling(false);
                        builder.SetRenderFunc((Data d, UnsafeGraphContext context) =>
                        {
                            var cmd = CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);
                            Blitter.BlitCameraTexture(cmd, d.color, d.state.sceneHandle, d.state.copy, 0);
                            Blitter.BlitCameraTexture(cmd, d.depth, d.state.depthHandle, d.state.copy, 1);
                            cmd.SetRenderTarget(d.state.resetMotion); cmd.ClearRenderTarget(false, true, new Color(.5f, .5f, 0, 0));
                            cmd.SetRenderTarget(d.state.resetHistoryScene); cmd.ClearRenderTarget(false, true, Color.black);
                            cmd.SetRenderTarget(d.state.resetHistoryCoC); cmd.ClearRenderTarget(false, true, Color.clear);
                            d.state.graph.RecordFrameConstants(cmd, d.stages);
                            d.state.graph.Record(cmd, d.state.inputs);
                            d.owner.LastExecutedCameraInstanceId = d.source.LastCameraInstanceId = d.camera;
                            d.owner.LastExecutedFrame = d.source.LastFrame = d.frame;
                            d.owner.LastDispatchCount = d.source.LastDispatches = d.state.graph.LastDispatchCount;
                            d.source.LastWidth = d.state.width; d.source.LastHeight = d.state.height;
                            d.source.LastUsedResolutionAdapter = d.aligned;
                            d.source.LastFarStart = BitConverter.ToSingle(d.stages[10].constant1, 32);
                            d.source.LastFarEnd = BitConverter.ToSingle(d.stages[10].constant1, 36);
                            d.owner.LastStatus = d.source.LastStatus = "Original107–117 arithmetic on current camera HDR/depth; explicit every-frame temporal reset and dry shared water-depth adapter. "
                                + (d.aligned ? "Aligned-resolution resampling active; no original pixel-parity claim." : "No resolution resampling.");
                        });
                    }
                    if (align)
                    {
                        var desc = renderGraph.GetTextureDesc(resources.activeColorTexture);
                        desc.name = "Endfield native DoF resolved camera size"; desc.clearBuffer = false;
                        desc.colorFormat = GraphicsFormat.B10G11R11_UFloatPack32;
                        desc.depthBufferBits = DepthBits.None; desc.msaaSamples = MSAASamples.None;
                        var resolved = renderGraph.CreateTexture(desc);
                        renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(output, resolved, state.copy, 0),
                            passName: "Endfield explicit DoF aligned-size resolve");
                        resources.cameraColor = resolved;
                    }
                    else resources.cameraColor = output;
                }
                catch (Exception error)
                {
                    bool changed = source.LastStatus != error.Message;
                    owner.LastStatus = source.LastStatus = error.Message;
                    if (changed) Debug.LogWarning("Endfield camera native DoF rejected: " + error.Message, source);
                }
            }
        }

        public static EndfieldNativeDepthOfFieldGraph.Stage[] BuildStages(Camera camera, byte[] captured160, int width, int height, Vector2? explicitFarRange = null)
        {
            if (camera == null || captured160 == null || captured160.Length != 160 || width < 64 || height < 64 || width % 64 != 0 || height % 64 != 0)
                throw new ArgumentException("Require a camera, original profile160 and explicit64-aligned dimensions.");
            byte[] profile = (byte[])captured160.Clone();
            for (int i = 0; i < 40; i++) if (!float.IsFinite(BitConverter.ToSingle(profile, 4 * i))) throw new ArgumentException("Nonfinite original DoF profile.");
            Put(profile, 52, 1); // Original Param3.y reset branch: no synthetic temporal reuse.
            if (explicitFarRange.HasValue)
            {
                Vector2 range = explicitFarRange.Value;
                if (!float.IsFinite(range.x) || !float.IsFinite(range.y) || range.x <= 0 || range.y <= range.x)
                    throw new ArgumentException("The explicit camera far-focus range must be finite, positive and increasing.");
                Put(profile, 32, range.x); Put(profile, 36, range.y);
            }
            Size(profile, 64, width / 2, height / 2); Size(profile, 80, width / 8, height / 8);
            byte[] globals = new byte[48]; Size(globals, 0, width, height);
            float near = camera.nearClipPlane, far = camera.farClipPlane;
            if (!(near > 0) || !(far > near)) throw new ArgumentException("Finite positive perspective clipping planes required.");
            float ratio = far / near;
            Vector4 z = SystemInfo.usesReversedZBuffer ? new Vector4(ratio - 1, 1, (ratio - 1) / far, 1 / far)
                : new Vector4(1 - ratio, ratio, (1 - ratio) / far, ratio / far);
            Put(globals, 32, z.x); Put(globals, 36, z.y); Put(globals, 40, z.z); Put(globals, 44, z.w);
            var stages = new EndfieldNativeDepthOfFieldGraph.Stage[11];
            for (int n = 0; n < 11; n++)
            {
                int divisor = n == 0 || n == 10 ? 1 : n == 2 || n == 3 ? 8 : 2;
                stages[n] = new EndfieldNativeDepthOfFieldGraph.Stage { observedEvent = 107 + n, width = width / divisor,
                    height = height / divisor, dispatchX = width / divisor / 8, dispatchY = height / divisor / 8, dispatchZ = 1,
                    constant0 = n == 0 ? Prefix(globals, 48) : n == 1 || n == 10 ? Prefix(globals, 16) : Prefix(profile, n == 2 || n == 3 ? 96 : 80),
                    constant1 = n == 0 ? Prefix(profile, 48) : n == 1 ? Prefix(profile, 80) : n == 10 ? Prefix(profile, 160) : null };
            }
            return stages;
        }
        static bool Equal(byte[] a, byte[] b) { if (a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }
        static byte[] Prefix(byte[] source, int count) { var result = new byte[count]; Buffer.BlockCopy(source, 0, result, 0, count); return result; }
        static void Size(byte[] bytes, int at, int width, int height) { Put(bytes, at, width); Put(bytes, at + 4, height); Put(bytes, at + 8, 1f / width); Put(bytes, at + 12, 1f / height); }
        static void Put(byte[] bytes, int at, float value) { byte[] data = BitConverter.GetBytes(value); Buffer.BlockCopy(data, 0, bytes, at, 4); }
    }
}
