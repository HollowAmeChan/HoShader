using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Current-camera native forced-scene R/raw-role G. Consumers must
    /// declare their graph reads; this product never publishes a global texture.</summary>
    public sealed class EndfieldNativeRoleShadowProduct : ContextItem
    {
        public TextureHandle ShadowMask { get; internal set; }
        public int CameraInstanceId { get; internal set; }
        public int SubmissionSerial { get; internal set; }
        public bool IsValid => ShadowMask.IsValid();
        public override void Reset()
        {
            ShadowMask = TextureHandle.nullHandle;
            CameraInstanceId = 0;
            SubmissionSerial = 0;
        }
    }

    /// <summary>
    /// Explicit optional scheduling of the unchanged opaque native role resolve.
    /// The owner supplies a current caster atlas and receiver resources, and
    /// retains them and this object until execution and GPU readers finish.
    /// This submission does not generate an atlas, convert animation palettes,
    /// enable casting, apply CMM, or claim transparent/HairT compatibility.
    /// </summary>
    public sealed class EndfieldNativeRoleShadowSubmission : IDisposable
    {
        public enum SubmissionState { Ready, Armed, Declared, CommandsRecorded, Rejected, Disposed }
        static readonly Dictionary<int, EndfieldNativeRoleShadowSubmission> Pending = new Dictionary<int, EndfieldNativeRoleShadowSubmission>();
        readonly Camera camera;
        readonly int cameraId;
        readonly RenderTexture depth, atlas, owner, normals, depthStencil, output;
        readonly RTHandle[] wrappers = new RTHandle[6];
        EndfieldNativeRoleShadowResolve resolve;
        EndfieldNativeRoleShadowProduct declaredProduct;
        bool graphPending;

        public SubmissionState State { get; private set; } = SubmissionState.Ready;
        public string Rejection { get; private set; }
        public int SubmissionSerial { get; private set; }
        public int RecordCalls { get; private set; }
        public int RegisteredPassCount { get; private set; }
        public int LastUniqueImports { get; private set; }
        public bool IsRenderGraphPending => graphPending;
        public Camera OwnerCamera => camera;

        public EndfieldNativeRoleShadowSubmission(Camera camera, Shader shader, byte[][] originalConstants,
            RenderTexture fullResolutionDepthCopy, RenderTexture originalRoleAtlas,
            RenderTexture packedReceiverOwner, RenderTexture octahedralNormals,
            RenderTexture populatedReceiverDepthStencil, RenderTexture nativeShadowMask)
        {
            if (camera == null) throw new ArgumentNullException(nameof(camera));
            this.camera = camera; cameraId = camera.GetInstanceID();
            depth = fullResolutionDepthCopy; atlas = originalRoleAtlas; owner = packedReceiverOwner;
            normals = octahedralNormals; depthStencil = populatedReceiverDepthStencil; output = nativeShadowMask;
            ValidateResources();
            try
            {
                resolve = new EndfieldNativeRoleShadowResolve(shader, originalConstants, depth, atlas, owner, normals);
                resolve.Validate(output, depthStencil);
                var textures = new[] { depth, atlas, owner, normals, depthStencil, output };
                for (int i = 0; i < textures.Length; i++) wrappers[i] = RTHandles.Alloc(textures[i], false);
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
            if (camera == null) throw new InvalidOperationException("The role-shadow camera no longer exists.");
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11 || !SystemInfo.usesReversedZBuffer)
                throw new NotSupportedException("The native role-shadow route requires calibrated reversed-Z D3D11.");
            RequireColor(depth, 2560, 1600, GraphicsFormat.R32_SFloat, "copied full depth");
            RequireColor(atlas, 4096, 2048, GraphicsFormat.R16_UNorm, "current original role atlas");
            RequireColor(owner, 2560, 1600, GraphicsFormat.A2B10G10R10_UNormPack32, "source receiver ownership");
            RequireColor(normals, 2560, 1600, GraphicsFormat.A2B10G10R10_UNormPack32, "source oct normals");
            RequireColor(output, 2560, 1600, GraphicsFormat.R8G8_UNorm, "native forced-scene/raw-role mask");
            if (depthStencil == null || !depthStencil.IsCreated() || depthStencil.width != 2560 || depthStencil.height != 1600
                || depthStencil.graphicsFormat != GraphicsFormat.None || depthStencil.depthStencilFormat != GraphicsFormat.D32_SFloat_S8_UInt
                || depthStencil.dimension != TextureDimension.Tex2D || depthStencil.volumeDepth != 1 || depthStencil.mipmapCount != 1
                || depthStencil.antiAliasing != 1 || depthStencil.sRGB || depthStencil.bindTextureMS || depthStencil.useDynamicScale
                || depthStencil.memorylessMode != RenderTextureMemoryless.None)
                throw new ArgumentException("Supply the current populated original receiver D32S8; ownership is not a stencil substitute.");
            var textures = new[] { depth, atlas, owner, normals, depthStencil, output };
            for (int i = 0; i < textures.Length; i++)
                for (int j = 0; j < i; j++)
                    if (ReferenceEquals(textures[i], textures[j])) throw new ArgumentException("Role inputs and output must be distinct resources.");
            resolve?.Validate(output, depthStencil);
        }

        /// <summary>One execution for this camera. Rearm only after prior GPU
        /// readers finish and the owner has populated all current inputs.</summary>
        public void Arm()
        {
            if (State != SubmissionState.Ready && State != SubmissionState.CommandsRecorded)
                throw new InvalidOperationException("Finish or cancel the prior role-shadow submission before arming.");
            try { ValidateResources(); } catch (Exception error) { Reject(error.Message); throw; }
            if (Pending.ContainsKey(cameraId)) throw new InvalidOperationException("This camera already has an armed role-shadow submission.");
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
        internal static EndfieldNativeRoleShadowSubmission Take(Camera camera)
        {
            if (!HasPending(camera)) return null;
            var prior = Pending[camera.GetInstanceID()]; Pending.Remove(camera.GetInstanceID()); return prior;
        }

        internal void Declare(RenderGraph renderGraph, ContextContainer frameData)
        {
            EndfieldNativeRoleShadowProduct product = null;
            try
            {
                product = frameData.GetOrCreate<EndfieldNativeRoleShadowProduct>(); product.Reset();
                if (State != SubmissionState.Armed) throw new InvalidOperationException("The role-shadow submission is not armed.");
                ValidateResources();
                var data = frameData.Get<UniversalCameraData>();
                if (!ReferenceEquals(data.camera, camera) || data.renderType != CameraRenderType.Base || data.xr != null && data.xr.enabled
                    || data.cameraTargetDescriptor.width != 2560 || data.cameraTargetDescriptor.height != 1600
                    || data.cameraTargetDescriptor.msaaSamples != 1 || camera.rect != new Rect(0, 0, 1, 1))
                    throw new InvalidOperationException("Require the matching native-size non-XR, non-MSAA base camera and full viewport.");
                // ImportTexture may retain a wrapper before it throws. Keep ownership
                // from the first attempted import until callback or owner acknowledgement.
                graphPending = true;
                var handles = new TextureHandle[6];
                for (int i = 0; i < handles.Length; i++) handles[i] = renderGraph.ImportTexture(wrappers[i]);
                LastUniqueImports = handles.Length;
                using (var builder = renderGraph.AddUnsafePass<PassData>("Endfield native opaque role-shadow resolve", out var pass))
                {
                    RegisteredPassCount++; State = SubmissionState.Declared; pass.frame = this;
                    for (int i = 0; i < 5; i++) builder.UseTexture(handles[i], AccessFlags.Read);
                    builder.UseTexture(handles[5], AccessFlags.Write);
                    builder.AllowPassCulling(false); builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc((PassData p, UnsafeGraphContext context) => p.frame.Record(CommandBufferHelpers.GetNativeCommandBuffer(context.cmd)));
                }
                declaredProduct = product; product.ShadowMask = handles[5]; product.CameraInstanceId = cameraId; product.SubmissionSerial = SubmissionSerial;
            }
            catch (Exception error)
            {
                product?.Reset(); Reject(error.Message);
                // A failed registered graph may still reference imported resources.
                if (graphPending) throw;
            }
        }

        sealed class PassData { public EndfieldNativeRoleShadowSubmission frame; }
        void Record(CommandBuffer commands)
        {
            try
            {
                if (State != SubmissionState.Declared) throw new InvalidOperationException("The role-shadow submission was already consumed.");
                ValidateResources();
                resolve.Record(commands, output, depthStencil);
                RecordCalls++; State = SubmissionState.CommandsRecorded;
            }
            catch (Exception error) { Reject(error.Message); throw; }
            finally { graphPending = false; declaredProduct = null; }
        }
        void Reject(string reason)
        {
            if (Pending.TryGetValue(cameraId, out var prior) && ReferenceEquals(prior, this)) Pending.Remove(cameraId);
            declaredProduct?.Reset(); Rejection = reason; State = SubmissionState.Rejected;
        }
        void ReleaseOwned()
        {
            for (int i = 0; i < wrappers.Length; i++) { wrappers[i]?.Release(); wrappers[i] = null; }
            resolve?.Dispose(); resolve = null;
        }
        /// <summary>Owner acknowledgement only after the owning renderer has
        /// discarded/unwound its graph and every GPU reference has retired.
        /// This does not cancel a graph or wait for a GPU. It permits disposal,
        /// never rearming, when no execution callback completed the submission.</summary>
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
            if (graphPending) throw new InvalidOperationException("Keep role-shadow imports until the registered graph completes.");
            CancelPending(); ReleaseOwned(); State = SubmissionState.Disposed;
        }
    }

    /// <summary>Optional URP17 scheduling only. Atlas production, original scene
    /// inputs, animation and downstream material composition remain explicit.</summary>
    public sealed class EndfieldNativeRoleShadowRendererFeature : ScriptableRendererFeature
    {
        sealed class NativePass : ScriptableRenderPass
        {
            public NativePass() { renderPassEvent = RenderPassEvent.BeforeRenderingOpaques; }
            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                EndfieldNativeRoleShadowSubmission.Take(frameData.Get<UniversalCameraData>().camera)?.Declare(renderGraph, frameData);
            }
        }
        NativePass pass;
        public override void Create() { pass = new NativePass(); }
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (EndfieldNativeRoleShadowSubmission.HasPending(renderingData.cameraData.camera)) renderer.EnqueuePass(pass);
        }
    }
}
