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

        private static readonly Dictionary<string, string[]> Labels = new Dictionary<string, string[]>
        {
            { "_MaterialType", new[] { "材质类型", "Material Type" } },
            { "_BaseMap", new[] { "基础色贴图", "Base Map" } }, { "_BaseColor", new[] { "基础色", "Base Color" } },
            { "_BumpMap", new[] { "法线贴图", "Normal Map" } }, { "_BumpScale", new[] { "法线强度", "Normal Strength" } },
            { "_NormalEncoding", new[] { "法线编码", "Normal Encoding" } },
            { "_RenderStateMode", new[] { "渲染状态模式", "Render State Mode" } },
            { "_SrcBlend", new[] { "RGB 源混合", "RGB Source Blend" } },
            { "_DstBlend", new[] { "RGB 目标混合", "RGB Destination Blend" } },
            { "_AlphaSrcBlend", new[] { "Alpha 源混合", "Alpha Source Blend" } },
            { "_AlphaDstBlend", new[] { "Alpha 目标混合", "Alpha Destination Blend" } },
            { "_ZWrite", new[] { "写入深度", "Depth Write" } },
            { "_ZTest", new[] { "深度测试", "Depth Test" } },
            { "_PackedMap", new[] { "打包贴图", "Packed Map" } }, { "_UsePackedMap", new[] { "使用打包贴图", "Use Packed Map" } },
            { "_Metallic", new[] { "金属度", "Metallic" } }, { "_Roughness", new[] { "粗糙度", "Roughness" } },
            { "_Reflectivity", new[] { "反射率（未使用 P 贴图时）", "Reflectivity (Without P Map)" } },
            { "_OcclusionStrength", new[] { "遮蔽强度", "Occlusion Strength" } },
            { "_DiffRampMap", new[] { "漫反射色带", "Diffuse Ramp" } }, { "_UseDiffRamp", new[] { "使用漫反射色带", "Use Diffuse Ramp" } },
            { "_RampRow", new[] { "色带纵坐标", "Ramp Row" } },
            { "_ShadowColor", new[] { "阴影颜色", "Shadow Color" } }, { "_ShadowThreshold", new[] { "明暗分界", "Shadow Threshold" } },
            { "_ShadowColorBrightness", new[] { "阴影颜色亮度", "Shadow Color Brightness" } },
            { "_ShadowColorSaturation", new[] { "阴影颜色饱和度", "Shadow Color Saturation" } },
            { "_ShadowDiffuseScale", new[] { "阴影分支强度", "Shadow Diffuse Scale" } },
            { "_DiffuseWrap", new[] { "镜头朝向漫反射包裹", "Camera Facing Diffuse Wrap" } },
            { "_ShadowSoftness", new[] { "明暗过渡", "Shadow Softness" } }, { "_ReceiveShadows", new[] { "接收实时阴影", "Receive Shadows" } },
            { "_DirectIntensity", new[] { "直接光强度", "Direct Intensity" } }, { "_IndirectIntensity", new[] { "环境光强度", "Indirect Intensity" } },
            { "_NativeIllumination", new[] { "原生 CP 光照（需要发布组件）", "Native CP Illumination (Requires Publisher)" } },
            { "_NativeAlphaPremultiply", new[] { "原生 Alpha 预乘", "Native Alpha Premultiply" } },
            { "_SDFLightmap", new[] { "面部 SDF", "Face SDF" } }, { "_SDFMask", new[] { "面部 SDF 遮罩", "Face SDF Mask" } },
            { "_SkinNative", new[] { "原生皮肤材质公式", "Native Skin Material Math" } },
            { "_SDFRimColor", new[] { "皮肤边缘底色色彩", "Skin Rim Albedo Color" } },
            { "_SkinRimOffScale", new[] { "身体边缘底色强度", "Body Rim Albedo Scale" } },
            { "_FaceRimOffScale", new[] { "面部边缘底色强度", "Face Rim Albedo Scale" } },
            { "_UseEmotionMap", new[] { "表情图集关键词", "Emotion Atlas Keyword" } },
            { "_EmotionMap", new[] { "表情图集 2×2", "Emotion Atlas 2×2" } },
            { "_EmotionIndex", new[] { "表情图集索引", "Emotion Atlas Index" } },
            { "_EmotionBlend", new[] { "表情混合", "Emotion Blend" } },
            { "_UseNativeHighlight", new[] { "原生高光贴图关键词", "Native Highlight Keyword" } },
            { "_HighlightMapVector", new[] { "原生高光 UV 偏移向量", "Native Highlight UV Offset" } },
            { "_FaceColorMask", new[] { "历史 CMM 副本", "Historical CMM Copy" } },
            { "_FaceLipMap", new[] { "原生 Highlight RGB（历史槽名）", "Native Highlight RGB (stable slot)" } },
            { "_FaceShadowSoftness", new[] { "面部阴影过渡", "Face Shadow Softness" } }, { "_FaceShadowOffset", new[] { "面部阴影偏移", "Face Shadow Offset" } },
            { "_FaceGeometryBlend", new[] { "面部几何明暗混合", "Face Geometry Blend" } },
            { "_FaceSDFChannelMode", new[] { "面部 SDF 通道模式", "Face SDF Channel Mode" } }, { "_FaceSDFGooCenter", new[] { "历史角度适配中心（Goo 来源）", "Historical Angle Center (Goo source)" } },
            { "_FaceSDFGooSharpness", new[] { "历史角度适配锐度（Goo 来源）", "Historical Angle Sharpness (Goo source)" } }, { "_FaceSDFForwardSign", new[] { "面部 SDF 前向符号", "Face SDF Forward Sign" } },
            { "_FaceLipStrength", new[] { "面部唇部高光强度", "Face Lip Highlight Strength" } }, { "_FaceLipViewOffset", new[] { "面部唇部视角偏移", "Face Lip View Offset" } }, { "_FaceLipLightFade", new[] { "面部唇部受光衰减", "Face Lip Light Fade" } },
            { "_FaceRimStrength", new[] { "面部 CMM 边缘光强度", "Face CMM Rim Strength" } }, { "_FaceRimWidth", new[] { "面部 CMM 边缘光宽度", "Face CMM Rim Width" } },
            { "_SpecRampMap", new[] { "高光色带", "Specular Ramp" } }, { "_UseSpecRamp", new[] { "使用高光色带", "Use Specular Ramp" } },
            { "_SpecColor", new[] { "高光颜色", "Specular Color" } }, { "_SpecularStrength", new[] { "高光强度", "Specular Strength" } },
            { "_ClearCoatMap", new[] { "清漆遮罩贴图", "Clear Coat Mask Map" } }, { "_ClearCoatMask", new[] { "清漆遮罩", "Clear Coat Mask" } }, { "_ClearCoatSmoothness", new[] { "清漆光滑度", "Clear Coat Smoothness" } },
            { "_ClothBroadStrength", new[] { "服装宽高光", "Cloth Broad Lobe" } }, { "_ClothBroadRoughness", new[] { "服装宽高光粗糙度", "Cloth Broad Roughness" } },
            { "_ClothAnisoStrength", new[] { "服装各向异性高光", "Cloth Anisotropic Lobe" } }, { "_ClothAnisoRoughness", new[] { "服装各向异性粗糙度", "Cloth Anisotropic Roughness" } }, { "_ClothAnisoDirection", new[] { "服装各向异性方向", "Cloth Anisotropic Direction" } }, { "_ClothRsStrength", new[] { "服装 RS 强度", "Cloth RS Strength" } },
            { "_Anisotropy", new[] { "各向异性", "Anisotropy" } }, { "_AnisoShift", new[] { "各向异性偏移", "Anisotropy Shift" } },
            { "_HairNative", new[] { "原生头发材质公式", "Native Hair Material Math" } },
            { "_SpecBumpScale", new[] { "高光法线强度", "Specular Normal Scale" } },
            { "_UseBumpMap", new[] { "使用漫反射法线", "Use Diffuse Normal" } }, { "_UseSpecBumpMap", new[] { "使用高光法线", "Use Specular Normal" } },
            { "_AnisotropyDirX", new[] { "原生各向异性轴 X", "Native Anisotropy Axis X" } },
            { "_AnisotropyValue", new[] { "主高光位移（映射至 -1~1）", "Primary Shift (Remapped to -1..1)" } },
            { "_AnisotropyValue2", new[] { "次高光位移（映射至 -1~1）", "Secondary Shift (Remapped to -1..1)" } },
            { "_AnisotropyRange2", new[] { "次高光范围", "Secondary Lobe Range" } }, { "_AnisotropyEdgeFade", new[] { "侧面高光衰减", "Anisotropy Edge Fade" } },
            { "_AnisotropyIntensity", new[] { "主高光强度", "Primary Lobe Intensity" } }, { "_AnisotropyColor2", new[] { "次高光颜色", "Secondary Lobe Color" } },
            { "_StrokeOn", new[] { "原生 Stroke 关键词", "Native Stroke Keyword" } }, { "_StrokeScale", new[] { "Stroke 位移强度", "Stroke Shift Scale" } },
            { "_SpecularLine", new[] { "原生 Line 关键词", "Native Line Keyword" } }, { "_UseLineMap", new[] { "使用 Line 贴图", "Use Line Map" } },
            { "_LineAmount", new[] { "原生线条数量", "Native Line Amount" } }, { "_LineValue", new[] { "原生线条位移", "Native Line Shift" } },
            { "_LineRange", new[] { "原生线条范围", "Native Line Range" } }, { "_LineIntensity", new[] { "原生线条强度", "Native Line Intensity" } },
            { "_LineSaturation", new[] { "原生线条饱和度", "Native Line Saturation" } },
            { "_HairHighlightMap", new[] { "头发高光贴图", "Hair Highlight Map" } }, { "_HairHighlightStrength", new[] { "头发高光强度", "Hair Highlight Strength" } },
            { "_HairStrokeMap", new[] { "头发 Stroke 贴图", "Hair Stroke Map" } }, { "_HairStrokeScale", new[] { "头发 Stroke 强度", "Hair Stroke Scale" } },
            { "_HairAnisoDirection", new[] { "头发各向异性方向", "Hair Anisotropy Direction" } }, { "_HairAnisoIntensity", new[] { "头发各向异性强度", "Hair Anisotropy Intensity" } },
            { "_HairSpecularLUT", new[] { "头发高光 LUT", "Hair Specular LUT" } }, { "_HairSpecularLUTStrength", new[] { "头发 LUT 强度", "Hair LUT Strength" } },
            { "_HairRSMap", new[] { "头发 RS 查找图", "Hair RS Lookup" } }, { "_HairRSStrength", new[] { "头发 RS 强度", "Hair RS Strength" } }, { "_HairRSGain", new[] { "头发 RS LUT 增益", "Hair RS LUT Gain" } }, { "_HairKajiyaFlatten", new[] { "头发圆柱法线压平", "Hair Cylinder Flatten" } }, { "_HairKajiyaPower", new[] { "头发 Kajiya 锐度", "Hair Kajiya Sharpness" } }, { "_HairKajiyaViewPower", new[] { "头发 Kajiya 视角锐度", "Hair Kajiya View Power" } }, { "_HairBackColor", new[] { "头发背光颜色", "Hair Backlight Color" } }, { "_HairBackStrength", new[] { "头发背光强度", "Hair Backlight Strength" } }, { "_HairSphereNormalStrength", new[] { "头发球形法线", "Hair Sphere Normal" } },
            { "_HairLineMap", new[] { "头发高光线条", "Hair Specular Line" } }, { "_HairLineAmount", new[] { "头发线条数量", "Hair Line Amount" } },
            { "_HairLineValue", new[] { "头发线条位置", "Hair Line Value" } }, { "_HairLineRange", new[] { "头发线条范围", "Hair Line Range" } }, { "_HairLineIntensity", new[] { "头发线条强度", "Hair Line Intensity" } },
            { "_EyeNative", new[] { "原生虹膜材质公式", "Native Iris Material Math" } },
            { "_EyeParallax", new[] { "眼睛视差", "Eye Parallax" } }, { "_EyeMatcap", new[] { "眼睛 MatCap", "Eye MatCap" } },
            { "_EyeMatcapColor", new[] { "眼睛 MatCap 颜色与透明度", "Eye MatCap Color / Alpha" } },
            { "_EyeMatcapStrength", new[] { "眼睛 MatCap 强度", "Eye MatCap Strength" } },
            { "_EyeMatcapNormalScale", new[] { "眼睛 MatCap 法线比例", "Eye MatCap Normal Scale" } }, { "_EyeHighlightColor", new[] { "眼睛高光颜色", "Eye Highlight Color" } },
            { "_EyeHighlightStrength", new[] { "眼睛高光强度", "Eye Highlight Strength" } }, { "_EyeScatteringColor", new[] { "眼睛散射颜色", "Eye Scattering Color" } }, { "_EyeScatteringStrength", new[] { "眼睛散射强度", "Eye Scattering Strength" } },
            { "_EmissionMap", new[] { "自发光贴图", "Emission Map" } }, { "_EmissionColor", new[] { "自发光颜色", "Emission Color" } },
            { "_EmissionStrength", new[] { "自发光强度", "Emission Strength" } },
            { "_RimColor", new[] { "边缘光颜色", "Rim Color" } }, { "_RimPower", new[] { "边缘光收缩", "Rim Power" } }, { "_RimStrength", new[] { "边缘光强度", "Rim Strength" } },
            { "_OutlineMask", new[] { "轮廓遮罩", "Outline Mask" } }, { "_OutlineStrength", new[] { "轮廓强度", "Outline Strength" } }, { "_OutlineWidth", new[] { "轮廓宽度", "Outline Width" } }, { "_OutlineOffsetZ", new[] { "轮廓深度偏移", "Outline Z Offset" } }, { "_OutlineAverageNormal", new[] { "轮廓平滑法线", "Outline Smooth Normal" } }, { "_OutlineMaskEnable", new[] { "启用轮廓遮罩", "Use Outline Mask" } }, { "_OutlineColorBrightness", new[] { "轮廓亮度", "Outline Brightness" } }, { "_OutlineColorSaturation", new[] { "轮廓饱和度", "Outline Saturation" } }, { "_OutlineColor", new[] { "轮廓颜色乘数", "Outline Color Multiplier" } },
            { "_MatcapMap", new[] { "材质 MatCap", "Material MatCap" } }, { "_MatcapColor", new[] { "材质 MatCap 颜色", "Material MatCap Color" } }, { "_MatcapStrength", new[] { "材质 MatCap 强度", "Material MatCap Strength" } },
            { "_Iridescence", new[] { "虹彩强度", "Iridescence" } }, { "_IridescencePower", new[] { "虹彩锐度", "Iridescence Power" } },
            { "_SkinSSSColor", new[] { "皮肤次表面颜色", "Skin SSS Color" } }, { "_SkinSSSStrength", new[] { "皮肤次表面强度", "Skin SSS Strength" } }, { "_SkinSSSRange", new[] { "皮肤次表面范围", "Skin SSS Range" } },
            { "_ExternalSelfShadow", new[] { "外部自阴影", "External Self Shadow" } }, { "_ExternalScreenRim", new[] { "外部屏幕边缘光", "External Screen Rim" } },
            { "_ExternalHairShadow", new[] { "外部头发投影", "External Hair Shadow" } }, { "_ExternalGI", new[] { "外部间接光", "External GI" } },
            { "_Surface", new[] { "表面模式", "Surface" } }, { "_AlphaClip", new[] { "透明裁剪", "Alpha Clip" } }, { "_Cutoff", new[] { "裁剪阈值", "Cutoff" } },
            { "_Cull", new[] { "剔除模式", "Culling" } }, { "_DebugMode", new[] { "调试视图", "Debug View" } }
        };

        private readonly EndfieldTextureControl textureControl = new EndfieldTextureControl();
        private int page;
        private bool Compatibility => EditorPrefs.GetBool("HoShader.ZMDGUI.Compatibility", false);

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
                page = GUILayout.Toolbar(page, English
                    ? new[] { "Material", "Texture Control", "Pipeline & Debug" }
                    : new[] { "材质属性", "贴图中控", "管线与调试" });
                EditorGUILayout.Space(4);
                if (page == 1) { textureControl.Draw(editor, properties, English); return; }
                bool compatibility = EditorGUILayout.ToggleLeft(T("显示兼容与历史适配参数", "Show compatibility and historical adapters"), Compatibility);
                if (compatibility != Compatibility) EditorPrefs.SetBool("HoShader.ZMDGUI.Compatibility", compatibility);
                EditorGUI.BeginChangeCheck();
                if (page == 0) DrawMaterialPage(); else DrawPipelinePage();
                if (EditorGUI.EndChangeCheck()) ValidateTargets(false);
            }
            finally
            {
                EditorGUIUtility.wideMode = oldWide;
                EditorGUI.indentLevel = oldIndent;
                EditorGUI.showMixedValue = false;
            }
        }

        private void DrawMaterialPage()
        {
            Section(0, "材质家族与表面", "Family & Surface", true, () =>
            {
                Property("_MaterialType"); Texture("_BaseMap", "_BaseColor");
                if (properties.TryGetValue("_BaseMap", out MaterialProperty map)) editor.TextureScaleOffsetProperty(map);
                EditorGUI.BeginChangeCheck();
                Property("_Surface"); Property("_AlphaClip");
                if (EditorGUI.EndChangeCheck()) ValidateTargets(true);
                Property("_Cutoff"); Property("_Cull"); Property("_NativeAlphaPremultiply");
            });
            if (!IsOnlyType(5)) Section(1, "法线与材质数据", "Normal & Material Data", true, () =>
            {
                Texture("_BumpMap", "_BumpScale"); Property("_NormalEncoding");
                EditorGUILayout.LabelField(T("原生 RG/BA 法线保留 Default 线性数据；不要使用 Unity NormalMap 重排通道。", "Preserve native RG/BA as linear Default data; Unity NormalMap import changes the channels."), EditorStyles.wordWrappedMiniLabel);
                if (IsType(1) || IsType(3))
                {
                    Texture("_PackedMap"); Property("_UsePackedMap");
                    EditorGUILayout.LabelField(T("服装 P：R 金属度 / G 反射率 / B AO / A 光滑度。头发 P：R 切线框架混合 / G 反射率 / B 阴影 / A 次高光。", "Cloth P: R metal / G reflectivity / B AO / A smoothness. Hair P: R tangent blend / G reflectivity / B shadow / A secondary lobe."), EditorStyles.wordWrappedMiniLabel);
                }
                Property("_Metallic"); Property("_Reflectivity"); Property("_Roughness"); Property("_OcclusionStrength");
            });
            if (!IsOnlyType(5)) Section(2, "原生光照与色带", "Native Illumination & Ramps", true, () =>
            {
                Property("_NativeIllumination");
                Texture("_DiffRampMap"); Property("_UseDiffRamp"); Property("_RampRow");
                if (IsType(0) || IsType(2) || IsType(4))
                { Texture("_SkinShadowLUT", "_SkinLutStrength"); Property("_SkinLutLayout"); Property("_SkinLutFlipY"); }
                if (IsType(1) || IsType(3))
                { Texture("_SpecRampMap"); Property("_UseSpecRamp"); Property("_SpecRampStrength"); }
                EditorGUILayout.HelpBox(T("原生光照需要角色 CP、参考坐标、相机和当前帧 Feature 输入。贴图绑定和材质数值不能代替这些发布组件；请在真实 Game 相机预览。", "Native illumination requires actor CP, reference axes, camera and current-frame Feature inputs. Material values and textures do not replace their publishers. Preview through the actual Game camera."), MessageType.None);
            });
            if (IsType(0) || IsType(2)) Section(3, "皮肤与面部", "Skin & Face", true, () =>
            {
                Property("_SkinNative"); Property("_SDFRimColor"); Property("_SkinRimOffScale");
                if (IsType(2))
                {
                    Property("_FaceRimOffScale"); Texture("_SDFMask"); Texture("_SDFLightmap");
                    Property("_UseEmotionMap"); Texture("_EmotionMap"); Property("_EmotionIndex"); Property("_EmotionBlend");
                    Property("_UseNativeHighlight"); Texture("_FaceLipMap"); Property("_HighlightMapVector");
                    EditorGUILayout.LabelField(T("原生 CMM 使用 _SDFMask；原生 Highlight 使用历史兼容槽 _FaceLipMap 的完整 RGB。保留底层名称以维护材质序列化。", "Native CMM uses _SDFMask; native Highlight reads full RGB from the historical _FaceLipMap slot. Serialized property names remain stable."), EditorStyles.wordWrappedMiniLabel);
                }
            });
            if (IsType(1)) Section(10, "服装高光", "Cloth Specular", true, () =>
            {
                Property("_SpecularStrength"); Property("_ClothRsStrength");
            });
            if (IsType(3)) Section(4, "原生头发与高光线条", "Native Hair & Specular Lines", true, () =>
            {
                Property("_HairNative"); Property("_SpecularStrength");
                Property("_UseBumpMap"); Property("_UseSpecBumpMap"); Property("_SpecBumpScale");
                Property("_AnisotropyDirX"); Property("_AnisotropyValue"); Property("_AnisotropyValue2");
                Property("_AnisotropyRange2"); Property("_AnisotropyEdgeFade"); Property("_AnisotropyIntensity"); Property("_AnisotropyColor2");
                Property("_StrokeOn"); Texture("_HairStrokeMap", "_StrokeScale");
                if (properties.TryGetValue("_HairStrokeMap", out MaterialProperty stroke)) editor.TextureScaleOffsetProperty(stroke);
                Property("_SpecularLine"); Texture("_HairLineMap");
                if (properties.TryGetValue("_HairLineMap", out MaterialProperty line)) editor.TextureScaleOffsetProperty(line);
                Property("_UseLineMap"); Property("_LineAmount"); Property("_LineValue"); Property("_LineRange"); Property("_LineIntensity"); Property("_LineSaturation");
                EditorGUILayout.LabelField(T("有贴图不代表原变体启用该分支。Stroke 与 Line 是两条独立路径；Line 调制漫反射。", "A stored texture does not enable its source variant. Stroke and Line are independent paths; Line modulates diffuse."), EditorStyles.wordWrappedMiniLabel);
            });
            if (IsType(4)) Section(5, "虹膜与眼睛", "Iris & Eye", true, () =>
            {
                Property("_EyeNative"); Property("_EyeParallax"); Texture("_EyeMatcap", "_EyeMatcapStrength"); Property("_EyeMatcapColor");
                Property("_EyeMatcapNormalScale"); Property("_EyeHighlightColor"); Property("_EyeHighlightStrength");
                Property("_EyeScatteringColor"); Property("_EyeScatteringStrength");
            });
            if (IsType(5)) Section(9, "眼影与影卡合成", "Eye & Hair Overlay", true, () =>
            {
                Property("_OverlayNative"); Property("_UseGrayAsAlpha"); Property("_OverlayDisableDrawUnderHair"); Property("_OverlayStencilRef");
                Property("_EnablePreDepthPass"); Property("_ShadowAngleRange"); Property("_EnableSceneDepthClip"); Property("_SceneDepthClipThreshold");
                Property("_EnableVFXColorAdjustment"); Property("_ColorAdjustmentColorBlend");
                EditorGUILayout.HelpBox(T("原生乘法合成需要 Character Receiver、Overlay 组件及对应 Feature；眼白/虹膜使用 Stencil 4/20。此类材质的普通 Forward/Depth/Shadow pass 应按源合同禁用。", "Native multiply composition requires Character Receiver / Overlay components and Features; eye white / iris use stencil 4/20. Ordinary Forward / Depth / Shadow passes must follow the source disabled-pass contract."), MessageType.Info);
            });
            if (!IsOnlyType(5)) Section(11, "自发光", "Emission", false, () =>
            { Texture("_EmissionMap", "_EmissionColor"); Property("_EmissionStrength"); });
            if (Compatibility) DrawCompatibility();
        }

        private void DrawCompatibility()
        {
            Section(12, "兼容与历史适配（不作为原生依据）", "Compatibility & Historical Adapters", false, () =>
            {
                EditorGUILayout.HelpBox(T("以下为早期或通用适配路径，保留以兼容既有材质。显示它们不启用效果，也不代表原始程序使用这些公式。来源详见技术档案；不要用它们补偿缺失的原生输入。", "These historical or generic adapters remain for material compatibility. Visibility does not enable them or establish source equivalence. Consult the technical archive before using them to compensate for missing native inputs."), MessageType.Warning);
                Property("_ShadowColor"); Property("_ShadowThreshold"); Property("_ShadowSoftness"); Property("_ShadowColorBrightness"); Property("_ShadowColorSaturation");
                Property("_ShadowDiffuseScale"); Property("_DiffuseWrap"); Property("_ReceiveShadows"); Property("_DirectIntensity"); Property("_IndirectIntensity");
                Property("_SpecColor");
                if (IsType(1))
                {
                    Property("_ClothBroadStrength"); Property("_ClothBroadRoughness"); Property("_ClothAnisoStrength");
                    Property("_ClothAnisoRoughness"); Property("_ClothAnisoDirection");
                    Texture("_ClearCoatMap", "_ClearCoatMask"); Property("_ClearCoatSmoothness");
                }
                if (IsType(2))
                {
                    Texture("_FaceColorMask"); Texture("_FaceHighlightMap"); Property("_FaceHighlightRange"); Property("_FaceHighlightStrength");
                    Property("_FaceShadowSoftness"); Property("_FaceShadowOffset"); Property("_FaceGeometryBlend");
                    DrawFaceChannelMode(); Property("_FaceSDFGooCenter"); Property("_FaceSDFGooSharpness"); Property("_FaceSDFForwardSign");
                    Property("_FaceLipStrength"); Property("_FaceLipViewOffset"); Property("_FaceLipLightFade"); Property("_FaceRimStrength"); Property("_FaceRimWidth");
                }
                if (IsType(3))
                {
                    Property("_Anisotropy"); Property("_AnisoShift"); Texture("_HairHighlightMap", "_HairHighlightStrength"); Property("_HairStrokeScale");
                    Property("_HairAnisoDirection"); Property("_HairAnisoIntensity"); Texture("_HairSpecularLUT", "_HairSpecularLUTStrength");
                    Texture("_HairRSMap", "_HairRSStrength"); Property("_HairRSGain"); Property("_HairKajiyaFlatten"); Property("_HairKajiyaPower"); Property("_HairKajiyaViewPower");
                    Property("_HairBackColor"); Property("_HairBackStrength"); Property("_HairSphereNormalStrength");
                    Property("_HairLineAmount"); Property("_HairLineValue"); Property("_HairLineRange"); Property("_HairLineIntensity");
                    Property("_HairSecondShift"); Property("_HairSecondRoughness"); Property("_HairSecondStrength"); Property("_HairSecondColor");
                }
                Property("_RimColor"); Property("_RimPower"); Property("_RimStrength"); Texture("_MatcapMap", "_MatcapColor"); Property("_MatcapStrength");
                Property("_Iridescence"); Property("_IridescencePower"); Property("_SkinSSSColor"); Property("_SkinSSSStrength"); Property("_SkinSSSRange");
            });
        }

        private void DrawPipelinePage()
        {
            Section(13, "轮廓 Pass", "Outline Pass", false, () =>
            {
                Texture("_OutlineMask"); Property("_OutlineStrength"); Property("_OutlineWidth"); Property("_OutlineOffsetZ");
                Property("_OutlineAverageNormal"); Property("_OutlineMaskEnable"); Property("_OutlineColorBrightness"); Property("_OutlineColorSaturation"); Property("_OutlineColor");
            });
            Section(7, "相机与渲染扩展", "Camera & Renderer Extensions", true, () =>
            {
                EditorGUILayout.HelpBox(T("脚边 AO、景深、原生角色阴影、Rim 遮挡与 Overlay 由同帧组件和 Feature 生成。下面四个权重仅用于通用外部适配，并非已集成原生 Feature 的总开关。", "Contact AO, DoF, native character shadows, Rim occlusion and Overlay are generated by current-frame components and Features. The four generic external weights below are not master switches for those native integrations."), MessageType.Info);
                if (Compatibility) { Property("_ExternalSelfShadow"); Property("_ExternalScreenRim"); Property("_ExternalHairShadow"); Property("_ExternalGI"); }
                if (GUILayout.Button(T("打开 Feature 合同", "Open Feature contracts"))) EndfieldTextureRegistry.OpenDocument("FeatureIntegration.md");
            });
            Section(8, "渲染状态与调试", "Render State & Debug", true, () =>
            {
                Property("_DebugMode");
                EditorGUI.BeginChangeCheck(); Property("_RenderStateMode");
                if (EditorGUI.EndChangeCheck() && properties.TryGetValue("_RenderStateMode", out MaterialProperty changed) && !changed.hasMixedValue && changed.floatValue < .5f) ValidateTargets(true);
                if (properties.TryGetValue("_RenderStateMode", out MaterialProperty mode) && (mode.hasMixedValue || mode.floatValue > .5f))
                { Property("_SrcBlend"); Property("_DstBlend"); Property("_AlphaSrcBlend"); Property("_AlphaDstBlend"); Property("_ZWrite"); Property("_ZTest"); }
                editor.EnableInstancingField(); editor.RenderQueueField();
                EditorGUILayout.HelpBox(T("普通属性编辑不重置导入的混合、深度、队列或禁用 Pass。此按钮会主动采用表面预设，仅在确实需要重建通用状态时使用。", "Ordinary property edits preserve imported blend, depth, queue and disabled passes. The button deliberately applies the surface preset; use only when that conventional state is intended."), MessageType.None);
                if (GUILayout.Button(T("主动应用表面混合与队列预设", "Apply surface blend & queue preset")))
                { editor.RegisterPropertyChangeUndo("Endfield rendering state"); ValidateTargets(true); }
            });
        }

        private bool IsOnlyType(int value) => properties.TryGetValue("_MaterialType", out MaterialProperty type) && !type.hasMixedValue && Mathf.RoundToInt(type.floatValue) == value;
        private void DrawFaceChannelMode()
        {
            if (!properties.TryGetValue("_FaceSDFChannelMode", out var property)) return;
            bool mixed = EditorGUI.showMixedValue; EditorGUI.showMixedValue = property.hasMixedValue;
            EditorGUI.BeginChangeCheck();
            int value = EditorGUILayout.Popup(T("兼容 SDF 解法", "Compatibility SDF solver"), Mathf.RoundToInt(property.floatValue), English
                ? new[] { "Front / back adapter", "Average adapter", "Historical Goo angle adapter", "Native wrapped" }
                : new[] { "前后适配", "平均适配", "历史 Goo 角度适配", "原生 Wrapped" });
            if (EditorGUI.EndChangeCheck()) property.floatValue = value;
            EditorGUI.showMixedValue = mixed;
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
                if (target is Material material)
                {
                    // A color/normal edit must not reset imported source blend,
                    // depth-write, queues or disabled passes. Only a deliberate
                    // surface-mode change requests conventional URP state.
                    if (queue) EndfieldMaterialUtility.Validate(material, true);
                    SynchronizeNativeKeywords(material);
                }
        }

        private static void SynchronizeNativeKeywords(Material material)
        {
            foreach (var pair in new[] {new[]{"_StrokeOn","_STROKE_ON"},new[]{"_SpecularLine","_SPECULAR_LINE"},
                new[]{"_UseEmotionMap","_EMOTION_MAP"},new[]{"_UseNativeHighlight","_HIGHLIGHT_MAP"}})
                if (material.HasProperty(pair[0]))
                {
                    if (material.GetFloat(pair[0])>.5f) material.EnableKeyword(pair[1]);
                    else material.DisableKeyword(pair[1]);
                }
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

    }
}
