using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.VolumeLight
{
    // The editor and the live light use the same ShadowCaster passes, bias and face layout.
    internal sealed class HoVolumeLightShadowCapture
    {
        private readonly Plane[] cullPlanes = new Plane[6];
        private readonly Matrix4x4[] projections = new Matrix4x4[6], views = new Matrix4x4[6];
        internal readonly Matrix4x4[] Matrices = new Matrix4x4[6];

        private sealed class ShadowData
        {
            internal RendererListHandle list;
            internal Matrix4x4 view, projection, cameraView, cameraProjection;
            internal Vector4 bias, lightPosition;
            internal Rect viewport;
        }

        internal bool Record(RenderGraph graph, ContextContainer frame, Light light, int resolution,
            int visibleIndex, out TextureHandle shadow, bool isolated = false)
        {
            shadow = graph.defaultResources.defaultShadowTexture;
            var cameraData = frame.Get<UniversalCameraData>();
            var shadowData = frame.Get<UniversalShadowData>();
            var cullContext = frame.Get<CullContextData>();
            var shadowCull = frame.Get<UniversalRenderingData>().cullResults;
            int shadowIndex = visibleIndex;
            bool point = light.type == LightType.Point;
            int faces = point ? 6 : 1, columns = point ? 3 : 1, rows = point ? 2 : 1;
            if (cameraData.camera.TryGetCullingParameters(out var culling))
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
                // An editor bake uses a private scene containing exactly one light.
                if (isolated)
                    culling.maximumVisibleLights = 1;
                shadowCull = cullContext.Cull(ref culling);
                shadowIndex = -1;
                for (int i = 0; i < shadowCull.visibleLights.Length; ++i)
                    if (shadowCull.visibleLights[i].light == light)
                    {
                        shadowIndex = i;
                        break;
                    }
            }
            if (shadowIndex < 0 || (isolated && shadowCull.visibleLights.Length != 1) ||
                !shadowCull.GetShadowCasterBounds(shadowIndex, out _))
                return false;

            var splits = new NativeArray<ShadowSplitData>(faces, Allocator.Temp);
            var perLight = new NativeArray<LightShadowCasterCullingInfo>(shadowCull.visibleLights.Length, Allocator.Temp);
            for (int face = 0; face < faces; ++face)
            {
                ShadowSplitData split;
                bool valid = point
                    ? ShadowUtils.ExtractPointLightMatrix(ref shadowCull, shadowData, shadowIndex, (CubemapFace)face, 2, out Matrices[face], out views[face], out projections[face], out split)
                    : ShadowUtils.ExtractSpotLightMatrix(ref shadowCull, shadowData, shadowIndex, out Matrices[face], out views[face], out projections[face], out split);
                if (!valid && isolated)
                {
                    splits.Dispose();
                    perLight.Dispose();
                    return false;
                }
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
                Matrices[face] = atlas * Matrices[face];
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
            }
            return true;
        }
    }
}
