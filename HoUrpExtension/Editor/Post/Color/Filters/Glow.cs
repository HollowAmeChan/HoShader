using HoUrpExtension.PostProcessing;
using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        private static readonly string[] GlowModeNames = { "正常", "条纹", "星芒", "金字塔叠加" };

        private bool GetGlowUsesMappedInput(SerializedProperty element)
        {
            if (!replaceBuiltinPostProcessing.value.boolValue) return true;
            for (int i = 0; i < layerValues.arraySize; ++i)
            {
                var previous = layerValues.GetArrayElementAtIndex(i);
                if (previous.propertyPath == element.propertyPath) break;
                if (GetEffect(previous) == HoPostEffect.ToonMap &&
                    previous.FindPropertyRelative("enabled").boolValue &&
                    previous.FindPropertyRelative("intensity").floatValue > 0 &&
                    previous.FindPropertyRelative("parameters0").vector4Value.x > 0.5f)
                    return true;
            }
            return false;
        }

        private int GetGlowLineCount(SerializedProperty element)
        {
            int count = 9;
            SerializedProperty parameters0 = element?.FindPropertyRelative("parameters0");
            if (GetGlowUsesMappedInput(element) && parameters0 != null && parameters0.vector4Value.x > 1.0f)
                count += 4; // Three warning lines and its corrective button.
            if (GetGlowMode(element) == 3) count++;
            if (GetGlowMode(element) == 2)
            {
                count += element.FindPropertyRelative("parameters3").vector4Value.x > .5f ? 6 : 3;
            }

            return count;
        }

        private static int GetGlowMode(SerializedProperty element)
        {
            SerializedProperty parameters0 = element?.FindPropertyRelative("parameters0");
            if (parameters0 == null || parameters0.propertyType != SerializedPropertyType.Vector4)
            {
                return 0;
            }

            return Mathf.Clamp(Mathf.RoundToInt(parameters0.vector4Value.w), 0, 3);
        }

        private void DrawGlowElement(Rect rect, SerializedProperty element)
        {
            SerializedProperty parameters0 = element.FindPropertyRelative("parameters0");
            SerializedProperty parameters1 = element.FindPropertyRelative("parameters1");
            SerializedProperty parameters2 = element.FindPropertyRelative("parameters2");
            SerializedProperty parameters3 = element.FindPropertyRelative("parameters3");
            SerializedProperty color = element.FindPropertyRelative("color");
            SerializedProperty enabled = element.FindPropertyRelative("enabled");

            float y = rect.y;
            y = DrawFoldoutLine(rect, y, element, enabled);
            if (!element.isExpanded)
            {
                return;
            }

            EditorGUI.indentLevel++;
            Vector4 threshold = parameters0.vector4Value;
            Vector4 look = parameters1.vector4Value;
            Vector4 star = parameters2.vector4Value;
            Vector4 profile = parameters3.vector4Value;

            threshold.x = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight),
                new GUIContent("阈值", "按当前图像亮度提取发光。Ho 模式的初始输入为 HDR；发光放在色调映射之前时，阈值可以大于 1。"),
                Mathf.Clamp(threshold.x, 0.0f, 16.0f), 0.0f, 16.0f);
            y += LineHeight + LineSpacing;
            threshold.y = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "阈值平滑", Mathf.Clamp01(threshold.y), 0.0f, 1.0f);
            y += LineHeight + LineSpacing;
            bool pyramid = GetGlowMode(element) == 3;
            threshold.z = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight),
                pyramid ? "扩散范围" : "半径", threshold.z, 0.0f, pyramid ? 12.0f : 6.0f);
            y += LineHeight + LineSpacing;
            star.z = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), new GUIContent("扩散倍率（档）",
                pyramid ? "每档将回加时的采样间距放大一倍。" : "每档将模糊采样间距放大一倍。只调此项时，模糊次数和中间图尺寸不变。"), star.z, -3, 2);
            y += LineHeight + LineSpacing;
            if (pyramid)
            {
                star.w = EditorGUI.IntSlider(new Rect(rect.x, y, rect.width, LineHeight),
                    new GUIContent("层数上限", "0 由画幅和扩散自动决定。限制总层数可控制大范围泛光和显存开销。"),
                    Mathf.RoundToInt(star.w), 0, 12);
                y += LineHeight + LineSpacing;
            }
            look.x = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "强度", Mathf.Clamp(look.x, 0.0f, 12.0f), 0.0f, 12.0f);
            y += LineHeight + LineSpacing;
            look.y = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "饱和度", Mathf.Clamp(look.y, -1.0f, 1.0f), -1.0f, 1.0f);
            y += LineHeight + LineSpacing;
            y = DrawPropertyLine(rect.x, y, rect.width, color, "颜色");
            look.w = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "不透明度", Mathf.Clamp01(look.w), 0.0f, 1.0f);
            y += LineHeight + LineSpacing;

            int mode = Mathf.Clamp(Mathf.RoundToInt(threshold.w), 0, 3);
            mode = EditorGUI.Popup(new Rect(rect.x, y, rect.width, LineHeight), "发光类型", mode, GlowModeNames);
            threshold.w = mode;
            y += LineHeight + LineSpacing;

            if (mode == 2)
            {
                star.x = EditorGUI.IntSlider(new Rect(rect.x, y, rect.width, LineHeight), "星芒数量", Mathf.Clamp(Mathf.RoundToInt(star.x), 1, 6), 1, 6);
                y += LineHeight + LineSpacing;
                star.y = EditorGUI.IntSlider(new Rect(rect.x, y, rect.width, LineHeight), "星芒角度", Mathf.Clamp(Mathf.RoundToInt(star.y), 0, 360), 0, 360);
                y += LineHeight + LineSpacing;
                bool enhanced = EditorGUI.Toggle(new Rect(rect.x, y, rect.width, LineHeight), "增强星芒", profile.x > .5f);
                y += LineHeight + LineSpacing;
                if (enhanced && profile == Vector4.zero) profile = new Vector4(1, 48, 3, 0);
                profile.x = enhanced ? 1 : 0;
                if (enhanced)
                {
                    profile.y = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "单侧长度（像素）", profile.y, 0, 128);
                    y += LineHeight + LineSpacing;
                    profile.z = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "末端衰减（档）", profile.z, 0, 12);
                    y += LineHeight + LineSpacing;
                    profile.w = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight),
                        new GUIContent("星芒色散", "沿各轴分离红蓝。0 使用同一组采样，打开后会增加采样。"), profile.w, 0, 1);
                    y += LineHeight + LineSpacing;
                }
            }

            bool mappedInput = GetGlowUsesMappedInput(element);
            if (mappedInput && threshold.x > 1.0f)
            {
                EditorGUI.HelpBox(new Rect(rect.x, y, rect.width, LineHeight * 3),
                    "前面可能已有色调映射，阈值 > 1 时请检查输入亮度。" +
                    "需要 HDR 发光时，将发光放在 Ho 色调映射之前。", MessageType.Warning);
                y += (LineHeight + LineSpacing) * 3;
                if (GUI.Button(new Rect(rect.x, y, rect.width, LineHeight), "将阈值设为图像域起点 0.7"))
                    threshold.x = 0.7f;
            }

            parameters0.vector4Value = threshold;
            parameters1.vector4Value = look;
            parameters2.vector4Value = star;
            parameters3.vector4Value = profile;
            EditorGUI.indentLevel--;
        }

    }
}
