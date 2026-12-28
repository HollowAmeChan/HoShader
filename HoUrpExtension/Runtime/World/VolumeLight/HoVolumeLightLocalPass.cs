using System.Collections.Generic;
using HoUrpExtension.Atmosphere;
using HoUrpExtension.Debugging;
using HoUrpExtension.Spatial;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.VolumeLight
{
    // Transient per-camera atlases: neither the SDF nor screen depth crops source shadows.
    internal sealed class HoVolumeLightLocalPass : HoDebugRenderPass
    {
        private Material material, boundedSpot, boundedPoint, unshadowed, apertureSpot, baked, sparse;
        private RTHandle noise;
        private float intensity, anisotropy, distance;
        private bool useScissor;
        private HoVolumeLightDebugMode debug;
        private static readonly int PageTableId = Shader.PropertyToID("_HoVisibilityTable");
        internal static RTHandle DebugShadowTarget;
        private readonly List<HoVolumeLightSource> sources = new();
        private readonly Dictionary<int, int> visibleIndices = new();
        private readonly HoVolumeLightShadowCapture shadowCapture = new();
        private readonly HoVolumeLightShadowBounds shadowBounds;
        internal HoVolumeLightLocalPass(HoVolumeLightShadowBounds shadowBounds)
        {
            this.shadowBounds = shadowBounds;
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }
        CameraOutput.HoCameraOptics opticalOverlay;
        internal void Setup(float intensity, float anisotropy, float distance, bool useScissor,
            HoVolumeLightDebugMode debug = HoVolumeLightDebugMode.Off, CameraOutput.HoCameraOptics overlay = null)
        {
            opticalOverlay = overlay;
            this.intensity = intensity;
            this.anisotropy = anisotropy;
            this.distance = distance;
            this.useScissor = useScissor;
            this.debug = debug;
        }
        internal void Dispose()
        {
            CoreUtils.Destroy(material);
            CoreUtils.Destroy(boundedSpot);
            CoreUtils.Destroy(boundedPoint);
            CoreUtils.Destroy(unshadowed);
            CoreUtils.Destroy(apertureSpot);
            CoreUtils.Destroy(baked);
            CoreUtils.Destroy(sparse);
            material = boundedSpot = boundedPoint = unshadowed = apertureSpot = baked = sparse = null;
            noise?.Release();
            noise = null;
            sources.Clear();
            visibleIndices.Clear();
        }

        // Render Graph executes after recording. Keep the keywords of each queued draw immutable.
        private Material Variant(ref Material variant, string keyword)
        {
            if (variant == null)
            {
                variant = CoreUtils.CreateEngineMaterial(material.shader);
                variant.EnableKeyword(keyword);
            }
            return variant;
        }

        private sealed class DrawData
        {
            internal Material material;
            internal HoAtmosphereMediumResources medium;
            internal TextureHandle depth, shadow, noise, bounds, visibility;
            internal BufferHandle pages;
            internal Vector4 gridDimensions, pageDimensions;
            internal Vector3 gridOrigin, gridInverseSize;
            internal Vector4 positionRange, directionType, color, attenuation, parameters, shape, shadowParameters, beam;
            internal Matrix4x4 worldToLight;
            internal Matrix4x4[] shadowMatrices;
            internal Rect scissor;
            internal bool restrictRaster;
        }
        private sealed class DebugData
        {
            internal Material material; internal TextureHandle shadow;
        }

        // URP removes just the main light when packing additional light cookies. Use its
        // actual atlas projection, format and enable bits instead of duplicating the texture.
        private static int CookieSlot(UniversalLightData lights, int visibleIndex, Light light, HoVolumeLightSource source)
        {
            if (source.ignoreCookie || light.type != LightType.Spot || light.cookie == null ||
                !UniversalRenderPipeline.asset.supportsLightCookies || visibleIndex == lights.mainLightIndex)
                return -1;
            int slot = visibleIndex - (lights.mainLightIndex >= 0 && lights.mainLightIndex < visibleIndex ? 1 : 0);
            return slot < lights.additionalLightsCount ? slot : -1;
        }

        private static Vector4 Beam(Light light, HoVolumeLightSource source, Vector4 attenuation, int cookie, float aperture, float beamAngle,
            out float gain, out float tangent)
        {
            gain = 1;
            tangent = 0;
            var parameters = new Vector4(0, 0, cookie, 0);
            if (light.type != LightType.Spot)
                return parameters;
            float realAngle = light.spotAngle;
            float angle = Mathf.Clamp(HoAtmosphereRegion.Finite(beamAngle), 0, 179);
            bool independent = angle > 0;
            float halfAngle = (independent ? Mathf.Max(angle, .1f) : realAngle) * Mathf.Deg2Rad * .5f;
            tangent = Mathf.Tan(halfAngle);

            // Use URP's returned coefficients, including this version's narrow-angle floor.
            float axis = Mathf.Clamp01(attenuation.z + attenuation.w);
            float peak = axis * axis;
            if (source.stabilizeBeam)
                gain = Mathf.Min(Mathf.Max(1, HoAtmosphereRegion.Finite(source.maxBeamGain, 16)), 1f / Mathf.Max(peak, 1e-6f));
            // Below URP's 2.6 degree floor the actual cone would fill the corners
            // of the aperture's square clip bounds. Evaluate the true circular cone.
            if (independent || (aperture > 0 && realAngle < 2.6f))
            {
                // Evaluate the art cone in sin² rather than subtracting nearly identical cosines.
                // Its peak still follows the emitting light, including the optional stabilization.
                float outer = Mathf.Sin(halfAngle);
                float inner = Mathf.Sin(halfAngle * Mathf.Clamp01(light.innerSpotAngle / Mathf.Max(realAngle, .01f)));
                parameters.x = outer * outer;
                parameters.y = 1 / Mathf.Max(1e-10f, parameters.x - inner * inner);
                gain *= peak;
            }
            return parameters;
        }

        // Enclose both ends of the frustum. A zero-radius spot only needs one
        // vertex at the apex. A point uses a box enclosing its sphere. Never crop
        // shadow capture to this rectangle: it can have off-camera casters.
        private static Rect Scissor(Matrix4x4 clipFromLight, bool point, float range, float tangent, float aperture, Rect full)
        {
            Vector2 lo = Vector2.one, hi = Vector2.zero;
            float farRadius = point ? range : tangent * range + aperture;
            float nearRadius = point ? range : aperture;
            for (int i = 0; i < (nearRadius > 0 ? 8 : 5); ++i)
            {
                float r = i < 4 ? farRadius : nearRadius;
                float z = i < 4 ? range : (point ? -range : 0);
                Vector4 clip = clipFromLight * new Vector4((i & 1) == 0 ? -r : r, (i & 2) == 0 ? -r : r, z, 1);
                if (!(clip.w > 1e-4f))
                    return full;
                Vector2 uv = new Vector2(clip.x, clip.y) * (.5f / clip.w) + Vector2.one * .5f;
                if (!float.IsFinite(uv.x) || !float.IsFinite(uv.y))
                    return full;
                lo = Vector2.Min(lo, uv);
                hi = Vector2.Max(hi, uv);
            }
            // Two pixels of guard band for projection jitter and subpixel rounding.
            return Rect.MinMaxRect(Mathf.Max(0, Mathf.Floor(lo.x * full.width) - 2),
                Mathf.Max(0, Mathf.Floor(lo.y * full.height) - 2),
                Mathf.Min(full.width, Mathf.Ceil(hi.x * full.width) + 2),
                Mathf.Min(full.height, Mathf.Ceil(hi.y * full.height) + 2));
        }

        private static void SetStatus(HoVolumeLightSource source, string reason) => source.Status = reason;

        private static void SetAllStatus(string reason)
        {
            foreach (var source in HoVolumeLightSource.Active)
                if (source && source.isActiveAndEnabled)
                    source.Status = reason;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            bool inspect = debug != HoVolumeLightDebugMode.Off;
            var target = frame.Get<UniversalResourceData>().activeColorTexture;
            if (inspect)
            {
                target = CreateDebugTarget(graph, frame);
                // A camera without any matching light still needs a defined, black output.
                using var clear = graph.AddRasterRenderPass<DebugData>("Ho Local Visibility Debug", out _);
                clear.SetRenderAttachment(target, 0, AccessFlags.WriteAll);
                clear.SetRenderFunc(static (DebugData _, RasterGraphContext ctx) =>
                    ctx.cmd.ClearRenderTarget(RTClearFlags.Color, Color.black, 1, 0));
            }
            var cameraData = frame.Get<UniversalCameraData>();
            var lights = frame.Get<UniversalLightData>();
            sources.Clear();
            visibleIndices.Clear();
            if (HoVolumeLightSource.Active.Count == 0)
                return;
            var medium = frame.GetOrCreate<HoAtmosphereMediumResources>();
            var resources = frame.Get<UniversalResourceData>();
            if (!medium.IsValid)
            {
                SetAllStatus("无有效大气介质");
                return;
            }
            if (!resources.cameraDepthTexture.IsValid())
            {
                SetAllStatus("无相机深度");
                return;
            }
            if (DebugShadowTarget == null && (medium.snapshot.densityAndWeight.x <= 0 || medium.snapshot.densityAndWeight.y <= 0))
            {
                SetAllStatus("大气密度或体积光权重为零");
                return;
            }
            if (intensity <= 0)
            {
                SetAllStatus("相机体积光强度为零");
                return;
            }
            var spatial = frame.Contains<HoSpatialResources>() ? frame.Get<HoSpatialResources>() : null;
            if (material == null)
            {
                var shader = Resources.Load<Shader>("HoVolumeLightLocal");
                if (shader == null)
                {
                    SetAllStatus("局部体积光 Shader 缺失");
                    return;
                }
                material = CoreUtils.CreateEngineMaterial(shader);
            }
            if (noise == null || noise.externalTexture == null)
            {
                noise?.Release();
                noise = RTHandles.Alloc(Resources.Load<Texture2D>("HoVolumeLightBlueNoise"));
            }
            for (int i = 0; i < lights.visibleLights.Length; ++i)
            {
                var visible = lights.visibleLights[i].light;
                if (visible)
                    visibleIndices[visible.GetInstanceID()] = i;
            }
            var desc = cameraData.cameraTargetDescriptor;
            var full = new Rect(0, 0, desc.width, desc.height);
            bool crop = useScissor && cameraData.isDefaultViewport && !desc.useDynamicScale && !desc.useDynamicScaleExplicit;
            var vp = cameraData.GetProjectionMatrix() * cameraData.GetViewMatrix();
            var optics = HoLightOptics.For(cameraData.camera);
            sources.AddRange(HoVolumeLightSource.Active);
            foreach (var source in sources)
            {
                if (source == null || !source.isActiveAndEnabled)
                    continue;
                if (opticalOverlay != null && opticalOverlay.Camera == cameraData.camera && opticalOverlay.Replaces(source))
                {
                    SetStatus(source, "当前相机已提交单独的光束");
                    continue;
                }
                var light = source.Source;
                if (light == null || !light.isActiveAndEnabled || light.intensity <= 0 || source.intensity <= 0)
                {
                    SetStatus(source, "灯光或体积亮度已关闭");
                    continue;
                }
                if (light.type != LightType.Spot && light.type != LightType.Point)
                {
                    SetStatus(source, "仅支持 Point / Spot");
                    continue;
                }
                if (!visibleIndices.TryGetValue(light.GetInstanceID(), out int visibleIndex))
                {
                    SetStatus(source, "本相机无可见照亮范围");
                    continue;
                }
                var bounds = new Bounds(light.transform.position, Vector3.one * light.range * 2);
                if (!bounds.Intersects(medium.snapshot.bounds))
                {
                    SetStatus(source, "与大气区域不相交");
                    continue;
                }
                bool point = light.type == LightType.Point;
                // Use the same scale-free pose for spot attenuation and the cone intersection.
                var lightPose = Matrix4x4.TRS(light.transform.position, light.transform.rotation, Vector3.one);
                UniversalRenderPipeline.GetLightAttenuationAndSpotDirection(light.type, light.range, lightPose,
                    light.spotAngle, light.innerSpotAngle, out var attenuation, out var spotDirection);
                int cookie = CookieSlot(lights, visibleIndex, light, source);
                // Neither a missing atlas slot nor an unshadowed HD draw opts into SD optics.
                // A view can opt an unconfigured SD spot into a different air shape, without
                // mutating the shared light or source during nested camera rendering.
                var shape = HoLightOptics.Resolve(optics, source);
                float aperture = !point && source.quality == HoVolumeLightQuality.SD && shape.Aperture > 0 && light.cookie == null
                    ? Mathf.Min(HoAtmosphereRegion.Finite(shape.Aperture), light.range) : 0;
                var beam = Beam(light, source, attenuation, cookie, aperture, shape.Angle, out float gain, out float tangent);
                Rect scissor = crop ? Scissor(vp * lightPose, point, light.range, tangent, aperture, full) : full;
                int resolution = Mathf.Clamp(Mathf.NextPowerOfTwo(source.shadowResolution), 128, 2048), faces = point ? 6 : 1;
                int columns = point ? 3 : 1, rows = point ? 2 : 1;
                TextureHandle shadow = graph.defaultResources.defaultShadowTexture;
                bool captured = false;
                float shadowStrength = light.shadowStrength * source.shadowStrength;
                bool wantsShadow = source.quality == HoVolumeLightQuality.HD && light.shadows != LightShadows.None
                    && (shadowStrength > 0 || DebugShadowTarget != null);
                HoVisibilityView field = default;
                bool useBake = wantsShadow && DebugShadowTarget == null &&
                    source.occlusion == HoVolumeLightOcclusion.BakedBackground &&
                    spatial != null && light.cookie == null && source.beamAngle <= 0 &&
                    (light.type == LightType.Point || light.spotAngle >= 2.6f) &&
                    spatial.TryImport(graph, light, resolution, out field);
                if (inspect && (!wantsShadow || source.occlusion != HoVolumeLightOcclusion.BakedBackground ||
                    useBake != (debug == HoVolumeLightDebugMode.BakedContribution)))
                {
                    SetStatus(source, useBake ? "HD：烘焙背景" : "当前调试视图已过滤此光源");
                    continue;
                }
                if (wantsShadow && !useBake)
                    captured = shadowCapture.Record(graph, frame, light, resolution, visibleIndex, out shadow);
                if (DebugShadowTarget != null && captured)
                    using (var builder = graph.AddRasterRenderPass<DebugData>("Local depth readback", out var data, HoVolumeLightLocalPassProfiling.VolumeLightDebug))
                    {
                        data.material = material;
                        data.shadow = shadow;
                        builder.UseTexture(shadow, AccessFlags.Read);
                        builder.SetRenderAttachment(graph.ImportTexture(DebugShadowTarget), 0, AccessFlags.WriteAll);
                        builder.AllowGlobalStateModification(true);
                        builder.SetRenderFunc(static (DebugData d, RasterGraphContext ctx) => { ctx.cmd.SetGlobalTexture("_HoDebugShadow", d.shadow); Blitter.BlitTexture(ctx.cmd, new Vector4(1, 1, 0, 0), d.material, 1); });
                    }
                // Only amortize a bounds pass on lights with a long march.
                TextureHandle tileBounds = TextureHandle.nullHandle;
                bool shadowed = captured && shadowStrength > 0;
                if (shadowed && light.shadows == LightShadows.Soft && source.stepCount >= 64 && SystemInfo.usesReversedZBuffer)
                    tileBounds = shadowBounds.Record(graph, shadow, out _, local: true);
                using (var builder = graph.AddRasterRenderPass<DrawData>("Ho Local Volume " + light.name, out var data, HoVolumeLightLocalPassProfiling.VolumeLightLocalDraw))
                {
                    data.material = material;
                    data.visibility = useBake ? field.texture : default;
                    data.pages = useBake ? field.pages : default;
                    if (useBake)
                    {
                        data.gridOrigin = field.grid.origin;
                        data.gridInverseSize = field.grid.InverseSize;
                        builder.UseTexture(field.texture, AccessFlags.Read);
                        if (field.pages.IsValid())
                        {
                            var size = field.grid.count;
                            var pages = HoSpatialLayout.PageSize(size);
                            data.gridDimensions = new Vector4(size.x, size.y, size.z, field.layout.Split);
                            data.pageDimensions = new Vector4(pages.x, pages.y, pages.z, 1f / field.layout.Depth);
                            builder.UseBuffer(field.pages, AccessFlags.Read);
                            data.material = Variant(ref sparse, "HO_VOLUME_SPARSE");
                        }
                        else data.material = Variant(ref baked, "HO_VOLUME_BAKED");
                    }
                    else if (aperture > 0)
                        data.material = Variant(ref apertureSpot, "HO_VOLUME_APERTURE");
                    else if (!shadowed)
                        data.material = Variant(ref unshadowed, "HO_VOLUME_UNSHADOWED");
                    else if (tileBounds.IsValid() && cookie < 0 && beam.x <= 0)
                        data.material = point ? Variant(ref boundedPoint, "HO_VOLUME_BOUNDED_POINT")
                                              : Variant(ref boundedSpot, "HO_VOLUME_BOUNDED_SPOT");
                    data.medium = medium;
                    data.depth = resources.cameraDepthTexture;
                    data.shadow = shadow;
                    data.bounds = tileBounds;
                    if (tileBounds.IsValid()) builder.UseTexture(tileBounds, AccessFlags.Read);
                    data.noise = graph.ImportTexture(noise);
                    if (captured)
                        System.Array.Copy(shadowCapture.Matrices, data.shadowMatrices ??= new Matrix4x4[6], faces);
                    data.worldToLight = lightPose.inverse;
                    var p = light.transform.position;
                    data.positionRange = new Vector4(p.x, p.y, p.z, light.range);
                    data.directionType = new Vector4(spotDirection.x, spotDirection.y, spotDirection.z, point ? 1 : 0);
                    Color color = lights.visibleLights[visibleIndex].finalColor * source.tint;
                    data.color = new Vector4(color.r, color.g, color.b, Mathf.Max(0, source.intensity) * gain);
                    data.attenuation = attenuation;
                    data.beam = beam;
                    // SD aperture and HD shadow bounds are mutually exclusive.
                    data.beam.w = tileBounds.IsValid() ? 1 : aperture;
                    data.scissor = scissor;
                    data.restrictRaster = scissor != full;
                    data.parameters = new Vector4(intensity, distance, Mathf.Clamp(source.stepCount, 16, 256), anisotropy);
                    data.shape = new Vector4(Mathf.Max(.01f, shape.Softness), Mathf.Clamp(source.edgeSoftness, .001f, 1), tangent, source.jitter ? 1 : 0);
                    data.shadowParameters = new Vector4(captured || useBake ? shadowStrength : 0, 1f / (resolution * columns), 1f / (resolution * rows), light.shadows == LightShadows.Soft ? 1 : 0);
                    builder.UseTexture(data.depth, AccessFlags.Read);
                    builder.UseTexture(medium.densityTexture, AccessFlags.Read);
                    if (!useBake) builder.UseTexture(shadow, AccessFlags.Read);
                    builder.UseTexture(data.noise, AccessFlags.Read);
                    builder.SetRenderAttachment(target, 0, AccessFlags.ReadWrite);
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc(static (DrawData d, RasterGraphContext ctx) =>
                    {
                        HoAtmosphereMediumBindings.Bind(ctx.cmd, d.medium, d.medium.snapshot.sampleTime);
                        ctx.cmd.SetGlobalTexture("_CameraDepthTexture", d.depth);
                        if (d.visibility.IsValid())
                        {
                            if (d.pages.IsValid())
                            {
                                ctx.cmd.SetGlobalBuffer(PageTableId, d.pages);
                                ctx.cmd.SetGlobalVector("_HoVisibilityGrid", d.gridDimensions);
                                ctx.cmd.SetGlobalVector("_HoVisibilityPages", d.pageDimensions);
                            }
                            ctx.cmd.SetGlobalTexture("_HoLocalVisibility", d.visibility);
                            ctx.cmd.SetGlobalVector("_HoVisibilityOrigin", d.gridOrigin);
                            ctx.cmd.SetGlobalVector("_HoVisibilityInverseSize", d.gridInverseSize);
                        }
                        else ctx.cmd.SetGlobalTexture("_HoLocalShadow", d.shadow);
                        if (d.bounds.IsValid())
                            ctx.cmd.SetGlobalTexture(HoVolumeLightShadowBounds.ShadowBoundsId, d.bounds);
                        ctx.cmd.SetGlobalTexture("_HoVolumeLightBlueNoise", d.noise);
                        ctx.cmd.SetGlobalVector("_HoLocalPositionRange", d.positionRange);
                        ctx.cmd.SetGlobalVector("_HoLocalDirectionType", d.directionType);
                        ctx.cmd.SetGlobalVector("_HoLocalColor", d.color);
                        ctx.cmd.SetGlobalVector("_HoLocalAttenuation", d.attenuation);
                        ctx.cmd.SetGlobalVector("_HoVolumeLightParams", d.parameters);
                        ctx.cmd.SetGlobalVector("_HoLocalShape", d.shape);
                        ctx.cmd.SetGlobalVector("_HoLocalShadowParams", d.shadowParameters);
                        ctx.cmd.SetGlobalMatrix("_HoLocalWorldToLight", d.worldToLight);
                        ctx.cmd.SetGlobalVector("_HoLocalBeam", d.beam);
                        if (!d.visibility.IsValid() && d.shadowParameters.x > 0)
                            ctx.cmd.SetGlobalMatrixArray("_HoLocalShadowMatrices", d.shadowMatrices);
                        if (d.restrictRaster)
                            ctx.cmd.EnableScissorRect(d.scissor);
                        Blitter.BlitTexture(ctx.cmd, new Vector4(1, 1, 0, 0), d.material, 0);
                        if (d.restrictRaster)
                            ctx.cmd.DisableScissorRect();
                    });
                }
                SetStatus(source, source.quality == HoVolumeLightQuality.SD ? "SD：范围 / 场景深度" :
                    useBake ? "HD：烘焙背景" :
                    captured && source.occlusion == HoVolumeLightOcclusion.BakedBackground ? "HD：烘焙未启用或已过期，当前实时" :
                    captured ? "HD：独立光源遮挡" :
                    light.shadows == LightShadows.None ? "HD：灯光未开启阴影" :
                    shadowStrength <= 0 ? "HD：阴影强度为零" : "HD：当前无有效 ShadowCaster");
            }
            sources.Clear();
        }
    }

    internal static class HoVolumeLightLocalPassProfiling
    {
        internal static readonly UnityEngine.Rendering.ProfilingSampler VolumeLightLocalShadow = new("Ho-VolumeLight Local Shadow");
        internal static readonly UnityEngine.Rendering.ProfilingSampler VolumeLightDebug = new("Ho-VolumeLight Debug");
        internal static readonly UnityEngine.Rendering.ProfilingSampler VolumeLightLocalDraw = new("Ho-VolumeLight Local Draw");
    }
}
