using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static HoShader.EnvironmentURP.Editor.EnvironmentInspectorUI;

namespace HoShader.EnvironmentURP.Editor
{
    public sealed class EnvironmentShaderGUI : ShaderGUI
    {
        public const string ShaderName = "HoShader/Environment URP";

        private static readonly string[] SurfaceChinese = { "不透明", "透明裁切", "透明" };
        private static readonly string[] SurfaceEnglish = { "Opaque", "Cutout", "Transparent" };
        private static readonly string[] QueueChinese = { "自动", "手动" };
        private static readonly string[] QueueEnglish = { "Automatic", "Override" };
        private static readonly string[] BlendChinese = { "Alpha 混合", "预乘 Alpha" };
        private static readonly string[] BlendEnglish = { "Alpha", "Premultiply" };
        private static readonly string[] CullChinese = { "双面", "剔除正面", "剔除背面" };
        private static readonly string[] CullEnglish = { "Off", "Front", "Back" };
        private static readonly string[] PbrChinese = { "独立贴图", "通道打包" };
        private static readonly string[] PbrEnglish = { "Separate", "Packed" };

        private bool showSurface = true;
        private bool showPbr = true;
        private bool showLighting = true;
        private bool showAo;
        private bool showBacklight;
        private bool showRim;
        private bool showReflections;
        private bool showOutline;
        private bool showRendering;

        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            DrawHeader("环境 · URP", "Environment · URP");
            EditorGUI.BeginChangeCheck();

            DrawPanel(ref showSurface, "表面", "Surface", MaterialAccent, () =>
            {
                DrawSurfaceType(editor, properties);
                DrawProperty(editor, properties, "_Cutoff", "裁切阈值", require: "_AlphaClip");
                if (IsVisible(properties, "_Surface"))
                {
                    DrawPopup(FindProperty("_Blend", properties), "混合模式", "Blend Mode", BlendChinese, BlendEnglish);
                    DrawProperty(editor, properties, "_SubpassCutoff", "深度与投影裁切阈值", require: "_AlphaClip",
                        tooltip: Text("设为 -1 时继承表面裁切阈值。", "-1 inherits the surface cutoff."));
                    DrawProperty(editor, properties, "_TransparentHoCoverage", "写入 Ho 几何缓冲");
                }
                DrawPopup(FindProperty("_Cull", properties), "剔除模式", "Cull Mode", CullChinese, CullEnglish);
                DrawProperty(editor, properties, "_FlipNormal", "翻转背面法线");
            });

            DrawPanel(ref showPbr, "主色与 PBR", "Main Color & PBR", MaterialAccent, () =>
            {
                DrawTexture(editor, properties, "_BaseMap", "主色", "Base Color", "_BaseColor");
                DrawTexture(editor, properties, "_BumpMap", "法线贴图", "Normal Map", "_BumpScale");
                MaterialProperty input = FindProperty("_PBRInputMode", properties);
                DrawPopup(input, "PBR 贴图模式", "PBR Input", PbrChinese, PbrEnglish);
                bool packed = input.floatValue > 0.5f;
                if (packed || input.hasMixedValue)
                    DrawTexture(editor, properties, "_PBRMap", "PBR 打包贴图", "Packed PBR",
                        tooltip: Text("使用线性贴图。R 金属度，G 介电 F0 权重，B 烘焙 AO，A 光滑度。",
                            "Use a linear texture: R metallic, G dielectric F0 weight, B baked AO, A smoothness."));
                if (!packed || input.hasMixedValue)
                {
                    DrawTexture(editor, properties, "_MetallicGlossMap", "金属度贴图", "Metallic Map");
                    DrawTexture(editor, properties, "_ReflectanceTex", "介电 F0 权重贴图", "Reflectance Map");
                    DrawTexture(editor, properties, "_AOMap", "烘焙 AO 贴图", "Baked AO Map");
                    DrawTexture(editor, properties, "_SmoothnessTex", "光滑度贴图", "Smoothness Map");
                }

                DrawProperty(editor, properties, "_Metallic", "金属度");
                DrawProperty(editor, properties, "_Reflectance", "介电 F0（线性）");
                DrawProperty(editor, properties, "_AOStrength", "烘焙 AO 强度");
                DrawProperty(editor, properties, "_Smoothness", "光滑度");
                DrawTexture(editor, properties, "_EmissionMap", "自发光", "Emission", "_EmissionColor");
                editor.LightmapEmissionProperty(0);
            });

