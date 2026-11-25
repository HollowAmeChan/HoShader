using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static HoShader.EnvironmentURP.Editor.EnvironmentInspectorUI;

namespace HoShader.EnvironmentURP.Editor
{
    public sealed class EnvironmentShaderGUI : ShaderGUI
    {
        public const string ShaderName = "HoShader/Environment URP";

        private static readonly string[] SurfaceChinese = { "不透明", "裁切", "透明" };
        private static readonly string[] SurfaceEnglish = { "Opaque", "Cutout", "Transparent" };
        private static readonly string[] QueueChinese = { "自动", "手动" };
        private static readonly string[] QueueEnglish = { "Automatic", "Manual" };
        private static readonly string[] BlendChinese = { "Alpha 混合", "预乘 Alpha" };
        private static readonly string[] BlendEnglish = { "Alpha", "Premultiply" };
        private static readonly string[] CullChinese = { "双面", "剔除正面", "剔除背面" };
        private static readonly string[] CullEnglish = { "Off", "Front", "Back" };
        private static readonly string[] PbrChinese = { "独立贴图", "打包贴图" };
        private static readonly string[] PbrEnglish = { "Independent", "Packed" };

        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            DrawHeader(editor, "环境 · URP", "Environment · URP");
            EditorGUI.BeginChangeCheck();

            DrawPanel(editor, "surface", "主色与表面", "Surface", MaterialAccent, () =>
            {
                DrawSurfaceType(editor, properties);
                DrawTexture(editor, properties, "_BaseMap", "主色贴图", "Base Map", "_BaseColor");
                DrawProperty(editor, properties, "_Cutoff", "裁切阈值", require: "_AlphaClip");
                if (IsEnabledOnAny(properties, "_Surface"))
                {
                    using var transparent = new EditorGUI.DisabledScope(IsReadOnly(properties, "_Surface"));
                    DrawPopup(FindProperty("_Blend", properties), "混合模式", "Blend Mode", BlendChinese, BlendEnglish);
                    DrawProperty(editor, properties, "_SubpassCutoff", "深度与投影裁切阈值", require: "_AlphaClip",
                        tooltip: Text("设为 -1 时继承表面裁切阈值。", "-1 inherits the surface cutoff."));
                }
                DrawPopup(FindProperty("_Cull", properties), "剔除模式", "Cull Mode", CullChinese, CullEnglish);
            }, expandedByDefault: true);

            DrawPanel(editor, "surfaceInputs", "PBR", "PBR", MaterialAccent, () =>
            {
                DrawTexture(editor, properties, "_BumpMap", "法线贴图", "Normal Map", "_BumpScale");
                DrawProperty(editor, properties, "_FlipNormal", "翻转背面法线");
                MaterialProperty input = FindProperty("_PBRInputMode", properties);
                DrawPopup(input, "PBR 输入模式", "PBR Input Mode", PbrChinese, PbrEnglish);
                bool packed = input.floatValue > 0.5f;
                if (packed || input.hasMixedValue)
                    DrawTexture(editor, properties, "_PBRMap", "PBR 打包图（M/F0/AO/S）", "Packed PBR (M/F0/AO/S)",
                        tooltip: Text("线性数据，RGBA 依次是金属度、非金属 F0 权重、烘焙 AO、光滑度。",
                            "Linear data. RGBA are metallic, dielectric F0 weight, baked AO, and smoothness."),
                        readOnly: input.hasMixedValue);
                if (!packed || input.hasMixedValue)
                {
                    DrawTexture(editor, properties, "_MetallicGlossMap", "金属度图 R", "Metallic Map (R)",
                        readOnly: input.hasMixedValue);
                    DrawTexture(editor, properties, "_ReflectanceTex", "非金属 F0 权重图 R", "Dielectric F0 Weight Map (R)",
                        readOnly: input.hasMixedValue);
                    DrawTexture(editor, properties, "_SmoothnessTex", "光滑度图 R", "Smoothness Map (R)",
                        readOnly: input.hasMixedValue);
                }

                DrawProperty(editor, properties, "_Metallic", "金属度",
                    tooltip: Text("有贴图时与贴图权重相乘。", "Multiplies the map weight when a texture is present."));
                DrawProperty(editor, properties, "_Reflectance", "非金属 F0（线性绝对值）",
                    tooltip: Text("线性正入射反射率。有贴图时乘以 F0 权重。", "Linear reflectance at normal incidence, multiplied by the F0 map weight."),
                    english: "Dielectric F0 (Absolute Linear)");
                DrawProperty(editor, properties, "_Smoothness", "光滑度",
                    tooltip: Text("有贴图时相乘。感知粗糙度等于 1 减光滑度。", "Multiplies the map value. Perceptual roughness is 1 minus smoothness."));
            }, expandedByDefault: true);

