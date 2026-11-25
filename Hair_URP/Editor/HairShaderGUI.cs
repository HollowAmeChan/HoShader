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
        private const string RenderTypeTag = "RenderType";
        private const string OpaqueTag = "Opaque";
        private const string CutoutTag = "TransparentCutout";
        private const string TransparentTag = "Transparent";
        private const string RampAssetFolder = "Packages/com.hoshader.hair-urp/Runtime/Textures/";

        private const string TextureStatePrefix = "HoShader.HairURP.GUI.Texture.";

        private static readonly Color SurfaceAccent = new Color(0.24f, 0.54f, 0.88f);
        private static readonly Color LightingAccent = new Color(0.86f, 0.54f, 0.20f);
        private static readonly Color RenderingAccent = new Color(0.55f, 0.58f, 0.62f);
        private static readonly string[] Languages = { "中", "EN" };
        private static readonly GUIContent[] StrandAxes = { new GUIContent("U"), new GUIContent("V") };

        private bool _english;
        private bool _showMainColor = true;
        private bool _showPbr = true;
        private bool _showLighting = true;
        private bool _showCardLine;
        private bool _showAo;
        private bool _showMatCap;
        private bool _showRim;
        private bool _showHoRp;
        private bool _showOutline;
        private bool _showRendering;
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
            try
            {
                DrawInspectorHeader(editor);
                SurfaceMode? surfaceMode = DrawMainColor(editor, properties);
                DrawPbrPanel(editor, properties);
                DrawLightingPanel(editor, properties);
                DrawRenderingPanels(editor, properties, surfaceMode);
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

        private bool DrawPanelHeader(ref bool open, string title, Color accent)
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
            bool previousChanged = GUI.changed;
            open = EditorGUI.Foldout(header, open, title, true, _panelStyle);
            GUI.changed = previousChanged;
            if (open)
                GUILayout.Space(5f);
            return open;
        }

        private SurfaceMode? DrawMainColor(MaterialEditor editor, MaterialProperty[] properties)
        {
            MaterialProperty surface = FindProperty(SurfaceModeProperty, properties);
            SurfaceMode? mode = surface.hasMixedValue ? null : DecodeSurfaceMode(surface.floatValue);
            EditorGUILayout.Space(4f);
            using var panel = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            if (!DrawPanelHeader(ref _showMainColor, Text("主色", "Main Color"), SurfaceAccent))
                return mode;

            mode = DrawSurfaceMode(editor, surface);
            DrawTextureInput(editor, FindProperty("_BaseMap", properties));
            DrawBaseColor(editor, FindProperty("_BaseColor", properties));
            if (mode.HasValue && mode.Value != SurfaceMode.Opaque)
                DrawAlphaOptions(editor, properties, mode.Value);
            return mode;
        }

        private void DrawPbrPanel(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using var panel = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            if (!DrawPanelHeader(ref _showPbr, "PBR", SurfaceAccent))
                return;

            DrawTextureInput(editor, FindProperty("_BumpMap", properties), FindProperty("_BumpScale", properties));

            EditorGUILayout.Space();
            MaterialProperty inputMode = FindProperty("_HairInputMode", properties);
            DrawEnum(editor, inputMode, HairShaderLanguage.PbrOptions(_english));
            if (!inputMode.hasMixedValue)
            {
                if (inputMode.floatValue > 0.5f)
                {
                    DrawTextureInput(editor, FindProperty("_HairPackedMap", properties));
                }
                else
                {
                    DrawTextureInput(editor, FindProperty("_HairFlowMap", properties));
                    DrawTextureInput(editor, FindProperty("_HairShiftMap", properties));
                    DrawTextureInput(editor, FindProperty("_HairSecondaryMask", properties));
                }
            }

            DrawEnum(editor, FindProperty("_StrandAxis", properties), StrandAxes);
            DrawProperty(editor, properties, "_HairFlowStrength");
            DrawProperty(editor, properties, "_HairShiftStrength");
            DrawProperty(editor, properties, "_SpecularNormalStrength");
            DrawHighlightLobe(editor, properties, Text("主瓣高光", "Primary Highlight"), "_PrimaryHighlight");
            DrawHighlightLobe(editor, properties, Text("次瓣高光", "Secondary Highlight"), "_SecondaryHighlight");
        }

        private void DrawLightingPanel(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using var panel = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            if (!DrawPanelHeader(ref _showLighting, Text("灯光与阴影", "Lighting & Shadows"), LightingAccent))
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
            DrawProperty(editor, properties, "_ReceiveShadowStrength");
            DrawProperty(editor, properties, "_MainLightStrength");
            DrawProperty(editor, properties, "_AdditionalLightStrength");
            DrawProperty(editor, properties, "_EnvironmentStrength");

            if (DrawOptionalHeader(ref _showAo, "AO"))
            {
                MaterialProperty source = FindProperty("_AOInput", properties);
                DrawEnum(editor, source, HairShaderLanguage.AoOptions(_english));
                int mode = Mathf.RoundToInt(source.floatValue);
                if (source.hasMixedValue || mode == 1 || mode == 3)
                    DrawTextureInput(editor, FindProperty("_AOMap", properties));

                if (source.hasMixedValue || mode != 0)
                {
                    DrawProperty(editor, properties, "_AODarkColor");
                    DrawProperty(editor, properties, "_AODarkStrength");
                }
            }

            if (DrawOptionalHeader(ref _showMatCap, "MatCap"))
            {
                DrawTextureInput(editor, FindProperty("_MatCapMap", properties), FindProperty("_MatCapColor", properties));
                DrawProperty(editor, properties, "_MatCapStrength");
                DrawEnum(editor, FindProperty("_MatCapBlend", properties), HairShaderLanguage.MatCapOptions(_english));
            }

            if (DrawOptionalHeader(ref _showRim, Text("边缘光", "Rim Light")))
            {
                DrawProperty(editor, properties, "_RimColor");
                DrawProperty(editor, properties, "_RimStrength");
                DrawProperty(editor, properties, "_RimWidth");
                DrawProperty(editor, properties, "_RimSoftness");
                DrawProperty(editor, properties, "_RimDirectionStrength");
                DrawProperty(editor, properties, "_HoRimStrength");
            }
        }

        private void DrawRenderingPanels(MaterialEditor editor, MaterialProperty[] properties, SurfaceMode? mode)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (DrawPanelHeader(ref _showHoRp, "HoRP", RenderingAccent))
                {
                    DrawProperty(editor, properties, "_HoSemanticWeight");
                    DrawTextureInput(editor, FindProperty("_HoSemanticMask", properties));
                }
            }

            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (DrawPanelHeader(ref _showOutline, Text("描边", "Outline"), RenderingAccent))
                {
                    DrawProperty(editor, properties, "_OutlineWidth");
                    DrawProperty(editor, properties, "_OutlineColor");
                    DrawProperty(editor, properties, "_OutlineBaseColorWeight");
                    DrawTextureInput(editor, FindProperty("_OutlineMask", properties));
                    DrawProperty(editor, properties, "_OutlineMaskStrength");
                    DrawProperty(editor, properties, "_OutlineDepthBias");
                    DrawProperty(editor, properties, "_OutlineUseSmoothNormals");
                }
            }

            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (DrawPanelHeader(ref _showRendering, Text("高级渲染", "Advanced Rendering"), RenderingAccent))
                {
                    DrawEnum(editor, FindProperty("_Cull", properties), HairShaderLanguage.CullOptions(_english));
                    if (mode == SurfaceMode.Transparent)
                        DrawSyncedProperty(editor, FindProperty(UseHoOitProperty, properties));

                    editor.EnableInstancingField();
                    EditorGUI.BeginChangeCheck();
                    editor.RenderQueueField();
                    if (EditorGUI.EndChangeCheck())
                    {
                        foreach (Material material in editor.targets)
                            SyncSurfaceMode(material);
                    }
                }
            }
        }

        private void DrawAlphaOptions(MaterialEditor editor, MaterialProperty[] properties, SurfaceMode mode)
        {
            if (mode == SurfaceMode.Transparent)
            {
                DrawProperty(editor, properties, "_Opacity");
                MaterialProperty shadows = FindProperty(TransparentShadowsProperty, properties);
                MaterialProperty coverage = FindProperty(TransparentHoCoverageProperty, properties);
                DrawSyncedProperty(editor, shadows);
                editor.ShaderProperty(coverage, Label(coverage));
                if (shadows.hasMixedValue || shadows.floatValue > 0.5f || coverage.hasMixedValue || coverage.floatValue > 0.5f)
                    DrawProperty(editor, properties, "_Cutoff");
            }
            else
            {
                DrawProperty(editor, properties, "_Cutoff");
            }

            if (DrawOptionalHeader(ref _showCardLine, Text("发片内线", "Card Line")))
            {
                MaterialProperty strength = FindProperty("_CardLineStrength", properties);
                editor.ShaderProperty(strength, Label(strength));
                if (strength.hasMixedValue || strength.floatValue > 0f)
                {
                    DrawTextureInput(editor, FindProperty("_CardLineMap", properties));
                    DrawProperty(editor, properties, "_CardLineColor");
                }
            }
        }

        private static bool DrawOptionalHeader(ref bool open, string label)
        {
            EditorGUILayout.Space(3f);
            bool previousChanged = GUI.changed;
            open = EditorGUILayout.Foldout(open, label, true);
            GUI.changed = previousChanged;
            return open;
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

                    bool previousChanged = GUI.changed;
                    bool next = GUILayout.Toggle(open, _textureTransformToggle, EditorStyles.miniButton,
                        GUILayout.Width(22f), GUILayout.Height(18f));
                    GUI.changed = previousChanged;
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

        private void DrawHighlightLobe(MaterialEditor editor, MaterialProperty[] properties, string heading, string prefix)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(heading, EditorStyles.boldLabel);
            using var indent = new EditorGUI.IndentLevelScope();
            DrawProperty(editor, properties, prefix + "Color");
            DrawProperty(editor, properties, prefix + "Strength");
            DrawProperty(editor, properties, prefix + "Width");
            DrawProperty(editor, properties, prefix + "Shift");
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

        private void DrawProperty(MaterialEditor editor, MaterialProperty[] properties, string name)
        {
            MaterialProperty property = FindProperty(name, properties);
            editor.ShaderProperty(property, Label(property));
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

            SetFloatIfChanged(material, "_SrcBlend", (float)(transparent ? BlendMode.SrcAlpha : BlendMode.One));
            SetFloatIfChanged(material, "_DstBlend", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            SetFloatIfChanged(material, "_DepthWrite", transparent ? 0 : 1);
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
                    next.a = current.a;
                    property.colorValue = next;
                }
            }
            MaterialEditor.EndProperty();
        }

        private SurfaceMode? DrawSurfaceMode(MaterialEditor editor, MaterialProperty property)
        {
            Rect rect = EditorGUILayout.GetControlRect();
            SurfaceMode? mode = property.hasMixedValue ? null : DecodeSurfaceMode(property.floatValue);
            MaterialEditor.BeginProperty(rect, property);
            using (new EditorGUI.MixedValueScope(property.hasMixedValue))
            {
                EditorGUI.BeginChangeCheck();
                int selectedIndex = mode.HasValue ? (int)mode.Value : -1;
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

                    mode = (SurfaceMode)selected;
                }
            }
            MaterialEditor.EndProperty();
            return mode;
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
