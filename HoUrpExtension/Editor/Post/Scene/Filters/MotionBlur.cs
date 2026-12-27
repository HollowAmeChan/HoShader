using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        static readonly GUIContent[] MotionPreviews = { new("关闭"), new("运动矢量"), new("脸部范围") };
        static readonly GUIContent Shutter = new("快门角度 (°)", "曝光占输出帧间隔的比例。180° 表示半帧，0° 直通。");
        static readonly GUIContent Samples = new("采样数", "采样越多，快速移动时的条纹越少，开销越高。");
        static readonly GUIContent Protection = new("脸部保护", "0 按真实速度。0.5 将脸部轨迹缩短一半。1 保持脸部和眼睛清晰。使用 Ho Region Mask 中登记的脸和眼睛，未登记时按真实速度。");
        static readonly GUIContent MotionRate = new("输出帧率", "0 跟随脚本时间表、录制步长或默认 30 fps。可指定实际出片帧率。");
        static readonly GUIContent MotionView = new("预览", "仅游戏相机。运动矢量按方向着色，越亮越快。脸部范围以白色显示脸和眼睛。");

        static void DrawMotionBlurProperties(Rect rect, ref float y, SerializedProperty element)
        {
            var a = element.FindPropertyRelative("parameters0");
            var b = element.FindPropertyRelative("parameters1");
            var x = a.vector4Value;
            var t = b.vector4Value;
            var row = new Rect(rect.x, y, rect.width, LineHeight);
            EditorGUI.BeginChangeCheck();
            x.x = EditorGUI.Slider(row, Shutter, x.x, 0, 360);
            row.y += LineHeight + LineSpacing;
            x.y = EditorGUI.IntSlider(row, Samples, Mathf.RoundToInt(x.y), 2, 32);
            row.y += LineHeight + LineSpacing;
            x.z = EditorGUI.Slider(row, "最大长度 (px)", x.z, 0, 64);
            row.y += LineHeight + LineSpacing;
            x.w = EditorGUI.Slider(row, Protection, x.w, 0, 1);
            row.y += LineHeight + LineSpacing;
            t.x = EditorGUI.Slider(row, "最小位移 (px)", t.x, 0, 4);
            row.y += LineHeight + LineSpacing;
            t.y = EditorGUI.Slider(row, "深度容差", t.y, .001f, .2f);
            row.y += LineHeight + LineSpacing;
            float rate = EditorGUI.FloatField(row, MotionRate, t.z);
            t.z = rate > 0 ? Mathf.Clamp(rate, 1, 240) : 0;
            row.y += LineHeight + LineSpacing;
            t.w = EditorGUI.Popup(row, MotionView, Mathf.Clamp(Mathf.RoundToInt(t.w), 0, 2), MotionPreviews);
            y = row.y + LineHeight + LineSpacing;
            if (EditorGUI.EndChangeCheck())
            {
                a.vector4Value = x;
                b.vector4Value = t;
            }
        }
    }
}
