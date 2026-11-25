using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.SkinStylizedURP.Editor
{
    public sealed class EyeShaderGUI : ShaderGUI
    {
        private const string ShaderName = "HoShader/Eye URP";
        private const string LanguagePreference = "HoShader.GUI.Language.English";
        private const string StatePrefix = "HoShader.SkinStylizedURP.Eye.";
        private static readonly Color Accent = new Color(0.24f, 0.54f, 0.88f);
        private static readonly string[] SurfaceChinese = { "不透明", "裁切", "透明" };
        private static readonly string[] SurfaceEnglish = { "Opaque", "Cutout", "Transparent" };
        private static readonly string[] AoChinese = { "AO 贴图 R", "主色贴图 A" };
        private static readonly string[] AoEnglish = { "AO Map R", "Base Map Alpha" };
        private static readonly string[] CullChinese = { "关闭", "正面", "背面" };
        private static readonly string[] CullEnglish = { "Off", "Front", "Back" };

        private bool english;
        private GUIStyle titleStyle;
        private GUIStyle sectionStyle;

        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            english = EditorPrefs.GetBool(LanguagePreference, false);
            DrawTitle();

            MaterialProperty Property(string name) => FindProperty(name, properties);
            void Row(string name, string chinese, string translation) =>
                editor.ShaderProperty(Property(name), Label(chinese, translation));

            EditorGUI.BeginChangeCheck();
            DrawSection("surface", "主色", "Main Color", true, () => DrawSurface(editor, properties));
            DrawSection("surfaceInputs", "表面输入", "Surface Inputs", true, () =>
            {
                editor.TexturePropertySingleLine(Label("法线贴图", "Normal Map"), Property("_BumpMap"), Property("_BumpScale"));
                var smoothnessMap=Property("_SmoothnessMap");
                using (new EditorGUILayout.HorizontalScope())
                {
                    editor.TexturePropertySingleLine(Label("光滑度贴图（R）", "Smoothness Map (R)",
                        "贴图 R 乘独立倍率；未指定贴图时使用标量光滑度。使用独立 UV0 缩放偏移。",
                        "Map R times its multiplier; an unassigned map uses scalar smoothness. Uses its own UV0 tiling and offset."), smoothnessMap);
                    DrawTextureTransformButton("smoothnessMapST");
                }
                if (SessionState.GetBool(StatePrefix + "smoothnessMapST", false))editor.TextureScaleOffsetProperty(smoothnessMap);
                DrawApplicable(editor,properties,material=>material.GetTexture("_SmoothnessMap")==null,source=>
                    editor.ShaderProperty(FindProperty("_Smoothness",source),Label("光滑度", "Smoothness")));
                DrawApplicable(editor,properties,material=>material.GetTexture("_SmoothnessMap")!=null,source=>
                    editor.ShaderProperty(FindProperty("_SmoothnessMapScale",source),Label("贴图倍率", "Map Multiplier")));
            });
            DrawSection("ao", "环境遮挡（AO）", "Ambient Occlusion (AO)", true, () =>
            {
                DrawEnum(editor, Property("_OcclusionSource"), Label("AO 来源", "AO Source"), english ? AoEnglish : AoChinese);
                DrawApplicable(editor, properties, material => material.GetFloat("_OcclusionSource") < 0.5f, source =>
                    editor.TexturePropertySingleLine(Label("AO 贴图（R）", "AO Map (R)"), FindProperty("_OcclusionMap", source)));
                Row("_OcclusionStrength", "AO 强度", "AO Strength");
                EditorGUILayout.Space(3);
                EditorGUILayout.LabelField(Label("Ho 实时 AO", "Ho Realtime AO"),EditorStyles.boldLabel);
                editor.TexturePropertySingleLine(Label("实时遮挡遮罩（R）", "Realtime AO Mask (R)",
                    "线性 R 控制 Ho 实时遮挡权重，使用主色 UV；仅影响环境照明。HoAO 不可用时为中性。",
                    "Linear R weights Ho realtime occlusion using BaseMap UV; affects environment lighting only. Neutral when HoAO is unavailable."),Property("_RealtimeAOMask"));
                Row("_RealtimeAOStrength", "实时 AO 强度", "Realtime AO Strength");
                Row("_RealtimeAOContrast", "实时 AO 对比度", "Realtime AO Contrast");
                Row("_RealtimeAOLevel", "实时 AO 偏移", "Realtime AO Level");
            });
            DrawSection("lighting", "灯光与阴影", "Lighting & Shadows", true, () =>
            {
                Row("_MainLightStrength", "主光强度", "Main Light Strength");
                Row("_ReceiveShadows", "接收阴影", "Receive Shadows");
            });
            DrawSection("environment", "环境照明", "Environment Lighting", true, () =>
            {
                Row("_EnvironmentDiffuse", "环境漫反射", "Environment Diffuse");
                Row("_EnvironmentReflection", "环境反射", "Environment Reflection");
            });
            DrawSection("shadow", "阴影响应", "Shadow Response", false, () => Row("_ShadowTint", "阴影颜色", "Shadow Tint"));
            DrawSection("specular", "高光", "Specular", false, () => Row("_SpecularStrength", "直接高光强度", "Direct Specular Strength"));
            DrawSection("emission", "自发光", "Emission", false, () =>
            {
                Row("_UseEmission", "启用自发光", "Enable Emission");
                DrawApplicable(editor, properties, material => material.GetFloat("_UseEmission") > 0.5f, source =>
                {
                    var map = FindProperty("_EmissionMap", source);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        editor.TexturePropertySingleLine(Label("自发光贴图（RGBA）", "Emission Map (RGBA)",
                            "RGB 为辐射颜色；贴图 A 与颜色 A 共同控制权重。使用独立 UV0 缩放偏移。",
                            "RGB is radiance; map A and color A multiply its weight. Uses its own UV0 tiling and offset."),
                            map, FindProperty("_EmissionColor", source));
                        DrawTextureTransformButton("emissionMapST");
                    }
                    if (SessionState.GetBool(StatePrefix + "emissionMapST", false))
                        editor.TextureScaleOffsetProperty(map);
                    editor.ShaderProperty(FindProperty("_EmissionMainStrength", source), Label("主色影响", "Albedo Influence"));
                });
            });
            DrawSection("hoIntegration", "Ho 集成", "Ho Integration", false, () =>
            {
                Row("_UseHoCastShadows", "接收 Ho 阴影", "Ho Cast Shadows");
                editor.ShaderProperty(Property("_HoCharacterCaptureOpacity"), Label("眼部捕获不透明度", "Eye Capture Opacity",
                    "只影响 Ho Eye 捕获的合成权重。", "Only affects compositing in Ho Eye capture."));
            });
            DrawSection("rendering", "高级渲染", "Advanced Rendering", false, () =>
            {
                DrawEnum(editor, Property("_Cull"), Label("剔除", "Cull"), english ? CullEnglish : CullChinese);
                DrawApplicable(editor, properties, material => material.GetFloat("_SurfaceMode") < 1.5f, source =>
                    editor.ShaderProperty(FindProperty("_CastShadows", source), Label("投射阴影", "Cast Shadows")));
                Row("_QueueOffset", "渲染队列偏移", "Queue Offset");
                EditorGUILayout.Space(3f);
                EditorGUILayout.LabelField(Text("模板测试", "Stencil"), EditorStyles.boldLabel);
                Row("_StencilRef", "参考值", "Reference");
                Row("_StencilReadMask", "读取掩码", "Read Mask");
                Row("_StencilWriteMask", "写入掩码", "Write Mask");
                Row("_StencilComp", "比较", "Comparison");
                Row("_StencilPass", "通过操作", "Pass Operation");
                Row("_StencilFail", "失败操作", "Fail Operation");
                Row("_StencilZFail", "深度失败操作", "Depth Fail Operation");
                editor.EnableInstancingField();
            });

            if (!EditorGUI.EndChangeCheck())
                return;

            foreach (Material material in editor.targets)
                SyncMaterial(material);
        }

        private void DrawSurface(MaterialEditor editor, MaterialProperty[] properties)
        {
            DrawEnum(editor, FindProperty("_SurfaceMode", properties), Label("表面模式", "Surface Mode"),
                english ? SurfaceEnglish : SurfaceChinese);
            MaterialProperty baseMap = FindProperty("_BaseMap", properties);
            MaterialProperty baseColor = FindProperty("_BaseColor", properties);
            bool showTransform = SessionState.GetBool(StatePrefix + "baseMapST", false);
            using (new EditorGUILayout.HorizontalScope())
            {
                editor.TexturePropertySingleLine(Label("主色贴图", "Base Map"), baseMap, baseColor);
                DrawTextureTransformButton();
            }
            if (showTransform)
                editor.TextureScaleOffsetProperty(baseMap);

            DrawApplicable(editor, properties, material => material.GetFloat("_SurfaceMode") >= 0.5f, source =>
                editor.TexturePropertySingleLine(Label("覆盖贴图（R）", "Coverage Map (R)",
                    "线性 R 乘主色颜色的 Alpha。底图 Alpha 独立用作 AO。",
                    "Linear R times the base color alpha. Base map alpha remains available for AO."),
                    FindProperty("_CoverageMap", source)));
            DrawApplicable(editor, properties, material => IsCutout(material.GetFloat("_SurfaceMode")), source =>
            {
                editor.ShaderProperty(FindProperty("_Cutoff", source), Label("裁切阈值", "Alpha Cutoff"));
                editor.ShaderProperty(FindProperty("_AlphaToCoverage", source), Label("Alpha 转覆盖", "Alpha to Coverage",
                    "在开启 MSAA 时平滑前向通道的裁切边缘。", "Softens forward cutout edges when MSAA is enabled."));
            });
            DrawApplicable(editor, properties, material => material.GetFloat("_SurfaceMode") >= 1.5f, source =>
            {
                editor.ShaderProperty(FindProperty("_TransparentAlphaFloor", source), Label("透明剔除下限", "Transparent Alpha Floor"));
                editor.ShaderProperty(FindProperty("_TransparentZWrite", source), Label("透明深度写入", "Transparent Depth Write"));
            });
        }

        private static void DrawApplicable(MaterialEditor editor, MaterialProperty[] properties,
            Func<Material, bool> applies, Action<MaterialProperty[]> draw)
        {
            var applicable = editor.targets.OfType<Material>().Where(applies).ToArray();
            using (new EditorGUI.DisabledScope(applicable.Length == 0))
            {
                var source = applicable.Length == 0 || applicable.Length == editor.targets.Length
                    ? properties : MaterialEditor.GetMaterialProperties(applicable);
                draw(source);
            }
        }

        private void DrawTitle()
        {
            titleStyle ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 13, alignment = TextAnchor.MiddleLeft };
            Rect rect = GUILayoutUtility.GetRect(0f, 32f, GUILayout.ExpandWidth(true));
            DrawHeaderBackground(rect);
            GUI.Label(new Rect(rect.x + 12f, rect.y, rect.width - 82f, rect.height), Text("眼部 · URP", "Eye · URP"), titleStyle);
            bool changed = GUI.changed;
            if (GUI.Toggle(new Rect(rect.xMax - 66f, rect.y + 4f, 28f, 24f), !english, "中", EditorStyles.miniButtonLeft) && english)
                EditorPrefs.SetBool(LanguagePreference, false);
            if (GUI.Toggle(new Rect(rect.xMax - 38f, rect.y + 4f, 30f, 24f), english, "EN", EditorStyles.miniButtonRight) && !english)
                EditorPrefs.SetBool(LanguagePreference, true);
            GUI.changed = changed;
        }

        private void DrawSection(string id, string chinese, string translation, bool defaultOpen, Action draw)
        {
            sectionStyle ??= new GUIStyle(EditorStyles.foldout) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            string key = StatePrefix + id;
            bool open = SessionState.GetBool(key, defaultOpen);
            EditorGUILayout.Space(4f);
            Rect header = GUILayoutUtility.GetRect(0f, 28f, GUILayout.ExpandWidth(true));
            DrawHeaderBackground(header);
            Rect label = new Rect(header.x + 12f, header.y, header.width - 16f, header.height);
            bool changed = GUI.changed;
            bool next = EditorGUI.Foldout(label, open, Text(chinese, translation), true, sectionStyle);
            GUI.changed = changed;
            if (next != open)
                SessionState.SetBool(key, next);
            if (!open)
                return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                draw();
        }

        private void DrawTextureTransformButton(string id = "baseMapST")
        {
            string key = StatePrefix + id;
            bool changed = GUI.changed;
            if (GUILayout.Button(Label("T", "T", "显示贴图缩放与偏移", "Show texture tiling and offset"),
                EditorStyles.miniButton, GUILayout.Width(23f)))
                SessionState.SetBool(key, !SessionState.GetBool(key, false));
            GUI.changed = changed;
        }

        private static void DrawHeaderBackground(Rect rect)
        {
            EditorGUI.DrawRect(rect, EditorGUIUtility.isProSkin ? new Color(0.12f, 0.14f, 0.17f) : new Color(0.86f, 0.88f, 0.90f));
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 4f, rect.height), Accent);
        }

        private static void DrawEnum(MaterialEditor editor, MaterialProperty property, GUIContent label, string[] options)
        {
            using (new EditorGUI.MixedValueScope(property.hasMixedValue))
            {
                EditorGUI.BeginChangeCheck();
                int next = EditorGUILayout.Popup(label, Mathf.Clamp(Mathf.RoundToInt(property.floatValue), 0, options.Length - 1),
                    Array.ConvertAll(options, option => new GUIContent(option)));
                if (!EditorGUI.EndChangeCheck())
                    return;

                editor.RegisterPropertyChangeUndo(label.text);
                property.floatValue = next;
            }
        }

        private string Text(string chinese, string translation) => english ? translation : chinese;

        private GUIContent Label(string chinese, string translation, string chineseTip = "", string translationTip = "") =>
            new GUIContent(Text(chinese, translation), Text(chineseTip, translationTip));

        public override void ValidateMaterial(Material material) => SyncMaterial(material);

        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            SyncMaterial(material);
        }

        public static void SyncMaterial(Material material)
        {
            if (material == null || material.shader == null || material.shader.name != ShaderName)
                return;

            SetFloat(material,"_UseSmoothnessMap",material.GetTexture("_SmoothnessMap")!=null?1f:0f);
            float mode = material.GetFloat("_SurfaceMode");
            bool transparent = mode >= 1.5f;
            bool cutout = IsCutout(mode);
            SetFloat(material, "_DstBlend", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            SetFloat(material, "_ZWrite", !transparent || material.GetFloat("_TransparentZWrite") > 0.5f ? 1f : 0f);
            SetFloat(material, "_AlphaToMask", cutout && material.GetFloat("_AlphaToCoverage") > 0.5f ? 1f : 0f);
            SetLocalKeyword(material, "_SURFACE_TYPE_TRANSPARENT", transparent);
            SetLocalKeyword(material, "_SKIN_HO_CAST_SHADOWS", material.GetFloat("_UseHoCastShadows") > 0.5f);

            string renderType = transparent ? "Transparent" : cutout ? "TransparentCutout" : "Opaque";
            if (material.GetTag("RenderType", false) != renderType)
                material.SetOverrideTag("RenderType", renderType);
            int queue = (int)(transparent ? RenderQueue.Transparent : cutout ? RenderQueue.AlphaTest : RenderQueue.Geometry)
                + Mathf.RoundToInt(material.GetFloat("_QueueOffset"));
            if (material.renderQueue != queue)
                material.renderQueue = queue;

            SetPass(material, "ShadowCaster", !transparent && material.GetFloat("_CastShadows") > 0.5f);
            SetPass(material, "DepthOnly", !transparent);
            SetPass(material, "DepthNormalsOnly", !transparent);
            SetPass(material, "HoGeometryBuffer", !transparent);
            SetPass(material, "HoObjectBuffer", !transparent);
            SetPass(material, "HoSurfaceBuffer", !transparent);
        }

        private static bool IsCutout(float mode) => mode >= 0.5f && mode < 1.5f;

        private static void SetFloat(Material material, string name, float value)
        {
            if (material.GetFloat(name) != value)
                material.SetFloat(name, value);
        }

        private static void SetLocalKeyword(Material material, string name, bool enabled)
        {
            var keyword = new LocalKeyword(material.shader, name);
            if (material.IsKeywordEnabled(keyword) != enabled)
                material.SetKeyword(keyword, enabled);
        }

        private static void SetPass(Material material, string lightMode, bool enabled)
        {
            if (material.GetShaderPassEnabled(lightMode) != enabled)
                material.SetShaderPassEnabled(lightMode, enabled);
        }
    }
}
