using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Coefficients for this camera's graph only. A receiver must declare
    /// its read; no scalar AO, global shader binding or camera-color replacement.</summary>
    public sealed class EndfieldNativeVisibilitySHProduct : ContextItem
    {
        public TextureHandle Coefficients { get; internal set; }
        public int CameraInstanceId { get; internal set; }
        public int SubmissionSerial { get; internal set; }
        public bool IsValid => Coefficients.IsValid();
        public override void Reset()
        {
            Coefficients = TextureHandle.nullHandle;
            CameraInstanceId = 0;
            SubmissionSerial = 0;
        }
    }

    /// <summary>
    /// Explicit fixed-contract native69 submission. The caller supplies the current
    /// full depth copy, source oct normals, original sphere/LUT, current constants,
    /// and an already populated half depth/stencil. This submission preserves that
    /// depth/stencil, clears only SH color, and executes the ten-capsule producer.
    /// It owns its raster constants and non-owning RT wrappers; the caller retains
    /// textures/mesh and this object until execution and GPU readers finish.
    /// Dynamic capsule repacking and source68/stencil production remain upstream.
    /// </summary>
    public sealed class EndfieldNativeVisibilitySHSubmission : IDisposable
    {
        public enum SubmissionState { Ready, Armed, Declared, CommandsRecorded, Rejected, Disposed }
        static readonly Dictionary<int, EndfieldNativeVisibilitySHSubmission> Pending = new Dictionary<int, EndfieldNativeVisibilitySHSubmission>();
        readonly Camera camera;
        readonly int cameraId;
        readonly RenderTexture fullDepth, normals, halfDepthStencil, output;
        readonly Texture2D lut;
        readonly Mesh sphere;
        readonly bool nativeFrontCounterClockwise, priorInvertCulling;
        readonly RTHandle[] wrappers = new RTHandle[5];
        EndfieldNativeVisibilitySHRaster raster;
        bool graphPending;
        EndfieldNativeVisibilitySHProduct declaredProduct;
        public SubmissionState State { get; private set; } = SubmissionState.Ready;
        public string Rejection { get; private set; }
        public int SubmissionSerial { get; private set; }
        public int RecordCalls { get; private set; }
        public int RegisteredPassCount { get; private set; }
        public int LastUniqueImports { get; private set; }
        public bool IsRenderGraphPending => graphPending;
        public Camera OwnerCamera => camera;

        public EndfieldNativeVisibilitySHSubmission(Camera camera, Shader shader, byte[][] constants,
            RenderTexture fullResolutionDepthCopy, RenderTexture octahedralNormals, Texture2D originalLogShLut,
            Mesh originalSphere, RenderTexture populatedHalfDepthStencil, RenderTexture coefficients,
            bool nativeFrontCounterClockwise, bool callerPriorInvertCulling)
        {
            if (camera == null) throw new ArgumentNullException(nameof(camera));
            this.camera = camera; cameraId = camera.GetInstanceID();
            fullDepth = fullResolutionDepthCopy; normals = octahedralNormals; lut = originalLogShLut;
            sphere = originalSphere; halfDepthStencil = populatedHalfDepthStencil; output = coefficients;
            this.nativeFrontCounterClockwise = nativeFrontCounterClockwise;
            priorInvertCulling = callerPriorInvertCulling;
            ValidateResources();
            try
            {
                raster = new EndfieldNativeVisibilitySHRaster(shader, constants, fullDepth, normals, lut);
                wrappers[0] = RTHandles.Alloc(fullDepth, false);
                wrappers[1] = RTHandles.Alloc(normals, false);
                wrappers[2] = RTHandles.Alloc(lut);
                wrappers[3] = RTHandles.Alloc(halfDepthStencil, false);
                wrappers[4] = RTHandles.Alloc(output, false);
            }
            catch { ReleaseOwned(); throw; }
        }

        static void RequireColor(RenderTexture texture, int width, int height, GraphicsFormat format, string label)
        {
            if (texture == null || !texture.IsCreated() || texture.width != width || texture.height != height
                || texture.graphicsFormat != format || texture.depthStencilFormat != GraphicsFormat.None
                || texture.dimension != TextureDimension.Tex2D || texture.volumeDepth != 1 || texture.mipmapCount != 1
                || texture.antiAliasing != 1 || texture.sRGB || texture.bindTextureMS || texture.useDynamicScale
                || texture.memorylessMode != RenderTextureMemoryless.None)
                throw new ArgumentException("Require a live exact-format single-mip linear color target: " + label);
        }

        void ValidateResources()
        {
            if (camera == null) throw new InvalidOperationException("The visibility camera no longer exists.");
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11 || !SystemInfo.usesReversedZBuffer)
                throw new NotSupportedException("This native VisibilitySH route requires calibrated reversed-Z D3D11.");
            RequireColor(fullDepth, 2560, 1600, GraphicsFormat.R32_SFloat, "copied full depth");
            RequireColor(normals, 2560, 1600, GraphicsFormat.A2B10G10R10_UNormPack32, "source oct normals");
            RequireColor(output, 1280, 800, GraphicsFormat.R16G16B16A16_SFloat, "SH coefficients");
            if (ReferenceEquals(fullDepth, normals) || ReferenceEquals(output, fullDepth) || ReferenceEquals(output, normals)
                || ReferenceEquals(output, halfDepthStencil)) throw new ArgumentException("Visibility inputs and SH output must not alias.");
            if (halfDepthStencil == null || !halfDepthStencil.IsCreated() || halfDepthStencil.width != 1280 || halfDepthStencil.height != 800
                || halfDepthStencil.graphicsFormat != GraphicsFormat.None || halfDepthStencil.depthStencilFormat != GraphicsFormat.D32_SFloat_S8_UInt
                || halfDepthStencil.dimension != TextureDimension.Tex2D || halfDepthStencil.volumeDepth != 1 || halfDepthStencil.mipmapCount != 1
                || halfDepthStencil.antiAliasing != 1 || halfDepthStencil.sRGB || halfDepthStencil.bindTextureMS || halfDepthStencil.useDynamicScale
                || halfDepthStencil.memorylessMode != RenderTextureMemoryless.None)
                throw new ArgumentException("Supply the populated original half D32S8; this feature never fabricates depth or stencil.");
            if (lut == null || lut.width != 256 || lut.height != 1 || lut.mipmapCount != 1 || lut.graphicsFormat != GraphicsFormat.R8G8B8A8_UNorm
                || lut.dimension != TextureDimension.Tex2D || lut.filterMode != FilterMode.Bilinear || lut.wrapModeU != TextureWrapMode.Clamp
                || lut.wrapModeV != TextureWrapMode.Clamp || lut.wrapModeW != TextureWrapMode.Clamp || lut.anisoLevel != 0 || lut.mipMapBias != 0)
                throw new ArgumentException("Supply the original one-mip linear Log-SH LUT with the validated LinearClamp policy.");
            if (sphere == null || sphere.vertexCount != 79 || sphere.subMeshCount != 1 || sphere.GetTopology(0) != MeshTopology.Triangles
                || sphere.GetIndexCount(0) != 336) throw new ArgumentException("Supply the verified original VisibilitySH sphere.");
            var submesh = sphere.GetSubMesh(0); var bounds = new Bounds(Vector3.zero, Vector3.one);
            if (submesh.firstVertex != 0 || submesh.vertexCount != 79 || submesh.baseVertex != 0 || submesh.indexStart != 0
                || submesh.indexCount != 336 || submesh.bounds != bounds || sphere.bounds != bounds)
                throw new ArgumentException("Preserve the original explicit VisibilitySH sphere extent and bounds.");
        }

        public void Arm()
        {
            if (State != SubmissionState.Ready && State != SubmissionState.CommandsRecorded)
                throw new InvalidOperationException("Finish or cancel the prior visibility submission before arming.");
            try { ValidateResources(); } catch (Exception error) { Reject(error.Message); throw; }
            if (Pending.ContainsKey(cameraId)) throw new InvalidOperationException("This camera already has an armed VisibilitySH submission.");
            SubmissionSerial++; Rejection = null; LastUniqueImports = 0;
            Pending.Add(cameraId, this); State = SubmissionState.Armed;
        }

        public void CancelPending()
        {
            if (State != SubmissionState.Armed) return;
            if (Pending.TryGetValue(cameraId, out var prior) && ReferenceEquals(prior, this)) Pending.Remove(cameraId);
            State = SubmissionState.Ready;
        }

        internal static bool HasPending(Camera camera) => camera != null && Pending.TryGetValue(camera.GetInstanceID(), out var prior)
            && ReferenceEquals(prior.camera, camera) && prior.State == SubmissionState.Armed;
        internal static EndfieldNativeVisibilitySHSubmission Take(Camera camera)
        {
            if (!HasPending(camera)) return null;
            var prior = Pending[camera.GetInstanceID()]; Pending.Remove(camera.GetInstanceID()); return prior;
        }

        internal void Declare(RenderGraph renderGraph, ContextContainer frameData)
        {
            EndfieldNativeVisibilitySHProduct product = null;
            try
            {
                product = frameData.GetOrCreate<EndfieldNativeVisibilitySHProduct>(); product.Reset();
                if (State != SubmissionState.Armed) throw new InvalidOperationException("The VisibilitySH submission is not armed.");
                ValidateResources();
                var data = frameData.Get<UniversalCameraData>();
                if (!ReferenceEquals(data.camera, camera) || data.renderType != CameraRenderType.Base || data.xr != null && data.xr.enabled
                    || data.cameraTargetDescriptor.width != 2560 || data.cameraTargetDescriptor.height != 1600
                    || data.cameraTargetDescriptor.msaaSamples != 1 || camera.rect != new Rect(0, 0, 1, 1))
                    throw new InvalidOperationException("Require the matching native-size non-XR, non-MSAA base camera and full viewport.");
                // ImportTexture may retain a wrapper before it throws. Keep ownership
                // from the first attempted import until callback or owner acknowledgement.
                graphPending = true;
                var handles = new TextureHandle[5];
                for (int i = 0; i < handles.Length; i++) handles[i] = renderGraph.ImportTexture(wrappers[i]);
                LastUniqueImports = handles.Length;
                using (var builder = renderGraph.AddUnsafePass<PassData>("Endfield native VisibilitySH69", out var pass))
                {
                    RegisteredPassCount++; State = SubmissionState.Declared; pass.frame = this;
                    for (int i = 0; i < 4; i++) builder.UseTexture(handles[i], AccessFlags.Read);
                    builder.UseTexture(handles[4], AccessFlags.Write);
                    builder.AllowPassCulling(false); builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc((PassData p, UnsafeGraphContext context) => p.frame.Record(CommandBufferHelpers.GetNativeCommandBuffer(context.cmd)));
                }
                declaredProduct = product; product.Coefficients = handles[4]; product.CameraInstanceId = cameraId; product.SubmissionSerial = SubmissionSerial;
            }
            catch (Exception error)
            {
                product?.Reset(); Reject(error.Message);
                // Registered failed passes may still retain imports. Keep ownership
                // until the host has unwound its graph; never release during failure.
                if (graphPending) throw;
            }
        }

        sealed class PassData { public EndfieldNativeVisibilitySHSubmission frame; }
        void Record(CommandBuffer commands)
        {
            bool cullingChanged = false;
            try
            {
                if (State != SubmissionState.Declared) throw new InvalidOperationException("The visibility submission was already consumed.");
                ValidateResources();
                commands.SetRenderTarget(new RenderTargetIdentifier(output), new RenderTargetIdentifier(halfDepthStencil));
                commands.SetViewport(new Rect(0, 0, 1280, 800));
                commands.ClearRenderTarget(false, true, Color.clear);
                commands.SetInvertCulling(EndfieldNativeVisibilitySHRaster.D3D11InvertCullingForNativeFront(nativeFrontCounterClockwise));
                cullingChanged = true;
                raster.RecordCapsules(commands, sphere);
                RecordCalls++; State = SubmissionState.CommandsRecorded;
            }
            catch (Exception error) { Reject(error.Message); throw; }
            finally
            {
                try { if (cullingChanged) commands.SetInvertCulling(priorInvertCulling); }
                finally { graphPending = false; declaredProduct = null; }
            }
        }

        void Reject(string reason)
        {
            if (Pending.TryGetValue(cameraId, out var prior) && ReferenceEquals(prior, this)) Pending.Remove(cameraId);
            declaredProduct?.Reset(); Rejection = reason; State = SubmissionState.Rejected;
        }
        void ReleaseOwned()
        {
            for (int i = 0; i < wrappers.Length; i++) { wrappers[i]?.Release(); wrappers[i] = null; }
            raster?.Dispose(); raster = null;
        }
        /// <summary>
        /// Recover a declared submission whose owning renderer failed before its
        /// execution callback. Call only after that renderer has discarded/unwound
        /// the graph and all GPU work that can reference these imports has retired.
        /// This is an explicit ownership acknowledgement, not a graph cancellation
        /// or GPU wait. The rejected submission can then be disposed, never rearmed.
        /// </summary>
        public void AcknowledgeDiscardedGraph()
        {
            if (!graphPending || State != SubmissionState.Declared && State != SubmissionState.Rejected)
                throw new InvalidOperationException("Only the owner of an unwound pending graph may acknowledge its discard.");
            Reject("The owner acknowledged that the discarded graph and its GPU references have finished.");
            graphPending = false; declaredProduct = null;
        }
        public void Dispose()
        {
            if (State == SubmissionState.Disposed) return;
            if (graphPending) throw new InvalidOperationException("Keep visibility imports until the registered graph completes.");
            CancelPending(); ReleaseOwned(); State = SubmissionState.Disposed;
        }
    }

    /// <summary>Optional URP17 scheduling for the native69 SH producer. Source58/68,
    /// exact normal/stencil, capsule animation and receiver composition are explicit
    /// caller duties. Base surface materials have no dependency on this feature.</summary>
    public sealed class EndfieldNativeVisibilitySHRendererFeature : ScriptableRendererFeature
    {
        sealed class NativePass : ScriptableRenderPass
        {
            public NativePass() { renderPassEvent = RenderPassEvent.BeforeRenderingOpaques; }
            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                EndfieldNativeVisibilitySHSubmission.Take(frameData.Get<UniversalCameraData>().camera)?.Declare(renderGraph, frameData);
            }
        }
        NativePass pass;
        public override void Create() { pass = new NativePass(); }
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (EndfieldNativeVisibilitySHSubmission.HasPending(renderingData.cameraData.camera)) renderer.EnqueuePass(pass);
        }
    }
}
