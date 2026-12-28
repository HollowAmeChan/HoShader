using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RendererUtils;

namespace HoUrpExtension.CameraOutput
{
    /// <summary>
    /// Per-view inputs before the lens stack. One submission owner per camera.
    /// Draws a depth-aware half-resolution optical overlay and/or reprojects
    /// opaque surfaces tagged HoCurrentFrame after TAA. No Volume is required.
    /// The submitter owns the material and buffers until Clear or Dispose.
    /// </summary>
    public sealed partial class HoCameraOptics : IDisposable
    {
        static readonly Dictionary<Camera, HoCameraOptics> Views = new();
        static readonly int ParticleFlag = Shader.PropertyToID("_HoOpticalParticles");
        readonly HashSet<Component> replaced = new();
        readonly CurrentPass capture, resolve;
        readonly OverlayPass overlay;
        readonly ParticleRouting routing;
        Camera camera;
        Material material;
        GraphicsBuffer quads, beams;
        int spritesCount, beamsCount, beamVertices;
        bool occlusion, particles;
        float time;
        public Camera Camera => camera;
        public int Resolves { get; private set; }
        public Vector2 Jitter { get; private set; }
        public bool CurrentSurfaces { get; set; }
#if UNITY_EDITOR
        public RTHandle DebugTarget { get; set; }
#endif
        public HoCameraOptics(Camera source)
        {
            if (!source)
                throw new ArgumentNullException(nameof(source));
            if (!Views.TryAdd(source, this))
                throw new InvalidOperationException("Optical input already bound to this camera.");
            camera = source;
            capture = new CurrentPass(this, false);
            resolve = new CurrentPass(this, true);
            overlay = new OverlayPass(this);
            routing = new ParticleRouting();
        }

        public void Clear()
        {
            replaced.Clear();
            material = null;
            quads = beams = null;
            spritesCount = beamsCount = 0;
            particles = false;
        }

        public void Dispose()
        {
            Clear();
            if (!ReferenceEquals(camera, null))
                Views.Remove(camera);
            camera = null;
        }

        /// <summary>Pass order on the supplied material is beam, quad, composite, depth.
        /// Either draw stream may be empty. Particles need a HoOpticalParticle pass.</summary>
        public void Submit(Material shader, float seconds, GraphicsBuffer sprites, int spriteCount,
            GraphicsBuffer volumes, int volumeCount, int verticesPerVolume, bool depthTest, bool drawParticles)
        {
            Clear();
            if (!camera || !shader || !shader.shader || !shader.shader.isSupported || shader.passCount < 4)
                return;
            if (spriteCount < 0 || (spriteCount > 0 && (sprites == null || !sprites.IsValid() || spriteCount > sprites.count)))
                throw new ArgumentOutOfRangeException(nameof(spriteCount));
            if (volumeCount < 0 || (volumeCount > 0 && (volumes == null || !volumes.IsValid() || volumeCount > volumes.count ||
                verticesPerVolume <= 0 || verticesPerVolume % 3 != 0)))
                throw new ArgumentOutOfRangeException(nameof(volumeCount));
            material = shader;
            time = seconds;
            quads = sprites;
            spritesCount = spriteCount;
            beams = volumes;
            beamsCount = volumeCount;
            beamVertices = verticesPerVolume;
            occlusion = depthTest;
            particles = drawParticles;
        }

        bool CanDraw => material && material.shader && material.shader.isSupported &&
            (spritesCount > 0 || beamsCount > 0 || particles) &&
            (spritesCount == 0 || (quads != null && quads.IsValid())) &&
            (beamsCount == 0 || (beams != null && beams.IsValid()));

        /// <summary>Called after Submit for sources represented by the submitted beam stream.
        /// Pass the source component itself. Each consuming renderer matches its own
        /// component by identity, only for this view. No scene component is disabled.</summary>
        public void ReplaceBeam(Component source)
        {
            if (source && beamsCount > 0)
                replaced.Add(source);
        }

        internal bool Replaces(Component source) => replaced.Contains(source);
        static HoCameraOptics For(in CameraData data)
        {
            if (Views.Count == 0 || !data.camera || data.cameraType != CameraType.Game ||
                data.renderType != CameraRenderType.Base || !Views.TryGetValue(data.camera, out var owner))
                return null;
            var target = data.cameraTargetDescriptor;
            return data.xrRendering || data.camera.orthographic || target.dimension != TextureDimension.Tex2D ||
                target.msaaSamples != 1 || target.useDynamicScale ? null : owner;
        }

