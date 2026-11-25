using System;
using System.Linq;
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
        private const string StatePrefix = "HoShader.SkinURP.Skin.";

        private static readonly Color SectionAccent = new Color(0.24f, 0.54f, 0.88f);
        private static readonly string[] OcclusionSourcesChinese = { "AO 贴图 R", "主色贴图 A" };
        private static readonly string[] OcclusionSourcesEnglish = { "AO Map R", "Base Map Alpha" };
        private static readonly string[] CullModesChinese = { "关闭", "正面", "背面" };
        private static readonly string[] CullModesEnglish = { "Off", "Front", "Back" };
        private static readonly string[] OutlineUnitsChinese = { "像素（px）", "世界米（m）", "物体单位（×0.01）" };
        private static readonly string[] OutlineUnitsEnglish = { "Pixels (px)", "World Meters (m)", "Object Units (x0.01)" };
        private static readonly string[] OutlineNormalsChinese = { "网格法线", "UV2 平滑法线", "Ho GeometryData" };
        private static readonly string[] OutlineNormalsEnglish = { "Mesh Normal", "UV2 Smooth Normal", "Ho GeometryData" };
        private static readonly string[] OutlineCorrectionChinese = { "网格法线", "顶点 R 宽度", "顶点 RGB 方向与 A 宽度", "Ho GeometryData" };
        private static readonly string[] OutlineCorrectionEnglish = { "Mesh Normal", "Vertex R Width", "Vertex RGB Direction and A Width", "Ho GeometryData" };

        private GUIStyle inspectorTitleStyle;
        private GUIStyle sectionTitleStyle;
        private bool isEnglish;

        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            isEnglish = EditorPrefs.GetBool(LanguagePreference, false);
            DrawInspectorHeader(editor);
            EditorGUI.BeginChangeCheck();
            DrawSurface(editor, properties);
            DrawSurfaceInputs(editor, properties);
            DrawOcclusion(editor, properties);
            DrawLighting(editor, properties);
            DrawEnvironment(editor, properties);
            DrawShadow(editor, properties);
            DrawSpecular(editor, properties);
            DrawFace(editor, properties);
            DrawEmission(editor, properties);
            DrawTension(editor, properties);
            DrawOutline(editor, properties);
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

            if (material.HasProperty("_AlphaClip"))
            {
                bool cutout = Enabled(material, "_AlphaClip");
                SetLocalKeyword(material, "_ALPHATEST_ON", cutout);
                string oldType = material.GetTag("RenderType", false);
                string newType = cutout ? "TransparentCutout" : "Opaque";
                if (oldType != newType)
                {
                    // Move only the prior mode's default queue; preserve authored queue overrides.
                    int oldQueue = oldType == "TransparentCutout" ? (int)RenderQueue.AlphaTest : (int)RenderQueue.Geometry;
                    bool defaultQueue = material.renderQueue < 0 || material.renderQueue == oldQueue;
                    material.SetOverrideTag("RenderType", newType);
                    if (defaultQueue)
                        material.renderQueue = (int)(cutout ? RenderQueue.AlphaTest : RenderQueue.Geometry);
                }
            }

            if (material.HasProperty("_UseSmoothnessMap"))
            {
                float assigned = HasTexture(material, "_SmoothnessMap") ? 1f : 0f;
                if (material.GetFloat("_UseSmoothnessMap") != assigned)
                    material.SetFloat("_UseSmoothnessMap", assigned);
            }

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

            if (material.HasProperty("_OutlineEnabled"))
            {
                bool outline = Enabled(material, "_OutlineEnabled");
                int unit = Mathf.RoundToInt(material.GetFloat("_OutlineWidthMode"));
                bool objectWidth = unit == 2;
                bool biasOnly = objectWidth && !Enabled(material, "_OutlineDeleteMesh") && material.GetFloat("_OutlineZBias") != 0f;
                outline &= material.GetFloat(unit == 1 ? "_OutlineWidthMeters" : "_OutlineWidth") > 0f || biasOnly;
                bool geometryData = objectWidth ? material.GetFloat("_OutlineVertexR2Width") > 2.5f : material.GetFloat("_OutlineNormalSource") > 1.5f;
                SetLocalKeyword(material, "_HO_GD_OUTLINE", outline && geometryData);
                SetPass(material, "SRPDefaultUnlit", outline);
                SetPass(material, "HoGeometryBufferOutlineNormalDepth", outline);
            }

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
                MaterialProperty clip = FindProperty("_AlphaClip", properties);
                editor.ShaderProperty(clip, Label("启用裁切", "Enable Alpha Clip"));
                using (new EditorGUI.DisabledScope(!IsOnOrMixed(clip)))
                {
                    var clipped = ApplicableProperties(clip, properties, material => Enabled(material, "_AlphaClip"));
                    editor.TexturePropertySingleLine(Label("覆盖贴图（R）", "Coverage Map (R)",
                        "线性 R 乘主色颜色 Alpha；共享主色 UV。主色贴图 Alpha 仍独立用于 AO。",
                        "Linear R times base color alpha, using base map UV. Base map alpha remains independent AO."),
                        FindProperty("_CoverageMap", clipped));
                    DrawProperty(editor, clipped, "_Cutoff", "裁切阈值", "Alpha Cutoff");
                }
            }
        }

        private void DrawSurfaceInputs(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (!DrawSectionHeader("surfaceInputs", true, "表面输入", "Surface Inputs"))
                    return;

                editor.TexturePropertySingleLine(Label("法线贴图", "Normal Map"), FindProperty("_BumpMap", properties),
                    FindProperty("_BumpScale", properties));
                MaterialProperty smoothnessMap = FindProperty("_SmoothnessMap", properties);
                DrawTextureRow(editor, Label("光滑度贴图（R）", "Smoothness Map (R)"), smoothnessMap, null, showTransform: true);
                var withMap = smoothnessMap.targets.OfType<Material>().Where(material => HasTexture(material, "_SmoothnessMap")).ToArray();
                if (withMap.Length != smoothnessMap.targets.Length)
                    DrawProperty(editor, withMap.Length == 0 ? properties : MaterialEditor.GetMaterialProperties(
                        smoothnessMap.targets.OfType<Material>().Where(material => !HasTexture(material, "_SmoothnessMap")).ToArray()),
                        "_Smoothness", "光滑度", "Smoothness");
                if (withMap.Length > 0)
                    DrawProperty(editor, withMap.Length == smoothnessMap.targets.Length ? properties : MaterialEditor.GetMaterialProperties(withMap),
                        "_SmoothnessMapScale", "贴图倍率", "Map Multiplier");
            }
        }

        private void DrawOcclusion(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (!DrawSectionHeader("ao", true, "环境遮挡（AO）", "Ambient Occlusion (AO)"))
                    return;

                MaterialProperty source = FindProperty("_OcclusionSource", properties);
                DrawPopup(editor, source, Text("AO 来源", "AO Source"),
                    isEnglish ? OcclusionSourcesEnglish : OcclusionSourcesChinese);
                if (source.hasMixedValue || source.floatValue < 0.5f)
                {
                    MaterialProperty occlusion = FindProperty("_OcclusionMap", ApplicableProperties(source, properties,
                        material => material.GetFloat("_OcclusionSource") < 0.5f));
                    editor.TexturePropertySingleLine(Label("AO 贴图", "AO Map", "线性 R 通道，白色为无遮蔽。",
                        "Linear visibility in R. White is unoccluded."), occlusion);
                    if (HasSrgbTexture(occlusion))
                        EditorGUILayout.HelpBox(Text("AO 贴图是线性数据，请在纹理导入设置中关闭 sRGB。",
                            "AO Map uses linear data. Disable sRGB on the texture."), MessageType.Warning);
                }
                DrawProperty(editor, properties, "_OcclusionStrength", "AO 强度", "AO Strength");
                MaterialProperty realtimeStrength = FindProperty("_RealtimeAOStrength", properties);
                editor.ShaderProperty(realtimeStrength, Label("Ho 实时 AO 强度", "Ho Realtime AO Strength"));
                using (new EditorGUI.DisabledScope(!realtimeStrength.hasMixedValue && realtimeStrength.floatValue <= 0f))
                {
                    var realtime = ApplicableProperties(realtimeStrength, properties, material => material.GetFloat("_RealtimeAOStrength") > 0f);
                    DrawTextureRow(editor, Label("Ho 实时 AO 遮罩（R）", "Ho Realtime AO Mask (R)",
                        "使用主色 UV。白色参与，黑色不参与；不改变烘焙 AO 或管线 SSAO。",
                        "Uses base UV. White participates and black excludes; baked AO and pipeline SSAO are independent."),
                        FindProperty("_RealtimeAOMask", realtime), null, false);
                    DrawProperty(editor, realtime, "_RealtimeAOContrast", "Ho 实时 AO 对比度", "Ho Realtime AO Contrast");
                    DrawProperty(editor, realtime, "_RealtimeAOLevel", "Ho 实时 AO 等级", "Ho Realtime AO Level");
                }
            }
        }

        private void DrawLighting(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (!DrawSectionHeader("lighting", true, "灯光与阴影", "Lighting & Shadows"))
                    return;

                DrawProperty(editor, properties, "_MainLightStrength", "主光强度", "Main Light Strength");
                DrawProperty(editor, properties, "_ReceiveShadows", "接收阴影", "Receive Shadows");
            }
        }

        private void DrawEnvironment(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (!DrawSectionHeader("environment", true, "环境照明", "Environment Lighting"))
                    return;

                DrawProperty(editor, properties, "_EnvironmentDiffuseStrength", "环境漫反射", "Environment Diffuse");
                DrawProperty(editor, properties, "_EnvironmentReflectionStrength", "环境反射", "Environment Reflection");
                DrawProperty(editor, properties, "_IndirectStrength", "环境总倍率（兼容）", "Environment Multiplier (Legacy)");
            }
        }

        private void DrawShadow(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (!DrawSectionHeader("shadow", true, "阴影响应", "Shadow Response"))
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
            }
        }

        private void DrawSpecular(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (!DrawSectionHeader("specular", true, "皮肤高光", "Skin Specular"))
                    return;

                editor.ShaderProperty(FindProperty("_SpecularStrength", properties), Label("非金属 F0 倍率", "Dielectric F0 Weight",
                    "将基准 F0 0.04 乘以此倍率。该结果用于直射高光、环境反射及 Ho 表面反射率。",
                    "Multiplies the reference F0 of 0.04 for direct specular, environment reflections, and Ho surface reflectance."));
                DrawProperty(editor, properties, "_DirectSpecularStrength", "直接高光强度", "Direct Specular Strength");
            }
        }

        private void DrawFace(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (!DrawSectionHeader("family.faceSdf", true, "脸部 SDF", "Face SDF"))
                    return;

                MaterialProperty useFace = FindProperty(UseFaceProperty, properties);
                editor.ShaderProperty(useFace, Label("启用脸部 SDF", "Enable Face SDF"));
                var faceProperties = ApplicableProperties(useFace, properties, material => Enabled(material, UseFaceProperty));
                MaterialProperty faceMap = FindProperty(FaceMapProperty, faceProperties);
                using (new EditorGUI.DisabledScope(!IsOnOrMixed(useFace)))
                {
                    editor.TexturePropertySingleLine(Label("脸部 SDF 贴图", "Face SDF Map",
                        "线性 RGBA。R、G 提供漫反射等级，B 编码漫反射法线方向，A 保留。",
                        "Linear RGBA. R and G provide the diffuse grade, B encodes the diffuse normal direction, and A is reserved."), faceMap);
                    DrawProperty(editor, faceProperties, "_FaceGeometryBlend", "几何明暗混合", "Blend With Geometry");
                }

                if (HasSrgbTexture(faceMap))
                    EditorGUILayout.HelpBox(Text("脸部 SDF 是线性 RGBA 数据，请在纹理导入设置中关闭 sRGB。",
                        "Face SDF uses linear RGBA data. Disable sRGB on the texture."), MessageType.Warning);
                if (HasEnabledFaceWithoutMap(faceMap))
                    EditorGUILayout.HelpBox(Text("指定 SDF 贴图后使用脸部明暗。当前使用几何明暗。",
                        "Face SDF uses geometry lighting until an SDF texture is assigned."), MessageType.Info);
            }
        }

        private void DrawEmission(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (!DrawSectionHeader("emission", false, "自发光", "Emission"))
                    return;
                MaterialProperty enabled = FindProperty("_UseEmission", properties);
                editor.ShaderProperty(enabled, Label("启用自发光", "Enable Emission"));
                using (new EditorGUI.DisabledScope(!IsOnOrMixed(enabled)))
                {
                    var emission = ApplicableProperties(enabled, properties, material => Enabled(material, "_UseEmission"));
                    DrawTextureRow(editor, Label("自发光贴图（RGBA）", "Emission Map (RGBA)",
                        "RGB 为辐射颜色；贴图 A 与颜色 A 共同控制权重。使用独立 UV0 缩放偏移。",
                        "RGB is radiance; map A and color A multiply its weight. Uses its own UV0 tiling and offset."),
                        FindProperty("_EmissionMap", emission), FindProperty("_EmissionColor", emission), showTransform: true);
                    DrawProperty(editor, emission, "_EmissionMainStrength", "主色影响", "Albedo Influence");
                }
            }
        }

        private void DrawTension(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (!DrawSectionHeader("tension", false, "张力", "Tension"))
                    return;

                MaterialProperty tension = FindProperty(TensionProperty, properties);
                editor.ShaderProperty(tension, Label("启用 Ho 张力", "Enable Ho Tension"));
                using (new EditorGUI.DisabledScope(!IsOnOrMixed(tension)))
                {
                    var tensionProperties = ApplicableProperties(tension, properties, material => Enabled(material, TensionProperty));
                    DrawProperty(editor, tensionProperties, "_HoTesionStrength", "张力强度", "Tension Strength");
                    DrawTensionTarget(editor, tensionProperties, Text("拉伸", "Stretch"), "_HoTesionStretch");
                    DrawTensionTarget(editor, tensionProperties, Text("挤压", "Compression"), "_HoTesionCompression");
                }
            }
        }

        private void DrawOutline(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (!DrawSectionHeader("outline", false, "描边", "Outline"))
                    return;

                MaterialProperty enabled = FindProperty("_OutlineEnabled", properties);
                editor.ShaderProperty(enabled, Label("启用描边", "Enable Outline"));
                using (new EditorGUI.DisabledScope(!IsOnOrMixed(enabled)))
                {
                    var outlineProperties = ApplicableProperties(enabled, properties, material => Enabled(material, "_OutlineEnabled"));
                    MaterialProperty unit = FindProperty("_OutlineWidthMode", outlineProperties);
                    DrawPopup(editor, unit, Text("宽度单位", "Width Unit"), isEnglish ? OutlineUnitsEnglish : OutlineUnitsChinese);
                    if (unit.hasMixedValue || unit.floatValue < 0.5f)
                        DrawProperty(editor, ApplicableProperties(unit, outlineProperties,
                            material => !Enabled(material, "_OutlineWidthMode")), "_OutlineWidth", "宽度（px）", "Width (px)");
                    if (unit.hasMixedValue || unit.floatValue > 0.5f && unit.floatValue < 1.5f)
                        DrawProperty(editor, ApplicableProperties(unit, outlineProperties,
                            material => Mathf.RoundToInt(material.GetFloat("_OutlineWidthMode")) == 1), "_OutlineWidthMeters", "宽度（m）", "Width (m)");
                    if (unit.hasMixedValue || unit.floatValue > 1.5f)
                    {
                        var objectProperties = ApplicableProperties(unit, outlineProperties,
                            material => Mathf.RoundToInt(material.GetFloat("_OutlineWidthMode")) == 2);
                        DrawProperty(editor, objectProperties, "_OutlineWidth", "宽度（物体单位 ×0.01）", "Width (Object Units x0.01)");
                        DrawProperty(editor, objectProperties, "_OutlineFixWidth", "相机距离影响", "Camera Distance Influence");
                        DrawPopup(editor, FindProperty("_OutlineVertexR2Width", objectProperties), Text("方向与宽度修正", "Direction and Width Correction"),
                            isEnglish ? OutlineCorrectionEnglish : OutlineCorrectionChinese);
                        DrawTextureRow(editor, Label("宽度遮罩（R）", "Width Mask (R)",
                            "使用主色 UV，线性重复采样。", "Uses base UV with linear repeat sampling."), FindProperty("_OutlineWidthMask", objectProperties), null, false);
                        DrawProperty(editor, objectProperties, "_OutlineZBias", "视线偏移（物体单位）", "View Bias (Object Units)");
                        DrawTextureRow(editor, Label("偏移遮罩（R）", "Bias Mask (R)"), FindProperty("_OutlineZBiasMask", objectProperties), null, false);
                        DrawProperty(editor, objectProperties, "_OutlineDeleteMesh", "裁剪零宽度壳面", "Clip Zero Width Shell");
                    }
                    DrawProperty(editor, outlineProperties, "_OutlineColor", "描边颜色", "Outline Color");
                    DrawTextureRow(editor, Label("描边颜色贴图（RGB）", "Outline Color Map (RGB)"),
                        FindProperty("_OutlineColorMap", outlineProperties), null, true);
                    DrawProperty(editor, outlineProperties, "_OutlineBaseColorWeight", "主色混合", "Base Color Influence");
                    if (unit.hasMixedValue || unit.floatValue < 1.5f)
                    {
                        var projectedProperties = ApplicableProperties(unit, outlineProperties,
                            material => material.GetFloat("_OutlineWidthMode") < 1.5f);
                        editor.ShaderProperty(FindProperty("_OutlineDepthBias", projectedProperties), Label("深度偏移（m）", "Depth Bias (m)",
                            "正值沿视线推远壳面。", "Positive values move the shell away from the camera."));
                        DrawTextureRow(editor, Label("宽度与深度遮罩（RG）", "Width and Depth Mask (RG)",
                            "线性数据。R 乘宽度，G 乘深度偏移。",
                            "Linear data. R multiplies width and G multiplies depth bias."),
                            FindProperty("_OutlineMask", projectedProperties), FindProperty("_OutlineMaskStrength", projectedProperties), showTransform: true);
                        DrawPopup(editor, FindProperty("_OutlineNormalSource", projectedProperties), Text("法线来源", "Normal Source"),
                            isEnglish ? OutlineNormalsEnglish : OutlineNormalsChinese);
                    }
                }
            }
        }

        private void DrawHo(MaterialEditor editor, MaterialProperty[] properties)
        {
            MaterialProperty thinness = FindProperty("_HoSurfaceThickness", properties, false);
            MaterialProperty semanticWeight = FindProperty("_HoSemanticWeight", properties, false);
            MaterialProperty castShadows = FindProperty(HoCastShadowsProperty, properties, false);
            if (thinness == null && semanticWeight == null && castShadows == null)
                return;

            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (!DrawSectionHeader("hoIntegration", false, "Ho 集成", "Ho Integration"))
                    return;

                if (castShadows != null)
                    editor.ShaderProperty(castShadows, Label("接收 Ho 阴影", "Ho Cast Shadows"));

                if (thinness != null)
                {
                    EditorGUILayout.Space();
                    EditorGUILayout.LabelField(Text("次表面散射", "Subsurface Scattering"), EditorStyles.boldLabel);
                    editor.ShaderProperty(thinness, Label("SSS 薄度权重", "SSS Thinness Weight"));
                    using (new EditorGUI.DisabledScope(!thinness.hasMixedValue && thinness.floatValue <= 0f))
                    {
                        var sss = ApplicableProperties(thinness, properties, material => material.GetFloat("_HoSurfaceThickness") > 0f);
                        DrawProperty(editor, sss, SssProfileProperty, "SSS 配置 ID", "SSS Profile ID");
                        MaterialProperty map = FindProperty("_SSSThicknessMap", sss);
                        MaterialProperty scale = FindProperty("_HoSSSThicknessScale", sss);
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
                EditorGUILayout.Space(3f);
                EditorGUILayout.LabelField(Text("模板测试", "Stencil"), EditorStyles.boldLabel);
                DrawProperty(editor, properties, "_StencilRef", "参考值", "Reference");
                DrawProperty(editor, properties, "_StencilReadMask", "读取掩码", "Read Mask");
                DrawProperty(editor, properties, "_StencilWriteMask", "写入掩码", "Write Mask");
                DrawProperty(editor, properties, "_StencilComp", "比较", "Comparison");
                DrawProperty(editor, properties, "_StencilPass", "通过操作", "Pass Operation");
                DrawProperty(editor, properties, "_StencilFail", "失败操作", "Fail Operation");
                DrawProperty(editor, properties, "_StencilZFail", "深度失败操作", "Depth Fail Operation");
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

        private static MaterialProperty[] ApplicableProperties(MaterialProperty selector,
            MaterialProperty[] properties, Func<Material, bool> applies)
        {
            if (!selector.hasMixedValue)
                return properties;

            var applicable = selector.targets.OfType<Material>().Where(applies).ToArray();
            if (applicable.Length == 0 || applicable.Length == selector.targets.Length)
                return properties;

            return MaterialEditor.GetMaterialProperties(applicable);
        }

        private static void DrawPopup(MaterialEditor editor, MaterialProperty property, string label, string[] options)
        {
            bool previousMixed = EditorGUI.showMixedValue;
            EditorGUI.showMixedValue = property.hasMixedValue;
            EditorGUI.BeginChangeCheck();
            int selected = Mathf.Clamp(Mathf.RoundToInt(property.floatValue), 0, options.Length - 1);
            int index = EditorGUILayout.Popup(label, selected, options);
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
            GUI.changed = true;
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

        private static void SetPass(Material material, string lightMode, bool enabled)
        {
            if (material.GetShaderPassEnabled(lightMode) != enabled)
                material.SetShaderPassEnabled(lightMode, enabled);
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
