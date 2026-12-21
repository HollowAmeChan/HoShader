using System;
using System.Collections.Generic;
using HoUrpExtension.Atmosphere;
using HoUrpExtension.Spatial;
using HoUrpExtension.VolumeLight;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoUrpExtension.Editor.Spatial
{
    internal sealed class HoVisibilityPlan
    {
        internal readonly List<MeshRenderer> casters = new();
        internal readonly List<HoVolumeLightSource> sources = new();
        internal readonly List<HoSpatialGrid> grids = new();
        internal readonly List<string> skipped = new();
        internal readonly HoAtmosphereRegion region;
        internal readonly long bytes;
        internal bool Sparse => bytes > HoSpatialBake.Budget;
        internal readonly string error;
        internal readonly bool renderingLayers;

        internal HoVisibilityPlan(HoAtmosphereRegion region)
        {
            this.region = region;
            if (!region || !region.gameObject.scene.IsValid() || string.IsNullOrEmpty(region.gameObject.scene.path))
            {
                error = "请在已保存的舞台场景中选择区域。";
                return;
            }
            string path = region.gameObject.scene.path;
            if (!path.StartsWith("Assets/", StringComparison.Ordinal) || !path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
            {
                error = "请先将舞台场景保存到项目的 Assets 目录。";
                return;
            }
            if (!UniversalRenderPipeline.asset || !SystemInfo.supports3DTextures || !SystemInfo.supportsComputeShaders ||
                !SystemInfo.IsFormatSupported(GraphicsFormat.R8_UNorm, GraphicsFormatUsage.Sample) ||
                !SystemInfo.IsFormatSupported(GraphicsFormat.R8_UNorm, GraphicsFormatUsage.Linear))
            {
                error = "需要启用 HoURP，并支持计算着色器和 R8 三维纹理过滤。";
                return;
            }
            renderingLayers = UniversalRenderPipeline.asset.useRenderingLayers;
            var lights = new List<HoVolumeLightSource>();
            foreach (var go in region.gameObject.scene.GetRootGameObjects())
                lights.AddRange(go.GetComponentsInChildren<HoVolumeLightSource>(true));
            foreach (var source in lights)
            {
                if (source.occlusion != HoVolumeLightOcclusion.BakedBackground) continue;
                string reason = Exclusion(source);
                if (reason != null) { skipped.Add(source.name + " · " + reason); continue; }
                if (sources.Count == HoSpatialBake.LightLimit)
                {
                    skipped.Add(source.name + " · 超过四盏，继续实时");
                    continue;
                }
                if (!HoSpatialGrid.TryCreate(region.transform.localToWorldMatrix, region.size, region.visibilitySpacing,
                    source.Source, out var grid))
                {
                    skipped.Add(source.name + " · 与雾盒不相交、尺寸无效或单轴超出 2048 格");
                    continue;
                }
                sources.Add(source);
                grids.Add(grid);
                bytes += grid.Bytes;
            }
            error = CollectCasters(region, casters, skipped);
            if (error != null) return;
            if (sources.Count == 0) error = "请在符合条件的 HD 体积光源上选择「烘焙背景」。";
            else if (casters.Count == 0) error = "固定布景中没有可用的投影网格。";
            else if (Sparse)
            {
                long minimum = 0;
                var layout = new HoSpatialLayout { sparse = true };
                foreach (var grid in grids) minimum += layout.Bytes(grid.count);
                if (minimum > HoSpatialBake.Budget) error = "仅分块索引就超过 32 MiB，请增大格距或减少背景灯。";
            }
        }

        // A build machine only validates geometry. It needs neither a graphics device nor active lights.
        internal static string CollectCasters(HoAtmosphereRegion region, List<MeshRenderer> casters, List<string> skipped = null)
        {
            if (region.staticRoots == null || region.staticRoots.Length == 0)
                return "请选择固定布景根节点，包括可能从区域外投影的物体。";
            var seen = new HashSet<Renderer>();
            foreach (var root in region.staticRoots)
            {
                if (!root || root.gameObject.scene != region.gameObject.scene)
                    return "固定布景中有空项或其他场景的物体。";
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (!seen.Add(renderer)) continue;
                    string reason = Exclusion(renderer);
                    if (reason != null) skipped?.Add(renderer.name + " · " + reason);
                    else casters.Add((MeshRenderer)renderer);
                }
            }
            return null;
        }

        internal static string Exclusion(HoVolumeLightSource source)
        {
            Light light = source.Source;
            if (!source.isActiveAndEnabled || !light || !light.isActiveAndEnabled) return "未启用";
            if (light.type != LightType.Spot && light.type != LightType.Point) return "仅支持聚光灯与点光源";
            if (source.quality != HoVolumeLightQuality.HD || light.shadows == LightShadows.None ||
                light.shadowStrength * source.shadowStrength <= 0) return "没有体积阴影";
            if (light.cookie || source.beamAngle > 0) return "图案灯和独立光柱保持实时";
            if (light.type == LightType.Spot && light.spotAngle < 2.6f) return "极窄光束保持实时";
            return Dynamic(source.transform);
        }

        private static string Dynamic(Transform t)
        {
            if (t.GetComponentInParent<Animator>(true) || t.GetComponentInParent<Animation>(true) ||
                t.GetComponentInParent<LODGroup>(true) || t.GetComponentInParent<Rigidbody>(true))
                return "动画、物理或分级网格";
            foreach (var script in t.GetComponentsInParent<MonoBehaviour>(true))
            {
                if (!script) continue;
                var type = script.GetType();
                if (type.Namespace?.StartsWith("HoLive", StringComparison.Ordinal) == true) return "演出驱动对象";
            }
            return null;
        }

        private static string Exclusion(Renderer r)
        {
            if (r is not MeshRenderer mesh) return "非固定网格";
            if (!r.gameObject.activeInHierarchy || !r.enabled || r.forceRenderingOff ||
                r.shadowCastingMode == ShadowCastingMode.Off) return "当前不投影";
            if (r.HasPropertyBlock()) return "存在独立材质参数";
            if (!r.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) return "缺少网格";
            var materials = mesh.sharedMaterials;
            if (materials.Length == 0 || Array.Exists(materials, item => !item)) return "缺少材质";
            return Dynamic(r.transform);
        }

        internal string GeometryHash() => GeometryHash(casters);

        internal static string GeometryHash(List<MeshRenderer> casters)
        {
            var hash = new Hash128();
            var assets = new Dictionary<Object, Hash128>();
            Hash128 Stamp(Object item)
            {
                if (!item) return default;
                if (assets.TryGetValue(item, out var value)) return value;
                if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(item, out string guid, out long fileId))
                    throw new InvalidOperationException(item.name + " 不是持久资产，请先保存固定布景的网格和材质。");
                value.Append(guid);
                value.Append(ref fileId);
                if (item is Material material)
                {
                    // Importers can fill in missing defaults on first use. Compare effective
                    // properties so an equivalent saved .mat does not invalidate a capture.
                    var shader = material.shader;
                    var shaderHash = Stamp(shader);
                    value.Append(ref shaderHash);
                    value.Append(material.GetShaderPassEnabled("ShadowCaster") ? 1 : 0);
                    value.Append(material.renderQueue);
                    var keywords = material.shaderKeywords;
                    Array.Sort(keywords, StringComparer.Ordinal);
                    foreach (var keyword in keywords) value.Append(keyword);
                    for (int i = 0; i < shader.GetPropertyCount(); i++)
                    {
                        int id = shader.GetPropertyNameId(i);
                        switch (shader.GetPropertyType(i))
                        {
                            case ShaderPropertyType.Texture:
                                var texture = Stamp(material.GetTexture(id));
                                var scale = material.GetTextureScale(id);
                                var offset = material.GetTextureOffset(id);
                                value.Append(ref texture);
                                value.Append(ref scale);
                                value.Append(ref offset);
                                break;
                            case ShaderPropertyType.Int:
                                value.Append(material.GetInteger(id));
                                break;
                            case ShaderPropertyType.Vector:
                            case ShaderPropertyType.Color:
                                var vector = material.GetVector(id);
                                value.Append(ref vector);
                                break;
                            default:
                                value.Append(material.GetFloat(id));
                                break;
                        }
                    }
                }
                else
                {
                    var dependency = AssetDatabase.GetAssetDependencyHash(AssetDatabase.GUIDToAssetPath(guid));
                    value.Append(ref dependency);
                }
                assets.Add(item, value);
                return value;
            }
            void AppendAsset(Object item)
            {
                var stamp = Stamp(item);
                hash.Append(ref stamp);
            }
            foreach (var mesh in casters)
            {
                var transform = mesh.localToWorldMatrix;
                hash.Append(ref transform);
                hash.Append(mesh.gameObject.layer);
                hash.Append((int)mesh.renderingLayerMask);
                hash.Append((int)mesh.shadowCastingMode);
                AppendAsset(mesh.GetComponent<MeshFilter>().sharedMesh);
                AppendAsset(mesh.additionalVertexStreams);
                foreach (var material in mesh.sharedMaterials) AppendAsset(material);
            }
            return hash.ToString();
        }
    }
}
