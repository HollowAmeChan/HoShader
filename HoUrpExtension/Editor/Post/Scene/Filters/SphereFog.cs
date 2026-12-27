using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        static void DrawSphereFogProperties(Rect rect, ref float y, SerializedProperty element)
        {
            var shape = element.FindPropertyRelative("parameters0");
            var fog = element.FindPropertyRelative("parameters1");
            Vector4 sphere = shape.vector4Value;
            Vector4 settings = fog.vector4Value;
            EditorGUI.BeginChangeCheck();
            var field = EditorGUI.PrefixLabel(new Rect(rect.x, y, rect.width, LineHeight), new GUIContent("世界中心"));
            Vector3 center;
            using (new EditorGUI.IndentLevelScope(-EditorGUI.indentLevel))
                center = EditorGUI.Vector3Field(field, GUIContent.none, (Vector3)sphere);
            y += LineHeight + LineSpacing;
            sphere.w = EditorGUI.FloatField(new Rect(rect.x, y, rect.width, LineHeight), "半径", sphere.w);
            y += LineHeight + LineSpacing;
            settings.x = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "密度", settings.x, 0, 10);
            y += LineHeight + LineSpacing;
            settings.y = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "浓度上限", settings.y, 0, 1);
            y += LineHeight + LineSpacing;
            settings.z = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "边缘柔和度", settings.z, 0, 1);
            y += LineHeight + LineSpacing;
            settings.w = EditorGUI.FloatField(new Rect(rect.x, y, rect.width, LineHeight),
                new GUIContent("天空计算距离", "0 跳过天空。大于 0 时，天空像素只计算此距离内的雾。"), settings.w);
            y += LineHeight + LineSpacing;
            if (!EditorGUI.EndChangeCheck()) return;
            shape.vector4Value = new Vector4(center.x, center.y, center.z, Mathf.Clamp(sphere.w, 0, 100000));
            settings.w = Mathf.Clamp(settings.w, 0, 100000);
            fog.vector4Value = settings;
        }
    }
}
