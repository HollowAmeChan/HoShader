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
            var model = element.FindPropertyRelative("parameters3");
            var depth = element.FindPropertyRelative("parameters2");
            var options = model.vector4Value;
            var air = depth.vector4Value;
            EditorGUI.BeginChangeCheck();
            bool analytic = EditorGUI.Toggle(new Rect(rect.x, y, rect.width, LineHeight),
                new GUIContent("抛物线密度", "球心最浓，向边界按距离平方减弱。可在同一次绘制中加入远景雾，二者按各自颜色和权重合成。"), options.x > .5f);
            y += LineHeight + LineSpacing;
            if (analytic && options.x <= .5f && options.y == 0 && air == Vector4.zero)
            {
                options.y = 1;
                var tint = element.FindPropertyRelative("color").colorValue;
                air = new Vector4(tint.r, tint.g, tint.b, 0);
            }
            options.x = analytic ? 1 : 0;
            var field = EditorGUI.PrefixLabel(new Rect(rect.x, y, rect.width, LineHeight), new GUIContent("世界中心"));
            Vector3 center;
            using (new EditorGUI.IndentLevelScope(-EditorGUI.indentLevel))
                center = EditorGUI.Vector3Field(field, GUIContent.none, (Vector3)sphere);
            y += LineHeight + LineSpacing;
            sphere.w = EditorGUI.FloatField(new Rect(rect.x, y, rect.width, LineHeight), "半径", sphere.w);
            y += LineHeight + LineSpacing;
            settings.x = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight),
                analytic ? new GUIContent("穿过球心的雾量", "完整穿过球体直径时的权重，不随半径增加。0 可单独保留远景雾。")
                    : new GUIContent("密度"), settings.x, 0, 10);
            y += LineHeight + LineSpacing;
            settings.y = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "浓度上限", settings.y, 0, 1);
            y += LineHeight + LineSpacing;
            if (analytic)
            {
                air.w = Mathf.Max(0, EditorGUI.FloatField(new Rect(rect.x, y, rect.width, LineHeight),
                    new GUIContent("远景密度（每米）", "按相机前向深度指数衰减，0 关闭远景雾。天空只参与球雾。"), air.w));
                y += LineHeight + LineSpacing;
                options.y = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "远景浓度上限", options.y, 0, 1);
                y += LineHeight + LineSpacing;
                Color tint = EditorGUI.ColorField(new Rect(rect.x, y, rect.width, LineHeight), new GUIContent("远景雾色"),
                    new Color(air.x, air.y, air.z), true, false, true);
                air.x = tint.r; air.y = tint.g; air.z = tint.b;
                y += LineHeight + LineSpacing;
            }
            else
            {
                settings.z = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "边缘柔和度", settings.z, 0, 1);
                y += LineHeight + LineSpacing;
            }
            settings.w = EditorGUI.FloatField(new Rect(rect.x, y, rect.width, LineHeight),
                new GUIContent("天空计算距离", "0 跳过天空。大于 0 时，天空像素只计算此距离内的雾。"), settings.w);
            y += LineHeight + LineSpacing;
            if (!EditorGUI.EndChangeCheck()) return;
            shape.vector4Value = new Vector4(center.x, center.y, center.z, Mathf.Clamp(sphere.w, 0, 100000));
            settings.w = Mathf.Clamp(settings.w, 0, 100000);
            fog.vector4Value = settings;
            model.vector4Value = options;
            depth.vector4Value = air;
        }
    }
}