            DrawPanel(ref showLighting, "灯光与阴影", "Lighting & Shadows", LightingAccent, () =>
            {
                DrawProperty(editor, properties, "_ReceiveShadows", "接收阴影");
                DrawProperty(editor, properties, "_CastShadows", "投射阴影");
                DrawProperty(editor, properties, "_UseHoShadowCast", "接收 Ho 附加灯阴影", require: "_ReceiveShadows");
                DrawProperty(editor, properties, "_MainLightShadowStrength", "主光阴影强度", require: "_ReceiveShadows");
                DrawProperty(editor, properties, "_AdditionalLightIntensity", "附加灯强度");
                DrawProperty(editor, properties, "_AdditionalLightShadowStrength", "附加灯阴影强度", require: "_ReceiveShadows");
                DrawProperty(editor, properties, "_EnvironmentDiffuseStrength", "间接漫反射强度");
                DrawProperty(editor, properties, "_DiffuseLightLimit", "漫反射亮度上限", tooltip:
                    Text("设为 0 时关闭上限。高光、反射和自发光独立计算。", "0 disables the limit. Specular, reflections, and emission are independent."));
                DrawProperty(editor, properties, "_SpecularHighlights", "直接光高光");
            });

            DrawPanel(ref showAo, "实时 AO", "Realtime AO", LightingAccent, () =>
            {
                DrawProperty(editor, properties, "_UseRealtimeAO", "启用实时 AO");
                if (!IsVisible(properties, "_UseRealtimeAO"))
                    return;
                DrawProperty(editor, properties, "_RealtimeAOStrength", "强度");
                DrawProperty(editor, properties, "_RealtimeAODiffuse", "压暗实时与间接漫反射");
                DrawProperty(editor, properties, "_RealtimeAOContrast", "对比度", require: "_RealtimeAODiffuse");
                DrawProperty(editor, properties, "_RealtimeAOLevel", "明暗偏移", require: "_RealtimeAODiffuse");
                DrawProperty(editor, properties, "_RealtimeAOTint", "压暗色调", require: "_RealtimeAODiffuse");
            });

            DrawPanel(ref showReflections, "环境反射", "Environment Reflections", LightingAccent, () =>
            {
                DrawProperty(editor, properties, "_EnvironmentReflections", "启用环境反射");
                if (!IsVisible(properties, "_EnvironmentReflections"))
                    return;
                DrawProperty(editor, properties, "_EnvironmentReflectionStrength", "反射强度");
                DrawProperty(editor, properties, "_ProbeReflections", "反射探针与天空");
                DrawProperty(editor, properties, "_UsePlanarReflection", "启用平面反射");
                DrawProperty(editor, properties, "_PlanarReflectionStrength", "平面反射强度", require: "_UsePlanarReflection");
                DrawProperty(editor, properties, "_PlanarReflectionMinSmoothness", "最低光滑度", require: "_UsePlanarReflection");
                DrawProperty(editor, properties, "_PlanarReflectionTint", "平面反射色调", require: "_UsePlanarReflection");
                DrawProperty(editor, properties, "_PlanarReflectionEdgeFade", "屏幕边缘淡出", require: "_UsePlanarReflection");
                DrawProperty(editor, properties, "_PlanarReflectionFadeStart", "距离淡出起点", require: "_UsePlanarReflection");
                DrawProperty(editor, properties, "_PlanarReflectionFadeEnd", "距离淡出终点", require: "_UsePlanarReflection");
                DrawProperty(editor, properties, "_PlanarReflectionFlipY", "垂直翻转", require: "_UsePlanarReflection");
            });