            DrawPanel(editor, "ao", "AO", "AO", MaterialAccent, () =>
            {
                MaterialProperty input = FindProperty("_PBRInputMode", properties);
                if (input.floatValue <= 0.5f || input.hasMixedValue)
                    DrawTexture(editor, properties, "_AOMap", "烘焙 AO（RGB）", "Baked AO (RGB)",
                        readOnly: input.hasMixedValue);
                DrawProperty(editor, properties, "_AOStrength", "烘焙 AO 强度", english: "Baked AO Strength");
                DrawProperty(editor, properties, "_UseRealtimeAO", "启用实时 AO");
                using var realtime = new EditorGUI.DisabledScope(IsReadOnly(properties, "_UseRealtimeAO"));
                DrawProperty(editor, properties, "_RealtimeAOStrength", "实时 AO 强度");
                DrawProperty(editor, properties, "_RealtimeAODiffuse", "压暗实时与间接漫反射");
                DrawProperty(editor, properties, "_RealtimeAOContrast", "实时 AO 对比度", require: "_RealtimeAODiffuse");
                DrawProperty(editor, properties, "_RealtimeAOLevel", "实时 AO 明暗偏移", require: "_RealtimeAODiffuse");
                DrawProperty(editor, properties, "_RealtimeAOTint", "实时 AO 压暗色调", require: "_RealtimeAODiffuse");
            });

            DrawPanel(editor, "lighting", "照明设置", "Lighting", LightingAccent, () =>
            {
                DrawProperty(editor, properties, "_AdditionalLightIntensity", "附加光强度");
                DrawProperty(editor, properties, "_DiffuseLightLimit", "漫反射亮度上限", tooltip:
                    Text("设为 0 时关闭上限。高光、反射和发光各自计算。", "0 disables the limit. Specular, reflections, and emission are independent."));
            }, expandedByDefault: true);

            DrawPanel(editor, "environment", "环境照明", "Environment Lighting", LightingAccent, () =>
            {
                DrawProperty(editor, properties, "_EnvironmentDiffuseStrength", "环境漫反射强度",
                    english: "Environment Diffuse Strength");
                DrawProperty(editor, properties, "_EnvironmentReflections", "环境反射");
                using var reflections = new EditorGUI.DisabledScope(IsReadOnly(properties, "_EnvironmentReflections"));
                DrawProperty(editor, properties, "_EnvironmentReflectionStrength", "环境反射强度",
                    english: "Environment Reflection Strength");
                DrawProperty(editor, properties, "_ProbeReflections", "探针与天空反射");
                DrawProperty(editor, properties, "_UsePlanarReflection", "平面反射");
                using var planar = new EditorGUI.DisabledScope(IsReadOnly(properties, "_UsePlanarReflection"));
                DrawProperty(editor, properties, "_PlanarReflectionStrength", "平面反射强度");
                DrawProperty(editor, properties, "_PlanarReflectionMinSmoothness", "平面反射最小光滑度");
                DrawProperty(editor, properties, "_PlanarReflectionTint", "平面反射色调");
                DrawProperty(editor, properties, "_PlanarReflectionEdgeFade", "屏幕边缘淡出");
                DrawProperty(editor, properties, "_PlanarReflectionFadeStart", "距离淡出起点（世界单位）",
                    english: "Planar Fade Start (World Units)");
                DrawProperty(editor, properties, "_PlanarReflectionFadeEnd", "距离淡出终点（世界单位）",
                    english: "Planar Fade End (World Units)");
                DrawProperty(editor, properties, "_PlanarReflectionFlipY", "垂直翻转");
            });

