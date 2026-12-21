using System.Collections.Generic;
using Unity.Collections;
using HoUrpExtension.Atmosphere;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.VolumeLight
{
    // Transient per-camera atlases: neither the SDF nor screen depth crops source shadows.
    internal sealed class HoVolumeLightLocalPass : ScriptableRenderPass
    {
        private Material material, boundedSpot, boundedPoint, unshadowed;
        private RTHandle noise;
        private float intensity, anisotropy, distance;
        private bool useScissor;
        internal static RTHandle DebugShadowTarget;
        private readonly List<HoVolumeLightSource> sources = new();
        private readonly Dictionary<int, int> visibleIndices = new();
        // Scratch space for recording only. RenderGraph jobs receive their own matrix copies.
        private readonly Matrix4x4[] views = new Matrix4x4[6], projections = new Matrix4x4[6], matrices = new Matrix4x4[6];
        private readonly Plane[] cullPlanes = new Plane[6];
        private readonly HoVolumeLightShadowBounds shadowBounds;
        internal HoVolumeLightLocalPass(HoVolumeLightShadowBounds shadowBounds)
        {
            this.shadowBounds = shadowBounds;
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }
        internal void Setup(float intensity, float anisotropy, float distance, bool useScissor)
        {
            this.intensity = intensity;
            this.anisotropy = anisotropy;
            this.distance = distance;
            this.useScissor = useScissor;
        }
        internal void Dispose()
        {
            CoreUtils.Destroy(material);
            CoreUtils.Destroy(boundedSpot);
            CoreUtils.Destroy(boundedPoint);
            CoreUtils.Destroy(unshadowed);
            material = boundedSpot = boundedPoint = unshadowed = null;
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

        private sealed class ShadowData
        {
            internal RendererListHandle list;
            internal Matrix4x4 view, projection, cameraView, cameraProjection;
            internal Vector4 bias, lightPosition;
            internal Rect viewport;
        }
        private sealed class DrawData
        {
            internal Material material;
            internal HoAtmosphereMediumResources medium;
            internal TextureHandle depth, shadow, noise, bounds;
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

        private static Vector4 Beam(Light light, HoVolumeLightSource source, Vector4 attenuation, int cookie,
            out float gain, out float tangent)
        {
            gain = 1;
            tangent = 0;
            var parameters = new Vector4(0, 0, cookie, 0);
            if (light.type != LightType.Spot)
                return parameters;
            float realAngle = light.spotAngle;
            float angle = Mathf.Clamp(HoAtmosphereRegion.Finite(source.beamAngle), 0, 179);
            bool independent = angle > 0;
            float halfAngle = (independent ? Mathf.Max(angle, .1f) : realAngle) * Mathf.Deg2Rad * .5f;
            tangent = Mathf.Tan(halfAngle);

            // Use URP's returned coefficients, including this version's narrow-angle floor.
            float axis = Mathf.Clamp01(attenuation.z + attenuation.w);
            float peak = axis * axis;
            if (source.stabilizeBeam)
                gain = Mathf.Min(Mathf.Max(1, HoAtmosphereRegion.Finite(source.maxBeamGain, 16)), 1f / Mathf.Max(peak, 1e-6f));
            if (independent)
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

        // A spot's apex and four far-plane corners conservatively enclose the entire
        // integration frustum. A point uses a box enclosing its sphere. Never crop
        // shadow capture to this rectangle: it can have off-camera casters.
        private static Rect Scissor(Matrix4x4 clipFromLight, bool point, float range, float tangent, Rect full)
        {
            Vector2 lo = Vector2.one, hi = Vector2.zero;
            float r = point ? range : tangent * range;
            for (int i = 0; i < (point ? 8 : 5); ++i)
            {
                var p = !point && i == 4 ? Vector3.zero : new Vector3((i & 1) == 0 ? -r : r,
                    (i & 2) == 0 ? -r : r, (i & 4) == 0 ? range : -range);
                Vector4 clip = clipFromLight * new Vector4(p.x, p.y, p.z, 1);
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
            var rendering = frame.Get<UniversalRenderingData>();
            var shadowData = frame.Get<UniversalShadowData>();
            // A nested camera or renderer rebuild can invalidate a context saved by a camera callback.
            var cullContext = frame.Get<CullContextData>();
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
            sources.AddRange(HoVolumeLightSource.Active);
            foreach (var source in sources)
            {
                if (source == null || !source.isActiveAndEnabled)
                    continue;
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
                var beam = Beam(light, source, attenuation, cookie, out float gain, out float tangent);
                Rect scissor = crop ? Scissor(vp * lightPose, point, light.range, tangent, full) : full;
                int resolution = Mathf.Clamp(Mathf.NextPowerOfTwo(source.shadowResolution), 128, 2048), faces = point ? 6 : 1;
                int columns = point ? 3 : 1, rows = point ? 2 : 1;
                TextureHandle shadow = graph.defaultResources.defaultShadowTexture;
                bool captured = false;
                var shadowCull = rendering.cullResults;
                int shadowIndex = visibleIndex;
                float shadowStrength = light.shadowStrength * source.shadowStrength;
                bool wantsShadow = source.quality == HoVolumeLightQuality.HD && light.shadows != LightShadows.None
                    && (shadowStrength > 0 || DebugShadowTarget != null);
                if (wantsShadow && cameraData.camera.TryGetCullingParameters(out var culling))
                {
                    float range = Mathf.Max(.1f, light.range);
                    var view = Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.TRS(light.transform.position - Vector3.forward * range, Quaternion.identity, Vector3.one).inverse;
                    culling.cullingMatrix = Matrix4x4.Ortho(-range, range, -range, range, .001f, range * 2 + .01f) * view;
                    GeometryUtility.CalculateFrustumPlanes(culling.cullingMatrix, cullPlanes);
                    culling.cullingPlaneCount = cullPlanes.Length;
                    for (int i = 0; i < cullPlanes.Length; ++i)
                        culling.SetCullingPlane(i, cullPlanes[i]);
                    culling.origin = light.transform.position;
                    culling.isOrthographic = true;
                    culling.cullingMask = uint.MaxValue;
                    culling.shadowDistance = range * 2;
                    culling.cullingOptions = CullingOptions.ShadowCasters | CullingOptions.NeedsLighting;
                    shadowCull = cullContext.Cull(ref culling);
                    shadowIndex = -1;
                    for (int i = 0; i < shadowCull.visibleLights.Length; ++i)
                        if (shadowCull.visibleLights[i].light == light)
                        {
                            shadowIndex = i;
                            break;
                        }
                }
                if (wantsShadow && shadowIndex >= 0 && shadowCull.GetShadowCasterBounds(shadowIndex, out _))
                {
                    var splits = new NativeArray<ShadowSplitData>(faces, Allocator.Temp);
                    var perLight = new NativeArray<LightShadowCasterCullingInfo>(shadowCull.visibleLights.Length, Allocator.Temp);
                    for (int face = 0; face < faces; ++face)
                    {
                        ShadowSplitData split;
                        if (point)
                            ShadowUtils.ExtractPointLightMatrix(ref shadowCull, shadowData, shadowIndex, (CubemapFace)face, 2, out matrices[face], out views[face], out projections[face], out split);
                        else
                            ShadowUtils.ExtractSpotLightMatrix(ref shadowCull, shadowData, shadowIndex, out matrices[face], out views[face], out projections[face], out split);
                        splits[face] = split;
                    }
                    perLight[shadowIndex] = new LightShadowCasterCullingInfo { splitRange = new RangeInt(0, faces), projectionType = BatchCullingProjectionType.Perspective };
                    cullContext.CullShadowCasters(shadowCull, new ShadowCastersCullingInfos { splitBuffer = splits, perLightInfos = perLight });
                    splits.Dispose();
                    perLight.Dispose();
                    shadow = graph.CreateTexture(new TextureDesc(resolution * columns, resolution * rows)
                    {
                        name = "Ho Local LightDepth " + light.name,
                        depthBufferBits = DepthBits.Depth16,
                        isShadowMap = true,
                        clearBuffer = true,
                        filterMode = FilterMode.Bilinear
                    });
                    for (int face = 0; face < faces; ++face)
                    {
                        var view = views[face];
                        var projection = projections[face];
                        var atlas = Matrix4x4.identity;
                        atlas.m00 = 1f / columns;
                        atlas.m11 = 1f / rows;
                        atlas.m03 = (float)(face % columns) / columns;
                        atlas.m13 = (float)(face / columns) / rows;
                        matrices[face] = atlas * matrices[face];
                        using var builder = graph.AddRasterRenderPass<ShadowData>("Ho Local LightDepth Face " + face, out var data, HoVolumeLightLocalPassProfiling.VolumeLightLocalShadow);
                        var settings = new ShadowDrawingSettings(shadowCull, shadowIndex) { splitIndex = face, useRenderingLayerMaskTest = UniversalRenderPipeline.asset.useRenderingLayers };
                        data.list = graph.CreateShadowRendererList(ref settings);
                        builder.UseRendererList(data.list);
                        data.view = view;
                        data.projection = projection;
                        data.cameraView = cameraData.GetViewMatrix();
                        data.cameraProjection = cameraData.GetProjectionMatrix();
                        float texelSize = (point ? Mathf.Tan(46 * Mathf.Deg2Rad) : Mathf.Tan(light.spotAngle * .5f * Mathf.Deg2Rad)) * light.range / resolution;
                        data.bias = new Vector4(-light.shadowBias * texelSize, point ? 0 : -light.shadowNormalBias * texelSize, 1, 0);
                        data.lightPosition = light.transform.position;
                        data.viewport = new Rect(face % columns * resolution, face / columns * resolution, resolution, resolution);
                        builder.SetRenderAttachmentDepth(shadow, AccessFlags.ReadWrite);
                        builder.AllowGlobalStateModification(true);
                        builder.SetRenderFunc(static (ShadowData d, RasterGraphContext ctx) =>
                        {
                            ctx.cmd.SetGlobalVector("_ShadowBias", d.bias);
                            ctx.cmd.SetGlobalVector("_LightPosition", d.lightPosition);
                            ctx.cmd.EnableShaderKeyword("_CASTING_PUNCTUAL_LIGHT_SHADOW");
                            ctx.cmd.SetGlobalDepthBias(1, 2.5f);
                            ctx.cmd.SetViewProjectionMatrices(d.view, d.projection);
                            ctx.cmd.SetViewport(d.viewport);
                            ctx.cmd.DrawRendererList(d.list);
                            ctx.cmd.SetGlobalDepthBias(0, 0);
                            ctx.cmd.DisableShaderKeyword("_CASTING_PUNCTUAL_LIGHT_SHADOW");
                            ctx.cmd.SetViewProjectionMatrices(d.cameraView, d.cameraProjection);
                        });
                        captured = true;
                    }
                }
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
                    if (!shadowed)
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
                        System.Array.Copy(matrices, data.shadowMatrices ??= new Matrix4x4[6], faces);
                    data.worldToLight = lightPose.inverse;
                    var p = light.transform.position;
                    data.positionRange = new Vector4(p.x, p.y, p.z, light.range);
                    data.directionType = new Vector4(spotDirection.x, spotDirection.y, spotDirection.z, point ? 1 : 0);
                    Color color = lights.visibleLights[visibleIndex].finalColor * source.tint;
                    data.color = new Vector4(color.r, color.g, color.b, Mathf.Max(0, source.intensity) * gain);
                    data.attenuation = attenuation;
                    data.beam = beam;
                    data.beam.w = tileBounds.IsValid() ? 1 : 0;
                    data.scissor = scissor;
                    data.restrictRaster = scissor != full;
                    data.parameters = new Vector4(intensity, distance, Mathf.Clamp(source.stepCount, 16, 256), anisotropy);
                    data.shape = new Vector4(Mathf.Max(.01f, source.sourceRadius), Mathf.Clamp(source.edgeSoftness, .001f, 1), tangent, source.jitter ? 1 : 0);
                    data.shadowParameters = new Vector4(captured ? shadowStrength : 0, 1f / (resolution * columns), 1f / (resolution * rows), light.shadows == LightShadows.Soft ? 1 : 0);
                    builder.UseTexture(data.depth, AccessFlags.Read);
                    builder.UseTexture(medium.densityTexture, AccessFlags.Read);
                    builder.UseTexture(shadow, AccessFlags.Read);
                    builder.UseTexture(data.noise, AccessFlags.Read);
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc(static (DrawData d, RasterGraphContext ctx) =>
                    {
                        HoAtmosphereMediumBindings.Bind(ctx.cmd, d.medium, d.medium.snapshot.sampleTime);
                        ctx.cmd.SetGlobalTexture("_CameraDepthTexture", d.depth);
                        ctx.cmd.SetGlobalTexture("_HoLocalShadow", d.shadow);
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
                        if (d.shadowParameters.x > 0)
                            ctx.cmd.SetGlobalMatrixArray("_HoLocalShadowMatrices", d.shadowMatrices);
                        if (d.restrictRaster)
                            ctx.cmd.EnableScissorRect(d.scissor);
                        Blitter.BlitTexture(ctx.cmd, new Vector4(1, 1, 0, 0), d.material, 0);
                        if (d.restrictRaster)
                            ctx.cmd.DisableScissorRect();
                    });
                }
                SetStatus(source, source.quality == HoVolumeLightQuality.SD ? "SD：范围 / 场景深度" :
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
