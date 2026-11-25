using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.SkinStylizedURP.Editor
{
    public sealed class SkinShaderGUI : ShaderGUI
    {
        private const string RampAssetFolder = "Packages/com.hoshader.skin-urp-stylized/Runtime/Textures/";
        private const string RampProperty = "_RampMap";
        private const string UseRampProperty = "_UseRamp";
        private const string UseFaceProperty = "_UseFaceSdf";
        private const string FaceMapProperty = "_FaceSdfMap";
        private const string HoCastShadowsProperty = "_UseHoCastShadows";
        private const string TensionProperty = "_HoTesionEnabled";
        private const string TensionMapsProperty = "_HoTesionMaps";
        private const string SssProfileProperty = "_HoSSSProfileId";
        private const string LanguagePreference = "HoShader.GUI.Language.English";
        private const string StatePrefix = "HoShader.SkinURP.";

        private static readonly Color SectionAccent = new Color(0.24f, 0.54f, 0.88f);
        private static readonly string[] OcclusionSourcesChinese = { "AO 贴图 R", "主色贴图 A" };
        private static readonly string[] OcclusionSourcesEnglish = { "AO Map R", "Base Map Alpha" };
        private static readonly string[] CullModesChinese = { "关闭", "正面", "背面" };
        private static readonly string[] CullModesEnglish = { "Off", "Front", "Back" };

        private GUIStyle inspectorTitleStyle;
        private GUIStyle sectionTitleStyle;
        private bool isEnglish;

        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            isEnglish = EditorPrefs.GetBool(LanguagePreference, false);
            DrawInspectorHeader(editor);
            EditorGUI.BeginChangeCheck();
            DrawSurface(editor, properties);
            DrawLighting(editor, properties);
            DrawFace(editor, properties);
            DrawHo(editor, properties);
            DrawRendering(editor, properties);

            if (EditorGUI.EndChangeCheck())
            {
                foreach (Material material in editor.targets)
                    SyncMaterial(material);
            }
        }

        public override void ValidateMaterial(Material material) => SyncMaterial(material);

        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            SyncMaterial(material);
        }

        /// <summary>Refreshes derived shader flags after editor scripts change Skin material properties.</summary>
        public static void SyncMaterial(Material material)
        {
            if (material == null)
                return;

            if (material.HasProperty(UseRampProperty) && material.HasProperty(RampProperty))
            {
                float useRamp = HasTexture(material, RampProperty) ? 1f : 0f;
                if (material.GetFloat(UseRampProperty) != useRamp)
                    material.SetFloat(UseRampProperty, useRamp);
            }

            if (material.HasProperty(UseFaceProperty))
                SetLocalKeyword(material, "_SKIN_FACE_SDF", Enabled(material, UseFaceProperty) && HasTexture(material, FaceMapProperty));

            if (material.HasProperty(HoCastShadowsProperty))
                SetLocalKeyword(material, "_SKIN_HO_CAST_SHADOWS", Enabled(material, HoCastShadowsProperty));

            if (material.HasProperty(TensionProperty))
                SetLocalKeyword(material, "_HO_GD_TENSION", Enabled(material, TensionProperty));

            if (material.HasProperty(TensionMapsProperty))
            {
                var maps = new Vector4(
                    HasTexture(material, "_HoTesionStretchBaseColor") ? 1f : 0f,
                    HasTexture(material, "_HoTesionCompressionBaseColor") ? 1f : 0f,
                    HasTexture(material, "_HoTesionStretchNormal") ? 1f : 0f,
                    HasTexture(material, "_HoTesionCompressionNormal") ? 1f : 0f);
                if (material.GetVector(TensionMapsProperty) != maps)
                    material.SetVector(TensionMapsProperty, maps);
            }
        }

        private void DrawSurface(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (!DrawSectionHeader("surface", true, "主色", "Main Color"))
                    return;

                MaterialProperty baseMap = FindProperty("_BaseMap", properties);
                DrawTextureRow(editor, Label("主色贴图", "Base Map"), baseMap,
                    FindProperty("_BaseColor", properties), showTransform: true);
                editor.TexturePropertySingleLine(Label("法线贴图", "Normal Map"), FindProperty("_BumpMap", properties),
                    FindProperty("_BumpScale", properties));

                MaterialProperty source = FindProperty("_OcclusionSource", properties);
                DrawPopup(editor, source, Text("AO 来源", "AO Source"),
                    isEnglish ? OcclusionSourcesEnglish : OcclusionSourcesChinese);
                if (source.hasMixedValue || source.floatValue < 0.5f)
                {
                    MaterialProperty occlusion = FindProperty("_OcclusionMap", properties);
                    editor.TexturePropertySingleLine(Label("AO 贴图", "AO Map", "线性 R 通道，白色为无遮蔽。",
                        "Linear visibility in R. White is unoccluded."), occlusion);
                    if (HasSrgbTexture(occlusion))
                        EditorGUILayout.HelpBox(Text("AO 贴图是线性数据，请在纹理导入设置中关闭 sRGB。",
                            "AO Map uses linear data. Disable sRGB on the texture."), MessageType.Warning);
                }
                DrawProperty(editor, properties, "_OcclusionStrength", "AO 强度", "AO Strength");
            }
        }

        private void DrawLighting(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (!DrawSectionHeader("lighting", true, "灯光与阴影", "Lighting & Shadows"))
                    return;

                MaterialProperty ramp = FindProperty(RampProperty, properties);
                editor.TexturePropertySingleLine(Label("阴影渐变", "Shadow Ramp",
                    "线性 RGBA。RGB 决定过渡染色，A 控制直射光权重。空槽使用内置解析曲线。",
                    "Linear RGBA. RGB colors the transition and A controls direct light. An empty slot uses the analytic curve."), ramp);
                using (new EditorGUILayout.HorizontalScope())
                {
                    DrawRampButton(editor, ramp, Text("中性", "Neutral"), "ShadowNeutral.png", EditorStyles.miniButtonLeft);
                    DrawRampButton(editor, ramp, Text("暖色", "Warm"), "ShadowWarm.png", EditorStyles.miniButtonRight);
                }

                if (HasSrgbTexture(ramp))
                    EditorGUILayout.HelpBox(Text("阴影渐变是线性 RGBA 数据，请关闭 sRGB 并保留源 Alpha。",
                        "Shadow Ramp uses linear RGBA data. Disable sRGB and retain input alpha."), MessageType.Warning);

                DrawProperty(editor, properties, "_ShadowTint", "阴影色", "Shadow Tint");
                DrawProperty(editor, properties, "_ReceiveShadows", "接收阴影", "Receive Shadows");
                DrawProperty(editor, properties, "_MainLightStrength", "主光强度", "Main Light Strength");
                DrawProperty(editor, properties, "_IndirectStrength", "间接照明", "Indirect Lighting");
                EditorGUILayout.Space(3f);
                DrawProperty(editor, properties, "_Smoothness", "光滑度", "Smoothness");
                DrawProperty(editor, properties, "_SpecularStrength", "高光强度", "Specular Strength");
            }
        }

        private void DrawFace(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (!DrawSectionHeader("face", true, "脸部 SDF", "Face SDF"))
                    return;

                MaterialProperty useFace = FindProperty(UseFaceProperty, properties);
                editor.ShaderProperty(useFace, Label("启用脸部 SDF", "Enable Face SDF"));
                if (!IsOnOrMixed(useFace))
                    return;

                MaterialProperty faceMap = FindProperty(FaceMapProperty, properties);
                editor.TexturePropertySingleLine(Label("脸部 SDF 贴图", "Face SDF Map",
                    "线性 RGBA。R、G 提供漫反射等级，B 编码漫反射法线方向。",
                    "Linear RGBA. R and G provide the diffuse grade. B encodes the diffuse normal direction."), faceMap);
                DrawProperty(editor, properties, "_FaceGeometryBlend", "几何明暗混合", "Blend With Geometry");

                if (HasSrgbTexture(faceMap))
                    EditorGUILayout.HelpBox(Text("脸部 SDF 是线性 RGBA 数据，请在纹理导入设置中关闭 sRGB。",
                        "Face SDF uses linear RGBA data. Disable sRGB on the texture."), MessageType.Warning);
                if (HasEnabledFaceWithoutMap(faceMap))
                    EditorGUILayout.HelpBox(Text("指定 SDF 贴图后使用脸部明暗。当前使用几何明暗。",
                        "Face SDF uses geometry lighting until an SDF texture is assigned."), MessageType.Info);
            }
        }

        private void DrawHo(MaterialEditor editor, MaterialProperty[] properties)
        {
            MaterialProperty tension = FindProperty(TensionProperty, properties, false);
            MaterialProperty profile = FindProperty(SssProfileProperty, properties, false);
            MaterialProperty semanticWeight = FindProperty("_HoSemanticWeight", properties, false);
            MaterialProperty castShadows = FindProperty(HoCastShadowsProperty, properties, false);
            if (tension == null && profile == null && semanticWeight == null && castShadows == null)
                return;

            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (!DrawSectionHeader("ho", false, "Ho 集成", "Ho Integration"))
                    return;

                if (castShadows != null)
                    editor.ShaderProperty(castShadows, Label("接收 Ho 阴影", "Ho Cast Shadows"));

                if (tension != null)
                {
                    EditorGUILayout.LabelField(Text("几何张力", "GeometryData Tension"), EditorStyles.boldLabel);
                    editor.ShaderProperty(tension, Label("启用 Ho 张力", "Enable Ho Tension"));
                    if (IsOnOrMixed(tension))
                    {
                        DrawProperty(editor, properties, "_HoTesionStrength", "张力强度", "Tension Strength");
                        DrawTensionTarget(editor, properties, Text("拉伸", "Stretch"), "_HoTesionStretch");
                        DrawTensionTarget(editor, properties, Text("挤压", "Compression"), "_HoTesionCompression");
                    }
                }

                if (profile != null)
                {
                    EditorGUILayout.Space();
                    EditorGUILayout.LabelField(Text("次表面散射", "Subsurface Scattering"), EditorStyles.boldLabel);
                    editor.ShaderProperty(profile, Label("SSS 配置 ID", "SSS Profile ID"));
                    DrawProperty(editor, properties, "_HoSurfaceThickness", "SSS 薄度权重", "SSS Thinness Weight");
                    MaterialProperty map = FindProperty("_SSSThicknessMap", properties, false);
                    if (map != null)
                    {
                        MaterialProperty scale = FindProperty("_HoSSSThicknessScale", properties, false);
                        editor.TexturePropertySingleLine(Label("薄度贴图", "Thickness Map", "Ho SSS 使用线性 R 通道的薄度权重。",
                            "Ho SSS uses a linear thinness weight in R."), map, scale);
                        if (HasSrgbTexture(map))
                            EditorGUILayout.HelpBox(Text("薄度贴图是线性数据，请在纹理导入设置中关闭 sRGB。",
                                "Thickness Map uses linear data. Disable sRGB on the texture."), MessageType.Warning);
                    }
                }

                if (semanticWeight != null)
                {
                    EditorGUILayout.Space();
                    EditorGUILayout.LabelField(Text("表面语义", "Surface Semantics"), EditorStyles.boldLabel);
                    editor.ShaderProperty(semanticWeight, Label("语义权重", "Semantic Weight"));
                    MaterialProperty mask = FindProperty("_HoSemanticMask", properties, false);
                    if (mask != null)
                        editor.TexturePropertySingleLine(Label("语义遮罩 (R)", "Semantic Mask (R)"), mask);
                    DrawProperty(editor, properties, "_HoSurfaceMaterialClassId", "材质分类 ID", "Material Class ID");
                }
            }
        }

        private void DrawTensionTarget(MaterialEditor editor, MaterialProperty[] properties, string label, string prefix)
        {
            EditorGUILayout.Space(3f);
            EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
            MaterialProperty colorMap = FindProperty(prefix + "BaseColor", properties, false);
            MaterialProperty normalMap = FindProperty(prefix + "Normal", properties, false);
            if (colorMap != null)
                DrawTextureRow(editor, Label("目标主色", "Target Base Color"), colorMap,
                    FindProperty(prefix + "Color", properties, false),
                    showTransform: HasTexture(colorMap) || (normalMap != null && HasTexture(normalMap)));
            if (normalMap != null)
                editor.TexturePropertySingleLine(Label("目标法线", "Target Normal Map"), normalMap,
                    FindProperty(prefix + "NormalScale", properties, false));
            DrawProperty(editor, properties, prefix + "Range", "响应范围", "Response Range");
            DrawProperty(editor, properties, prefix + "Strength", "混合强度", "Weight");
        }

        private void DrawRendering(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (!DrawSectionHeader("rendering", false, "高级渲染", "Advanced Rendering"))
                    return;

                DrawPopup(editor, FindProperty("_Cull", properties), Text("剔除模式", "Cull Mode"),
                    isEnglish ? CullModesEnglish : CullModesChinese);
                editor.EnableInstancingField();
            }
        }

        private string Text(string chinese, string english) => isEnglish ? english : chinese;

        private GUIContent Label(string chinese, string english, string chineseTooltip = "", string englishTooltip = "") =>
            new GUIContent(Text(chinese, english), Text(chineseTooltip, englishTooltip));

        private void DrawProperty(MaterialEditor editor, MaterialProperty[] properties, string name, string chinese, string english)
        {
            MaterialProperty property = FindProperty(name, properties, false);
            if (property != null)
                editor.ShaderProperty(property, Label(chinese, english));
        }

        private static void DrawPopup(MaterialEditor editor, MaterialProperty property, string label, string[] options)
        {
            bool previousMixed = EditorGUI.showMixedValue;
            EditorGUI.showMixedValue = property.hasMixedValue;
            EditorGUI.BeginChangeCheck();
            int index = EditorGUILayout.Popup(label, Mathf.RoundToInt(property.floatValue), options);
            bool changed = EditorGUI.EndChangeCheck();
            EditorGUI.showMixedValue = previousMixed;
            if (changed)
            {
                editor.RegisterPropertyChangeUndo(label);
                property.floatValue = index;
            }
        }

        private void DrawTextureRow(MaterialEditor editor, GUIContent label, MaterialProperty texture,
            MaterialProperty extra, bool showTransform)
        {
            if (!showTransform)
            {
                editor.TexturePropertySingleLine(label, texture, extra);
                return;
            }

            string state = StatePrefix + "Texture." + texture.name;
            bool open = SessionState.GetBool(state, false);
            using (new EditorGUILayout.HorizontalScope())
            {
                editor.TexturePropertySingleLine(label, texture, extra);
                var toggleLabel = new GUIContent("T", open
                    ? Text("隐藏平铺与偏移", "Hide Tiling & Offset")
                    : Text("显示平铺与偏移", "Show Tiling & Offset"));
                bool previousChanged = GUI.changed;
                bool next = GUILayout.Toggle(open, toggleLabel, EditorStyles.miniButton,
                    GUILayout.Width(24f), GUILayout.Height(EditorGUIUtility.singleLineHeight));
                GUI.changed = previousChanged;
                if (next != open)
                {
                    open = next;
                    SessionState.SetBool(state, open);
                }
            }
            if (open)
                editor.TextureScaleOffsetProperty(texture);
        }

        private void DrawRampButton(MaterialEditor editor, MaterialProperty ramp, string label, string fileName, GUIStyle style)
        {
            if (!GUILayout.Button(label, style))
                return;

            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(RampAssetFolder + fileName);
            if (texture == null)
                return;

            editor.RegisterPropertyChangeUndo(Text("应用" + label + "阴影渐变", "Apply " + label + " Shadow Ramp"));
            ramp.textureValue = texture;
            foreach (Material material in editor.targets)
                SyncMaterial(material);
        }

        private static bool HasTexture(Material material, string property) =>
            material.HasProperty(property) && material.GetTexture(property) != null;

        private static bool HasTexture(MaterialProperty property) => property.hasMixedValue || property.textureValue != null;

        private static bool Enabled(Material material, string property) => material.GetFloat(property) > 0.5f;

        private static bool IsOnOrMixed(MaterialProperty property) => property.hasMixedValue || property.floatValue > 0.5f;

        private static bool HasEnabledFaceWithoutMap(MaterialProperty property)
        {
            foreach (Material material in property.targets)
            {
                if (Enabled(material, UseFaceProperty) && !HasTexture(material, FaceMapProperty))
                    return true;
            }
            return false;
        }

        private static bool HasSrgbTexture(MaterialProperty property)
        {
            foreach (Material material in property.targets)
            {
                Texture texture = material.GetTexture(property.name);
                if (texture == null)
                    continue;

                string path = AssetDatabase.GetAssetPath(texture);
                if (!string.IsNullOrEmpty(path) && AssetImporter.GetAtPath(path) is TextureImporter importer && importer.sRGBTexture)
                    return true;
            }
            return false;
        }

        private static void SetLocalKeyword(Material material, string name, bool enabled)
        {
            LocalKeyword keyword = material.shader.keywordSpace.FindKeyword(name);
            if (keyword.isValid && material.IsKeywordEnabled(keyword) != enabled)
                material.SetKeyword(keyword, enabled);
        }

        private void DrawInspectorHeader(MaterialEditor editor)
        {
            EditorGUILayout.Space(2f);
            Rect rect = GUILayoutUtility.GetRect(0f, 32f, GUILayout.ExpandWidth(true));
            DrawHeaderBackground(rect, EditorGUIUtility.isProSkin
                ? new Color(0.12f, 0.14f, 0.17f) : new Color(0.86f, 0.88f, 0.90f));

            Rect englishButton = new Rect(rect.xMax - 35f, rect.y + 4f, 28f, 24f);
            Rect chineseButton = new Rect(englishButton.x - 30f, englishButton.y, 28f, englishButton.height);
            Rect title = new Rect(rect.x + 13f, rect.y, Mathf.Max(0f, chineseButton.x - rect.x - 18f), rect.height);
            inspectorTitleStyle ??= new GUIStyle(EditorStyles.boldLabel)
            {
                alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, fontSize = 13
            };
            GUI.Label(title, Text("皮肤 · URP", "Skin · URP"), inspectorTitleStyle);

            bool previousChanged = GUI.changed;
            bool chinese = GUI.Toggle(chineseButton, !isEnglish, "中", EditorStyles.toolbarButton);
            bool english = GUI.Toggle(englishButton, isEnglish, "EN", EditorStyles.toolbarButton);
            GUI.changed = previousChanged;
            bool nextEnglish = isEnglish ? !chinese : english;
            if (nextEnglish != isEnglish)
            {
                isEnglish = nextEnglish;
                EditorPrefs.SetBool(LanguagePreference, isEnglish);
                editor.Repaint();
            }
        }

        private bool DrawSectionHeader(string id, bool defaultOpen, string chinese, string english)
        {
            Rect rect = GUILayoutUtility.GetRect(0f, 28f, GUILayout.ExpandWidth(true));
            DrawHeaderBackground(rect, EditorGUIUtility.isProSkin
                ? new Color(0.17f, 0.18f, 0.20f) : new Color(0.82f, 0.83f, 0.85f));
            sectionTitleStyle ??= new GUIStyle(EditorStyles.foldout)
            {
                alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, fontStyle = FontStyle.Bold
            };

            string state = StatePrefix + "Section." + id;
            bool open = SessionState.GetBool(state, defaultOpen);
            Rect toggle = new Rect(rect.x + 12f, rect.y, Mathf.Max(0f, rect.width - 18f), rect.height);
            bool previousChanged = GUI.changed;
            bool next = EditorGUI.Foldout(toggle, open, Text(chinese, english), true, sectionTitleStyle);
            GUI.changed = previousChanged;
            if (next != open)
                SessionState.SetBool(state, next);
            if (next)
                EditorGUILayout.Space(5f);
            return next;
        }

        private static void DrawHeaderBackground(Rect rect, Color background)
        {
            EditorGUI.DrawRect(rect, background);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 4f, rect.height), SectionAccent);
        }
    }
}
