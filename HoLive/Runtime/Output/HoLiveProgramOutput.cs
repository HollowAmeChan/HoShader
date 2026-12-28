using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoLive
{
    /// <summary>
    /// A full-sensor program camera and its dedicated, otherwise empty display camera.
    /// The owner calls Present outside rendering and Dispose when releasing the cameras.
    /// Screen output never depends on a lighting or post-processing feature.
    /// </summary>
    public sealed class HoLiveProgramOutput : IDisposable
    {
        Camera source, display;
        Rect originalRect;
        Material presentation;
        RenderTexture image;
        DisplayPass pass;
        public RenderTexture Image => image;
        public Camera Source => source;
        public bool Ready => source && display && image && image.IsCreated() && source.targetTexture == image;
        public ulong Presentations { get; private set; }

        static ScriptableRenderer Renderer(Camera camera)
        {
            if (!camera || !UniversalRenderPipeline.asset || camera.stereoEnabled)
                return null;
            if (!camera.TryGetComponent(out UniversalAdditionalCameraData data))
                return UniversalRenderPipeline.asset.scriptableRenderer;
            return data.renderType == CameraRenderType.Base ? data.scriptableRenderer : null;
        }

        /// <summary>Material pass 0 reads _Program with _Framing.xy (centered sensor fit).
        /// The dedicated display must render after the program. An external program target always wins.</summary>
        public bool Present(Camera program, Camera screen, Material material, int width, int height)
        {
            if (!program || !program.isActiveAndEnabled || !screen || program == screen ||
                !screen.gameObject.activeInHierarchy || screen.depth <= program.depth ||
                !material || !material.shader || !material.shader.isSupported || material.passCount < 1 ||
                width < 1 || height < 1 || width > SystemInfo.maxTextureSize || height > SystemInfo.maxTextureSize ||
                (program.targetTexture && program.targetTexture != image) ||
                Renderer(screen) == null || Renderer(program) == null)
            {
                Dispose();
                return false;
            }
            if (program != source || screen != display || !image || !image.IsCreated() ||
                image.width != width || image.height != height)
            {
                Dispose();
                var hdr = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGB111110Float)
                    ? RenderTextureFormat.RGB111110Float : RenderTextureFormat.DefaultHDR;
                image = new RenderTexture(width, height, 24, hdr, RenderTextureReadWrite.Linear)
                {
                    name = "HoLive / Program sensor",
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    antiAliasing = 1
                };
                if (!image.Create())
                { Dispose(); return false; }
                source = program;
                originalRect = source.rect;
                display = screen;
                RenderPipelineManager.beginCameraRendering += Queue;
            }
            presentation = material;
            if (source.targetTexture != image)
                source.targetTexture = image;
            if (source.rect != new Rect(0, 0, 1, 1))
                source.rect = new Rect(0, 0, 1, 1);
            if (!display.enabled)
                display.enabled = true;
            return true;
        }

        void Queue(ScriptableRenderContext _, Camera camera)
        {
            if (camera != display || !Ready)
                return;
            Renderer(camera)?.EnqueuePass(pass ??= new DisplayPass(this));
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= Queue;
            if (display && display.enabled)
                display.enabled = false;
            if (source && source.targetTexture == image)
            {
                source.targetTexture = null;
                if (source.rect == new Rect(0, 0, 1, 1))
                    source.rect = originalRect;
            }
            if (image)
            { image.Release(); CoreUtils.Destroy(image); }
            image = null;
            presentation = null;
            source = display = null;
        }

        sealed class DisplayPass : ScriptableRenderPass
        {
            static readonly int Program = Shader.PropertyToID("_Program");
            static readonly int Framing = Shader.PropertyToID("_Framing");
            readonly HoLiveProgramOutput output;
            sealed class Data
            {
                public Material material;
                public RenderTexture input;
                public Vector4 fit;
                public HoLiveProgramOutput output;
            }

            public DisplayPass(HoLiveProgramOutput output)
            {
                this.output = output;
                renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
                profilingSampler = new ProfilingSampler("HoLive / Present program");
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var camera = frame.Get<UniversalCameraData>();
                var dst = frame.Get<UniversalResourceData>().activeColorTexture;
                if (camera.camera != output.display || !output.Ready || !dst.IsValid())
                    return;
                var image = output.image;
                float ratio = (float)camera.cameraTargetDescriptor.width * image.height /
                    (Mathf.Max(1, camera.cameraTargetDescriptor.height) * image.width);
                using var b = graph.AddRasterRenderPass<Data>("HoLive / Present program", out var d, profilingSampler);
                // The earlier camera owns this external color + depth target.
                // Sample its color through the material. The display graph cannot
                // import a combined target as a single color or depth handle.
                d.input = image;
                d.material = output.presentation;
                d.fit = new Vector4(Mathf.Max(1, ratio), Mathf.Max(1, 1 / ratio), 0, 0);
                d.output = output;
                b.SetRenderAttachment(dst, 0, AccessFlags.WriteAll);
                b.SetRenderFunc(static (Data data, RasterGraphContext ctx) =>
                {
                    if (data.material && data.material.shader && data.material.shader.isSupported)
                    {
                        var props = ctx.renderGraphPool.GetTempMaterialPropertyBlock();
                        props.SetTexture(Program, data.input);
                        props.SetVector(Framing, data.fit);
                        ctx.cmd.DrawProcedural(Matrix4x4.identity, data.material, 0, MeshTopology.Triangles, 3, 1, props);
                        data.output.Presentations++;
                    }
                });
            }
        }
    }
}
