using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMDURP.Editor
{
    /// <summary>HoShader-style bilingual, multi-material inspector for the Endfield material contract.</summary>
    public sealed class EndfieldShaderGUI : ShaderGUI
    {
        private const string LanguageKey = "HoShader.GUI.Language.English";
        private MaterialEditor editor;
        private readonly Dictionary<string, MaterialProperty> properties = new Dictionary<string, MaterialProperty>();
        private bool English => EditorPrefs.GetBool(LanguageKey, false);
        private string T(string zh, string en) => English ? en : zh;

        private static readonly string[][] Groups =
        {
            new[] { "_MaterialType", "_BaseMap", "_BaseColor", "_Surface", "_AlphaClip", "_Cutoff", "_Cull" },
            new[] { "_BumpMap", "_BumpScale", "_NormalEncoding", "_PackedMap", "_UsePackedMap", "_Metallic", "_Roughness", "_OcclusionStrength" },
            new[] { "_DiffRampMap", "_UseDiffRamp", "_RampRow", "_ShadowColor", "_ShadowThreshold", "_ShadowSoftness", "_ReceiveShadows", "_DirectIntensity", "_IndirectIntensity", "_SkinShadowLUT", "_SkinLutStrength", "_SkinLutLayout", "_SkinLutFlipY" },
            new[] { "_SDFLightmap", "_SDFMask", "_FaceShadowSoftness", "_FaceShadowOffset", "_FaceGeometryBlend", "_FaceSDFChannelMode", "_FaceSDFGooCenter", "_FaceSDFGooSharpness", "_FaceSDFForwardSign" },
            new[] { "_SpecRampMap", "_UseSpecRamp", "_SpecRampStrength", "_SpecColor", "_SpecularStrength", "_Anisotropy", "_AnisoShift", "_HairHighlightMap", "_HairHighlightStrength", "_HairStrokeMap", "_HairStrokeScale", "_HairAnisoDirection", "_HairAnisoIntensity", "_HairSpecularLUT", "_HairSpecularLUTStrength", "_HairLineMap", "_HairLineAmount", "_HairLineValue", "_HairLineRange", "_HairLineIntensity", "_HairSecondShift", "_HairSecondRoughness", "_HairSecondStrength", "_HairSecondColor" },
            new[] { "_EyeParallax", "_EyeMatcap", "_EyeMatcapStrength", "_EyeMatcapNormalScale", "_EyeHighlightColor", "_EyeHighlightStrength", "_EyeScatteringColor", "_EyeScatteringStrength", "_EmissionMap", "_EmissionColor", "_EmissionStrength" },
            new[] { "_RimColor", "_RimPower", "_RimStrength", "_MatcapMap", "_MatcapColor", "_MatcapStrength", "_Iridescence", "_IridescencePower", "_SkinSSSColor", "_SkinSSSStrength", "_SkinSSSRange" },
            new[] { "_ExternalSelfShadow", "_ExternalScreenRim", "_ExternalHairShadow", "_ExternalGI" },
            new[] { "_DebugMode" }
        };

        private static readonly Dictionary<string, string[]> Labels = new Dictionary<string, string[]>
        {
            { "_MaterialType", new[] { "材质类型", "Material Type" } },
            { "_BaseMap", new[] { "基础色贴图", "Base Map" } }, { "_BaseColor", new[] { "基础色", "Base Color" } },
            { "_BumpMap", new[] { "法线贴图", "Normal Map" } }, { "_BumpScale", new[] { "法线强度", "Normal Strength" } },
            { "_NormalEncoding", new[] { "法线编码", "Normal Encoding" } },
            { "_PackedMap", new[] { "打包贴图", "Packed Map" } }, { "_UsePackedMap", new[] { "使用打包贴图", "Use Packed Map" } },
            { "_Metallic", new[] { "金属度", "Metallic" } }, { "_Roughness", new[] { "粗糙度", "Roughness" } },
            { "_OcclusionStrength", new[] { "遮蔽强度", "Occlusion Strength" } },
            { "_DiffRampMap", new[] { "漫反射色带", "Diffuse Ramp" } }, { "_UseDiffRamp", new[] { "使用漫反射色带", "Use Diffuse Ramp" } },
            { "_RampRow", new[] { "色带纵坐标", "Ramp Row" } },
            { "_ShadowColor", new[] { "阴影颜色", "Shadow Color" } }, { "_ShadowThreshold", new[] { "明暗分界", "Shadow Threshold" } },
            { "_ShadowSoftness", new[] { "明暗过渡", "Shadow Softness" } }, { "_ReceiveShadows", new[] { "接收实时阴影", "Receive Shadows" } },
            { "_DirectIntensity", new[] { "直接光强度", "Direct Intensity" } }, { "_IndirectIntensity", new[] { "环境光强度", "Indirect Intensity" } },
            { "_SDFLightmap", new[] { "面部 SDF", "Face SDF" } }, { "_SDFMask", new[] { "面部 SDF 遮罩", "Face SDF Mask" } },
            { "_FaceShadowSoftness", new[] { "面部阴影过渡", "Face Shadow Softness" } }, { "_FaceShadowOffset", new[] { "面部阴影偏移", "Face Shadow Offset" } },
            { "_FaceGeometryBlend", new[] { "面部几何明暗混合", "Face Geometry Blend" } },
            { "_FaceSDFChannelMode", new[] { "面部 SDF 通道模式", "Face SDF Channel Mode" } }, { "_FaceSDFGooCenter", new[] { "面部 SDF Goo 中心", "Face SDF Goo Center" } },
            { "_FaceSDFGooSharpness", new[] { "面部 SDF Goo 锐度", "Face SDF Goo Sharpness" } }, { "_FaceSDFForwardSign", new[] { "面部 SDF 前向符号", "Face SDF Forward Sign" } },
            { "_SpecRampMap", new[] { "高光色带", "Specular Ramp" } }, { "_UseSpecRamp", new[] { "使用高光色带", "Use Specular Ramp" } },
            { "_SpecColor", new[] { "高光颜色", "Specular Color" } }, { "_SpecularStrength", new[] { "高光强度", "Specular Strength" } },
            { "_Anisotropy", new[] { "各向异性", "Anisotropy" } }, { "_AnisoShift", new[] { "各向异性偏移", "Anisotropy Shift" } },
            { "_HairHighlightMap", new[] { "头发高光贴图", "Hair Highlight Map" } }, { "_HairHighlightStrength", new[] { "头发高光强度", "Hair Highlight Strength" } },
            { "_HairStrokeMap", new[] { "头发 Stroke 贴图", "Hair Stroke Map" } }, { "_HairStrokeScale", new[] { "头发 Stroke 强度", "Hair Stroke Scale" } },
            { "_HairAnisoDirection", new[] { "头发各向异性方向", "Hair Anisotropy Direction" } }, { "_HairAnisoIntensity", new[] { "头发各向异性强度", "Hair Anisotropy Intensity" } },
            { "_HairSpecularLUT", new[] { "头发高光 LUT", "Hair Specular LUT" } }, { "_HairSpecularLUTStrength", new[] { "头发 LUT 强度", "Hair LUT Strength" } },
            { "_HairLineMap", new[] { "头发高光线条", "Hair Specular Line" } }, { "_HairLineAmount", new[] { "头发线条数量", "Hair Line Amount" } },
            { "_HairLineValue", new[] { "头发线条位置", "Hair Line Value" } }, { "_HairLineRange", new[] { "头发线条范围", "Hair Line Range" } }, { "_HairLineIntensity", new[] { "头发线条强度", "Hair Line Intensity" } },
            { "_EyeParallax", new[] { "眼睛视差", "Eye Parallax" } }, { "_EyeMatcap", new[] { "眼睛 MatCap", "Eye MatCap" } },
            { "_EyeMatcapStrength", new[] { "眼睛 MatCap 强度", "Eye MatCap Strength" } },
            { "_EyeMatcapNormalScale", new[] { "眼睛 MatCap 法线比例", "Eye MatCap Normal Scale" } }, { "_EyeHighlightColor", new[] { "眼睛高光颜色", "Eye Highlight Color" } },
            { "_EyeHighlightStrength", new[] { "眼睛高光强度", "Eye Highlight Strength" } }, { "_EyeScatteringColor", new[] { "眼睛散射颜色", "Eye Scattering Color" } }, { "_EyeScatteringStrength", new[] { "眼睛散射强度", "Eye Scattering Strength" } },
            { "_EmissionMap", new[] { "自发光贴图", "Emission Map" } }, { "_EmissionColor", new[] { "自发光颜色", "Emission Color" } },
            { "_EmissionStrength", new[] { "自发光强度", "Emission Strength" } },
            { "_RimColor", new[] { "边缘光颜色", "Rim Color" } }, { "_RimPower", new[] { "边缘光收缩", "Rim Power" } }, { "_RimStrength", new[] { "边缘光强度", "Rim Strength" } },
            { "_MatcapMap", new[] { "材质 MatCap", "Material MatCap" } }, { "_MatcapColor", new[] { "材质 MatCap 颜色", "Material MatCap Color" } }, { "_MatcapStrength", new[] { "材质 MatCap 强度", "Material MatCap Strength" } },
            { "_Iridescence", new[] { "虹彩强度", "Iridescence" } }, { "_IridescencePower", new[] { "虹彩锐度", "Iridescence Power" } },
            { "_SkinSSSColor", new[] { "皮肤次表面颜色", "Skin SSS Color" } }, { "_SkinSSSStrength", new[] { "皮肤次表面强度", "Skin SSS Strength" } }, { "_SkinSSSRange", new[] { "皮肤次表面范围", "Skin SSS Range" } },
            { "_ExternalSelfShadow", new[] { "外部自阴影", "External Self Shadow" } }, { "_ExternalScreenRim", new[] { "外部屏幕边缘光", "External Screen Rim" } },
            { "_ExternalHairShadow", new[] { "外部头发投影", "External Hair Shadow" } }, { "_ExternalGI", new[] { "外部间接光", "External GI" } },
            { "_Surface", new[] { "表面模式", "Surface" } }, { "_AlphaClip", new[] { "透明裁剪", "Alpha Clip" } }, { "_Cutoff", new[] { "裁剪阈值", "Cutoff" } },
            { "_Cull", new[] { "剔除模式", "Culling" } }, { "_DebugMode", new[] { "调试视图", "Debug View" } }
        };

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] materialProperties)
        {
            editor = materialEditor;
            properties.Clear();
            foreach (MaterialProperty property in materialProperties) properties[property.name] = property;
            bool oldWide = EditorGUIUtility.wideMode;
            int oldIndent = EditorGUI.indentLevel;
            EditorGUIUtility.wideMode = true;
            try
            {
                Header();
                EditorGUI.BeginChangeCheck();
                Section(0, "基础色与表面", "Base & Surface", true, () =>
                {
                    Property("_MaterialType"); Texture("_BaseMap", "_BaseColor");
                    if (properties.TryGetValue("_BaseMap", out MaterialProperty map)) editor.TextureScaleOffsetProperty(map);
                    EditorGUI.BeginChangeCheck();
                    Property("_Surface"); Property("_AlphaClip");
                    if (EditorGUI.EndChangeCheck()) ValidateTargets(true);
                    Property("_Cutoff"); Property("_Cull");
                });
                Section(1, "法线与打包通道", "Normal & Packed Data", true, () =>
                {
                    Texture("_BumpMap", "_BumpScale"); Property("_NormalEncoding");
                    EditorGUILayout.HelpBox(T("RawRG 用于原始 RG/BA 法线数据，贴图应按线性 Default 导入；UnityNormal 用于 Unity Normal Map。", "Use RawRG for raw RG/BA data imported as linear Default textures; use UnityNormal for Unity Normal Map imports."), MessageType.None);
                    Texture("_PackedMap"); Property("_UsePackedMap");
                    EditorGUILayout.LabelField(T("P：R 金属度 · G 反射率 · B AO · A 光滑度", "P: R metallic · G reflectivity · B AO · A smoothness"), EditorStyles.wordWrappedMiniLabel);
                    EditorGUILayout.LabelField(T("头发 P.R 用于软法线混合，不作金属度。", "Hair P.R blends the soft normal and is not metallic."), EditorStyles.wordWrappedMiniLabel);
                    Property("_Metallic"); Property("_Roughness"); Property("_OcclusionStrength");
                });
                Section(2, "漫反射与阴影", "Diffuse & Shadow", true, () =>
                {
                    Texture("_DiffRampMap"); Property("_UseDiffRamp"); Property("_RampRow");
                    Property("_ShadowColor"); Property("_ShadowThreshold"); Property("_ShadowSoftness");
                    Property("_ReceiveShadows"); Property("_DirectIntensity"); Property("_IndirectIntensity");
                    Texture("_SkinShadowLUT", "_SkinLutStrength"); Property("_SkinLutLayout"); Property("_SkinLutFlipY");
                });
                Section(3, "面部 SDF", "Face SDF", IsType(2), () =>
                {
                    Texture("_SDFLightmap"); Texture("_SDFMask"); Texture("_FaceHighlightMap");
                    Property("_FaceHighlightRange"); Property("_FaceHighlightStrength");
                    Property("_FaceShadowSoftness"); Property("_FaceShadowOffset"); Property("_FaceGeometryBlend");
                    Property("_FaceSDFChannelMode"); Property("_FaceSDFGooCenter"); Property("_FaceSDFGooSharpness"); Property("_FaceSDFForwardSign");
                    EditorGUILayout.HelpBox(T("头部方向由角色绑定组件更新；SDF 不代替头发的独立投影。", "Head axes are updated by the character binding component. SDF does not replace a separate hair-shadow pass."), MessageType.Info);
                });
                Section(4, "高光与头发", "Specular & Hair", true, () =>
                {
                    Texture("_SpecRampMap"); Property("_UseSpecRamp"); Property("_SpecRampStrength"); Property("_SpecColor"); Property("_SpecularStrength");
                    Property("_Anisotropy"); Property("_AnisoShift"); Texture("_HairHighlightMap", "_HairHighlightStrength");
                    Texture("_HairStrokeMap", "_HairStrokeScale"); Property("_HairAnisoDirection"); Property("_HairAnisoIntensity");
                    Texture("_HairSpecularLUT", "_HairSpecularLUTStrength");
                    Texture("_HairLineMap"); Property("_HairLineAmount"); Property("_HairLineValue"); Property("_HairLineRange"); Property("_HairLineIntensity");
                    Property("_HairSecondShift"); Property("_HairSecondRoughness"); Property("_HairSecondStrength"); Property("_HairSecondColor");
                });
                Section(5, "眼睛与自发光", "Eye & Emission", IsType(4), () =>
                {
                    Property("_EyeParallax"); Texture("_EyeMatcap", "_EyeMatcapStrength");
                    Property("_EyeMatcapNormalScale"); Property("_EyeHighlightColor"); Property("_EyeHighlightStrength");
                    Property("_EyeScatteringColor"); Property("_EyeScatteringStrength");
                    Texture("_EmissionMap", "_EmissionColor"); Property("_EmissionStrength");
                });
                Section(6, "材质边缘光", "Material Rim", false, () =>
                {
                    Property("_RimColor"); Property("_RimPower"); Property("_RimStrength");
                    Texture("_MatcapMap", "_MatcapColor"); Property("_MatcapStrength");
                    Property("_Iridescence"); Property("_IridescencePower");
                    Property("_SkinSSSColor"); Property("_SkinSSSStrength"); Property("_SkinSSSRange");
                });
                Section(7, "独立渲染扩展接口", "Renderer Extension Inputs", false, () =>
                {
                    EditorGUILayout.HelpBox(T("这些输入默认关闭，需要外部发布器。仅开启数值不会生成自阴影、屏幕边缘光或头发投影；请查看 Documentation~/FeatureIntegration.md。", "These inputs default to off and require an external publisher. A weight alone does not generate self shadows, screen rims, or hair shadows. See Documentation~/FeatureIntegration.md."), MessageType.Info);
                    foreach (string name in Groups[7]) Property(name);
                });
                Section(8, "渲染与调试", "Rendering & Debug", false, () =>
                {
                    Property("_DebugMode"); editor.EnableInstancingField(); editor.RenderQueueField();
                    if (GUILayout.Button(T("根据表面模式同步混合与队列", "Synchronize blend state and queue")))
                    {
                        editor.RegisterPropertyChangeUndo("Endfield rendering state"); ValidateTargets(true);
                    }
                });
                if (EditorGUI.EndChangeCheck()) ValidateTargets(false);
            }
            finally
            {
                EditorGUIUtility.wideMode = oldWide;
                EditorGUI.indentLevel = oldIndent;
                EditorGUI.showMixedValue = false;
            }
        }

        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            EndfieldMaterialUtility.Validate(material, true);
        }

        public override void ValidateMaterial(Material material) => EndfieldMaterialUtility.Validate(material);

        private void ValidateTargets(bool queue)
        {
            foreach (UnityEngine.Object target in editor.targets)
                if (target is Material material) EndfieldMaterialUtility.Validate(material, queue);
        }

        private bool IsType(int value) => properties.TryGetValue("_MaterialType", out MaterialProperty type) && (type.hasMixedValue || Mathf.RoundToInt(type.floatValue) == value);

        private void Header()
        {
            Rect rect = EditorGUILayout.GetControlRect(false, 32);
            EditorGUI.DrawRect(rect, EditorGUIUtility.isProSkin ? new Color(.12f, .14f, .17f) : new Color(.86f, .88f, .90f));
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 4, rect.height), new Color(.24f, .54f, .88f));
            GUI.Label(new Rect(rect.x + 12, rect.y + 7, rect.width - 90, 20), T("HoShader 终末地 URP", "HoShader Endfield URP"), EditorStyles.boldLabel);
            if (GUI.Button(new Rect(rect.xMax - 67, rect.y + 5, 62, 22), English ? "EN / 中" : "中 / EN", EditorStyles.miniButton))
                EditorPrefs.SetBool(LanguageKey, !English);
        }

        private void Section(int group, string zh, string en, bool defaultOpen, Action draw)
        {
            string key = "HoShader.ZMDGUI." + group;
            bool open = SessionState.GetBool(key, defaultOpen);
            EditorGUILayout.Space(3);
            Rect rect = EditorGUILayout.GetControlRect(false, 24);
            EditorGUI.DrawRect(rect, EditorGUIUtility.isProSkin ? new Color(.235f, .235f, .235f) : new Color(.86f, .86f, .86f));
            Rect fold = new Rect(rect.x + 5, rect.y + 3, rect.width - 34, 18);
            open = EditorGUI.Foldout(fold, open, T(zh, en), true, EditorStyles.foldoutHeader);
            if (GUI.Button(new Rect(rect.xMax - 25, rect.y + 3, 22, 18), "⋮", EditorStyles.miniButton))
            {
                var menu = new GenericMenu();
                menu.AddItem(new GUIContent(T("重置本组", "Reset section")), false, () => ResetGroup(group));
                menu.ShowAsContext();
            }
            SessionState.SetBool(key, open);
            if (open) using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) draw();
        }

        private GUIContent Label(MaterialProperty property)
        {
            string label = Labels.TryGetValue(property.name, out string[] pair) ? pair[English ? 1 : 0] : property.displayName;
            return new GUIContent(label, property.name);
        }

        private void Property(string name)
        {
            if (properties.TryGetValue(name, out MaterialProperty property)) editor.ShaderProperty(property, Label(property));
        }

        private void Texture(string name, string companion = null)
        {
            if (!properties.TryGetValue(name, out MaterialProperty map)) return;
            MaterialProperty extra = null;
            if (companion != null) properties.TryGetValue(companion, out extra);
            if (extra != null && (extra.propertyType == ShaderPropertyType.Float || extra.propertyType == ShaderPropertyType.Range))
            {
                editor.TexturePropertySingleLine(Label(map), map);
                Property(companion);
            }
            else editor.TexturePropertySingleLine(Label(map), map, extra);
        }

        private void ResetGroup(int group)
        {
            editor.RegisterPropertyChangeUndo("Reset Endfield material section");
            foreach (UnityEngine.Object target in editor.targets)
            {
                if (!(target is Material material)) continue;
                var defaults = new Material(material.shader) { hideFlags = HideFlags.HideAndDontSave };
                try
                {
                    foreach (string name in Groups[group])
                    {
                        if (!material.HasProperty(name) || !properties.TryGetValue(name, out MaterialProperty property)) continue;
                        switch (property.propertyType)
                        {
                            case ShaderPropertyType.Color: material.SetColor(name, defaults.GetColor(name)); break;
                            case ShaderPropertyType.Vector: material.SetVector(name, defaults.GetVector(name)); break;
                            case ShaderPropertyType.Texture:
                                material.SetTexture(name, defaults.GetTexture(name));
                                material.SetTextureScale(name, defaults.GetTextureScale(name));
                                material.SetTextureOffset(name, defaults.GetTextureOffset(name));
                                break;
                            default: material.SetFloat(name, defaults.GetFloat(name)); break;
                        }
                    }
                    EndfieldMaterialUtility.Validate(material, group == 0);
                    EditorUtility.SetDirty(material);
                }
                finally { UnityEngine.Object.DestroyImmediate(defaults); }
            }
            editor.Repaint();
        }
    }
}
