using UnityEditor;
using UnityEngine;
using static HoShader.EnvironmentURP.Editor.EnvironmentInspectorUI;

namespace HoShader.EnvironmentURP.Editor
{
    public sealed class EnvironmentSkyShaderGUI : ShaderGUI
    {
        private bool appearanceExpanded = true;
        private bool renderingExpanded;

        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            DrawHeader("环境 · 天空", "Environment · Sky");
            DrawPanel(ref appearanceExpanded, "外观", "Appearance", MaterialAccent,
                () => DrawAppearance(editor, properties));
            DrawPanel(ref renderingExpanded, "高级渲染", "Advanced Rendering", RenderingAccent, () =>
            {
                editor.RenderQueueField();
                editor.EnableInstancingField();
                editor.DoubleSidedGIField();
            });
        }

        private static void DrawAppearance(MaterialEditor editor, MaterialProperty[] properties)
        {
            MaterialProperty useHdr = FindProperty("_UseHdr", properties, false);
            if (useHdr != null)
            {
                editor.ShaderProperty(useHdr, Text("使用 HDR 天空", "Use HDR Sky"));
                if (useHdr.hasMixedValue || useHdr.floatValue <= 0.5f)
                {
                    DrawProperty("_Top", "天顶颜色", "Zenith Colour");
                    DrawProperty("_Horizon", "地平线颜色", "Horizon Colour");
                    DrawProperty("_SunColor", "日月颜色", "Sun or Moon Colour");
                    DrawProperty("_SunDirection", "日月方向", "Sun or Moon Direction");
                    DrawProperty("_SunSize", "日月半径", "Disc Radius");
                    DrawProperty("_Stars", "星光强度", "Star Intensity");
                }

                if (useHdr.hasMixedValue || useHdr.floatValue > 0.5f)
                {
                    DrawSkyTexture("_HdrTex", "HDR 立方体贴图", "HDR Cubemap");
                    DrawProperty("_HdrExposure", "HDR 曝光", "HDR Exposure");
                    DrawProperty("_HdrRotation", "HDR 旋转（度）", "HDR Rotation (Degrees)");
                }
                return;
            }

            if (FindProperty("_Bottom", properties, false) != null)
            {
                DrawProperty("_Top", "天空顶部颜色", "Sky Top Colour");
                DrawProperty("_Bottom", "天空底部颜色", "Sky Bottom Colour");
                DrawProperty("_Exposure", "曝光", "Exposure");
                return;
            }

            DrawProperty("_Tint", "色调", "Tint");
            DrawProperty("_Exposure", "曝光", "Exposure");
            DrawProperty("_Rotation", "旋转（度）", "Rotation (Degrees)");
            if (FindProperty("_Tex", properties, false) != null)
            {
                DrawSkyTexture("_Tex", "HDR 立方体贴图", "HDR Cubemap");
                return;
            }

            DrawSkyTexture("_FrontTex", "前方（+Z）", "Front (+Z)");
            DrawSkyTexture("_BackTex", "后方（−Z）", "Back (−Z)");
            DrawSkyTexture("_LeftTex", "左侧（+X）", "Left (+X)");
            DrawSkyTexture("_RightTex", "右侧（−X）", "Right (−X)");
            DrawSkyTexture("_UpTex", "上方（+Y）", "Up (+Y)");
            DrawSkyTexture("_DownTex", "下方（−Y）", "Down (−Y)");

            void DrawProperty(string key, string chinese, string english)
            {
                editor.ShaderProperty(FindProperty(key, properties), Text(chinese, english));
            }

            void DrawSkyTexture(string key, string chinese, string english)
            {
                DrawTexture(editor, FindProperty(key, properties), new GUIContent(Text(chinese, english)));
            }
        }
    }
}
