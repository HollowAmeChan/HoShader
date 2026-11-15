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
            new[] { "_BumpMap", "_BumpScale", "_NormalEncoding", "_PackedMap", "_UsePackedMap", "_Metallic", "_Roughness", "_Reflectivity", "_OcclusionStrength" },
            new[] { "_DiffRampMap", "_UseDiffRamp", "_RampRow", "_ShadowColor", "_ShadowColorBrightness", "_ShadowColorSaturation", "_ShadowDiffuseScale", "_DiffuseWrap", "_ShadowThreshold", "_ShadowSoftness", "_ReceiveShadows", "_DirectIntensity", "_IndirectIntensity", "_SkinShadowLUT", "_SkinLutStrength", "_SkinLutLayout", "_SkinLutFlipY" },
            new[] { "_SkinNative", "_SDFRimColor", "_SkinRimOffScale", "_FaceRimOffScale", "_UseEmotionMap", "_EmotionMap", "_EmotionIndex", "_EmotionBlend", "_UseNativeHighlight", "_HighlightMapVector", "_SDFLightmap", "_SDFMask", "_FaceColorMask", "_FaceHighlightMap", "_FaceLipMap", "_FaceShadowSoftness", "_FaceShadowOffset", "_FaceGeometryBlend", "_FaceSDFChannelMode", "_FaceSDFGooCenter", "_FaceSDFGooSharpness", "_FaceSDFForwardSign", "_FaceLipStrength", "_FaceLipViewOffset", "_FaceLipLightFade", "_FaceRimStrength", "_FaceRimWidth" },
            new[] { "_SpecRampMap", "_UseSpecRamp", "_SpecRampStrength", "_SpecColor", "_SpecularStrength", "_ClearCoatMap", "_ClearCoatMask", "_ClearCoatSmoothness", "_ClothBroadStrength", "_ClothBroadRoughness", "_ClothAnisoStrength", "_ClothAnisoRoughness", "_ClothAnisoDirection", "_ClothRsStrength", "_Anisotropy", "_AnisoShift", "_HairHighlightMap", "_HairHighlightStrength", "_HairStrokeMap", "_HairStrokeScale", "_HairAnisoDirection", "_HairAnisoIntensity", "_HairSpecularLUT", "_HairSpecularLUTStrength", "_HairRSMap", "_HairRSStrength", "_HairRSGain", "_HairKajiyaFlatten", "_HairKajiyaPower", "_HairKajiyaViewPower", "_HairBackColor", "_HairBackStrength", "_HairSphereNormalStrength", "_HairLineMap", "_HairLineAmount", "_HairLineValue", "_HairLineRange", "_HairLineIntensity", "_HairSecondShift", "_HairSecondRoughness", "_HairSecondStrength", "_HairSecondColor", "_HairNative", "_SpecBumpScale", "_UseBumpMap", "_UseSpecBumpMap", "_AnisotropyDirX", "_AnisotropyValue", "_AnisotropyValue2", "_AnisotropyRange2", "_AnisotropyEdgeFade", "_AnisotropyIntensity", "_AnisotropyColor2", "_StrokeOn", "_StrokeScale", "_SpecularLine", "_UseLineMap", "_LineAmount", "_LineValue", "_LineRange", "_LineIntensity", "_LineSaturation" },
            new[] { "_EyeNative", "_EyeParallax", "_EyeMatcap", "_EyeMatcapColor", "_EyeMatcapStrength", "_EyeMatcapNormalScale", "_EyeHighlightColor", "_EyeHighlightStrength", "_EyeScatteringColor", "_EyeScatteringStrength", "_EmissionMap", "_EmissionColor", "_EmissionStrength" },
            new[] { "_RimColor", "_RimPower", "_RimStrength", "_MatcapMap", "_MatcapColor", "_MatcapStrength", "_Iridescence", "_IridescencePower", "_SkinSSSColor", "_SkinSSSStrength", "_SkinSSSRange", "_OutlineMask", "_OutlineStrength", "_OutlineWidth", "_OutlineOffsetZ", "_OutlineAverageNormal", "_OutlineMaskEnable", "_OutlineColorBrightness", "_OutlineColorSaturation", "_OutlineColor" },
            new[] { "_ExternalSelfShadow", "_ExternalScreenRim", "_ExternalHairShadow", "_ExternalGI" },
            new[] { "_DebugMode", "_RenderStateMode", "_SrcBlend", "_DstBlend", "_AlphaSrcBlend", "_AlphaDstBlend", "_ZWrite", "_ZTest" },
            new[] { "_OverlayNative", "_UseGrayAsAlpha", "_OverlayDisableDrawUnderHair", "_OverlayStencilRef", "_EnablePreDepthPass", "_ShadowAngleRange", "_EnableSceneDepthClip", "_SceneDepthClipThreshold", "_EnableVFXColorAdjustment", "_ColorAdjustmentColorBlend" }
        };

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
            { "_FaceColorMask", new[] { "面部颜色遮罩 CMM", "Face Color Mask CMM" } },
            { "_FaceLipMap", new[] { "面部唇部高光", "Face Lip Highlight" } },
            { "_FaceShadowSoftness", new[] { "面部阴影过渡", "Face Shadow Softness" } }, { "_FaceShadowOffset", new[] { "面部阴影偏移", "Face Shadow Offset" } },
            { "_FaceGeometryBlend", new[] { "面部几何明暗混合", "Face Geometry Blend" } },
            { "_FaceSDFChannelMode", new[] { "面部 SDF 通道模式", "Face SDF Channel Mode" } }, { "_FaceSDFGooCenter", new[] { "面部 SDF Goo 中心", "Face SDF Goo Center" } },
            { "_FaceSDFGooSharpness", new[] { "面部 SDF Goo 锐度", "Face SDF Goo Sharpness" } }, { "_FaceSDFForwardSign", new[] { "面部 SDF 前向符号", "Face SDF Forward Sign" } },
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
                    EditorGUILayout.LabelField(T("原生头发：HN.RG 漫反射、BA 高光；P.R 混合各向异性方向，G 高光缩放，B 阴影，A 次高光。", "Native hair: HN.RG diffuse, BA specular; P.R blends the anisotropy frame, G scales specular, B shadows, A controls the secondary lobe."), EditorStyles.wordWrappedMiniLabel);
                    Property("_Metallic"); Property("_Reflectivity"); Property("_Roughness"); Property("_OcclusionStrength");
                });
                Section(2, "漫反射与阴影", "Diffuse & Shadow", true, () =>
                {
                    Texture("_DiffRampMap"); Property("_UseDiffRamp"); Property("_RampRow");
                    Property("_ShadowColor"); Property("_ShadowThreshold"); Property("_ShadowSoftness");
                    Property("_ShadowColorBrightness"); Property("_ShadowColorSaturation"); Property("_ShadowDiffuseScale"); Property("_DiffuseWrap");
                    Property("_NativeIllumination");
                    Property("_ReceiveShadows"); Property("_DirectIntensity"); Property("_IndirectIntensity");
                    Texture("_SkinShadowLUT", "_SkinLutStrength"); Property("_SkinLutLayout"); Property("_SkinLutFlipY");
                });
                Section(3, "皮肤与面部 SDF", "Skin & Face SDF", IsType(0)||IsType(2), () =>
                {
                    Property("_SkinNative"); Property("_SDFRimColor"); Property("_SkinRimOffScale"); Property("_FaceRimOffScale");
                    Property("_UseEmotionMap"); Texture("_EmotionMap"); Property("_EmotionIndex"); Property("_EmotionBlend");
                    Property("_UseNativeHighlight"); Property("_HighlightMapVector");
                    Texture("_SDFLightmap"); Texture("_SDFMask"); Texture("_FaceColorMask"); Texture("_FaceHighlightMap"); Texture("_FaceLipMap");
                    Property("_FaceHighlightRange"); Property("_FaceHighlightStrength");
                    Property("_FaceShadowSoftness"); Property("_FaceShadowOffset"); Property("_FaceGeometryBlend");
                    Property("_FaceSDFChannelMode"); Property("_FaceSDFGooCenter"); Property("_FaceSDFGooSharpness"); Property("_FaceSDFForwardSign");
                    Property("_FaceLipStrength"); Property("_FaceLipViewOffset"); Property("_FaceLipLightFade"); Property("_FaceRimStrength"); Property("_FaceRimWidth");
                    EditorGUILayout.HelpBox(T("头部方向由角色绑定组件更新；SDF 不代替头发的独立投影。", "Head axes are updated by the character binding component. SDF does not replace a separate hair-shadow pass."), MessageType.Info);
                });
                Section(4, "高光与头发", "Specular & Hair", true, () =>
                {
                    Texture("_SpecRampMap"); Property("_UseSpecRamp"); Property("_SpecRampStrength"); Property("_SpecColor"); Property("_SpecularStrength");
                    Texture("_ClearCoatMap", "_ClearCoatMask"); Property("_ClearCoatSmoothness");
                    Property("_ClothBroadStrength"); Property("_ClothBroadRoughness"); Property("_ClothAnisoStrength"); Property("_ClothAnisoRoughness"); Property("_ClothAnisoDirection"); Property("_ClothRsStrength");
                    Property("_HairNative");
                    if (properties.TryGetValue("_HairNative", out MaterialProperty hairNative) && hairNative.floatValue > 0.5f)
                    {
                        Property("_UseBumpMap"); Property("_UseSpecBumpMap"); Property("_SpecBumpScale");
                        Property("_AnisotropyDirX"); Property("_AnisotropyValue"); Property("_AnisotropyValue2");
                        Property("_AnisotropyRange2"); Property("_AnisotropyEdgeFade"); Property("_AnisotropyIntensity"); Property("_AnisotropyColor2");
                        Property("_StrokeOn"); Texture("_HairStrokeMap", "_StrokeScale");
                        if (properties.TryGetValue("_HairStrokeMap", out MaterialProperty strokeMap)) editor.TextureScaleOffsetProperty(strokeMap);
                        Property("_SpecularLine"); Texture("_HairLineMap");
                        if (properties.TryGetValue("_HairLineMap", out MaterialProperty lineMap)) editor.TextureScaleOffsetProperty(lineMap);
                        Property("_UseLineMap"); Property("_LineAmount"); Property("_LineValue"); Property("_LineRange"); Property("_LineIntensity"); Property("_LineSaturation");
                        EditorGUILayout.HelpBox(T("此模式使用已核对的原始 Hair 材质公式；CharacterParams 全局光照与屏幕效果仍需单独对接。Line 调制漫反射，不额外发光。", "This mode uses verified native Hair material formulas. CharacterParams lighting and screen effects still need separate integration. Line modulates diffuse rather than adding emission."), MessageType.Info);
                    }
                    else
                    {
                    Property("_Anisotropy"); Property("_AnisoShift"); Texture("_HairHighlightMap", "_HairHighlightStrength");
                    Texture("_HairStrokeMap", "_HairStrokeScale"); Property("_HairAnisoDirection"); Property("_HairAnisoIntensity");
                    Texture("_HairSpecularLUT", "_HairSpecularLUTStrength");
                    Texture("_HairRSMap", "_HairRSStrength"); Property("_HairRSGain"); Property("_HairKajiyaFlatten"); Property("_HairKajiyaPower"); Property("_HairKajiyaViewPower"); Property("_HairBackColor"); Property("_HairBackStrength"); Property("_HairSphereNormalStrength");
                    Texture("_HairLineMap"); Property("_HairLineAmount"); Property("_HairLineValue"); Property("_HairLineRange"); Property("_HairLineIntensity");
                    Property("_HairSecondShift"); Property("_HairSecondRoughness"); Property("_HairSecondStrength"); Property("_HairSecondColor");
                    }
                });
                Section(5, "眼睛与自发光", "Eye & Emission", IsType(4), () =>
                {
                    Property("_EyeNative"); Property("_EyeParallax"); Texture("_EyeMatcap", "_EyeMatcapStrength"); Property("_EyeMatcapColor");
                    Property("_EyeMatcapNormalScale"); Property("_EyeHighlightColor"); Property("_EyeHighlightStrength");
                    Property("_EyeScatteringColor"); Property("_EyeScatteringStrength");
                    Texture("_EmissionMap", "_EmissionColor"); Property("_EmissionStrength");
                });
                if (IsType(5)) Section(9, "原生眼影与影卡合成", "Native Eye and Hair Overlay", true, () =>
                {
                    Property("_OverlayNative"); Property("_UseGrayAsAlpha");
                    Property("_OverlayDisableDrawUnderHair"); Property("_OverlayStencilRef");
                    Property("_EnablePreDepthPass"); Property("_ShadowAngleRange");
                    Property("_EnableSceneDepthClip"); Property("_SceneDepthClipThreshold");
                    Property("_EnableVFXColorAdjustment"); Property("_ColorAdjustmentColorBlend");
                    EditorGUILayout.HelpBox(T("此材质使用原生乘法合成，需要相机上的 Character Receiver、Character Overlay 组件及对应 Renderer Feature。眼白与虹膜使用原始 Stencil 4/20；头发影卡读取同一相机的头发元数据。普通 Forward、Depth 和 Shadow pass 应保持关闭。", "Native multiplicative composition requires camera Character Receiver / Character Overlay components and their renderer features. Eye white and iris use source stencil 4/20; the hair card reads same-camera hair metadata. Keep ordinary Forward, Depth and Shadow passes disabled."), MessageType.Info);
                });
                Section(6, "材质边缘光", "Material Rim", false, () =>
                {
                    Property("_RimColor"); Property("_RimPower"); Property("_RimStrength");
                    Texture("_MatcapMap", "_MatcapColor"); Property("_MatcapStrength");
                    Property("_Iridescence"); Property("_IridescencePower");
                    Property("_SkinSSSColor"); Property("_SkinSSSStrength"); Property("_SkinSSSRange");
                    Texture("_OutlineMask"); Property("_OutlineStrength"); Property("_OutlineWidth"); Property("_OutlineOffsetZ");
                    Property("_OutlineAverageNormal"); Property("_OutlineMaskEnable"); Property("_OutlineColorBrightness"); Property("_OutlineColorSaturation"); Property("_OutlineColor");
                });
                Section(7, "独立渲染扩展接口", "Renderer Extension Inputs", false, () =>
                {
                    EditorGUILayout.HelpBox(T("这些输入默认关闭，需要外部发布器。仅开启数值不会生成自阴影、屏幕边缘光或头发投影；请查看 Documentation~/FeatureIntegration.md。", "These inputs default to off and require an external publisher. A weight alone does not generate self shadows, screen rims, or hair shadows. See Documentation~/FeatureIntegration.md."), MessageType.Info);
                    foreach (string name in Groups[7]) Property(name);
                });
                Section(8, "渲染与调试", "Rendering & Debug", false, () =>
                {
                    Property("_DebugMode");
                    EditorGUI.BeginChangeCheck();
                    Property("_RenderStateMode");
                    if (EditorGUI.EndChangeCheck() && properties.TryGetValue("_RenderStateMode", out MaterialProperty changedStateMode)
                        && !changedStateMode.hasMixedValue && changedStateMode.floatValue < .5f) ValidateTargets(true);
                    if (properties.TryGetValue("_RenderStateMode", out MaterialProperty stateMode)
                        && (stateMode.hasMixedValue || stateMode.floatValue > .5f))
                    {
                        Property("_SrcBlend"); Property("_DstBlend");
                        Property("_AlphaSrcBlend"); Property("_AlphaDstBlend");
                        Property("_ZWrite"); Property("_ZTest");
                        EditorGUILayout.HelpBox(T("显式模式保留混合、深度与 pass 开关。深度测试须匹配当前管线是否有预深度；此开关不会生成原游戏渲染阶段。", "Explicit mode preserves blend, depth and pass states. Depth tests must match the current pipeline's depth prepass; this mode does not generate the original render stages."), MessageType.None);
                    }
                    editor.EnableInstancingField(); editor.RenderQueueField();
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
                    if (group == 0 || group == 8) EndfieldMaterialUtility.Validate(material, true);
                    if (group == 4)
                    {
                        if (material.GetFloat("_StrokeOn") > 0.5f) material.EnableKeyword("_STROKE_ON");
                        else material.DisableKeyword("_STROKE_ON");
                        if (material.GetFloat("_SpecularLine") > 0.5f) material.EnableKeyword("_SPECULAR_LINE");
                        else material.DisableKeyword("_SPECULAR_LINE");
                    }
                    SynchronizeNativeKeywords(material);
                    EditorUtility.SetDirty(material);
                }
                finally { UnityEngine.Object.DestroyImmediate(defaults); }
            }
            editor.Repaint();
        }
    }
}