        internal static HoCameraOptics EnqueueLights(ScriptableRenderer renderer, in CameraData data)
        {
            var owner = For(data);
            if (owner == null || !owner.CanDraw ||
                !SystemInfo.IsFormatSupported(UnityEngine.Experimental.Rendering.GraphicsFormat.R16G16B16A16_SFloat,
                    UnityEngine.Experimental.Rendering.GraphicsFormatUsage.Render))
                return null;
            if (owner.particles)
                renderer.EnqueuePass(owner.routing);
            renderer.EnqueuePass(owner.overlay);
            return owner;
        }

        internal static void EnqueueCurrent(ScriptableRenderer renderer, in CameraData data)
        {
            var owner = For(data);
            if (owner == null || !owner.CurrentSurfaces || !data.postProcessEnabled ||
                data.antialiasing != AntialiasingMode.TemporalAntiAliasing)
                return;
            renderer.EnqueuePass(owner.capture);
            renderer.EnqueuePass(owner.resolve);
        }

        // Redirect tagged particles only when the destination pass is actually
        // enqueued. A missing material or unsupported camera keeps the normal draw.
        sealed class ParticleRouting : ScriptableRenderPass
        {
            sealed class State { internal float redirect; }
            internal ParticleRouting() => renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame) => Set(graph, true);
            internal static void Set(RenderGraph graph, bool redirect)
            {
                using var b = graph.AddRasterRenderPass<State>("Ho Optics / Optical particle routing", out var data);
                data.redirect = redirect ? 1 : 0;
                b.AllowGlobalStateModification(true);
                b.AllowPassCulling(false);
                b.SetRenderFunc(static (State d, RasterGraphContext ctx) => ctx.cmd.SetGlobalFloat(ParticleFlag, d.redirect));
            }
        }

