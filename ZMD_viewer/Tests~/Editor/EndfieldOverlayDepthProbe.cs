using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>One-shot test readback of the actual main depth attachment after
    /// early Overlay and before ordinary transparent draws. No scene or asset is saved.</summary>
    public sealed class EndfieldOverlayDepthProbe : ScriptableRendererFeature
    {
        const string ShaderName = "Hidden/HoShader/Endfield/Tests/OverlayDepthProbe";
        static readonly int SourceDepth = Shader.PropertyToID("_EndfieldOverlayProbeDepth");
        Material material;
        ProbePass pass;
        int cameraInstanceId;
        bool armed, inFlight;
        Result latest;

        public sealed class Result
        {
            public int cameraInstanceId, frame, width, height;
            public float[] data;
            public string error;
        }

        /// <summary>Temporary renderer feature attachment. Request once before
        /// SubmitRenderRequest, then WaitAllRequests before inspecting Latest.
        /// Data uses GPU row order, without an assumed image Y origin.</summary>
        public sealed class Attachment : IDisposable
        {
            ScriptableRendererData rendererData;
            EndfieldOverlayDepthProbe feature;
            internal Attachment(ScriptableRendererData data, EndfieldOverlayDepthProbe probe)
            { rendererData = data; feature = probe; }

            public Result Latest => feature != null ? feature.latest : null;

            public void Request()
            {
                if (feature == null) throw new ObjectDisposedException(nameof(Attachment));
                if (feature.armed || feature.inFlight)
                    throw new InvalidOperationException("An Overlay depth probe request is already pending.");
                feature.latest = null;
                feature.armed = true;
            }

            public void Dispose()
            {
                if (feature == null) return;
                // Callers normally wait after their render request. Also finish
                // any submitted readback before disposing its callback owner.
                if (feature.inFlight) AsyncGPUReadback.WaitAllRequests();
                if (rendererData != null)
                {
                    rendererData.rendererFeatures.Remove(feature);
                    rendererData.SetDirty();
                }
                feature.armed = false;
                feature.Dispose();
                Object.DestroyImmediate(feature);
                feature = null;
                rendererData = null;
            }
        }

        public static Attachment Attach(Camera camera)
        {
            if (camera == null) throw new ArgumentNullException(nameof(camera));
            var pipeline = UniversalRenderPipeline.asset;
            var current = camera.GetUniversalAdditionalCameraData().scriptableRenderer;
            ScriptableRendererData data = null;
            if (pipeline != null)
                for (int index = 0; index < pipeline.rendererDataList.Length; index++)
                    if (pipeline.rendererDataList[index] != null
                        && ReferenceEquals(pipeline.GetRenderer(index), current))
                    { data = pipeline.rendererDataList[index]; break; }
            if (data == null)
                throw new InvalidOperationException("The camera's current URP renderer data is unavailable.");
            if (Shader.Find(ShaderName) == null)
                throw new InvalidOperationException("Import EndfieldOverlayDepthProbe.shader into the test project first.");
            var feature = CreateInstance<EndfieldOverlayDepthProbe>();
            feature.name = "Endfield main depth readback (temporary test)";
            feature.hideFlags = HideFlags.HideAndDontSave;
            feature.cameraInstanceId = camera.GetInstanceID();
            feature.Create();
            feature.SetActive(true);
            data.rendererFeatures.Add(feature);
            data.SetDirty();
            return new Attachment(data, feature);
        }

        public override void Create()
        {
            pass = new ProbePass(this);
            if (material == null)
            {
                Shader shader = Shader.Find(ShaderName);
                if (shader != null) material = CoreUtils.CreateEngineMaterial(shader);
            }
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(material);
            material = null;
            pass = null;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!armed || renderingData.cameraData.camera == null
                || renderingData.cameraData.camera.GetInstanceID() != cameraInstanceId) return;
            if (pass == null || material == null) Create();
            renderer.EnqueuePass(pass);
        }

        sealed class CopyData { public TextureHandle source; public Material material; }
        sealed class ReadbackData
        {
            public TextureHandle source;
            public EndfieldOverlayDepthProbe owner;
            public Result result;
        }

        sealed class ProbePass : ScriptableRenderPass
        {
            readonly EndfieldOverlayDepthProbe owner;
            public ProbePass(EndfieldOverlayDepthProbe owner)
            {
                this.owner = owner;
                requiresIntermediateTexture = true;
                renderPassEvent = (RenderPassEvent)((int)RenderPassEvent.BeforeRenderingTransparents - 1);
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                var camera = frameData.Get<UniversalCameraData>();
                if (!owner.armed || camera.camera == null
                    || camera.camera.GetInstanceID() != owner.cameraInstanceId) return;
                owner.armed = false;
                var descriptor = camera.cameraTargetDescriptor;
                var result = new Result { cameraInstanceId = owner.cameraInstanceId,
                    frame = Time.frameCount, width = descriptor.width, height = descriptor.height };
                var resources = frameData.Get<UniversalResourceData>();
                if (owner.material == null || !resources.activeDepthTexture.IsValid()
                    || SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11
                    || descriptor.msaaSamples != 1 || descriptor.dimension != TextureDimension.Tex2D
                    || descriptor.width <= 0 || descriptor.height <= 0)
                {
                    result.error = "The test requires its probe shader and a valid single-sample D3D11 Tex2D main depth attachment.";
                    owner.latest = result;
                    return;
                }
                var copy = graph.CreateTexture(new TextureDesc(result.width, result.height) {
                    name = "Endfield actual main depth readback R32F", format = GraphicsFormat.R32_SFloat,
                    clearBuffer = false, filterMode = FilterMode.Point, msaaSamples = MSAASamples.None
                });
                using (var builder = graph.AddRasterRenderPass<CopyData>("Endfield test copy actual main depth", out var data))
                {
                    data.source = resources.activeDepthTexture;
                    data.material = owner.material;
                    builder.UseTexture(data.source, AccessFlags.Read);
                    builder.SetRenderAttachment(copy, 0, AccessFlags.Write);
                    builder.AllowGlobalStateModification(true);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc((CopyData d, RasterGraphContext context) => {
                        context.cmd.SetGlobalTexture(SourceDepth, d.source);
                        context.cmd.DrawProcedural(Matrix4x4.identity, d.material, 0, MeshTopology.Triangles, 3, 1);
                    });
                }
                using (var builder = graph.AddUnsafePass<ReadbackData>("Endfield test main depth GPU readback", out var data))
                {
                    data.source = copy; data.owner = owner; data.result = result;
                    builder.UseTexture(copy, AccessFlags.Read);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc((ReadbackData d, UnsafeGraphContext context) => {
                        var cmd = CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);
                        // Do not capture pooled RenderGraph pass data in a
                        // callback that can outlive this graph execution.
                        var callbackOwner = d.owner;
                        var callbackResult = d.result;
                        cmd.RequestAsyncReadback((Texture)d.source, 0, 0, callbackResult.width, 0, callbackResult.height,
                            0, 1, TextureFormat.RFloat, request => {
                                if (request.hasError) callbackResult.error = "Main depth GPU readback failed.";
                                else callbackResult.data = request.GetData<float>().ToArray();
                                callbackOwner.latest = callbackResult;
                                callbackOwner.inFlight = false;
                            });
                    });
                }
                owner.inFlight = true;
            }
        }
    }
}
