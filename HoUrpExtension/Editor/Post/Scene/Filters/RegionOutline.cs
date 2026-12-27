using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        static void DrawRegionOutlineProperties(Rect rect, ref float y, SerializedProperty element)
        {
            var shape = element.FindPropertyRelative("parameters0");
            var secondary = element.FindPropertyRelative("parameters1");
            Vector4 values = shape.vector4Value;
            PostSlider(rect, ref y, "主线宽度（像素）", ref values.x, 0, 16);
            PostSlider(rect, ref y, "主线位置（负内正外）", ref values.y, -8, 8);
            PostSlider(rect, ref y, "副线宽度（像素）", ref values.z, 0, 16);
            PostSlider(rect, ref y, "副线位置（负内正外）", ref values.w, -8, 8);
            shape.vector4Value = values;
            EditorGUI.BeginChangeCheck();
            Color color = EditorGUI.ColorField(NextPostRow(rect, ref y), new GUIContent("副线颜色"),
                (Color)secondary.vector4Value, true, true, true);
            if (EditorGUI.EndChangeCheck()) secondary.vector4Value = color;
        }
    }
}
