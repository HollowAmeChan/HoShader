using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        static readonly string[] GlitchModes = { "综合故障", "波形抖动", "RGB 块噪声" };

        private void DrawGlitchArtElement(Rect rect, SerializedProperty element)
        {
            SerializedProperty parameters0 = element.FindPropertyRelative("parameters0");
            SerializedProperty parameters1 = element.FindPropertyRelative("parameters1");
            SerializedProperty enabled = element.FindPropertyRelative("enabled");

            float y = rect.y;
            y = DrawFoldoutLine(rect, y, element, enabled);
            if (!element.isExpanded)
            {
                return;
            }

            EditorGUI.indentLevel++;
            y = DrawLayerCoreFields(
                rect.x,
                y,
                rect.width,
                element,
                includeBlendMode: false,
                includeColor: false,
                includeTexture: false,
                includePassIndex: false,
                includeMaterialOverride: false,
                includeParameters: false,
                showAdvancedFields: showAdvancedSettings);

            var options = element.FindPropertyRelative("parameters2");
            Vector4 p2 = options.vector4Value;
            int mode = EditorGUI.Popup(NextPostRow(rect, ref y), "模式", Mathf.Clamp(Mathf.RoundToInt(p2.x), 0, 2), GlitchModes);
            p2.x = mode;
            if (mode == 0)
            {
                Vector4 p0 = parameters0.vector4Value;
                Vector4 p1 = parameters1.vector4Value;
                y = DrawSliderLine(rect.x, y, rect.width, "屏幕抖动", Mathf.Clamp01(p0.x), 0.0f, 1.0f, value => p0.x = value);
                y = DrawSliderLine(rect.x, y, rect.width, "行撕裂", Mathf.Clamp01(p0.y), 0.0f, 1.0f, value => p0.y = value);
                y = DrawSliderLine(rect.x, y, rect.width, "块状错位", Mathf.Clamp01(p0.z), 0.0f, 1.0f, value => p0.z = value);
                y = DrawSliderLine(rect.x, y, rect.width, "闪动", Mathf.Clamp01(p0.w), 0.0f, 1.0f, value => p0.w = value);
                y = DrawSliderLine(rect.x, y, rect.width, "色散", Mathf.Clamp01(p1.x), 0.0f, 1.0f, value => p1.x = value);
                y = DrawSliderLine(rect.x, y, rect.width, "节奏", Mathf.Clamp(p1.y, 0.0f, 8.0f), 0.0f, 8.0f, value => p1.y = value);
                y = DrawSliderLine(rect.x, y, rect.width, "噪点", Mathf.Clamp01(p1.z), 0.0f, 1.0f, value => p1.z = value);
                y = DrawSliderLine(rect.x, y, rect.width, "条带密度", Mathf.Clamp(p1.w, 1.0f, 32.0f), 1.0f, 32.0f, value => p1.w = value);
                parameters0.vector4Value = p0;
                parameters1.vector4Value = p1;
            }
            else
            {
                var wave = element.FindPropertyRelative("parameters3");
                var block = element.FindPropertyRelative("parameters4");
                var color = element.FindPropertyRelative("parameters5");
                if (p2.y <= 0)
                {
                    p2 = new Vector4(mode, 8, 1, 0);
                    wave.vector4Value = new Vector4(8, 4, 1, 2);
                    block.vector4Value = new Vector4(48, 24, 12, 4);
                    color.vector4Value = new Vector4(1, 1, .5f, 0);
                }
                PostSlider(rect, ref y, "频率（Hz）", ref p2.y, .1f, 60);
                PostSlider(rect, ref y, "每周期开启比例", ref p2.z, 0, 1);
                p2.w = Mathf.Clamp(EditorGUI.IntField(NextPostRow(rect, ref y), "种子", Mathf.RoundToInt(p2.w)), 0, 65535);
                if (mode == 1)
                {
                    Vector4 shape = wave.vector4Value;
                    PostSlider(rect, ref y, "振幅（像素）", ref shape.x, 0, 128);
                    PostSlider(rect, ref y, "波数", ref shape.y, 0, 64);
                    PostSlider(rect, ref y, "波速", ref shape.z, -8, 8);
                    PostSlider(rect, ref y, "条带高度（像素）", ref shape.w, 1, 256);
                    wave.vector4Value = shape;
                }
                else
                {
                    Vector4 cell = block.vector4Value, grade = color.vector4Value;
                    PostPair(rect, ref y, "块宽高（像素）", ref cell.x, ref cell.y, 1, 1024);
                    PostPair(rect, ref y, "偏移（像素）", ref cell.z, ref cell.w, -128, 128);
                    PostSlider(rect, ref y, "周期内衰减（档）", ref grade.x, 0, 8);
                    PostSlider(rect, ref y, "饱和度", ref grade.y, 0, 3);
                    PostSlider(rect, ref y, "通道错位", ref grade.z, 0, 1);
                    block.vector4Value = cell;
                    color.vector4Value = grade;
                }
            }
            options.vector4Value = p2;
            EditorGUI.indentLevel--;
        }

    }
}
