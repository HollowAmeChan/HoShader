using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.VolumeLight
{
    /// <summary>Draw camera-facing spikes, then optionally diffract only the depth-tested pupils.</summary>
    internal sealed class HoLightOpticsPass : ScriptableRenderPass, IDisposable
    {
        // Matches the constant arrays in HoLightOptics.shader. This is not a scene limit.
        internal const int BatchSize = 24;
        static readonly int Origins = Shader.PropertyToID("_Origins"), Axes = Shader.PropertyToID("_Axes"),
            Rays = Shader.PropertyToID("_Rays"), Radiance = Shader.PropertyToID("_Radiance"),
            Rects = Shader.PropertyToID("_Rects"), Gate = Shader.PropertyToID("_Gate"),
            Response = Shader.PropertyToID("_Response"), BlitTex = Shader.PropertyToID("_BlitTexture"),
            Scale = Shader.PropertyToID("_BlitScaleBias"), Extent = Shader.PropertyToID("_Radius"),
            L0 = Shader.PropertyToID("_LayerParams0"), L2 = Shader.PropertyToID("_LayerParams2"),
            L3 = Shader.PropertyToID("_LayerParams3");

        internal sealed class Sources
        {
            sealed class Batch
            {
                internal readonly Vector4[] origin = new Vector4[BatchSize], axis = new Vector4[BatchSize],
                    rays = new Vector4[BatchSize], color = new Vector4[BatchSize], rect = new Vector4[BatchSize];
            }

            readonly List<Batch> batches = new();
            public int Count { get; private set; }
            internal void Reset() => Count = 0;

            internal void Add(Vector4 origin, Vector4 axis, Vector4 rays, Color color, Vector4 rect)
            {
                int b = Count / BatchSize, i = Count % BatchSize;
                if (b == batches.Count) batches.Add(new Batch());
                var batch = batches[b];
                batch.origin[i] = origin;
                batch.axis[i] = axis;
                batch.rays[i] = rays;
                batch.color[i] = color;
                batch.rect[i] = rect;
                ++Count;
            }

            internal void Draw(RasterGraphContext context, Material material, int id, Vector4 gate, Vector4 response)
            {
                for (int start = 0; start < Count; start += BatchSize)
                {
                    var batch = batches[start / BatchSize];
                    var props = context.renderGraphPool.GetTempMaterialPropertyBlock();
                    props.SetVectorArray(Origins, batch.origin);
                    props.SetVectorArray(Axes, batch.axis);
                    props.SetVectorArray(Rays, batch.rays);
                    props.SetVectorArray(Radiance, batch.color);
                    props.SetVectorArray(Rects, batch.rect);
                    props.SetVector(Gate, gate);
                    props.SetVector(Response, response);
                    context.cmd.DrawProcedural(Matrix4x4.identity, material, id, MeshTopology.Triangles, 6,
                        Mathf.Min(BatchSize, Count - start), props);
                }
            }
        }

        readonly Camera camera;
        readonly Material optics, glow;
        readonly int directional;
        internal readonly Sources Faces = new(), Mouths = new();
        internal float Length, SpikeGain, GlowGain;
        internal bool LongStreak;
        internal bool SupportsGlow => directional >= 0 && glow;

        internal HoLightOpticsPass(Camera camera)
        {
            this.camera = camera;
            var shader = Resources.Load<Shader>("HoLightOptics");
            if (!shader || !shader.isSupported)
                throw new InvalidOperationException("HoLightOptics needs the HoLightOptics shader and shader model 4.5.");
            optics = CoreUtils.CreateEngineMaterial(shader);
            var filter = Resources.Load<Shader>("HoPost/Color/Glow");
            directional = -1;
            if (filter && filter.isSupported && filter.keywordSpace.FindKeyword("HO_POST_STAR_PROFILE").isValid)
            {
                glow = CoreUtils.CreateEngineMaterial(filter);
                directional = glow.FindPass("ColorLayer Glow Directional");
                if (directional >= 0) glow.EnableKeyword("HO_POST_STAR_PROFILE");
            }
            ConfigureInput(ScriptableRenderPassInput.Depth);
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            profilingSampler = new ProfilingSampler("Ho Light Optics");
        }

        internal void Reset()
        {
            Faces.Reset();
            Mouths.Reset();
            Length = SpikeGain = GlowGain = 0;
        }

        sealed class DrawData
        {
            public Sources sources;
            public int pass;
            public Vector4 gate, response;
            public Material material;
            public TextureHandle input;
            public float radius;
        }

        void Layer(RenderGraph graph, string name, TextureHandle target, TextureHandle depth,
            Sources sources, int id, TextureHandle input = default, bool filter = false, float radius = 0)
        {
            using var builder = graph.AddRasterRenderPass<DrawData>(name, out var data, profilingSampler);
            data.sources = sources;
            data.pass = id;
            data.material = filter ? glow : optics;
            data.gate = new Vector4(camera.aspect, Length / 1080, LongStreak ? 1 : 0, 0);
            data.response = new Vector4(SpikeGain, GlowGain, 0, 0);
            data.input = input;
            data.radius = radius;
            builder.SetRenderAttachment(target, 0, filter ? AccessFlags.WriteAll : AccessFlags.ReadWrite);
            if (depth.IsValid()) builder.UseTexture(depth, AccessFlags.Read);
            if (input.IsValid()) builder.UseTexture(input, AccessFlags.Read);
            builder.SetRenderFunc(static (DrawData d, RasterGraphContext ctx) =>
            {
                if (d.sources != null)
                {
                    d.sources.Draw(ctx, d.material, d.pass, d.gate, d.response);
                    return;
                }
                var props = ctx.renderGraphPool.GetTempMaterialPropertyBlock();
                props.SetTexture(BlitTex, (Texture)d.input);
                props.SetVector(Scale, new Vector4(1, 1, 0, 0));
                props.SetFloat(Extent, d.radius);
                props.SetVector(L0, new Vector4(0, 0, 1, 2));
                props.SetVector(L2, new Vector4(4, 0, 0, 0));
                props.SetVector(L3, new Vector4(1, d.gate.y * 1080, 2.12f, .087f));
                CoreUtils.DrawFullScreen(ctx.cmd, d.material, props, d.pass);
            });
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            var view = frameData.Get<UniversalCameraData>();
            if (camera != view.camera || !optics || !HoLightOptics.Supports(camera)) return;
            var resources = frameData.Get<UniversalResourceData>();
            var color = resources.activeColorTexture;
            var depth = resources.cameraDepthTexture;
            if (!color.IsValid() || !depth.IsValid()) return;
            if (Mouths.Count > 0)
                Layer(graph, "Ho Light Optics / Near field", color, depth, Mouths, 0);
            if (Faces.Count == 0) return;
            if (SpikeGain > 0)
                Layer(graph, "Ho Light Optics / Spikes", color, depth, Faces, 3);
            if (GlowGain <= 0 || !SupportsGlow) return;
            var desc = graph.GetTextureDesc(color);
            desc.width = Mathf.Max(1, desc.width / 2);
            desc.height = Mathf.Max(1, desc.height / 2);
            desc.msaaSamples = MSAASamples.None;
            desc.bindTextureMS = false;
            desc.depthBufferBits = DepthBits.None;
            desc.colorFormat = GraphicsFormat.R16G16B16A16_SFloat;
            desc.name = "Ho Light Optics / Visible lenses";
            desc.clearColor = Color.clear;
            desc.clearBuffer = true;
            var seeds = graph.CreateTexture(desc);
            desc.name = "Ho Light Optics / Diffracted lenses";
            desc.clearBuffer = false;
            var streaks = graph.CreateTexture(desc);
            Layer(graph, "Ho Light Optics / Lens visibility", seeds, depth, Faces, 1);
            Layer(graph, "Ho Light Optics / Directional glow", streaks, default, null, directional,
                seeds, true, Mathf.Min(64, Length * desc.height / 1080f * .70f));
            Layer(graph, "Ho Light Optics / Composite", color, default, null, 2, streaks);
        }

        public void Dispose()
        {
            CoreUtils.Destroy(optics);
            CoreUtils.Destroy(glow);
        }
    }
}
