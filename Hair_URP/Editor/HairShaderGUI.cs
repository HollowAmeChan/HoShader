using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.HairURP.Editor
{
    public sealed class HairShaderGUI : ShaderGUI
    {
        public enum SurfaceMode { Opaque, Cutout, Transparent }

        private const string SurfaceModeProperty = "_SurfaceMode";
        private const string LegacyAlphaClipProperty = "_AlphaClip";
        private const string AlphaClipKeyword = "_ALPHATEST_ON";
        private const string TransparentKeyword = "_SURFACE_TYPE_TRANSPARENT";
        private const string TransparentShadowsProperty = "_TransparentShadows";
        private const string TransparentHoCoverageProperty = "_TransparentHoCoverage";
        private const string UseHoOitProperty = "_UseHoOIT";
        private const string AoSourceProperty = "_AOInput";
        private const string AoDarkStrengthProperty = "_AODarkStrength";
        private const string RenderTypeTag = "RenderType";
        private const string OpaqueTag = "Opaque";
        private const string CutoutTag = "TransparentCutout";
        private const string TransparentTag = "Transparent";
        private const string RampAssetFolder = "Packages/com.hoshader.hair-urp/Runtime/Textures/";

        private const string SectionStatePrefix = "HoShader.HairURP.GUI.";
        private const string TextureStatePrefix = "HoShader.HairURP.GUI.Texture.";

        private static readonly Color SurfaceAccent = new Color(0.24f, 0.54f, 0.88f);
        private static readonly Color LightingAccent = new Color(0.86f, 0.54f, 0.20f);
        private static readonly Color RenderingAccent = new Color(0.55f, 0.58f, 0.62f);
        private static readonly string[] Languages = { "中", "EN" };
        private static readonly GUIContent[] StrandAxes = { new GUIContent("U"), new GUIContent("V") };

        private bool _english;
        private string _sectionStatePrefix;
        private GUIStyle _titleStyle;
        private GUIStyle _panelStyle;
        private GUIContent _textureTransformToggle;

        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            bool previousWideMode = EditorGUIUtility.wideMode;
            int previousIndentLevel = EditorGUI.indentLevel;
            EditorGUIUtility.wideMode = true;
            EditorGUI.indentLevel = 0;
            _english = HairShaderLanguage.IsEnglish;
            _sectionStatePrefix = SectionStatePrefix + ((Material)editor.target).shader.name + ".";
            try
            {
                MaterialProperty surface = FindProperty(SurfaceModeProperty, properties);
                DrawInspectorHeader(editor);
                DrawMainColor(editor, properties, surface);
                DrawPbrPanel(editor, properties);
                DrawAoPanel(editor, properties);
                DrawLightingPanel(editor, properties);
                DrawEnvironmentPanel(editor, properties);
                DrawShadowPanel(editor, properties);
                DrawHighlightPanel(editor, properties);
                DrawMatCapPanel(editor, properties);
                DrawRimPanel(editor, properties);
                DrawOutlinePanel(editor, properties, surface);
                DrawHoPanel(editor, properties);
                DrawRenderingPanel(editor, properties, surface);
            }
            finally
            {
                EditorGUIUtility.wideMode = previousWideMode;
                EditorGUI.indentLevel = previousIndentLevel;
            }
        }

        private string Text(string chinese, string english) => _english ? english : chinese;
        private GUIContent Label(MaterialProperty property) => HairShaderLanguage.Property(property, _english);

        private void DrawInspectorHeader(MaterialEditor editor)
        {
            _titleStyle ??= new GUIStyle(EditorStyles.boldLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                fontSize = 13
            };

            EditorGUILayout.Space(2f);
            Rect header = GUILayoutUtility.GetRect(0f, 32f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(header, EditorGUIUtility.isProSkin
                ? new Color(0.12f, 0.14f, 0.17f) : new Color(0.86f, 0.88f, 0.90f));
            EditorGUI.DrawRect(new Rect(header.x, header.y, 4f, header.height), SurfaceAccent);

            var languageRect = new Rect(header.xMax - 65f, header.y + 4f, 58f, header.height - 8f);
            var titleRect = new Rect(header.x + 13f, header.y, Mathf.Max(0f, languageRect.x - header.x - 18f), header.height);
            GUI.Label(titleRect, Text("头发材质", "Hair URP"), _titleStyle);

            bool previousChanged = GUI.changed;
            int language = GUI.Toolbar(languageRect, _english ? 1 : 0, Languages, EditorStyles.toolbarButton);
            GUI.changed = previousChanged;
            if ((language == 1) != _english)
            {
                _english = language == 1;
                HairShaderLanguage.SetEnglish(_english);
                editor.Repaint();
            }
        }

        private bool DrawPanelHeader(string id, string title, Color accent, bool defaultOpen = false)
        {
            _panelStyle ??= new GUIStyle(EditorStyles.foldout)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                fontStyle = FontStyle.Bold
            };

            Rect header = GUILayoutUtility.GetRect(0f, 28f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(header, EditorGUIUtility.isProSkin
                ? new Color(0.17f, 0.18f, 0.20f) : new Color(0.82f, 0.83f, 0.85f));
            EditorGUI.DrawRect(new Rect(header.x, header.y, 4f, header.height), accent);
            header.xMin += 12f;
            string stateKey = _sectionStatePrefix + id;
            bool open = SessionState.GetBool(stateKey, defaultOpen);
            bool previousChanged = GUI.changed;
            bool next = EditorGUI.Foldout(header, open, title, true, _panelStyle);
            GUI.changed = previousChanged;
            if (next != open)
                SessionState.SetBool(stateKey, next);
            if (next)
                GUILayout.Space(5f);
            return next;
        }

        private void DrawMainColor(MaterialEditor editor, MaterialProperty[] properties, MaterialProperty surface)
        {
            EditorGUILayout.Space(4f);
            using var panel = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            if (!DrawPanelHeader("surface", Text("主色与表面", "Surface"), SurfaceAccent, defaultOpen: true))
                return;

            DrawSurfaceMode(editor, surface);
            DrawTextureInput(editor, FindProperty("_BaseMap", properties));
            DrawBaseColor(editor, FindProperty("_BaseColor", properties));
            bool transparent = AnySelected(surface, IsTransparent);
            if (transparent || AnySelected(surface, material => MaterialSurfaceMode(material) == SurfaceMode.Cutout))
                DrawAlphaOptions(editor, properties, surface, transparent);
        }

        private void DrawPbrPanel(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using var panel = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            if (!DrawPanelHeader("surfaceInputs", "PBR", SurfaceAccent, defaultOpen: true))
                return;

            DrawTextureInput(editor, FindProperty("_BumpMap", properties), FindProperty("_BumpScale", properties));

            EditorGUILayout.Space();
            MaterialProperty inputMode = FindProperty("_HairInputMode", properties);
            DrawEnum(editor, inputMode, HairShaderLanguage.PbrOptions(_english));
            if (inputMode.hasMixedValue || inputMode.floatValue > 0.5f)
                DrawTextureInput(editor, FindProperty("_HairPackedMap", properties));
            if (inputMode.hasMixedValue || inputMode.floatValue <= 0.5f)
            {
                DrawTextureInput(editor, FindProperty("_HairFlowMap", properties));
                DrawTextureInput(editor, FindProperty("_HairShiftMap", properties));
                DrawTextureInput(editor, FindProperty("_HairSecondaryMask", properties));
            }

            DrawEnum(editor, FindProperty("_StrandAxis", properties), StrandAxes);
            DrawProperty(editor, properties, "_HairFlowStrength");
            DrawProperty(editor, properties, "_HairShiftStrength");
        }

        private void DrawAoPanel(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using var panel = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            if (!DrawPanelHeader("ao", "AO", SurfaceAccent, defaultOpen: true))
                return;

            MaterialProperty source = FindProperty(AoSourceProperty, properties);
            DrawEnum(editor, source, HairShaderLanguage.AoOptions(_english));
            using var aoDisabled = new EditorGUI.DisabledScope(!AnySelected(source, HasAoSource));
            DrawProperty(editor, properties, AoDarkStrengthProperty);
            using (new EditorGUI.DisabledScope(!AnySelected(source, UsesBakedAo)))
                DrawTextureInput(editor, FindProperty("_AOMap", properties));
            using (new EditorGUI.DisabledScope(!AnySelected(source, HasAoDarkening)))
                DrawProperty(editor, properties, "_AODarkColor");
        }

        private void DrawLightingPanel(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using var panel = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            if (!DrawPanelHeader("lighting", Text("照明设置", "Lighting"), LightingAccent, defaultOpen: true))
                return;

            DrawProperty(editor, properties, "_MainLightStrength");
            DrawProperty(editor, properties, "_AdditionalLightStrength");
            DrawProperty(editor, properties, "_ReceiveShadowStrength");
        }

        private void DrawEnvironmentPanel(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using var panel = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            if (DrawPanelHeader("environment", Text("环境照明", "Environment Lighting"), LightingAccent, defaultOpen: true))
                DrawProperty(editor, properties, "_EnvironmentStrength");
        }

        private void DrawShadowPanel(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using var panel = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            if (!DrawPanelHeader("shadow", Text("阴影响应", "Shadow Response"), LightingAccent))
                return;

            MaterialProperty ramp = FindProperty("_ShadowRamp", properties);
            DrawTextureInput(editor, ramp);
            using (new EditorGUILayout.HorizontalScope())
            {
                ApplyRampPresetButton(editor, ramp, Text("柔和", "Soft"), "ShadowSoft.png", EditorStyles.miniButtonLeft);
                ApplyRampPresetButton(editor, ramp, Text("硬边", "Hard"), "ShadowHard.png", EditorStyles.miniButtonMid);
                ApplyRampPresetButton(editor, ramp, Text("冷阴影", "Cool"), "ShadowCool.png", EditorStyles.miniButtonRight);
            }
            DrawProperty(editor, properties, "_ShadowFloor");
        }

        private void DrawHighlightPanel(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using var panel = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            if (!DrawPanelHeader("specular", Text("头发高光", "Hair Highlights"), LightingAccent))
                return;

            bool primaryActive = DrawHighlightLobe(editor, properties, Text("主瓣高光", "Primary Highlight"), "_PrimaryHighlight");
            bool secondaryActive = DrawHighlightLobe(editor, properties, Text("次瓣高光", "Secondary Highlight"), "_SecondaryHighlight");
            using (new EditorGUI.DisabledScope(!primaryActive && !secondaryActive))
                DrawProperty(editor, properties, "_SpecularNormalStrength");
        }

        private void DrawMatCapPanel(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using var panel = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            if (!DrawPanelHeader("matcap", "MatCap", LightingAccent))
                return;

            MaterialProperty strength = FindProperty("_MatCapStrength", properties);
            DrawProperty(editor, strength);
            using var disabled = new EditorGUI.DisabledScope(!IsPositive(strength));
            DrawTextureInput(editor, FindProperty("_MatCapMap", properties), FindProperty("_MatCapColor", properties));
            DrawEnum(editor, FindProperty("_MatCapBlend", properties), HairShaderLanguage.MatCapOptions(_english));
        }

        private void DrawRimPanel(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using var panel = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            if (!DrawPanelHeader("rim", Text("边缘光", "Rim"), LightingAccent))
                return;

            MaterialProperty strength = FindProperty("_RimStrength", properties);
            DrawProperty(editor, strength);
            using var disabled = new EditorGUI.DisabledScope(!IsPositive(strength));
            DrawProperty(editor, properties, "_RimColor");
            DrawProperty(editor, properties, "_RimWidth");
            DrawProperty(editor, properties, "_RimSoftness");
            DrawProperty(editor, properties, "_RimDirectionStrength");
        }

        private void DrawOutlinePanel(MaterialEditor editor, MaterialProperty[] properties, MaterialProperty surface)
        {
            EditorGUILayout.Space(4f);
            using var panel = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            if (!DrawPanelHeader("outline", Text("描边", "Outline"), RenderingAccent))
                return;

            DrawEnum(editor, FindProperty("_OutlineWidthMode", properties), HairShaderLanguage.OutlineSpaceOptions(_english));
            DrawProperty(editor, properties, "_OutlineWidth");
            using var widthDisabled = new EditorGUI.DisabledScope(!AnySelected(surface, HasOutline));
            DrawProperty(editor, properties, "_OutlineColor");
            DrawTextureInput(editor, FindProperty("_OutlineColorMap", properties));
            if (AnySelected(surface, material => MaterialSurfaceMode(material) != SurfaceMode.Opaque))
                DrawTextureInput(editor, FindProperty("_OutlineCoverageMap", properties));
            if (AnySelected(surface, material => IsTransparent(material) || MaterialSurfaceMode(material) == SurfaceMode.Cutout && material.GetTexture("_OutlineCoverageMap") != null))
                DrawProperty(editor, properties, "_OutlineCutoff");
            DrawProperty(editor, properties, "_OutlineBaseColorWeight");
            DrawProperty(editor, properties, "_OutlineUseSmoothNormals");
            MaterialProperty widthMode = FindProperty("_OutlineWidthMode", properties);
            DrawSyncedOutlineCorrection(editor, properties);
            DrawProperty(editor, properties, "_OutlineDeleteMesh");
            if (widthMode.hasMixedValue || widthMode.floatValue > .5f)
            {
                DrawProperty(editor, properties, "_OutlineFixWidth");
                DrawTextureInput(editor, FindProperty("_OutlineWidthMask", properties));
                DrawProperty(editor, properties, "_OutlineZBias");
                DrawTextureInput(editor, FindProperty("_OutlineZBiasMask", properties));
            }
            if (widthMode.hasMixedValue || widthMode.floatValue < .5f)
            {
                DrawProperty(editor, properties, "_OutlineDepthBias");
                DrawProperty(editor, properties, "_OutlineMaskStrength");
                using (new EditorGUI.DisabledScope(!AnySelected(surface,
                    material => HasOutline(material) && material.GetFloat("_OutlineMaskStrength") > 0f)))
                    DrawTextureInput(editor, FindProperty("_OutlineMask", properties));
            }
        }

        private void DrawSyncedOutlineCorrection(MaterialEditor editor, MaterialProperty[] properties)
        {
            DrawEnum(editor, FindProperty("_OutlineVertexR2Width", properties), HairShaderLanguage.OutlineCorrectionOptions(_english));
        }

        private void DrawStencil(MaterialEditor editor, MaterialProperty[] properties, string prefix, string title)
        {
            if (!DrawOptionalHeader(prefix, title)) return;
            foreach (string suffix in new[] { "Ref", "ReadMask", "WriteMask", "Comp", "Pass", "Fail", "ZFail" })
                DrawProperty(editor, properties, prefix + suffix);
        }

        private void DrawHoPanel(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using var panel = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            if (!DrawPanelHeader("hoIntegration", Text("Ho 集成", "Ho Integration"), RenderingAccent))
                return;

            MaterialProperty weight = FindProperty("_HoSemanticWeight", properties);
            DrawProperty(editor, weight);
            using (new EditorGUI.DisabledScope(!IsPositive(weight)))
                DrawTextureInput(editor, FindProperty("_HoSemanticMask", properties));
            DrawProperty(editor, properties, "_HoRimStrength");
        }

        private void DrawRenderingPanel(MaterialEditor editor, MaterialProperty[] properties, MaterialProperty surface)
        {
            EditorGUILayout.Space(4f);
            using var panel = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            if (!DrawPanelHeader("rendering", Text("高级渲染", "Rendering"), RenderingAccent))
                return;

            DrawEnum(editor, FindProperty("_Cull", properties), HairShaderLanguage.CullOptions(_english));
            if (AnySelected(surface, IsTransparent))
                DrawSyncedProperty(editor, FindProperty(UseHoOitProperty, properties));

            DrawStencil(editor, properties, "_Stencil", Text("表面模板", "Surface Stencil"));
            DrawStencil(editor, properties, "_OutlineStencil", Text("描边模板", "Outline Stencil"));
            editor.EnableInstancingField();
            EditorGUI.BeginChangeCheck();
            editor.RenderQueueField();
            if (EditorGUI.EndChangeCheck())
            {
                foreach (Material material in editor.targets)
                    SyncSurfaceMode(material);
            }
        }

        private void DrawAlphaOptions(MaterialEditor editor, MaterialProperty[] properties, MaterialProperty surface, bool transparent)
        {
            if (transparent)
            {
                DrawProperty(editor, properties, "_Opacity");
                DrawSyncedProperty(editor, FindProperty(TransparentShadowsProperty, properties));
                DrawProperty(editor, properties, TransparentHoCoverageProperty);
            }

            using (new EditorGUI.DisabledScope(!AnySelected(surface, UsesAlphaCutoff)))
                DrawProperty(editor, properties, "_Cutoff");

            if (!DrawOptionalHeader("cardLine", Text("发片内线", "Card Line")))
                return;

            MaterialProperty strength = FindProperty("_CardLineStrength", properties);
            DrawProperty(editor, strength);
            using var disabled = new EditorGUI.DisabledScope(!AnySelected(surface, material =>
                MaterialSurfaceMode(material) != SurfaceMode.Opaque && material.GetFloat("_CardLineStrength") > 0f));
            DrawTextureInput(editor, FindProperty("_CardLineMap", properties));
            DrawProperty(editor, properties, "_CardLineColor");
        }

        private bool DrawOptionalHeader(string id, string label)
        {
            EditorGUILayout.Space(3f);
            string stateKey = _sectionStatePrefix + id;
            bool open = SessionState.GetBool(stateKey, false);
            bool previousChanged = GUI.changed;
            bool next = EditorGUILayout.Foldout(open, label, true);
            GUI.changed = previousChanged;
            if (next != open)
                SessionState.SetBool(stateKey, next);
            return next;
        }

        private void DrawTextureInput(MaterialEditor editor, MaterialProperty map, MaterialProperty extra = null)
        {
            bool canScale = (map.propertyFlags & ShaderPropertyFlags.NoScaleOffset) == 0;
            string stateKey = TextureStatePrefix + map.name;
            bool open = canScale && SessionState.GetBool(stateKey, false);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (extra == null)
                    editor.TexturePropertySingleLine(Label(map), map);
                else
                    editor.TexturePropertySingleLine(Label(map), map, extra);

                if (canScale)
                {
                    _textureTransformToggle ??= CreateTextureTransformToggle();
                    _textureTransformToggle.tooltip = open ? Text("隐藏平铺与偏移", "Hide Tiling & Offset")
                        : Text("显示平铺与偏移", "Show Tiling & Offset");

                    // Tiling and offset can still be inspected when the material fields are disabled.
                    bool previousEnabled = GUI.enabled;
                    bool previousChanged = GUI.changed;
                    bool next;
                    try
                    {
                        GUI.enabled = true;
                        next = GUILayout.Toggle(open, _textureTransformToggle, EditorStyles.miniButton,
                            GUILayout.Width(22f), GUILayout.Height(18f));
                    }
                    finally
                    {
                        GUI.enabled = previousEnabled;
                        GUI.changed = previousChanged;
                    }
                    if (next != open)
                    {
                        open = next;
                        SessionState.SetBool(stateKey, open);
                    }
                }
            }

            if (open)
            {
                using var box = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
                editor.TextureScaleOffsetProperty(map);
            }
        }

        private static GUIContent CreateTextureTransformToggle()
        {
            Texture icon = EditorGUIUtility.IconContent("RectTool").image;
            return icon != null ? new GUIContent(icon) : new GUIContent("T");
        }

        private bool DrawHighlightLobe(MaterialEditor editor, MaterialProperty[] properties, string heading, string prefix)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(heading, EditorStyles.boldLabel);
            using var indent = new EditorGUI.IndentLevelScope();
            MaterialProperty strength = FindProperty(prefix + "Strength", properties);
            DrawProperty(editor, strength);
            bool active = IsPositive(strength);
            using var disabled = new EditorGUI.DisabledScope(!active);
            DrawProperty(editor, properties, prefix + "Color");
            DrawProperty(editor, properties, prefix + "Width");
            DrawProperty(editor, properties, prefix + "Shift");
            return active;
        }

        private void ApplyRampPresetButton(MaterialEditor editor, MaterialProperty ramp, string label, string fileName, GUIStyle style)
        {
            if (!GUILayout.Button(label, style))
                return;

            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(RampAssetFolder + fileName);
            if (texture == null)
                return;

            editor.RegisterPropertyChangeUndo(Label(ramp).text);
            ramp.textureValue = texture;
        }

        private void DrawProperty(MaterialEditor editor, MaterialProperty[] properties, string name) =>
            DrawProperty(editor, FindProperty(name, properties));

        private void DrawProperty(MaterialEditor editor, MaterialProperty property) =>
            editor.ShaderProperty(property, Label(property));

        private static bool IsPositive(MaterialProperty property) => property.hasMixedValue || property.floatValue > 0f;

        private static bool AnySelected(MaterialProperty property, Predicate<Material> match)
        {
            foreach (Material material in property.targets)
                if (match(material))
                    return true;
            return false;
        }

        private static SurfaceMode MaterialSurfaceMode(Material material) =>
            DecodeSurfaceMode(material.GetFloat(SurfaceModeProperty));

        private static bool IsTransparent(Material material) => MaterialSurfaceMode(material) == SurfaceMode.Transparent;

        private static bool UsesAlphaCutoff(Material material) =>
            MaterialSurfaceMode(material) == SurfaceMode.Cutout || (IsTransparent(material)
                && (material.GetFloat(TransparentShadowsProperty) > 0.5f
                    || material.GetFloat(TransparentHoCoverageProperty) > 0.5f));

        private static bool HasOutline(Material material) => material.GetFloat("_OutlineWidth") > 0f;

        private static bool HasAoSource(Material material) => material.GetFloat(AoSourceProperty) >= 0.5f;

        private static bool HasAoDarkening(Material material) => HasAoSource(material)
            && material.GetFloat(AoDarkStrengthProperty) > 0f;

        private static bool UsesBakedAo(Material material)
        {
            float source = material.GetFloat(AoSourceProperty);
            return (source < 1.5f || source > 2.5f) && HasAoDarkening(material);
        }

        private void DrawEnum(MaterialEditor editor, MaterialProperty property, GUIContent[] options)
        {
            Rect rect = EditorGUILayout.GetControlRect();
            MaterialEditor.BeginProperty(rect, property);
            using (new EditorGUI.MixedValueScope(property.hasMixedValue))
            {
                EditorGUI.BeginChangeCheck();
                int previous = property.hasMixedValue ? -1 : Mathf.Clamp(Mathf.RoundToInt(property.floatValue), 0, options.Length - 1);
                GUIContent label = Label(property);
                int next = EditorGUI.Popup(rect, label, previous, options);
                if (EditorGUI.EndChangeCheck() && next >= 0)
                {
                    editor.RegisterPropertyChangeUndo(label.text);
                    property.floatValue = next;
                }
            }
            MaterialEditor.EndProperty();
        }

        public override void ValidateMaterial(Material material)
        {
            SyncSurfaceMode(material);
        }

        public static void SetSurfaceMode(Material material, SurfaceMode mode)
        {
            if (material == null || !material.HasProperty(SurfaceModeProperty))
                return;

            ClearLegacyAlphaClip(material);
            material.SetFloat(SurfaceModeProperty, (float)mode);
            SyncSurfaceMode(material);
        }

        public static void SyncSurfaceMode(Material material)
        {
            if (material == null || !material.HasProperty(SurfaceModeProperty))
                return;

            SurfaceMode mode = DecodeSurfaceMode(material.GetFloat(SurfaceModeProperty));
            if (ClearLegacyAlphaClip(material) && mode == SurfaceMode.Opaque)
            {
                mode = SurfaceMode.Cutout;
                material.SetFloat(SurfaceModeProperty, (float)mode);
            }

            bool cutout = mode == SurfaceMode.Cutout;
            bool transparent = mode == SurfaceMode.Transparent;
            SetKeywordIfChanged(material, AlphaClipKeyword, cutout);
            SetKeywordIfChanged(material, TransparentKeyword, transparent);
            SetKeywordIfChanged(material, "_HO_GD_OUTLINE", material.GetFloat("_OutlineVertexR2Width") > 2.5f);

            SetFloatIfChanged(material, "_SrcBlend", (float)(transparent ? BlendMode.SrcAlpha : BlendMode.One));
            SetFloatIfChanged(material, "_DstBlend", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            SetFloatIfChanged(material, "_DepthWrite", transparent ? 0 : 1);
            SetFloatIfChanged(material, "_UseOutlineCoverageMap", material.GetTexture("_OutlineCoverageMap") != null ? 1 : 0);
            // Width is evaluated in the vertex shader, including runtime width
            // animation from zero. It must not become a baked pass-disable state.
            SetPassIfChanged(material, "SRPDefaultUnlit", true);
            SetPassIfChanged(material, "HoGeometryBufferOutlineNormalDepth", !transparent || material.GetFloat(TransparentHoCoverageProperty) > .5f);
            SetPassIfChanged(material, "ShadowCaster", !transparent || material.GetFloat(TransparentShadowsProperty) > 0.5f);
            SetPassIfChanged(material, "HoOIT", transparent && material.GetFloat(UseHoOitProperty) > 0.5f);

            string previousType = material.GetTag(RenderTypeTag, false);
            string renderType = transparent ? TransparentTag : cutout ? CutoutTag : OpaqueTag;
            if (previousType != renderType)
            {
                // Shift the automatic queue on a surface change. Keep an explicit queue override.
                int previousQueue = material.rawRenderQueue;
                int defaultQueue = QueueForRenderType(previousType);
                bool usedDefaultQueue = previousQueue == -1 || previousQueue == defaultQueue
                    || (defaultQueue == -1 && previousQueue == material.shader.renderQueue);
                material.SetOverrideTag(RenderTypeTag, mode == SurfaceMode.Opaque ? string.Empty : renderType);
                if (usedDefaultQueue)
                    material.renderQueue = QueueForRenderType(renderType);
            }

            SetFloatIfChanged(material, "_HoOITMaterialQueue", material.renderQueue);
        }

        private static SurfaceMode DecodeSurfaceMode(float value) => value > 1.5f ? SurfaceMode.Transparent
            : value > 0.5f ? SurfaceMode.Cutout : SurfaceMode.Opaque;

        private static int QueueForRenderType(string renderType) => renderType switch
        {
            CutoutTag => (int)RenderQueue.AlphaTest,
            TransparentTag => (int)RenderQueue.Transparent,
            _ => -1
        };

        private static bool ClearLegacyAlphaClip(Material material)
        {
            if (!material.HasProperty(LegacyAlphaClipProperty) || material.GetFloat(LegacyAlphaClipProperty) <= 0.5f)
                return false;

            material.SetFloat(LegacyAlphaClipProperty, 0);
            return true;
        }

        private static void SetFloatIfChanged(Material material, string property, float value)
        {
            if (material.GetFloat(property) != value)
                material.SetFloat(property, value);
        }

        private static void SetKeywordIfChanged(Material material, string keyword, bool enabled)
        {
            if (material.IsKeywordEnabled(keyword) != enabled)
                material.SetKeyword(new LocalKeyword(material.shader, keyword), enabled);
        }

        private static void SetPassIfChanged(Material material, string pass, bool enabled)
        {
            if (material.GetShaderPassEnabled(pass) != enabled)
                material.SetShaderPassEnabled(pass, enabled);
        }

        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            ValidateMaterial(material);
        }

        private void DrawBaseColor(MaterialEditor materialEditor, MaterialProperty property)
        {
            Rect rect = EditorGUILayout.GetControlRect();
            MaterialEditor.BeginProperty(rect, property);
            using (new EditorGUI.MixedValueScope(property.hasMixedValue))
            {
                Color current = property.colorValue;
                EditorGUI.BeginChangeCheck();
                GUIContent label = Label(property);
                Color next = EditorGUI.ColorField(rect, label, current,
                    showEyedropper: true, showAlpha: false, hdr: false);
                if (EditorGUI.EndChangeCheck())
                {
                    materialEditor.RegisterPropertyChangeUndo(label.text);
                    if (property.targets.Length == 1)
                    {
                        next.a = current.a;
                        property.colorValue = next;
                    }
                    else
                    {
                        // Each target keeps its own hidden alpha when the RGB is edited together.
                        foreach (Material material in property.targets)
                        {
                            next.a = material.GetColor(property.name).a;
                            material.SetColor(property.name, next);
                        }
                    }
                }
            }
            MaterialEditor.EndProperty();
        }

        private void DrawSurfaceMode(MaterialEditor editor, MaterialProperty property)
        {
            Rect rect = EditorGUILayout.GetControlRect();
            MaterialEditor.BeginProperty(rect, property);
            using (new EditorGUI.MixedValueScope(property.hasMixedValue))
            {
                EditorGUI.BeginChangeCheck();
                int selectedIndex = property.hasMixedValue ? -1 : (int)DecodeSurfaceMode(property.floatValue);
                GUIContent label = Label(property);
                int selected = EditorGUI.Popup(rect, label, selectedIndex, HairShaderLanguage.SurfaceOptions(_english));
                if (EditorGUI.EndChangeCheck() && selected >= 0)
                {
                    editor.RegisterPropertyChangeUndo(label.text);
                    foreach (Material material in property.targets)
                        ClearLegacyAlphaClip(material);

                    property.floatValue = (float)selected;
                    foreach (Material material in property.targets)
                        SyncSurfaceMode(material);
                }
            }
            MaterialEditor.EndProperty();
        }

        private void DrawSyncedProperty(MaterialEditor editor, MaterialProperty property)
        {
            EditorGUI.BeginChangeCheck();
            editor.ShaderProperty(property, Label(property));
            if (EditorGUI.EndChangeCheck())
            {
                foreach (Material material in property.targets)
                    SyncSurfaceMode(material);
            }
        }
    }
}