        sealed class OverlayPass : ScriptableRenderPass
        {
            static readonly ShaderTagId ParticleTag = new("HoOpticalParticle");
            static readonly int BlitTexture = Shader.PropertyToID("_BlitTexture");
            static readonly int Scale = Shader.PropertyToID("_BlitScaleBias");
            static readonly int EyeDepth = Shader.PropertyToID("_HoOpticalSceneDepth");
            static readonly int AirZ = Shader.PropertyToID("_HoOpticalDepthTexture");
            static readonly int Dims = Shader.PropertyToID("_HoOpticalDims");
            readonly HoCameraOptics owner;
            public OverlayPass(HoCameraOptics rig)
            {
                owner = rig;
                ConfigureInput(ScriptableRenderPassInput.Depth);
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                profilingSampler = new ProfilingSampler("Ho Optics / Optical overlay");
            }
            sealed class Data
            {
                internal TextureHandle image, depth, halfDepth;
                internal Vector4 dimensions;
                internal bool particles;
                internal RendererListHandle emitters;
                internal Material material;
                internal GraphicsBuffer sprites, beams;
                internal int count, cones, beamVertices;
                internal Vector4 frame;
            }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                var r = frameData.Get<UniversalResourceData>();
                var cam = frameData.Get<UniversalCameraData>().camera;
                if (!owner.CanDraw || cam != owner.camera || !r.activeColorTexture.IsValid() || !r.cameraDepthTexture.IsValid())
                {
                    if (owner.particles)
                        ParticleRouting.Set(graph, false);
                    return;
                }
                var desc = graph.GetTextureDesc(r.activeColorTexture);
                int fullWidth = desc.width, fullHeight = desc.height;
                desc.width = Mathf.Max(1, desc.width / 2);
                desc.height = Mathf.Max(1, desc.height / 2);
                desc.colorFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R16G16B16A16_SFloat;
                desc.msaaSamples = MSAASamples.None;
                desc.bindTextureMS = false;
                desc.depthBufferBits = DepthBits.None;
                desc.clearColor = Color.black;
                desc.clearBuffer = true;
                desc.filterMode = FilterMode.Bilinear;
                desc.name = "Ho Optics / Air and flares";
#if UNITY_EDITOR
                var image=owner.DebugTarget?.rt && owner.DebugTarget.rt.width==desc.width && owner.DebugTarget.rt.height==desc.height
                    ? graph.ImportTexture(owner.DebugTarget) : graph.CreateTexture(desc);
#else
                var image = graph.CreateTexture(desc);
#endif
                var dimensions = new Vector4(fullWidth, fullHeight, desc.width, desc.height);
                var halfDepth = graph.CreateTexture(new TextureDesc(desc.width, desc.height)
                {
                    name = "Ho Optics / Air depth",
                    depthBufferBits = DepthBits.Depth32,
                    clearBuffer = false,
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp
                });
                using (var b = graph.AddRasterRenderPass<Data>("Ho Optics / Optical layer", out var d, profilingSampler))
                {
                    d.material = owner.material;
                    d.count = owner.spritesCount;
                    d.beamVertices = owner.beamVertices;
                    d.cones = owner.beamsCount;
                    d.sprites = owner.quads;
                    d.beams = owner.beams;
                    d.frame = new Vector4(cam.aspect, owner.time, owner.occlusion ? 1 : 0, cam.nearClipPlane);
                    d.depth = r.cameraDepthTexture;
                    d.dimensions = dimensions;
                    d.particles = owner.particles;
                    if (d.particles)
                    {
                        var rendering = frameData.Get<UniversalRenderingData>();
                        d.emitters = graph.CreateRendererList(new RendererListDesc(ParticleTag, rendering.cullResults, cam)
                        {
                            renderQueueRange = RenderQueueRange.transparent,
                            sortingCriteria = SortingCriteria.CommonTransparent,
                            rendererConfiguration = rendering.perObjectData,
                            layerMask = cam.cullingMask
                        });
                        b.UseRendererList(d.emitters);
                        b.UseAllGlobalTextures(true);
                        b.AllowGlobalStateModification(true);
                    }
                    b.SetRenderAttachmentDepth(halfDepth, AccessFlags.WriteAll);
                    b.UseTexture(d.depth, AccessFlags.Read);
                    if (d.count > 0)
                        b.UseBuffer(graph.ImportBuffer(d.sprites), AccessFlags.Read);
                    if (d.cones > 0)
                        b.UseBuffer(graph.ImportBuffer(d.beams), AccessFlags.Read);
                    b.SetRenderAttachment(image, 0, AccessFlags.Write);
                    b.SetRenderFunc(static (Data data, RasterGraphContext ctx) =>
                    {
                        ctx.cmd.ClearRenderTarget(RTClearFlags.Color, Color.black, 1, 0);
                        var props = ctx.renderGraphPool.GetTempMaterialPropertyBlock();
                        props.SetVector("_HoOpticalFrame", data.frame);
                        props.SetTexture(EyeDepth, (Texture)data.depth);
                        props.SetVector(Scale, new Vector4(1, 1, 0, 0));
                        props.SetVector(Dims, data.dimensions);
                        CoreUtils.DrawFullScreen(ctx.cmd, data.material, props, 3);
                        if (data.particles)
                        {
                            ctx.cmd.DrawRendererList(data.emitters);
                            ctx.cmd.SetGlobalFloat(ParticleFlag, 0);
                        }
                        if (data.cones > 0)
                        {
                            props.SetBuffer("_HoOpticalBeams", data.beams);
                            ctx.cmd.DrawProcedural(Matrix4x4.identity, data.material, 0, MeshTopology.Triangles, data.beamVertices, data.cones, props);
                        }
                        if (data.count > 0)
                        {
                            props.SetBuffer("_HoOpticalFlares", data.sprites);
                            ctx.cmd.DrawProcedural(Matrix4x4.identity, data.material, 1, MeshTopology.Triangles, 6, data.count, props);
                        }
                    });
                }
                using (var b = graph.AddRasterRenderPass<Data>("Ho Optics / Air composition", out var d, profilingSampler))
                {
                    d.image = image;
                    d.material = owner.material;
                    d.depth = r.cameraDepthTexture;
                    d.halfDepth = halfDepth;
                    d.dimensions = dimensions;
                    b.UseTexture(d.depth, AccessFlags.Read);
                    b.UseTexture(d.halfDepth, AccessFlags.Read);
                    b.UseTexture(image, AccessFlags.Read);
                    b.SetRenderAttachment(r.activeColorTexture, 0, AccessFlags.ReadWrite);
                    b.SetRenderFunc(static (Data data, RasterGraphContext ctx) =>
                    {
                        var props = ctx.renderGraphPool.GetTempMaterialPropertyBlock();
                        props.SetTexture(BlitTexture, (Texture)data.image);
                        props.SetVector(Scale, new Vector4(1, 1, 0, 0));
                        props.SetTexture(EyeDepth, (Texture)data.depth);
                        props.SetTexture(AirZ, (Texture)data.halfDepth);
                        props.SetVector(Dims, data.dimensions);
                        CoreUtils.DrawFullScreen(ctx.cmd, data.material, props, 2);
                    });
                }
            }
        }
    }
}