            DrawPanel(ref showBacklight, "背光", "Backlight", LightingAccent, () =>
            {
                DrawProperty(editor, properties, "_UseBacklight", "启用背光");
                if (!IsVisible(properties, "_UseBacklight"))
                    return;
                DrawTexture(editor, properties, "_BacklightColorTex", "背光颜色", "Backlight Tint", "_BacklightColor");
                DrawProperty(editor, properties, "_BacklightMainStrength", "主色权重");
                DrawProperty(editor, properties, "_BacklightNormalStrength", "法线贴图权重");
                DrawProperty(editor, properties, "_BacklightBorder", "边界");
                DrawProperty(editor, properties, "_BacklightBlur", "柔化");
                DrawProperty(editor, properties, "_BacklightDirectivity", "方向性");
                DrawProperty(editor, properties, "_BacklightViewStrength", "视角影响");
                DrawProperty(editor, properties, "_BacklightReceiveShadow", "接收阴影");
                DrawProperty(editor, properties, "_BacklightBackfaceMask", "屏蔽背面");
            });

            DrawPanel(ref showRim, "边缘光", "Rim Light", LightingAccent, () =>
            {
                DrawProperty(editor, properties, "_UseRim", "启用边缘光");
                if (!IsVisible(properties, "_UseRim"))
                    return;
                DrawTexture(editor, properties, "_RimColorTex", "边缘光颜色与遮罩", "Rim Tint and Mask", "_RimColor");
                DrawProperty(editor, properties, "_RimStrength", "强度");
                DrawProperty(editor, properties, "_RimWidth", "宽度");
                DrawProperty(editor, properties, "_RimSoftness", "柔和度");
                DrawProperty(editor, properties, "_RimDirStrength", "主光方向权重");
                DrawProperty(editor, properties, "_RimEnableLighting", "主光颜色权重");
                DrawProperty(editor, properties, "_RimShadowMask", "主光阴影权重");
                DrawProperty(editor, properties, "_RimMainStrength", "主色权重");
                DrawProperty(editor, properties, "_RimNormalStrength", "法线贴图权重");
                DrawProperty(editor, properties, "_RimBackfaceMask", "屏蔽背面");
            });

            DrawPanel(ref showOutline, "描边", "Outline", RenderingAccent, () =>
            {
                DrawProperty(editor, properties, "_OutlineEnabled", "启用描边");
                if (!IsVisible(properties, "_OutlineEnabled"))
                    return;
                DrawProperty(editor, properties, "_OutlineColor", "颜色");
                DrawProperty(editor, properties, "_OutlineWidth", "宽度（像素）");
                DrawTexture(editor, properties, "_OutlineWidthMask", "宽度遮罩（R）", "Width Mask (R)");
                DrawProperty(editor, properties, "_OutlineUseSmoothNormals", "使用平滑法线（第三组 UV）");
            });

            DrawPanel(ref showRendering, "高级渲染", "Advanced Rendering", RenderingAccent, () =>
            {
                MaterialProperty queueControl = FindProperty("_QueueControl", properties);
                DrawQueueControl(editor, queueControl);
                if (queueControl.floatValue > 0.5f && !queueControl.hasMixedValue)
                    editor.RenderQueueField();
                else
                    DrawProperty(editor, properties, "_QueueOffset", "队列偏移");

                DrawProperty(editor, properties, "_ZWrite", "写入深度");
                DrawProperty(editor, properties, "_AlphaToMask", "Alpha 转覆盖率", require: "_AlphaClip");
                editor.EnableInstancingField();
                editor.DoubleSidedGIField();
            });

            if (EditorGUI.EndChangeCheck())
            {
                foreach (Object target in editor.targets)
                {
                    if (target is Material material)
                        SyncMaterial(material);
                }
            }
        }

        public override void ValidateMaterial(Material material)
        {
            SyncMaterial(material);
        }

