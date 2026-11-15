using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Current animated capsule SH and the recovered capsule-only
    /// receiver, restricted to one actual planar MenuFloor. The fullscreen
    /// integrator domain replaces the original sphere hull/stencil optimization;
    /// original PS distance gating and receiver AB decoding remain intact.</summary>
    public sealed class EndfieldGroundContactOcclusionRendererFeature : ScriptableRendererFeature
    {
        [Serializable] public sealed class Settings { public Shader contactShader, copyShader; }
        public Settings settings = new Settings();
        public int LastExecutedCameraInstanceId { get; private set; }
        public int LastExecutedFrame { get; private set; } = -1;
        public string LastStatus { get; private set; } = "Not rendered.";
        public int ActiveCameraStateCount => states.Count;
        readonly Dictionary<int, CameraState> states = new Dictionary<int, CameraState>();
        ContactPass pass;
        public override void Create()
        {
            EndfieldCameraCapabilityResourceRetirement.Initialize();
            ReleaseStates();
            if (settings == null) settings = new Settings();
            pass = new ContactPass(this);
        }
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            PruneDestroyedCameras();
            Camera camera = data.cameraData.camera;
            if (camera == null || camera.cameraType != CameraType.Game || data.cameraData.renderType != CameraRenderType.Base) return;
            var source = camera.GetComponent<EndfieldGroundContactOcclusion>();
            if (source == null || !source.isActiveAndEnabled || !source.visualEnabled) return;
            if (settings.copyShader == null || settings.contactShader == null)
            { LastStatus = source.LastStatus = "Assign original contact-integrator adapter and camera copy shader."; return; }
            renderer.EnqueuePass(pass);
        }
        protected override void Dispose(bool disposing) { ReleaseStates(); }
        internal void RetireAllCameraStates() { ReleaseStates(); }
        void PruneDestroyedCameras()
        {
            List<int> stale = null;
            foreach (var pair in states) if (pair.Value.camera == null) { if (stale == null) stale = new List<int>(); stale.Add(pair.Key); }
            if (stale == null) return;
            foreach (int id in stale) { var state = states[id]; states.Remove(id); Retire(state); }
        }
        void ReleaseStates() { foreach (var state in states.Values) Retire(state); states.Clear(); }
        static void Retire(CameraState state)
        { if (state != null) EndfieldCameraCapabilityResourceRetirement.Retire(state, state.rawDepth, state.hasGraphReferences); }

        sealed class CameraState : IDisposable
        {
            public readonly int width, height, shWidth, shHeight;
            public readonly Camera camera;
            public readonly Texture2D shLut, abLut;
            public readonly RenderTexture rawDepth, normal, sh;
            public readonly RTHandle rawDepthHandle, normalHandle, shHandle, shLutHandle, abLutHandle;
            public readonly ComputeBuffer transform, shConstants, capsules;
            public readonly Material material;
            public readonly Material copy;
            public bool hasGraphReferences;
            bool disposed;
            public CameraState(Camera camera, Settings settings, EndfieldGroundContactOcclusion source, int w, int h)
            {
                this.camera = camera; width = w; height = h;
                // The original PS reconstructs normalized UV from the actual
                // coefficient viewport. Ceil-half covers odd Game View sizes
                // without padding/rescaling the full-resolution camera depth.
                shWidth = (w + 1) / 2; shHeight = (h + 1) / 2;
                shLut = source.originalLogShLut; abLut = source.originalAbLut;
                try
                {
                    copy = CoreUtils.CreateEngineMaterial(settings.copyShader);
                    RequireLut(shLut); RequireLut(abLut);
                    rawDepth = Target(w, h, GraphicsFormat.R32_SFloat, FilterMode.Point, "Contact AO actual camera raw depth");
                    normal = Target(w, h, GraphicsFormat.A2B10G10R10_UNormPack32, FilterMode.Bilinear, "Contact AO planar floor normal domain");
                    sh = Target(shWidth, shHeight, GraphicsFormat.R16G16B16A16_SFloat, FilterMode.Bilinear, "Contact AO original capsule SH");
                    rawDepthHandle = RTHandles.Alloc(rawDepth, false); normalHandle = RTHandles.Alloc(normal, false); shHandle = RTHandles.Alloc(sh, false);
                    shLutHandle = RTHandles.Alloc(shLut); abLutHandle = RTHandles.Alloc(abLut);
                    transform = new ComputeBuffer(1536 / 4, 4, ComputeBufferType.Constant);
                    shConstants = new ComputeBuffer(256 / 4, 4, ComputeBufferType.Constant);
                    capsules = new ComputeBuffer(6400 / 4, 4, ComputeBufferType.Constant);
                    material = new Material(settings.contactShader) { name = "Endfield current-camera capsule-only floor receiver", hideFlags = HideFlags.HideAndDontSave, enableInstancing = true };
                    material.SetConstantBuffer(Shader.PropertyToID("EndfieldVisibilityTransformVariables"), transform, 0, 1536);
                    material.SetConstantBuffer(Shader.PropertyToID("EndfieldVisibilitySHConstData"), shConstants, 0, 256);
                    material.SetConstantBuffer(Shader.PropertyToID("EndfieldVisibilityCapsuleData"), capsules, 0, 6400);
                    material.SetTexture("_CameraDepthTexture", rawDepth); material.SetTexture("_GBufferTexture1", normal);
                    material.SetTexture("_LogSHLutTex", shLut); material.SetTexture("_GroundContactSH", sh); material.SetTexture("_GroundContactAB", abLut);
                }
                catch { Dispose(); throw; }
            }
            static void RequireLut(Texture2D lut)
            {
                if (lut == null || lut.width != 256 || lut.height != 1 || lut.mipmapCount != 1 || lut.graphicsFormat != GraphicsFormat.R8G8B8A8_UNorm
                    || lut.filterMode != FilterMode.Bilinear || lut.wrapMode != TextureWrapMode.Clamp)
                    throw new ArgumentException("Require the exact original linear one-mip RGBA8 256x1 LUT with LinearClamp sampling.");
            }
            static RenderTexture Target(int w, int h, GraphicsFormat format, FilterMode filter, string name)
            {
                var desc = new RenderTextureDescriptor(w, h) { graphicsFormat = format, depthStencilFormat = GraphicsFormat.None,
                    msaaSamples = 1, volumeDepth = 1, mipCount = 1, useMipMap = false, autoGenerateMips = false, sRGB = false };
                var result = new RenderTexture(desc) { name = name, hideFlags = HideFlags.HideAndDontSave, filterMode = filter, wrapMode = TextureWrapMode.Clamp };
                if (!result.Create() || result.graphicsFormat != format) { CoreUtils.Destroy(result); throw new NotSupportedException("Contact target format unavailable: " + format); }
                return result;
            }
            public void Dispose()
            {
                if (disposed) return; disposed = true;
                rawDepthHandle?.Release(); normalHandle?.Release(); shHandle?.Release(); shLutHandle?.Release(); abLutHandle?.Release();
                transform?.Dispose(); shConstants?.Dispose(); capsules?.Dispose(); CoreUtils.Destroy(material); CoreUtils.Destroy(copy);
                Destroy(rawDepth); Destroy(normal); Destroy(sh);
            }
            static void Destroy(RenderTexture target) { if (target != null) { target.Release(); CoreUtils.Destroy(target); } }
        }

        sealed class ContactPass : ScriptableRenderPass
        {
            readonly EndfieldGroundContactOcclusionRendererFeature owner;
            sealed class Data
            {
                public EndfieldGroundContactOcclusionRendererFeature owner;
                public EndfieldGroundContactOcclusion source;
                public CameraState state;
                public TextureHandle cameraDepth, color, depthAttachment;
                public uint[] transform, shConstants, capsules;
                public Mesh mesh;
                public Matrix4x4 floorMatrix;
                public Color packedNormal;
                public Vector4 capsuleColor;
                public int camera, frame;
            }
            public ContactPass(EndfieldGroundContactOcclusionRendererFeature owner)
            {
                this.owner = owner; requiresIntermediateTexture = true;
                renderPassEvent = RenderPassEvent.AfterRenderingOpaques;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                var cameraData = frameData.Get<UniversalCameraData>();
                var resources = frameData.Get<UniversalResourceData>();
                var camera = cameraData.camera;
                var source = camera != null ? camera.GetComponent<EndfieldGroundContactOcclusion>() : null;
                if (source == null || !source.isActiveAndEnabled || !source.visualEnabled) return;
                try
                {
                    if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11 || !SystemInfo.usesReversedZBuffer
                        || cameraData.renderType != CameraRenderType.Base || camera.cameraType != CameraType.Game || camera.orthographic
                        || cameraData.xr != null && cameraData.xr.enabled || camera.rect != new Rect(0, 0, 1, 1)
                        || cameraData.cameraTargetDescriptor.msaaSamples != 1 || resources.isActiveTargetBackBuffer
                        || !resources.activeColorTexture.IsValid() || !resources.activeDepthTexture.IsValid() || !resources.cameraDepthTexture.IsValid())
                        throw new NotSupportedException("Contact AO requires the D3D11 reversed-Z non-MSAA non-XR full-viewport base camera with opaque color and depth.");
                    int w = cameraData.cameraTargetDescriptor.width, h = cameraData.cameraTargetDescriptor.height;
                    if (w < 1 || h < 1) throw new ArgumentException("Contact SH requires positive full camera dimensions.");
                    source.GetFloor(out var mesh, out var normal);
                    if (source.floor.sharedMaterial == null || source.floor.sharedMaterial.shader == null
                        || source.floor.sharedMaterial.shader.name != "HoShader/Endfield/URP/MenuFloor")
                        throw new ArgumentException("The Equal-depth receiver is calibrated to the current MenuFloor vertex path only.");
                    byte[] material = source.receiverMaterial64 != null ? source.receiverMaterial64.bytes : null;
                    if (material == null || material.Length != 64) throw new ArgumentException("Require original receiver material64 for CapsuleAoColor.");
                    Vector4 capsuleColor = new Vector4(Read(material, 48), Read(material, 52), Read(material, 56), Read(material, 60));
                    byte[] capsules = source.BuildCapsules();
                    int id = camera.GetInstanceID();
                    if (!owner.states.TryGetValue(id, out var state) || state.camera != camera || state.width != w || state.height != h
                        || state.shLut != source.originalLogShLut || state.abLut != source.originalAbLut)
                    {
                        var replacement = new CameraState(camera, owner.settings, source, w, h);
                        var previous = state; state = replacement; owner.states[id] = replacement;
                        Retire(previous);
                    }
                    // The old UniversalCameraData.GetGPUProjectionMatrix(int)
                    // compatibility stub returns default in this URP RenderGraph
                    // build. The declared current color/depth targets are RTs.
                    Matrix4x4 inv = (GL.GetGPUProjectionMatrix(cameraData.GetProjectionMatrix(), true) * cameraData.GetViewMatrix()).inverse;
                    var transforms = new byte[1536];
                    for (int column = 0; column < 4; column++) for (int row = 0; row < 4; row++)
                        EndfieldGroundContactOcclusion.Put(transforms, 16 * (24 + column) + 4 * row, inv[row, column]);
                    var constants = new byte[256];
                    Put4(constants, 16, new Vector4(17.420700073242188f, 9.554789543151855f, -17.420700073242188f, -9.554789543151855f));
                    Put4(constants, 32, new Vector4(1, .31518998742103577f, 1, 1));
                    Put4(constants, 48, new Vector4(.21420201659202576f, 0, state.shWidth, state.shHeight));
                    Put4(constants, 64, new Vector4(.800000011920929f, 5, 1f / state.shWidth, 1f / state.shHeight));
                    var imports = new[] { graph.ImportTexture(state.rawDepthHandle), graph.ImportTexture(state.normalHandle), graph.ImportTexture(state.shHandle) };
                    var lutSh = graph.ImportTexture(state.shLutHandle); var lutAb = graph.ImportTexture(state.abLutHandle);
                    state.hasGraphReferences = true;
                    EndfieldCameraCapabilityResourceRetirement.TrackGraphUse();
                    using (var builder = graph.AddUnsafePass<Data>("Endfield animated capsule SH and original floor-only AO", out var data))
                    {
                        data.owner = owner; data.source = source; data.state = state;
                        data.cameraDepth = resources.cameraDepthTexture; data.color = resources.activeColorTexture; data.depthAttachment = resources.activeDepthTexture;
                        data.transform = Words(transforms); data.shConstants = Words(constants); data.capsules = Words(capsules);
                        data.mesh = mesh; data.floorMatrix = source.floor.localToWorldMatrix; data.packedNormal = PackNormal(normal); data.capsuleColor = capsuleColor;
                        data.camera = id; data.frame = Time.frameCount;
                        builder.UseTexture(data.cameraDepth, AccessFlags.Read); builder.UseTexture(data.color, AccessFlags.ReadWrite);
                        builder.UseTexture(data.depthAttachment, AccessFlags.Read);
                        foreach (var target in imports) builder.UseTexture(target, AccessFlags.ReadWrite);
                        builder.UseTexture(lutSh, AccessFlags.Read); builder.UseTexture(lutAb, AccessFlags.Read);
                        builder.AllowGlobalStateModification(true); builder.AllowPassCulling(false);
                        builder.SetRenderFunc((Data d, UnsafeGraphContext context) =>
                        {
                            var cmd = CommandBufferHelpers.GetNativeCommandBuffer(context.cmd); var s = d.state;
                            Blitter.BlitCameraTexture(cmd, d.cameraDepth, s.rawDepthHandle, s.copy, 1);
                            cmd.SetRenderTarget(s.normal); cmd.ClearRenderTarget(false, true, d.packedNormal);
                            cmd.SetBufferData(s.transform, d.transform); cmd.SetBufferData(s.shConstants, d.shConstants); cmd.SetBufferData(s.capsules, d.capsules);
                            cmd.SetRenderTarget(s.sh); cmd.SetViewport(new Rect(0, 0, s.shWidth, s.shHeight)); cmd.ClearRenderTarget(false, true, Color.clear);
                            cmd.DrawProcedural(Matrix4x4.identity, s.material, 0, MeshTopology.Triangles, 3, 10);
                            RTHandle color = d.color, depth = d.depthAttachment;
                            cmd.SetRenderTarget(color.nameID, depth.nameID); cmd.SetViewport(new Rect(0, 0, s.width, s.height));
                            var properties = new MaterialPropertyBlock();
                            properties.SetVector("_GroundContactABParams", new Vector4(1, .31518998742103577f, 1, 1));
                            properties.SetVector("_GroundContactFHatParams", new Vector4(.21420201659202576f, 0, s.shWidth, s.shHeight));
                            properties.SetVector("_GroundContactColor", d.capsuleColor);
                            properties.SetVector("_GroundContactScreenSize", new Vector4(s.width, s.height, 1f / s.width, 1f / s.height));
                            for (int submesh = 0; submesh < d.mesh.subMeshCount; submesh++) cmd.DrawMesh(d.mesh, d.floorMatrix, s.material, submesh, 1, properties);
                            d.owner.LastExecutedCameraInstanceId = d.source.LastCameraInstanceId = d.camera;
                            d.owner.LastExecutedFrame = d.source.LastFrame = d.frame;
                            d.source.LastCapsuleCount = 10; d.source.LastReceiverDraws = d.mesh.subMeshCount;
                            d.owner.LastStatus = d.source.LastStatus = "Ten current skeletal capsules; unchanged original SH PS and AB receiver arithmetic; exact MenuFloor Equal-depth multiply. Planar-normal/fullscreen-domain adapter, capsule-only; source hull/stencil and whole-scene parity not claimed. Full "
                                + s.width + "x" + s.height + "; SH " + s.shWidth + "x" + s.shHeight
                                + ((s.width % 2 != 0 || s.height % 2 != 0) ? "; explicit ceil-half viewport for odd camera dimensions; full camera depth/receiver coordinates unchanged." : "; exact half-resolution viewport.");
                        });
                    }
                }
                catch (Exception error)
                {
                    bool changed = source.LastStatus != error.Message;
                    owner.LastStatus = source.LastStatus = error.Message;
                    if (changed) Debug.LogWarning("Endfield contact AO rejected: " + error.Message, source);
                }
            }
            static float Read(byte[] bytes, int at) { float f = BitConverter.ToSingle(bytes, at); if (!float.IsFinite(f)) throw new ArgumentException("Nonfinite original AO material."); return f; }
            static uint[] Words(byte[] bytes) { var result = new uint[bytes.Length / 4]; Buffer.BlockCopy(bytes, 0, result, 0, bytes.Length); return result; }
            static void Put4(byte[] bytes, int at, Vector4 value) { for (int c = 0; c < 4; c++) EndfieldGroundContactOcclusion.Put(bytes, at + c * 4, value[c]); }
            static Color PackNormal(Vector3 n)
            {
                n /= Mathf.Abs(n.x) + Mathf.Abs(n.y) + Mathf.Abs(n.z);
                Vector2 p = new Vector2(n.x, n.z);
                if (n.y <= 0) p = new Vector2((1 - Mathf.Abs(p.y)) * (p.x >= 0 ? 1 : -1), (1 - Mathf.Abs(p.x)) * (p.y >= 0 ? 1 : -1));
                return new Color(p.x * .5f + .5f, p.y * .5f + .5f, 0, .7f);
            }
        }
    }
}