            DrawPanel(editor, "shadow", "阴影响应", "Shadow Response", LightingAccent, () =>
            {
                DrawProperty(editor, properties, "_ReceiveShadows", "接收阴影");
                DrawProperty(editor, properties, "_CastShadows", "投射阴影");
                DrawProperty(editor, properties, "_MainLightShadowStrength", "主光阴影强度", require: "_ReceiveShadows");
                DrawProperty(editor, properties, "_AdditionalLightShadowStrength", "附加光阴影强度", require: "_ReceiveShadows");
            }, expandedByDefault: true);

            DrawPanel(editor, "specular", "高光", "Specular", LightingAccent, () =>
            {
                DrawProperty(editor, properties, "_SpecularHighlights", "直接高光",
                    tooltip: Text("只控制直接光的高光，环境反射和漫反射独立。", "Controls direct specular only. Environment reflections and diffuse lighting are independent."),
                    english: "Direct Specular");
            });

            DrawPanel(editor, "backlight", "背光", "Backlight", LightingAccent, () =>
            {
                DrawProperty(editor, properties, "_UseBacklight", "背光");
                bool readOnly = IsReadOnly(properties, "_UseBacklight");
                DrawTexture(editor, properties, "_BacklightColorTex", "背光颜色", "Backlight Tint", "_BacklightColor",
                    readOnly: readOnly);
                using var backlight = new EditorGUI.DisabledScope(readOnly);
                DrawProperty(editor, properties, "_BacklightMainStrength", "主色权重");
                DrawProperty(editor, properties, "_BacklightNormalStrength", "法线贴图权重");
                DrawProperty(editor, properties, "_BacklightBorder", "边界");
                DrawProperty(editor, properties, "_BacklightBlur", "柔化");
                DrawProperty(editor, properties, "_BacklightDirectivity", "方向性");
                DrawProperty(editor, properties, "_BacklightViewStrength", "视角影响");
                DrawProperty(editor, properties, "_BacklightReceiveShadow", "接收阴影");
                DrawProperty(editor, properties, "_BacklightBackfaceMask", "屏蔽背面");
            });

