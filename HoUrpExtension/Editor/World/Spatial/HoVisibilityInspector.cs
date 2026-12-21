using System;
using System.Linq;
using HoUrpExtension.Atmosphere;
using HoUrpExtension.Spatial;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoUrpExtension.Editor.Spatial
{
    internal sealed class HoVisibilityInspector : IDisposable
    {
        private bool expanded, exclusions, preview;
        private double nextRefresh;
        private HoVisibilityPlan plan;
        private string error;
        private int lightIndex, slice, drawnSlice = -1;
        private Texture2D image;
        private HoSpatialBake.Field cached;
        private byte[] samples;

        internal void Draw(SerializedObject serialized)
        {
            expanded = EditorGUILayout.Foldout(expanded, "固定布景遮挡", true);
            if (!expanded)
            {
                Dispose();
                return;
            }

            EditorGUILayout.PropertyField(serialized.FindProperty("staticRoots"), true);
            EditorGUILayout.PropertyField(serialized.FindProperty("visibilitySpacing"));
            if (serialized.ApplyModifiedProperties()) nextRefresh = 0;
            if (serialized.isEditingMultipleObjects)
            {
                EditorGUILayout.HelpBox("请单选一个大气区域烘焙。", MessageType.Info);
                return;
            }

            var region = (HoAtmosphereRegion)serialized.targetObject;
            if (plan == null || plan.region != region || EditorApplication.timeSinceStartup >= nextRefresh)
            {
                plan = new HoVisibilityPlan(region);
                nextRefresh = EditorApplication.timeSinceStartup + .75;
            }
            EditorGUILayout.LabelField("固定投影网格", plan.casters.Count.ToString());
            EditorGUILayout.LabelField("直接存储", $"{plan.bytes / 1048576.0:F2} / 32 MiB");
            if (plan.Sparse && plan.error == null)
                EditorGUILayout.HelpBox("直接存储超出预算，将按原格距分块。分块后仍超过 32 MiB 时保留原烘焙。", MessageType.Info);
            var asset = region.spatial?.asset;
            for (int i = 0; i < plan.sources.Count; i++)
            {
                var source = plan.sources[i];
                if (!source) { nextRefresh = 0; continue; }
                var grid = plan.grids[i];
                EditorGUILayout.LabelField(source.name, $"{grid.count}   {grid.Bytes / 1048576.0:F2} MiB");
                if (!asset || region.spatial.lights == null || asset.fields == null) continue;
                int index = Array.IndexOf(region.spatial.lights, source.Source);
                int resolution = Mathf.Clamp(Mathf.NextPowerOfTwo(source.shadowResolution), 128, 2048);
                if (index < 0 || index >= asset.fields.Length || asset.fields[index] == null ||
                    !asset.fields[index].Matches(source.Source, resolution) || !asset.fields[index].IsComplete(grid))
                    EditorGUILayout.LabelField("此灯缺少匹配的遮挡数据，重新烘焙前保持实时。", EditorStyles.wordWrappedMiniLabel);
            }

            if (plan.skipped.Count > 0 && (exclusions = EditorGUILayout.Foldout(exclusions, $"排除项 ({plan.skipped.Count})", true)))
                foreach (string item in plan.skipped) EditorGUILayout.LabelField(item, EditorStyles.wordWrappedMiniLabel);
            if (plan.error != null)
                EditorGUILayout.HelpBox(plan.error, plan.bytes > HoSpatialBake.Budget ? MessageType.Warning : MessageType.Info);
            else
                EditorGUILayout.HelpBox("请包含区域外的固定挡光物和仅投影网格。角色与动态道具不参与背景遮挡。烘焙后请在 Ho Atmosphere Volume 中开启「使用烘焙遮挡」。", MessageType.Info);

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(plan.error != null))
                    if (GUILayout.Button(asset ? "重新烘焙" : "烘焙固定遮挡"))
                    {
                        error = null;
                        try
                        {
                            asset = HoVisibilityBaker.Bake(region);
                            nextRefresh = 0;
                            Dispose();
                        }
                        catch (Exception ex) { error = ex.Message; }
                    }
                using (new EditorGUI.DisabledScope(!asset))
                    if (GUILayout.Button(new GUIContent("解除引用", "保留历史资产，允许撤销。")))
                    {
                        HoVisibilityBaker.Assign(region, new HoSpatialBinding());
                        Dispose();
                        error = null;
                        asset = null;
                    }
            }
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
            if (!asset) return;
            using (new EditorGUI.DisabledScope(true)) EditorGUILayout.ObjectField("烘焙资产", asset, typeof(HoSpatialBake), false);
            var binding = region.spatial;
            if (asset.WithinBudget())
            {
                string storage = asset.fields.Any(f => f.layout.sparse) ? "分块" : "直接";
                EditorGUILayout.LabelField("当前烘焙", $"{storage} · {asset.fields.Sum(f => f.Bytes) / 1048576.0:F2} MiB");
            }
            if (!asset.Matches(region.transform.localToWorldMatrix, region.size, region.visibilitySpacing, plan.renderingLayers) ||
                !binding.Matches(region.staticRoots))
                EditorGUILayout.HelpBox("区域或布景已变化，体积阴影回退实时。", MessageType.Warning);
            if (!asset.WithinBudget() || binding.lights == null || binding.lights.Length != asset.fields.Length) return;
            preview = EditorGUILayout.Foldout(preview, "逐灯遮挡切片", true);
            if (!preview) { Dispose(); return; }
            int previous = lightIndex;
            lightIndex = EditorGUILayout.Popup("光源", Mathf.Clamp(lightIndex, 0, binding.lights.Length - 1),
                binding.lights.Select(l => l ? l.name : "光源已移除").ToArray());
            var field = asset.fields[lightIndex];
            if (previous != lightIndex || cached != field)
            {
                Dispose();
                cached = field;
                samples = field.Unpack();
                if (!field.Verify(samples)) samples = null;
                slice = field.grid.count.z / 2;
            }
            if (samples == null)
            {
                EditorGUILayout.HelpBox("切片数据损坏，请重新烘焙。", MessageType.Warning);
                return;
            }
            var light = binding.lights[lightIndex];
            if (light && light.TryGetComponent<HoUrpExtension.VolumeLight.HoVolumeLightSource>(out var previewSource))
                EditorGUILayout.LabelField("当前路径", previewSource.Status);
            var n = field.grid.count;
            slice = EditorGUILayout.IntSlider("局部 Z", slice, 0, n.z - 1);
            if (slice != drawnSlice || !image)
            {
                DrawSlice(n);
                SceneView.RepaintAll();
            }
            var rect = GUILayoutUtility.GetRect(40, 180, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint) EditorGUI.DrawPreviewTexture(rect, image, null, ScaleMode.ScaleToFit);
            EditorGUILayout.LabelField("白色表示光能到达，黑色表示被布景遮挡。场景视图显示对应的裁剪盒和切片。", EditorStyles.wordWrappedMiniLabel);
        }

        private void DrawSlice(Vector3Int n)
        {
            int w = Mathf.Min(512, n.x), h = Mathf.Min(512, n.y);
            if (!image) image = new Texture2D(w, h, TextureFormat.RGBA32, false, true)
                { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    byte v = cached.layout.Sample(samples, n, x * n.x / w, y * n.y / h, slice);
                    pixels[y * w + x] = new Color32(v, v, v, 255);
                }
            image.SetPixels32(pixels);
            image.Apply(false);
            drawnSlice = slice;
        }

        internal void DrawCoverage(HoAtmosphereRegion region)
        {
            if (cached == null || !image || region.spatial?.asset == null) return;
            var grid = cached.grid;
            var size = Vector3.Scale(grid.step, grid.count);
            var center = grid.origin + size * .5f;
            using (new Handles.DrawingScope(region.spatial.asset.localToWorld))
            {
                Handles.DrawWireCube(center, size);
                center.z = grid.origin.z + (slice + .5f) * grid.step.z;
                size.z = 0;
                Handles.DrawWireCube(center, size);
            }
        }

        public void Dispose()
        {
            if (image) Object.DestroyImmediate(image);
            image = null;
            drawnSlice = -1;
            samples = null;
            cached = null;
        }
    }
}
