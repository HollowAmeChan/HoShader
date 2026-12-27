using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        static bool StageMaskShown(SerializedProperty element) => CanDrawMask(element) &&
            (element.FindPropertyRelative("useMask").boolValue || element.FindPropertyRelative("debugMask").boolValue);

        static int StageGradeRows(SerializedProperty element) =>
            10 + (StageMaskShown(element) ? 2 : 0)
            + (element.FindPropertyRelative("parameters1").isExpanded ? 5 : 0)
            + (element.FindPropertyRelative("parameters4").isExpanded ? 8 : 0)
            + (element.FindPropertyRelative("parameters5").isExpanded ? 8 : 0);

        void DrawStageGradeElement(Rect rect, SerializedProperty element)
        {
            float y = DrawFoldoutLine(rect, rect.y, element, element.FindPropertyRelative("enabled"));
            if (!element.isExpanded) return;
            using var indent = new EditorGUI.IndentLevelScope();
            if (CanDrawMask(element)) DrawMaskProperties(rect, ref y, element);
            y = DrawLayerCoreFields(rect.x, y, rect.width, element, false, false, false, false, false, false, showAdvancedSettings);

            Rect Next() => NextPostRow(rect, ref y);
            void Slider(string label, ref float field, float min, float max) =>
                PostSlider(rect, ref y, label, ref field, min, max);
            void Pair(string label, ref float a, ref float b, float min, float max) =>
                PostPair(rect, ref y, label, ref a, ref b, min, max);

            void Gain(string label, ref Vector4 rgb)
            {
                EditorGUI.BeginChangeCheck();
                Color value = EditorGUI.ColorField(Next(), new GUIContent(label),
                    new Color(rgb.x, rgb.y, rgb.z), true, false, true);
                if (!EditorGUI.EndChangeCheck()) return;
                rgb.x = Mathf.Clamp(value.r, 0, 16);
                rgb.y = Mathf.Clamp(value.g, 0, 16);
                rgb.z = Mathf.Clamp(value.b, 0, 16);
            }

            void Toggle(string label, ref float member)
            {
                member = EditorGUI.Toggle(Next(), label, member > .5f) ? 1 : 0;
            }

            SerializedProperty Slot(int index) => element.FindPropertyRelative("parameters" + index);
            bool Group(SerializedProperty slot, string label) =>
                slot.isExpanded = EditorGUI.Foldout(Next(), slot.isExpanded, label, true);

            var grade = Slot(0).vector4Value;
            var shadow = Slot(1).vector4Value;
            var middle = Slot(2).vector4Value;
            var highlight = Slot(3).vector4Value;
            var controls = Slot(10).vector4Value;
            var filter = Slot(12).vector4Value;
            EditorGUI.BeginChangeCheck();
            if (StageMaskShown(element))
            {
                Toggle("遮罩同时影响调色", ref controls.w);
                Toggle("只接受完整覆盖", ref filter.w);
            }
            Slider("曝光 EV", ref grade.x, -10, 10);
            Slider("对比度", ref grade.y, 0, 3);
            Slider("饱和度", ref grade.z, 0, 3);
            Slider("边缘衰减 EV", ref grade.w, -4, 4);
            Gain("滤色", ref filter);
            Slider("软光高光保护", ref controls.z, 0, 1);
            highlight.w = Mathf.Max(0, EditorGUI.FloatField(Next(), new GUIContent("软光参考宽高比",
                "填 0 让中心跟随画幅。填 1.77778 锁定 16∶9 画布，改变窗口宽度时以画面中心裁切或扩展。"), highlight.w));
            if (Group(Slot(1), "暗部、中间调与高光"))
            {
                var edges = Slot(11).vector4Value;
                EditorGUI.BeginChangeCheck();
                Gain("暗部", ref shadow);
                Gain("中间调", ref middle);
                Gain("高光", ref highlight);
                Pair("暗部过渡", ref edges.x, ref edges.y, 0, 16);
                Pair("高光过渡", ref edges.z, ref edges.w, 0, 16);
                if (EditorGUI.EndChangeCheck())
                {
                    Slot(11).vector4Value = edges;
                }
            }

            void Light(int index, string title, ref float angle, ref float falloff)
            {
                var ellipse = Slot(4 + index);
                if (!Group(ellipse, title)) return;
                var shape = ellipse.vector4Value;
                var inner = Slot(6 + 2 * index).vector4Value;
                var outer = Slot(7 + 2 * index).vector4Value;
                EditorGUI.BeginChangeCheck();
                Pair("中心 UV", ref shape.x, ref shape.y, -2, 3);
                Pair("半径（画面高度）", ref shape.z, ref shape.w, .001f, 4);
                Slider("旋转", ref angle, -360, 360);
                Slider("衰减", ref falloff, .01f, 16);
                Gain("中心颜色", ref inner);
                Slider("中心强度", ref inner.w, 0, 8);
                Gain("边缘颜色", ref outer);
                Slider("边缘强度", ref outer.w, 0, 8);
                if (!EditorGUI.EndChangeCheck()) return;
                ellipse.vector4Value = shape;
                Slot(6 + 2 * index).vector4Value = inner;
                Slot(7 + 2 * index).vector4Value = outer;
            }
            Light(0, "软光 A", ref controls.x, ref shadow.w);
            Light(1, "软光 B", ref controls.y, ref middle.w);
            if (!EditorGUI.EndChangeCheck()) return;
            Slot(0).vector4Value = grade;
            Slot(1).vector4Value = shadow;
            Slot(2).vector4Value = middle;
            Slot(3).vector4Value = highlight;
            Slot(10).vector4Value = controls;
            Slot(12).vector4Value = filter;
        }
    }
}
