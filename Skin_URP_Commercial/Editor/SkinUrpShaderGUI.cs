using UnityEditor;
using UnityEngine;

namespace HoShader.SkinURP.Editor
{
    /// <summary>
    /// `HoShader/Skin/URP/Skin` 的材质面板入口。
    ///
    /// 这里只声明分组与属性顺序，绘制细节全部由 <see cref="HoShaderSkinGUI"/> 提供。
    /// 后续新增皮肤组分时，在对应面板里加一个 DrawComponentSection 即可：
    /// 材质属性、`_SKIN_*` 关键字和标题栏编译开关三者一一对应。
    /// </summary>
    public sealed class SkinUrpShaderGUI : HoShaderSkinGUI
    {
        private static readonly Color SurfaceAccent = new Color(0.24f, 0.54f, 0.88f);
        private static readonly Color LightingAccent = new Color(0.93f, 0.69f, 0.24f);
        private static readonly Color RenderingAccent = new Color(0.55f, 0.60f, 0.66f);

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            BeginInspector(materialEditor, properties);

            DrawInspectorHeader("header.skin");

            DrawPanel("panel.surface", SurfaceAccent, delegate
            {
                DrawSection("base", "section.base", delegate
                {
                    DrawTexture("_BaseMap");
                    DrawProperty("_BaseColor");
                }, true);

                DrawSection("normal", "section.normal", delegate
                {
                    DrawTexture("_NormalMap");
                    DrawProperty("_NormalScale");
                });

                DrawSection("occlusion", "section.occlusion", delegate
                {
                    DrawTexture("_OcclusionMap");
                    DrawProperty("_OcclusionStrength");
                });

                DrawSection("smoothness", "section.smoothness", delegate
                {
                    DrawProperty("_Smoothness");
                });

                DrawSection("alpha", "section.alpha", delegate
                {
                    DrawProperty("_AlphaClip");
                    DrawProperty("_Cutoff");
                });
            });

            DrawPanel("panel.lighting", LightingAccent, delegate
            {
                // 编译开关示例：关闭后 _SKIN_RIM 变体连同片元代码一起被移除。
                DrawComponentSection("rim", "component.rim", "_EnableRim", "_SKIN_RIM", delegate
                {
                    DrawProperty("_RimColor");
                    DrawProperty("_RimPower");
                    DrawProperty("_RimIntensity");
                });
            });

            DrawPanel("panel.rendering", RenderingAccent, delegate
            {
                DrawStandardMaterialSettings();
            });

            EndInspector();
        }
    }
}
