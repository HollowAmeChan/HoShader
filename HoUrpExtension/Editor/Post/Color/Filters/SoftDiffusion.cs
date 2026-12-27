using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        void DrawSoftDiffusionElement(Rect rect, SerializedProperty element)
        {
            float y = DrawFoldoutLine(rect, rect.y, element, element.FindPropertyRelative("enabled"));
            if (!element.isExpanded) return;
            using var indent = new EditorGUI.IndentLevelScope();
            y = DrawLayerCoreFields(rect.x, y, rect.width, element, false, false, false, false, false, false, showAdvancedSettings);
            var shape = element.FindPropertyRelative("parameters0");
            var shadows = element.FindPropertyRelative("parameters1");
            Vector4 p0 = shape.vector4Value, p1 = shadows.vector4Value;
            PostSlider(rect, ref y, "扩散半径（像素）", ref p0.x, 0, 12);
            PostSlider(rect, ref y, "反差门限", ref p0.y, 0, 1);
            PostSlider(rect, ref y, "边缘保护幂次", ref p0.z, .25f, 8);
            PostSlider(rect, ref y, "混合", ref p0.w, 0, 1);
            PostSlider(rect, ref y, "暗部保护", ref p1.x, 0, 1);
            shape.vector4Value = p0;
            shadows.vector4Value = p1;
        }
    }
}
