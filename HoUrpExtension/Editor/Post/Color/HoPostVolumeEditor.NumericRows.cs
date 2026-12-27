using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        static Rect NextPostRow(Rect rect, ref float y)
        {
            var line = new Rect(rect.x, y, rect.width, LineHeight);
            y += LineHeight + LineSpacing;
            return line;
        }

        static void PostSlider(Rect rect, ref float y, string label, ref float value, float min, float max)
        {
            EditorGUI.BeginChangeCheck();
            float next = EditorGUI.Slider(NextPostRow(rect, ref y), label, value, min, max);
            if (EditorGUI.EndChangeCheck()) value = next;
        }

        static void PostPair(Rect rect, ref float y, string label, ref float a, ref float b, float min, float max)
        {
            var field = EditorGUI.PrefixLabel(NextPostRow(rect, ref y), new GUIContent(label));
            using var flat = new EditorGUI.IndentLevelScope(-EditorGUI.indentLevel);
            EditorGUI.BeginChangeCheck();
            Vector2 result = EditorGUI.Vector2Field(field, GUIContent.none, new Vector2(a, b));
            if (!EditorGUI.EndChangeCheck()) return;
            a = Mathf.Clamp(result.x, min, max);
            b = Mathf.Clamp(result.y, min, max);
        }

        static void PostMatrixRow(Rect rect, ref float y, string label, SerializedProperty row)
        {
            var field = EditorGUI.PrefixLabel(NextPostRow(rect, ref y), new GUIContent(label));
            using var flat = new EditorGUI.IndentLevelScope(-EditorGUI.indentLevel);
            EditorGUI.BeginChangeCheck();
            Vector3 rgb = EditorGUI.Vector3Field(field, GUIContent.none, (Vector3)row.vector4Value);
            if (EditorGUI.EndChangeCheck())
                row.vector4Value = new Vector4(Mathf.Clamp(rgb.x, -4, 4), Mathf.Clamp(rgb.y, -4, 4),
                    Mathf.Clamp(rgb.z, -4, 4), row.vector4Value.w);
        }

        static bool IsPostMode(SerializedProperty element, int mode) =>
            Mathf.RoundToInt(element.FindPropertyRelative("parameters0").vector4Value.x) == mode;
    }
}
