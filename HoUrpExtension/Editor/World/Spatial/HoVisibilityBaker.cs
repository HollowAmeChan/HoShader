using System;
using System.IO;
using System.Linq;
using HoUrpExtension.Atmosphere;
using HoUrpExtension.Spatial;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoUrpExtension.Editor.Spatial
{
    internal static class HoVisibilityBaker
    {
        // Each successful version has its own path. Failed captures and Undo keep the previous data intact.
        internal static HoSpatialBake Bake(HoAtmosphereRegion region)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请在编辑模式烘焙。");
            var plan = new HoVisibilityPlan(region);
            if (plan.error != null) throw new InvalidOperationException(plan.error);

            var draft = ScriptableObject.CreateInstance<HoSpatialBake>();
            try
            {
                draft.version = HoSpatialBake.CurrentVersion;
                draft.geometryHash = plan.GeometryHash();
                draft.localToWorld = region.transform.localToWorldMatrix;
                draft.regionSize = region.size;
                draft.spacing = region.visibilitySpacing;
                draft.renderingLayers = plan.renderingLayers;
                draft.fields = new HoSpatialBake.Field[plan.sources.Count];
                using (var capture = new HoStaticLightCapture(plan.casters))
                {
                    long remaining = HoSpatialBake.Budget;
                    for (int i = 0; i < draft.fields.Length; i++)
                    {
                        var source = plan.sources[i];
                        var grid = plan.grids[i];
                        var light = source.Source;
                        byte[] Capture(int z, int depth)
                        {
                            if (!Application.isBatchMode && EditorUtility.DisplayCancelableProgressBar("Ho Atmosphere",
                                source.name, (i + (float)z / grid.count.z) / draft.fields.Length))
                                throw new OperationCanceledException("已取消，保留原烘焙。");
                            var samples = capture.Capture(source, grid, draft.localToWorld, z, depth);
                            if (!samples.AsSpan().SequenceEqual(capture.Capture(source, grid, draft.localToWorld, z, depth)))
                                throw new InvalidOperationException(source.name + " 连续两次捕获不一致，请排除动态布景或时变裁切。");
                            return samples;
                        }
                        HoSpatialLayout layout = default;
                        byte[] data = plan.Sparse
                            ? HoVisibilityPacker.Pack(grid.count, remaining, Capture, out layout)
                            : Capture(0, grid.count.z);
                        remaining -= data.Length;
                        var key = GlobalObjectId.GetGlobalObjectIdSlow(light).ToString();
                        int resolution = Mathf.Clamp(Mathf.NextPowerOfTwo(source.shadowResolution), 128, 2048);
                        var field = new HoSpatialBake.Field(light, resolution, grid, key, data, layout);
                        if (!field.Verify(field.Unpack())) throw new InvalidDataException(source.name + " 数据校验失败。");
                        draft.fields[i] = field;
                    }
                }
                var asset = Store(region.gameObject.scene.path, draft);
                Assign(region, new HoSpatialBinding
                {
                    asset = asset,
                    roots = (Transform[])region.staticRoots.Clone(),
                    lights = plan.sources.Select(s => s.Source).ToArray(),
                    casters = plan.casters.Select(m => new HoSpatialBinding.Caster(m)).ToArray()
                });
                return asset;
            }
            finally
            {
                if (!Application.isBatchMode) EditorUtility.ClearProgressBar();
                if (draft && !EditorUtility.IsPersistent(draft)) Object.DestroyImmediate(draft);
            }
        }

        private static string Fingerprint(HoSpatialBake asset)
        {
            var hash = new Hash128();
            hash.Append(asset.version);
            hash.Append(asset.geometryHash);
            hash.Append(ref asset.localToWorld);
            hash.Append(ref asset.regionSize);
            hash.Append(asset.spacing);
            hash.Append(asset.renderingLayers ? 1 : 0);
            foreach (var f in asset.fields)
            {
                hash.Append(f.key);
                hash.Append(ref f.position);
                hash.Append(ref f.direction);
                hash.Append((int)f.type);
                hash.Append((int)f.shadows);
                hash.Append(f.range);
                hash.Append(f.angle);
                hash.Append(f.nearPlane);
                hash.Append(f.bias);
                hash.Append(f.normalBias);
                hash.Append(f.resolution);
                hash.Append(f.layers);
                hash.Append(f.renderingLayers);
                hash.Append(ref f.grid);
                hash.Append(f.layout.sparse ? 1 : 0);
                hash.Append(f.layout.smallCount);
                hash.Append(f.layout.largeCount);
                hash.Append(ref f.checksum);
            }
            return hash.ToString();
        }

        private static HoSpatialBake Store(string scenePath, HoSpatialBake draft)
        {
            string parent = Path.GetDirectoryName(scenePath).Replace('\\', '/');
            string folder = parent + "/HoSpatial";
            if (!AssetDatabase.IsValidFolder(folder) && string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent, "HoSpatial")))
                throw new IOException("无法在舞台目录下建立 HoSpatial 文件夹。");
            string key = Fingerprint(draft);
            string path = $"{folder}/{Path.GetFileNameWithoutExtension(scenePath)}_{key}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<HoSpatialBake>(path);
            if (existing && existing.WithinBudget() && Fingerprint(existing) == key &&
                Array.TrueForAll(existing.fields, f => f.Verify(f.Unpack()))) return existing;

            path = AssetDatabase.GenerateUniqueAssetPath(path);
            if (File.Exists(path) || File.Exists(path + ".meta") || Directory.Exists(path))
                throw new IOException("烘焙路径已被占用，请刷新项目后重试。");
            AssetDatabase.CreateAsset(draft, path);
            if (!AssetDatabase.Contains(draft)) throw new IOException("无法创建空间遮挡资产。");
            AssetDatabase.SaveAssetIfDirty(draft);
            if (EditorUtility.IsDirty(draft) || !File.Exists(path)) throw new IOException("空间遮挡资产保存失败。");
            return draft;
        }

        internal static void Assign(HoAtmosphereRegion region, HoSpatialBinding binding)
        {
            Undo.RegisterCompleteObjectUndo(region, "更新固定布景遮挡");
            region.spatial = binding;
            PrefabUtility.RecordPrefabInstancePropertyModifications(region);
            EditorSceneManager.MarkSceneDirty(region.gameObject.scene);
            SceneView.RepaintAll();
        }
    }
}