        public static void SyncMaterial(Material material)
        {
            if (material == null || material.shader == null || material.shader.name != ShaderName)
                return;

            bool transparent = IsEnabled(material, "_Surface");
            bool clipped = IsEnabled(material, "_AlphaClip");
            bool premultiplied = transparent && IsEnabled(material, "_Blend");
            bool outlined = IsEnabled(material, "_OutlineEnabled");
            SetKeyword(material, "_SURFACE_TYPE_TRANSPARENT", transparent);
            SetKeyword(material, "_ALPHATEST_ON", clipped);
            SetKeyword(material, "_ALPHAPREMULTIPLY_ON", premultiplied);
            bool receivesShadows = IsEnabled(material, "_ReceiveShadows");
            SetKeyword(material, "_RECEIVE_SHADOWS_OFF", !receivesShadows);
            SetKeyword(material, "_ENVIRONMENT_HO_SHADOWS", receivesShadows && IsEnabled(material, "_UseHoShadowCast"));
            SetKeyword(material, "_ENVIRONMENT_BACKLIGHT", IsEnabled(material, "_UseBacklight"));
            SetKeyword(material, "_ENVIRONMENT_RIM", IsEnabled(material, "_UseRim"));
            SetKeyword(material, "_ENVIRONMENT_DIFFUSE_LIMIT",
                material.HasProperty("_DiffuseLightLimit") && material.GetFloat("_DiffuseLightLimit") > 0);
            SetKeyword(material, "_ENVIRONMENT_DIFFUSE_AO", IsEnabled(material, "_UseRealtimeAO") &&
                IsEnabled(material, "_RealtimeAODiffuse") && material.GetFloat("_RealtimeAOStrength") > 0);
            SetKeyword(material, "_NORMALMAP", material.GetTexture("_BumpMap") != null);
            MaterialEditor.FixupEmissiveFlag(material);
            Color emission = material.GetColor("_EmissionColor");
            bool emissive = Mathf.Max(emission.r, Mathf.Max(emission.g, emission.b)) > 0;
            SetKeyword(material, "_EMISSION", emissive);

            BlendMode source = transparent && !premultiplied ? BlendMode.SrcAlpha : BlendMode.One;
            BlendMode destination = transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero;
            SetFloat(material, "_SrcBlend", (float)source);
            SetFloat(material, "_DstBlend", (float)destination);
            SetFloat(material, "_SrcBlendAlpha", (float)BlendMode.One);
            SetFloat(material, "_DstBlendAlpha", (float)destination);

            string renderType = transparent ? "Transparent" : clipped ? "TransparentCutout" : "Opaque";
            if (material.GetTag("RenderType", false) != renderType)
                material.SetOverrideTag("RenderType", renderType == "Opaque" ? string.Empty : renderType);

            if (!IsEnabled(material, "_QueueControl"))
            {
                int baseQueue = (int)(transparent ? RenderQueue.Transparent : clipped ? RenderQueue.AlphaTest : RenderQueue.Geometry);
                int offset = Mathf.RoundToInt(material.GetFloat("_QueueOffset"));
                int targetQueue = Mathf.Clamp(baseQueue + offset, 0, 5000);
                int rawQueue = targetQueue == material.shader.renderQueue ? -1 : targetQueue;
                if (material.rawRenderQueue != rawQueue)
                    material.renderQueue = rawQueue;
            }

            SetPass(material, "ShadowCaster", IsEnabled(material, "_CastShadows"));
            SetPass(material, "HoGeometryBuffer", !transparent || IsEnabled(material, "_TransparentHoCoverage"));
            SetPass(material, "SRPDefaultUnlit", outlined);
            SetPass(material, "HoGeometryBufferOutlineNormalDepth", outlined && !transparent);
        }

        private static void DrawSurfaceType(MaterialEditor editor, MaterialProperty[] properties)
        {
            MaterialProperty surface = FindProperty("_Surface", properties);
            MaterialProperty clip = FindProperty("_AlphaClip", properties);
            int index = surface.floatValue > 0.5f ? 2 : clip.floatValue > 0.5f ? 1 : 0;
            string label = Text("表面类型", "Surface Type");
            using (new EditorGUI.MixedValueScope(surface.hasMixedValue || clip.hasMixedValue))
            {
                EditorGUI.BeginChangeCheck();
                int selection = EditorGUILayout.Popup(label, index, IsEnglish ? SurfaceEnglish : SurfaceChinese);
                if (EditorGUI.EndChangeCheck())
                {
                    editor.RegisterPropertyChangeUndo(label);
                    foreach (Object target in editor.targets)
                    {
                        if (target is Material material && IsEnabled(material, "_Surface") != (selection == 2))
                        {
                            SetFloat(material, "_ZWrite", selection == 2 ? 0 : 1);
                            SetFloat(material, "_CastShadows", selection == 2 ? 0 : 1);
                        }
                    }
                    surface.floatValue = selection == 2 ? 1 : 0;
                    clip.floatValue = selection == 1 ? 1 : 0;
                }
            }

            if (surface.hasMixedValue || surface.floatValue > 0.5f)
                editor.ShaderProperty(clip, Text("启用透明裁切", clip.displayName));
        }

