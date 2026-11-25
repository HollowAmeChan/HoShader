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

        private static readonly Color SurfaceAccent = new Color(0.24f, 0.54f, 0.88f);
        private static readonly GUIContent SurfaceModeLabel = new GUIContent("Surface Mode");
        private static readonly GUIContent[] SurfaceModeLabels =
        {
            new GUIContent("Opaque"),
            new GUIContent("Cutout"),
            new GUIContent("Transparent")
        };
        private static readonly GUIContent BaseMapLabel = new GUIContent("Base Map");
        private static readonly GUIContent OpacityLabel = new GUIContent("Opacity", "Scales alpha from the Base Map.");
        private static readonly GUIContent TransparentShadowsLabel = new GUIContent(
            "Cast Cutout Shadows", "Applies the alpha cutoff to transparent coverage when casting shadows.");
        private static readonly GUIContent TransparentHoCoverageLabel = new GUIContent(
            "Ho Front Coverage", "Uses the alpha cutoff to capture the front layer of transparent cards in Ho buffers.");
        private static readonly GUIContent HoOitLabel = new GUIContent(
            "Ho OIT", "Uses order-independent transparency when the camera's Ho OIT pass is active.");
        private static readonly GUIContent CardLineMapLabel = new GUIContent(
            "Card Line Mask", "Linear inner-band weight in R for cutout and transparent hair cards.");
        private static readonly GUIContent NormalMapLabel = new GUIContent("Normal Map");
        private static readonly GUIContent FlowMapLabel = new GUIContent(
            "Flow Map", "Linear data. RG encodes a signed strand direction in mesh UV space. Midgray uses Strand Axis.");
        private static readonly GUIContent ShiftMapLabel = new GUIContent(
            "Shift Map", "Linear data. R controls the local highlight shift. 0.5 is neutral.");
        private static readonly GUIContent SecondaryMaskLabel = new GUIContent(
            "Secondary Mask", "Linear data. R controls the secondary highlight strength.");
        private static readonly GUIContent PackedMapLabel = new GUIContent(
            "Packed Strand Map", "Linear data. RG encodes flow in mesh UV space, B encodes shift (0.5 is neutral), and A masks the secondary highlight.");
        private static readonly GUIContent ShadowRampLabel = new GUIContent(
            "Shadow Ramp", "Linear RGBA. RGB tints the shadow, alpha controls the lit response.");
        private static readonly GUIContent AoSourceLabel = new GUIContent(
            "AO Source", "Realtime reads HoRP camera AO when available. Mixed multiplies baked and realtime visibility.");
        private static readonly GUIContent AoMapLabel = new GUIContent(
            "Baked AO", "Linear visibility in R. White leaves the material color unchanged.");
        private static readonly GUIContent MatCapMapLabel = new GUIContent(
            "MatCap", "Sampled with the view-space normal. Alpha scales the effect.");
        private static readonly GUIContent SemanticMaskLabel = new GUIContent(
            "Semantic Mask", "Linear coverage weight in R for HoRP character effects, using mesh UVs.");
        private static readonly GUIContent OutlineWidthLabel = new GUIContent(
            "Outline Width (px)", "Set the width to zero to disable the outline.");
        private static readonly GUIContent OutlineMaskLabel = new GUIContent(
            "Outline Mask", "Linear data. R scales width and G scales depth bias. Uses the Base Map texture transform.");
        private static readonly GUIContent SmoothOutlineNormalLabel = new GUIContent(
            "Smooth Normals (UV2)", "Reads signed tangent-space normal XY from TEXCOORD2 for outline expansion.");

        private bool _showCardLine;
        private bool _showAo;
        private bool _showMatCap;
        private bool _showRim;
        private bool _showHoRp;
        private bool _showOutline;
        private bool _showRendering;

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            MaterialProperty baseMap = FindProperty("_BaseMap", properties);
            MaterialProperty baseColor = FindProperty("_BaseColor", properties);
            SurfaceMode? surfaceMode;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawSectionHeader("Surface");
                surfaceMode = DrawSurfaceMode(materialEditor, FindProperty(SurfaceModeProperty, properties));
                materialEditor.TexturePropertySingleLine(BaseMapLabel, baseMap);
                DrawBaseColor(materialEditor, baseColor);
                materialEditor.TextureScaleOffsetProperty(baseMap);
                if (surfaceMode.HasValue && surfaceMode.Value != SurfaceMode.Opaque)
                    DrawAlphaOptions(materialEditor, properties, surfaceMode.Value);
            }

            EditorGUILayout.Space();
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawSectionHeader("PBR");
                DrawHairPbr(materialEditor, properties);
            }

            EditorGUILayout.Space();
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawSectionHeader("Lighting");
                MaterialProperty ramp = FindProperty("_ShadowRamp", properties);
                materialEditor.TexturePropertySingleLine(ShadowRampLabel, ramp);
                using (new EditorGUILayout.HorizontalScope())
                {
                    ApplyRampPresetButton(materialEditor, ramp, "Soft", "ShadowSoft.png");
                    ApplyRampPresetButton(materialEditor, ramp, "Hard", "ShadowHard.png");
                    ApplyRampPresetButton(materialEditor, ramp, "Cool", "ShadowCool.png");
                }
                DrawProperty(materialEditor, properties, "_ShadowFloor");
                DrawProperty(materialEditor, properties, "_ReceiveShadowStrength");
                DrawProperty(materialEditor, properties, "_MainLightStrength");
                DrawProperty(materialEditor, properties, "_AdditionalLightStrength");
                DrawProperty(materialEditor, properties, "_EnvironmentStrength");
            }

            DrawOptionalSections(materialEditor, properties);

            EditorGUILayout.Space();
            _showRendering = EditorGUILayout.BeginFoldoutHeaderGroup(_showRendering, "Rendering");
            if (_showRendering)
            {
                MaterialProperty cull = FindProperty("_Cull", properties);
                materialEditor.ShaderProperty(cull, cull.displayName);
                if (surfaceMode == SurfaceMode.Transparent)
                    DrawSyncedProperty(materialEditor, FindProperty(UseHoOitProperty, properties), HoOitLabel);

                materialEditor.EnableInstancingField();
                EditorGUI.BeginChangeCheck();
                materialEditor.RenderQueueField();
                if (EditorGUI.EndChangeCheck())
                {
                    foreach (Material material in materialEditor.targets)
                        SyncSurfaceMode(material);
                }
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        private void DrawAlphaOptions(MaterialEditor editor, MaterialProperty[] properties, SurfaceMode mode)
        {
            if (mode == SurfaceMode.Transparent)
            {
                editor.ShaderProperty(FindProperty("_Opacity", properties), OpacityLabel);
                MaterialProperty shadows = FindProperty(TransparentShadowsProperty, properties);
                MaterialProperty coverage = FindProperty(TransparentHoCoverageProperty, properties);
                DrawSyncedProperty(editor, shadows, TransparentShadowsLabel);
                editor.ShaderProperty(coverage, TransparentHoCoverageLabel);
                if (shadows.hasMixedValue || shadows.floatValue > 0.5f || coverage.hasMixedValue || coverage.floatValue > 0.5f)
                    DrawProperty(editor, properties, "_Cutoff");
            }
            else
            {
                DrawProperty(editor, properties, "_Cutoff");
            }

            if (DrawOptionalHeader(ref _showCardLine, "Card Line"))
            {
                MaterialProperty strength = FindProperty("_CardLineStrength", properties);
                editor.ShaderProperty(strength, strength.displayName);
                if (strength.hasMixedValue || strength.floatValue > 0f)
                {
                    DrawTextureInput(editor, CardLineMapLabel, FindProperty("_CardLineMap", properties));
                    DrawProperty(editor, properties, "_CardLineColor");
                }
            }
        }

        private void DrawOptionalSections(MaterialEditor editor, MaterialProperty[] properties)
        {
            if (DrawOptionalHeader(ref _showAo, "AO"))
            {
                MaterialProperty source = FindProperty("_AOInput", properties);
                editor.ShaderProperty(source, AoSourceLabel);
                int mode = Mathf.RoundToInt(source.floatValue);
                if (source.hasMixedValue || mode == 1 || mode == 3)
                    DrawTextureInput(editor, AoMapLabel, FindProperty("_AOMap", properties));

                if (source.hasMixedValue || mode != 0)
                {
                    DrawProperty(editor, properties, "_AODarkColor");
                    DrawProperty(editor, properties, "_AODarkStrength");
                }
            }

            if (DrawOptionalHeader(ref _showMatCap, "MatCap"))
            {
                DrawTextureInput(editor, MatCapMapLabel, FindProperty("_MatCapMap", properties),
                    FindProperty("_MatCapColor", properties));
                DrawProperty(editor, properties, "_MatCapStrength");
                DrawProperty(editor, properties, "_MatCapBlend");
            }

            if (DrawOptionalHeader(ref _showRim, "Rim"))
            {
                DrawProperty(editor, properties, "_RimColor");
                DrawProperty(editor, properties, "_RimStrength");
                DrawProperty(editor, properties, "_RimWidth");
                DrawProperty(editor, properties, "_RimSoftness");
                DrawProperty(editor, properties, "_RimDirectionStrength");
                DrawProperty(editor, properties, "_HoRimStrength");
            }

            if (DrawOptionalHeader(ref _showHoRp, "HoRP"))
            {
                DrawProperty(editor, properties, "_HoSemanticWeight");
                DrawTextureInput(editor, SemanticMaskLabel, FindProperty("_HoSemanticMask", properties));
            }

            if (DrawOptionalHeader(ref _showOutline, "Hair Outline"))
            {
                editor.ShaderProperty(FindProperty("_OutlineWidth", properties), OutlineWidthLabel);
                DrawProperty(editor, properties, "_OutlineColor");
                DrawProperty(editor, properties, "_OutlineBaseColorWeight");
                DrawTextureInput(editor, OutlineMaskLabel, FindProperty("_OutlineMask", properties));
                DrawProperty(editor, properties, "_OutlineMaskStrength");
                DrawProperty(editor, properties, "_OutlineDepthBias");
                editor.ShaderProperty(FindProperty("_OutlineUseSmoothNormals", properties), SmoothOutlineNormalLabel);
            }
        }

        private static bool DrawOptionalHeader(ref bool open, string label)
        {
            EditorGUILayout.Space();
            open = EditorGUILayout.BeginFoldoutHeaderGroup(open, label);
            EditorGUILayout.EndFoldoutHeaderGroup();
            return open;
        }

        private void DrawHairPbr(MaterialEditor editor, MaterialProperty[] properties)
        {
            DrawTextureInput(editor, NormalMapLabel, FindProperty("_BumpMap", properties),
                FindProperty("_BumpScale", properties));

            EditorGUILayout.Space();
            MaterialProperty inputMode = FindProperty("_HairInputMode", properties);
            editor.ShaderProperty(inputMode, inputMode.displayName);
            if (!inputMode.hasMixedValue)
            {
                if (inputMode.floatValue > 0.5f)
                    DrawTextureInput(editor, PackedMapLabel, FindProperty("_HairPackedMap", properties));
                else
                {
                    DrawTextureInput(editor, FlowMapLabel, FindProperty("_HairFlowMap", properties));
                    DrawTextureInput(editor, ShiftMapLabel, FindProperty("_HairShiftMap", properties));
                    DrawTextureInput(editor, SecondaryMaskLabel, FindProperty("_HairSecondaryMask", properties));
                }
            }

            DrawProperty(editor, properties, "_StrandAxis");
            DrawProperty(editor, properties, "_HairFlowStrength");
            DrawProperty(editor, properties, "_HairShiftStrength");
            DrawProperty(editor, properties, "_SpecularNormalStrength");

            DrawHighlightLobe(editor, properties, "Primary Highlight", "_PrimaryHighlight");
            DrawHighlightLobe(editor, properties, "Secondary Highlight", "_SecondaryHighlight");
        }

        private static void DrawTextureInput(MaterialEditor editor, GUIContent label, MaterialProperty map,
            MaterialProperty extra = null)
        {
            if (extra == null)
                editor.TexturePropertySingleLine(label, map);
            else
                editor.TexturePropertySingleLine(label, map, extra);

            if ((map.propertyFlags & ShaderPropertyFlags.NoScaleOffset) == 0)
                editor.TextureScaleOffsetProperty(map);
        }

        private void DrawHighlightLobe(MaterialEditor editor, MaterialProperty[] properties, string heading, string prefix)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(heading, EditorStyles.boldLabel);
            using (new EditorGUI.IndentLevelScope())
            {
                DrawProperty(editor, properties, prefix + "Color", "Color");
                DrawProperty(editor, properties, prefix + "Strength", "Strength");
                DrawProperty(editor, properties, prefix + "Width", "Width");
                DrawProperty(editor, properties, prefix + "Shift", "Shift");
            }
        }

        private static void ApplyRampPresetButton(MaterialEditor editor, MaterialProperty ramp, string label, string fileName)
        {
            if (!GUILayout.Button(label, EditorStyles.miniButton))
                return;

            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(RampAssetFolder + fileName);
            if (texture == null)
                return;

            editor.RegisterPropertyChangeUndo("Shadow Ramp");
            ramp.textureValue = texture;
        }

        private void DrawProperty(MaterialEditor editor, MaterialProperty[] properties, string name, string label = null)
        {
            MaterialProperty property = FindProperty(name, properties);
            editor.ShaderProperty(property, label ?? property.displayName);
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

        private static void DrawSectionHeader(string label)
        {
            Rect header = EditorGUILayout.GetControlRect(false, 24f);
            Color background = EditorGUIUtility.isProSkin
                ? new Color(0.17f, 0.18f, 0.20f)
                : new Color(0.82f, 0.83f, 0.85f);
            EditorGUI.DrawRect(header, background);
            EditorGUI.DrawRect(new Rect(header.x, header.y, 4f, header.height), SurfaceAccent);
            header.xMin += 12f;
            EditorGUI.LabelField(header, label, EditorStyles.boldLabel);
            EditorGUILayout.Space(3f);
        }

        private static void DrawBaseColor(MaterialEditor materialEditor, MaterialProperty property)
        {
            Rect rect = EditorGUILayout.GetControlRect();
            MaterialEditor.BeginProperty(rect, property);
            using (new EditorGUI.MixedValueScope(property.hasMixedValue))
            {
                Color current = property.colorValue;
                EditorGUI.BeginChangeCheck();
                Color next = EditorGUI.ColorField(rect, new GUIContent(property.displayName), current,
                    showEyedropper: true, showAlpha: false, hdr: false);
                if (EditorGUI.EndChangeCheck())
                {
                    materialEditor.RegisterPropertyChangeUndo(property.displayName);
                    next.a = current.a;
                    property.colorValue = next;
                }
            }
            MaterialEditor.EndProperty();
        }

        private static SurfaceMode? DrawSurfaceMode(MaterialEditor editor, MaterialProperty property)
        {
            Rect rect = EditorGUILayout.GetControlRect();
            SurfaceMode? mode = property.hasMixedValue ? null : DecodeSurfaceMode(property.floatValue);
            MaterialEditor.BeginProperty(rect, property);
            using (new EditorGUI.MixedValueScope(property.hasMixedValue))
            {
                EditorGUI.BeginChangeCheck();
                int selectedIndex = mode.HasValue ? (int)mode.Value : -1;
                var selected = (SurfaceMode)EditorGUI.Popup(rect, SurfaceModeLabel, selectedIndex, SurfaceModeLabels);
                if (EditorGUI.EndChangeCheck())
                {
                    editor.RegisterPropertyChangeUndo(property.displayName);
                    foreach (Material material in property.targets)
                        ClearLegacyAlphaClip(material);

                    property.floatValue = (float)selected;
                    foreach (Material material in property.targets)
                        SyncSurfaceMode(material);

                    mode = selected;
                }
            }
            MaterialEditor.EndProperty();
            return mode;
        }

        private static void DrawSyncedProperty(MaterialEditor editor, MaterialProperty property, GUIContent label)
        {
            EditorGUI.BeginChangeCheck();
            editor.ShaderProperty(property, label);
            if (EditorGUI.EndChangeCheck())
            {
                foreach (Material material in property.targets)
                    SyncSurfaceMode(material);
            }
        }
    }
}
