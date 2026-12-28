using HoUrpExtension.PostProcessing;
using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        private static readonly string[] DepthOfFieldModes =
        {
            "Gaussian",
            "Bokeh",
            "目标跟焦 Bokeh"
        };

        private const float DepthOfFieldMaxRadiusLimit = 48.0f;

        private static float DrawFocusDistance(Rect rect, ref float y, string label, float value)
        {
            float result = EditorGUI.FloatField(new Rect(rect.x, y, rect.width, LineHeight), label, value);
            y += LineHeight + LineSpacing;
            return Mathf.Clamp(result, 0, 100000);
        }

        private static int GetDepthOfFieldLineCount(SerializedProperty element)
        {
            SerializedProperty parameters0 = element.FindPropertyRelative("parameters0");
            int mode = parameters0 != null ? Mathf.Clamp(Mathf.RoundToInt(parameters0.vector4Value.x), 0, DepthOfFieldModes.Length - 1) : 1;
            if (mode == 0)
            {
                return 10; // Foldout + mask + Gaussian controls + resolution.
            }

            bool apertureBokeh = element.FindPropertyRelative("parameters4").vector4Value.x > 0.5f;
            bool band = element.FindPropertyRelative("parameters6").vector4Value.x > .5f;
            bool split = !apertureBokeh && element.FindPropertyRelative("parameters8").vector4Value.x > .5f;
            return (mode == 2 ? 19 : 15) + (apertureBokeh ? 10 : 1) + (band ? 5 : 3)
                + (split ? (band ? 3 : 1) : 0);
        }

        private static void DrawDepthOfFieldProperties(Rect rect, ref float y, SerializedProperty element)
        {
            SerializedProperty parameters0 = element.FindPropertyRelative("parameters0");
            SerializedProperty parameters1 = element.FindPropertyRelative("parameters1");
            SerializedProperty parameters2 = element.FindPropertyRelative("parameters2");
            SerializedProperty parameters3 = element.FindPropertyRelative("parameters3");
            SerializedProperty focusTarget = element.FindPropertyRelative("depthOfFieldFocusTarget");
            SerializedProperty focusTargetPath = element.FindPropertyRelative("depthOfFieldFocusTargetPath");
            SerializedProperty focusOffset = element.FindPropertyRelative("depthOfFieldFocusOffset");
            if (parameters0 == null || parameters1 == null || parameters2 == null || parameters3 == null)
            {
                return;
            }

            Vector4 p0 = parameters0.vector4Value;
            Vector4 p1 = parameters1.vector4Value;
            Vector4 p2 = parameters2.vector4Value;
            Vector4 p3 = parameters3.vector4Value;
            if (p0 == Vector4.zero && p1 == Vector4.zero && p2 == Vector4.zero && p3 == Vector4.zero)
            {
                p0 = new Vector4(1.0f, 10.0f, 50.0f, 5.6f);
                p1 = new Vector4(10.0f, 30.0f, 18.0f, 1.0f);
                p2 = new Vector4(5.0f, 1.0f, 0.0f, 0.0f);
                p3 = new Vector4(3.0f, 1.35f, 1.0f, 1.0f);
            }
            else
            {
                if (p3.x <= 0.0001f)
                {
                    p3.x = 3.0f;
                }

                if (p3.y <= 0.0001f)
                {
                    p3.y = 1.35f;
                }

                if (p3.z <= 0.0001f)
                {
                    p3.z = 1.0f;
                }

                if (p3.w <= 0.0001f)
                {
                    p3.w = 1.0f;
                }
            }

            int mode = EditorGUI.Popup(
                new Rect(rect.x, y, rect.width, LineHeight),
                "模式",
                Mathf.Clamp(Mathf.RoundToInt(p0.x), 0, DepthOfFieldModes.Length - 1),
                DepthOfFieldModes);
            bool split = false, calibrated = false;
            p0.x = mode;
            y += LineHeight + LineSpacing;

            if (mode == 0)
            {
                p1.x = EditorGUI.FloatField(new Rect(rect.x, y, rect.width, LineHeight), "开始距离", Mathf.Max(0.0f, p1.x));
                y += LineHeight + LineSpacing;
                p1.y = EditorGUI.FloatField(new Rect(rect.x, y, rect.width, LineHeight), "结束距离", Mathf.Max(p1.x + 0.001f, p1.y));
                y += LineHeight + LineSpacing;
                p1.z = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "最大半径", p1.z, 0.0f, DepthOfFieldMaxRadiusLimit);
                y += LineHeight + LineSpacing;
                p1.w = EditorGUI.Toggle(new Rect(rect.x, y, rect.width, LineHeight), "高质量采样", p1.w > 0.5f) ? 1.0f : 0.0f;
                y += LineHeight + LineSpacing;
                p3.x = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "景深强度", Mathf.Clamp(p3.x, 0.1f, 12.0f), 0.1f, 12.0f);
                y += LineHeight + LineSpacing;
                p3.w = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "虚化曲线", Mathf.Clamp(p3.w, 0.25f, 4.0f), 0.25f, 4.0f);
                y += LineHeight + LineSpacing;
            }
            else
            {
                if (mode == 2)
                {
                    DrawDepthOfFieldFocusTargetStatus(rect, ref y, focusTarget, focusTargetPath);
                    DrawDepthOfFieldPickFocusTargetButton(rect, ref y, focusTarget, focusTargetPath);

                    if (focusTargetPath != null)
                    {
                        focusTargetPath.stringValue = EditorGUI.TextField(new Rect(rect.x, y, rect.width, LineHeight), "跟焦路径", focusTargetPath.stringValue);
                        y += LineHeight + LineSpacing;
                    }

                    p0.y = EditorGUI.FloatField(new Rect(rect.x, y, rect.width, LineHeight), "备用焦点距离", Mathf.Max(0.001f, p0.y));
                    y += LineHeight + LineSpacing;

                    if (focusOffset != null)
                    {
                        focusOffset.floatValue = EditorGUI.FloatField(new Rect(rect.x, y, rect.width, LineHeight), "跟焦偏移", focusOffset.floatValue);
                        y += LineHeight + LineSpacing;
                    }
                }
                else
                {
                    p0.y = EditorGUI.FloatField(new Rect(rect.x, y, rect.width, LineHeight), "焦点距离", Mathf.Max(0.001f, p0.y));
                    y += LineHeight + LineSpacing;
                }

                var bandProperty = element.FindPropertyRelative("parameters6");
                var transitionProperty = element.FindPropertyRelative("parameters7");
                var band = bandProperty.vector4Value;
                var transitions = transitionProperty.vector4Value;
                bool artistic = EditorGUI.Toggle(new Rect(rect.x, y, rect.width, LineHeight), "手动清晰范围", band.x > .5f);
                y += LineHeight + LineSpacing;
                if (artistic && band.x <= .5f && transitions == Vector4.zero)
                {
                    band = new Vector4(1, .25f, .5f, 0);
                    transitions = new Vector4(1, 4, 1, 1);
                }
                band.x = artistic ? 1 : 0;
                var disc = element.FindPropertyRelative("parameters8");
                var options = disc.vector4Value;
                bool aperture = element.FindPropertyRelative("parameters4").vector4Value.x > .5f;
                using (new EditorGUI.DisabledScope(aperture))
                {
                    options.x = EditorGUI.Toggle(new Rect(rect.x, y, rect.width, LineHeight),
                        new GUIContent("分层圆斑", "半分辨率下独立过滤前后景。开启光圈散景增强时使用常规景深。"), options.x > .5f) ? 1 : 0;
                }
                y += LineHeight + LineSpacing;
                split = options.x > .5f && !aperture;
                if (split)
                {
                    options.w = 1 - EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight),
                        new GUIContent("前景覆盖率", "近景散焦后对背景的最大覆盖量。"), 1 - options.w, 0, 1);
                    y += LineHeight + LineSpacing;
                    if (artistic)
                    {
                        float coefficient = Mathf.Max(0, EditorGUI.FloatField(new Rect(rect.x, y, rect.width, LineHeight),
                            new GUIContent("镜头散焦系数", "0 使用清晰范围。导入已计算的镜头参数时，非零值乘以（物距－焦点距离）/ 物距得到归一化弥散圆。"), options.y));
                        y += LineHeight + LineSpacing;
                        if (options.y <= 0 && coefficient > 0 && options.z == 0) options.z = 1;
                        options.y = coefficient;
                        calibrated = coefficient > 0;
                        using (new EditorGUI.DisabledScope(!calibrated))
                            options.z = Mathf.Max(0, EditorGUI.FloatField(new Rect(rect.x, y, rect.width, LineHeight), "镜头前景倍率", options.z));
                        y += LineHeight + LineSpacing;
                    }
                }
                disc.vector4Value = options;
                if (artistic)
                {
                    using (new EditorGUI.DisabledScope(calibrated))
                    {
                        band.y = DrawFocusDistance(rect, ref y, "焦点前清晰距离", band.y);
                        band.z = DrawFocusDistance(rect, ref y, "焦点后清晰距离", band.z);
                        transitions.x = DrawFocusDistance(rect, ref y, "前景过渡距离", transitions.x);
                        transitions.y = DrawFocusDistance(rect, ref y, "远景过渡距离", transitions.y);
                        transitions.z = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "前景半径比例", transitions.z, 0, 1);
                        y += LineHeight + LineSpacing;
                        transitions.w = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "远景半径比例", transitions.w, 0, 1);
                        y += LineHeight + LineSpacing;
                    }
                    using (new EditorGUI.DisabledScope(split))
                        band.w = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), new GUIContent("前景扩展（像素）",
                            "常规景深的近景遮挡补偿。分层圆斑按近景覆盖率合成。"), band.w, 0, 4);
                    y += LineHeight + LineSpacing;
                }
                else
                {
                    p0.z = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "焦距", p0.z, 1.0f, 180.0f);
                    y += LineHeight + LineSpacing;
                    p0.w = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "光圈", p0.w, 1.0f, 24.0f);
                    y += LineHeight + LineSpacing;
                    p3.x = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "景深强度", Mathf.Clamp(p3.x, 0.1f, 8.0f), 0.1f, 8.0f);
                    y += LineHeight + LineSpacing;
                    p3.y = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "前景虚化", Mathf.Clamp(p3.y, 0.1f, 2.0f), 0.1f, 2.0f);
                    y += LineHeight + LineSpacing;
                    p3.z = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "远景虚化", Mathf.Clamp(p3.z, 0.1f, 2.0f), 0.1f, 2.0f);
                    y += LineHeight + LineSpacing;
                }
                bandProperty.vector4Value = band;
                transitionProperty.vector4Value = transitions;
                p1.z = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "最大半径", p1.z, 0.0f, DepthOfFieldMaxRadiusLimit);
                y += LineHeight + LineSpacing;
                p1.w = EditorGUI.Toggle(new Rect(rect.x, y, rect.width, LineHeight), "高质量采样", p1.w > 0.5f) ? 1.0f : 0.0f;
                y += LineHeight + LineSpacing;
                using (new EditorGUI.DisabledScope(calibrated))
                    p3.w = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "虚化曲线", Mathf.Clamp(p3.w, 0.25f, 4.0f), 0.25f, 4.0f);
                y += LineHeight + LineSpacing;
                p2.x = EditorGUI.IntSlider(new Rect(rect.x, y, rect.width, LineHeight), "叶片数量", Mathf.Clamp(Mathf.RoundToInt(p2.x), 3, 9), 3, 9);
                y += LineHeight + LineSpacing;
                p2.y = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "叶片弧度", p2.y, 0.0f, 1.0f);
                y += LineHeight + LineSpacing;
                p2.z = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "叶片旋转", p2.z, -180.0f, 180.0f);
                y += LineHeight + LineSpacing;
                DrawDepthOfFieldApertureBokeh(rect, ref y, element, ref p2);
            }

            if (split)
            {
                EditorGUI.LabelField(new Rect(rect.x, y, rect.width, LineHeight), "滤波分辨率", "半分辨率，前后景独立");
                y += LineHeight + LineSpacing;
            }
            else DrawBlurResolution(rect, ref y, element);
            parameters0.vector4Value = p0;
            parameters1.vector4Value = p1;
            parameters2.vector4Value = p2;
            parameters3.vector4Value = p3;
        }

        private static readonly string[] DofBokehBlendNames = { "相加", "滤色", "叠加", "替换" };
        private static readonly int[] DofBokehBlendValues = { 1, 3, 9, 0 };

        private static void DrawDepthOfFieldApertureBokeh(Rect rect, ref float y, SerializedProperty element, ref Vector4 p2)
        {
            var p4Property = element.FindPropertyRelative("parameters4");
            var p5Property = element.FindPropertyRelative("parameters5");
            Vector4 p4 = p4Property.vector4Value, p5 = p5Property.vector4Value;
            bool wasEnabled = p4.x > 0.5f;
            bool enabled = EditorGUI.Toggle(BokehZoomRow(rect, ref y), "光圈散景增强", wasEnabled);
            if (enabled && !wasEnabled && p4 == Vector4.zero && p5 == Vector4.zero)
            {
                p4 = new Vector4(1.0f, 1.0f, 0.25f, 1.0f);
                p5 = new Vector4(1.0f, 0.75f, 0.0f, 0.0f);
                p2.w = (int)HoPostBlendMode.Add;
            }
            p4.x = enabled ? 1.0f : 0.0f;
            if (enabled)
            {
                p4.y = EditorGUI.Slider(BokehZoomRow(rect, ref y), "亮部阈值", p4.y, 0.0f, 8.0f);
                p4.z = EditorGUI.Slider(BokehZoomRow(rect, ref y), "阈值柔化", p4.z, 0.0f, 4.0f);
                p4.w = EditorGUI.Slider(BokehZoomRow(rect, ref y), "光斑增益", p4.w, 0.0f, 8.0f);
                p5.x = EditorGUI.Slider(BokehZoomRow(rect, ref y), "光斑曝光", p5.x, 0.0f, 4.0f);
                p5.y = EditorGUI.Slider(BokehZoomRow(rect, ref y), "光斑硬度", p5.y, 0.0f, 1.0f);
                p5.z = EditorGUI.Slider(BokehZoomRow(rect, ref y), "光斑色散", p5.z, 0.0f, 1.0f);
                var color = element.FindPropertyRelative("color");
                color.colorValue = EditorGUI.ColorField(BokehZoomRow(rect, ref y), new GUIContent("光斑染色"), color.colorValue, true, true, true);
                int blend = System.Array.IndexOf(DofBokehBlendValues, Mathf.RoundToInt(p2.w));
                blend = EditorGUI.Popup(BokehZoomRow(rect, ref y), "光斑叠加", Mathf.Max(blend, 0), DofBokehBlendNames);
                p2.w = DofBokehBlendValues[blend];
                p5.w = EditorGUI.Toggle(BokehZoomRow(rect, ref y), "只显示光斑层", p5.w > 0.5f) ? 1.0f : 0.0f;
            }
            p4Property.vector4Value = p4;
            p5Property.vector4Value = p5;
        }

        private static void DrawDepthOfFieldFocusTargetStatus(
            Rect rect,
            ref float y,
            SerializedProperty focusTarget,
            SerializedProperty focusTargetPath)
        {
            string label = GetDepthOfFieldFocusTargetDisplayName(focusTarget, focusTargetPath);
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUI.TextField(new Rect(rect.x, y, rect.width, LineHeight), "当前目标", label);
            }

            y += LineHeight + LineSpacing;
        }

        private static void DrawDepthOfFieldPickFocusTargetButton(
            Rect rect,
            ref float y,
            SerializedProperty focusTarget,
            SerializedProperty focusTargetPath)
        {
            using (new EditorGUI.DisabledScope(Selection.activeTransform == null))
            {
                if (GUI.Button(new Rect(rect.x, y, rect.width, LineHeight), "吸取当前选择"))
                {
                    Transform target = Selection.activeTransform;
                    if (focusTarget != null)
                    {
                        focusTarget.objectReferenceValue = target;
                    }

                    if (focusTargetPath != null)
                    {
                        focusTargetPath.stringValue = GetDepthOfFieldFocusTargetPath(target);
                    }
                }
            }

            y += LineHeight + LineSpacing;
        }

        private static string GetDepthOfFieldFocusTargetDisplayName(
            SerializedProperty focusTarget,
            SerializedProperty focusTargetPath)
        {
            Transform target = focusTarget != null ? focusTarget.objectReferenceValue as Transform : null;
            if (target != null)
            {
                return GetDepthOfFieldFocusTargetPath(target);
            }

            if (focusTargetPath != null && !string.IsNullOrEmpty(focusTargetPath.stringValue))
            {
                return focusTargetPath.stringValue;
            }

            return "未设置";
        }

        private static string GetDepthOfFieldFocusTargetPath(Transform target)
        {
            if (target == null)
            {
                return string.Empty;
            }

            string path = target.name;
            Transform parent = target.parent;
            while (parent != null)
            {
                path = parent.name + "/" + path;
                parent = parent.parent;
            }

            return path;
        }
    }
}