        private static void DrawQueueControl(MaterialEditor editor, MaterialProperty property)
        {
            string label = Text("渲染队列模式", "Render Queue Mode");
            using (new EditorGUI.MixedValueScope(property.hasMixedValue))
            {
                EditorGUI.BeginChangeCheck();
                int selected = EditorGUILayout.Popup(label, property.floatValue > 0.5f ? 1 : 0,
                    IsEnglish ? QueueEnglish : QueueChinese);
                if (EditorGUI.EndChangeCheck())
                {
                    editor.RegisterPropertyChangeUndo(label);
                    if (selected == 1)
                    {
                        foreach (Object target in editor.targets)
                        {
                            if (target is Material material && material.rawRenderQueue < 0)
                                material.renderQueue = material.renderQueue;
                        }
                    }
                    property.floatValue = selected;
                }
            }
        }

        private static void DrawPopup(MaterialProperty property, string chinese, string english,
            string[] chineseOptions, string[] englishOptions)
        {
            Rect rect = EditorGUILayout.GetControlRect();
            MaterialEditor.BeginProperty(rect, property);
            try
            {
                EditorGUI.BeginChangeCheck();
                int selected = EditorGUI.Popup(rect, Text(chinese, english), Mathf.RoundToInt(property.floatValue),
                    IsEnglish ? englishOptions : chineseOptions);
                if (EditorGUI.EndChangeCheck())
                    property.floatValue = selected;
            }
            finally
            {
                MaterialEditor.EndProperty();
            }
        }

        private static void DrawProperty(MaterialEditor editor, MaterialProperty[] properties, string name,
            string chinese, string require = null, string tooltip = null)
        {
            if (!IsVisible(properties, require))
                return;

            MaterialProperty property = FindProperty(name, properties, false);
            if (property != null)
                editor.ShaderProperty(property, new GUIContent(Text(chinese, property.displayName), tooltip));
        }

        private static void DrawTexture(MaterialEditor editor, MaterialProperty[] properties, string name,
            string chinese, string english, string extra = null, string tooltip = null)
        {
            MaterialProperty texture = FindProperty(name, properties, false);
            if (texture != null)
                EnvironmentInspectorUI.DrawTexture(editor, texture, new GUIContent(Text(chinese, english), tooltip),
                    extra == null ? null : FindProperty(extra, properties, false), textureTransform: true);
        }

        private static bool IsVisible(MaterialProperty[] properties, string name)
        {
            if (name == null)
                return true;

            MaterialProperty toggle = FindProperty(name, properties, false);
            return toggle != null && (toggle.hasMixedValue || toggle.floatValue > 0.5f);
        }

        private static bool IsEnabled(Material material, string name)
        {
            return material.HasProperty(name) && material.GetFloat(name) > 0.5f;
        }

        private static void SetFloat(Material material, string name, float value)
        {
            if (material.HasProperty(name) && material.GetFloat(name) != value)
                material.SetFloat(name, value);
        }

        private static void SetKeyword(Material material, string name, bool enabled)
        {
            LocalKeyword keyword = material.shader.keywordSpace.FindKeyword(name);
            if (keyword.isValid && material.IsKeywordEnabled(keyword) != enabled)
                material.SetKeyword(keyword, enabled);
        }

        private static void SetPass(Material material, string name, bool enabled)
        {
            if (material.GetShaderPassEnabled(name) != enabled)
                material.SetShaderPassEnabled(name, enabled);
        }
    }
}
