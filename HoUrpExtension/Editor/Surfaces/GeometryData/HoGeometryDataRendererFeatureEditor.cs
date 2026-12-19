using System.Collections.Generic;
using HoUrpExtension.GeometryData;
using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.GeometryData
{
    [CustomEditor(typeof(HoGeometryDataRendererFeature))]
    internal sealed class HoGeometryDataRendererFeatureEditor : UnityEditor.Editor
    {
        private bool showSources, showOutlines, showTensions;
        private double refreshAt;
        private HoGeometryDataOutlineCorrection[] outlines = new HoGeometryDataOutlineCorrection[0];
        private HoGeometryDataTension[] tensions = new HoGeometryDataTension[0];
        public override bool RequiresConstantRepaint() => showSources;
        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox($"在 {HoVolumeNames.GeometryData} 的 Volume 组件中启用描边修正、Tension 和预览。", MessageType.None);
            if (HoVolumeEditorGUI.Section(ref showSources, "数据源", "可定位场景中的描边修正与 Tension 组件。"))
            {
                RefreshSources();
                using (new EditorGUI.IndentLevelScope())
                {
                    if (outlines.Length + tensions.Length == 0)
                        EditorGUILayout.LabelField(new GUIContent("未找到数据源", "在对象上添加 Geometry Data 描边修正或 Tension 组件。"), EditorStyles.miniLabel);
                    showOutlines = EditorGUILayout.Foldout(showOutlines, $"描边修正 ({outlines.Length})", true);
                    if (showOutlines) foreach (var p in outlines)
                    {
                        if (p == null) continue;
                        SourceLink(p);
                        string state = !p.isActiveAndEnabled ? "停用" : HoOutlineDataRegistry.IsPublished(p) ? "已发布" : p.HasData ? "已准备 / 待发布" : "未准备或缓存失效";
                        EditorGUILayout.LabelField($"{state} / {HoOutlineDataRegistry.GetPublishedRendererCount(p)} / {p.TargetCount} Renderer");
                    }
                    showTensions = EditorGUILayout.Foldout(showTensions, $"Tension ({tensions.Length})", true);
                    if (showTensions) foreach (var p in tensions)
                    {
                        if (p == null) continue;
                        SourceLink(p);
                        string state = !p.isActiveAndEnabled ? "停用" : HoTensionDataRegistry.IsValid(p) ? "有有效样本" : p.HasData ? "参考已准备 / 当前来源未有效" : "未准备或缓存失效";
                        EditorGUILayout.LabelField($"{state} / GD 槽 {Slot(p.targetRenderer)}");
                        EditorGUILayout.LabelField($"顶点 {p.VertexCount} / 面 {p.TriangleCount} / 参考版本 {p.ReferenceVersion}");
                        EditorGUILayout.LabelField(new GUIContent("组件状态", p.Status), EditorStyles.miniLabel);
                    }
                }
            }
        }
        private static uint Slot(Renderer renderer) => HoGeometryRendererBinding.GetManagedValue(renderer) >> 16;
        private static void SourceLink(Component source)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(true)) EditorGUILayout.ObjectField(source, source.GetType(), true);
                if (GUILayout.Button("定位", GUILayout.Width(44))) { Selection.activeObject = source; EditorGUIUtility.PingObject(source.gameObject); }
            }
        }
        private void RefreshSources()
        {
            if (EditorApplication.timeSinceStartup < refreshAt) return;
            refreshAt = EditorApplication.timeSinceStartup + 0.5;
            outlines = SceneSources<HoGeometryDataOutlineCorrection>(); tensions = SceneSources<HoGeometryDataTension>();
        }
        private static T[] SceneSources<T>() where T : Component
        {
            var scene = new List<T>();
            foreach (var item in Resources.FindObjectsOfTypeAll<T>())
                if (item != null && item.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(item)) scene.Add(item);
            return scene.ToArray();
        }
    }
}