            DrawPanel(editor, "rim", "边缘光", "Rim", LightingAccent, () =>
            {
                DrawProperty(editor, properties, "_UseRim", "边缘光", english: "Rim");
                bool readOnly = IsReadOnly(properties, "_UseRim");
                DrawTexture(editor, properties, "_RimColorTex", "边缘光颜色与遮罩", "Rim Tint and Mask", "_RimColor",
                    readOnly: readOnly);
                using var rim = new EditorGUI.DisabledScope(readOnly);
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

            DrawPanel(editor, "emission", "发光", "Emission", LightingAccent, () =>
            {
                DrawTexture(editor, properties, "_EmissionMap", "发光贴图", "Emission Map", "_EmissionColor");
                editor.LightmapEmissionProperty(0);
            });

            DrawPanel(editor, "outline", "描边", "Outline", RenderingAccent, () =>
            {
                DrawProperty(editor, properties, "_OutlineEnabled", "描边");
                bool readOnly = IsReadOnly(properties, "_OutlineEnabled");
                DrawTexture(editor, properties, "_OutlineWidthMask", "描边宽度遮罩 R", "Outline Width Mask (R)",
                    readOnly: readOnly);
                using var outline = new EditorGUI.DisabledScope(readOnly);
                DrawProperty(editor, properties, "_OutlineColor", "描边颜色");
                DrawProperty(editor, properties, "_OutlineWidth", "描边宽度（px）",
                    tooltip: Text("以渲染目标像素计量。", "Measured in render-target pixels."),
                    english: "Outline Width (px)");
                DrawProperty(editor, properties, "_OutlineUseSmoothNormals", "描边平滑法线（UV2）");
            });

            DrawPanel(editor, "hoIntegration", "Ho 集成", "Ho Integration", RenderingAccent, () =>
            {
                DrawProperty(editor, properties, "_UseHoShadowCast", "Ho 阴影接收", require: "_ReceiveShadows",
                    tooltip: Text("匹配的附加光优先使用 Ho ShadowCast，缺少有效数据时沿用 URP 阴影。",
                        "Uses Ho ShadowCast for matching additional lights, with URP shadows as the fallback."));
                if (IsEnabledOnAny(properties, "_Surface"))
                    DrawProperty(editor, properties, "_TransparentHoCoverage", "透明表面写入 Ho 几何缓冲", require: "_Surface",
                        tooltip: Text("供 Ho 景深等效果读取，沿用前向裁切阈值。",
                            "Feeds effects such as Ho depth of field with the forward cutoff."));
            });

            DrawPanel(editor, "rendering", "高级渲染", "Rendering", RenderingAccent, () =>
            {
                MaterialProperty queueControl = FindProperty("_QueueControl", properties);
                DrawQueueControl(editor, queueControl);
                if (queueControl.floatValue > 0.5f || queueControl.hasMixedValue)
                {
                    using var manual = new EditorGUI.DisabledScope(queueControl.hasMixedValue);
                    editor.RenderQueueField();
                }
                if (queueControl.floatValue <= 0.5f || queueControl.hasMixedValue)
                {
                    using var automatic = new EditorGUI.DisabledScope(queueControl.hasMixedValue);
                    DrawProperty(editor, properties, "_QueueOffset", "队列偏移");
                }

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
            bool transparent = surface.floatValue > 0.5f;
            bool mixedMode = surface.hasMixedValue || (!transparent && clip.hasMixedValue);
            int index = mixedMode ? -1 : transparent ? 2 : clip.floatValue > 0.5f ? 1 : 0;
            string label = Text("表面模式", "Surface Mode");
            using (new EditorGUI.MixedValueScope(mixedMode))
            {
                EditorGUI.BeginChangeCheck();
                int selection = EditorGUILayout.Popup(label, index, IsEnglish ? SurfaceEnglish : SurfaceChinese);
                if (EditorGUI.EndChangeCheck() && selection >= 0)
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
            {
                using var transparentOnly = new EditorGUI.DisabledScope(surface.hasMixedValue);
                editor.ShaderProperty(clip, Text("启用透明裁切", "Transparent Alpha Clipping"));
            }
        }

        private static void DrawQueueControl(MaterialEditor editor, MaterialProperty property)
        {
            string label = Text("渲染队列模式", "Render Queue Mode");
            using (new EditorGUI.MixedValueScope(property.hasMixedValue))
            {
                EditorGUI.BeginChangeCheck();
                int selected = EditorGUILayout.Popup(label, property.hasMixedValue ? -1 : property.floatValue > 0.5f ? 1 : 0,
                    IsEnglish ? QueueEnglish : QueueChinese);
                if (EditorGUI.EndChangeCheck() && selected >= 0)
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
                using var mixed = new EditorGUI.MixedValueScope(property.hasMixedValue);
                EditorGUI.BeginChangeCheck();
                int selected = EditorGUI.Popup(rect, Text(chinese, english),
                    property.hasMixedValue ? -1 : Mathf.RoundToInt(property.floatValue),
                    IsEnglish ? englishOptions : chineseOptions);
                if (EditorGUI.EndChangeCheck() && selected >= 0)
                    property.floatValue = selected;
            }
            finally
            {
                MaterialEditor.EndProperty();
            }
        }

        private static void DrawProperty(MaterialEditor editor, MaterialProperty[] properties, string name,
            string chinese, string require = null, string tooltip = null, string english = null)
        {
            MaterialProperty property = FindProperty(name, properties, false);
            if (property != null)
            {
                using var disabled = new EditorGUI.DisabledScope(require != null && IsReadOnly(properties, require));
                editor.ShaderProperty(property, new GUIContent(Text(chinese, english ?? property.displayName), tooltip));
            }
        }

        private static void DrawTexture(MaterialEditor editor, MaterialProperty[] properties, string name,
            string chinese, string english, string extra = null, string tooltip = null, bool readOnly = false)
        {
            MaterialProperty texture = FindProperty(name, properties, false);
            if (texture != null)
                EnvironmentInspectorUI.DrawTexture(editor, texture, new GUIContent(Text(chinese, english), tooltip),
                    extra == null ? null : FindProperty(extra, properties, false), textureTransform: true, readOnly: readOnly);
        }

        private static bool IsEnabledOnAny(MaterialProperty[] properties, string name)
        {
            MaterialProperty toggle = FindProperty(name, properties);
            return toggle.hasMixedValue || toggle.floatValue > 0.5f;
        }

        private static bool IsReadOnly(MaterialProperty[] properties, string name)
        {
            // A single MaterialProperty edit applies to the whole selection.
            MaterialProperty toggle = FindProperty(name, properties);
            return toggle.hasMixedValue || toggle.floatValue <= 0.5f;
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
