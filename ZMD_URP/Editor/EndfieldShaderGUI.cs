using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMDURP.Editor
{
    /// <summary>Compact bilingual inspector for the supported Endfield material inputs.</summary>
    public sealed class EndfieldShaderGUI : ShaderGUI
    {
        private const string LanguageKey = "HoShader.GUI.Language.English";
        private MaterialEditor editor;
        private readonly Dictionary<string, MaterialProperty> properties = new Dictionary<string, MaterialProperty>();
        private readonly EndfieldTextureControl textureControl = new EndfieldTextureControl();
        private bool English => EditorPrefs.GetBool(LanguageKey, false);
        private string T(string zh, string en) => English ? en : zh;
        private int page, sectionIndex, rowIndex;

        private static readonly Dictionary<string, string[]> Labels = new Dictionary<string, string[]>
        {
            { "_MaterialType", new[] { "材质类型", "Material Type" } },
            { "_BaseMap", new[] { "基础色贴图", "Base Map" } },
            { "_BaseColor", new[] { "基础色", "Base Color" } },
            { "_BumpMap", new[] { "法线贴图", "Normal Map" } },
            { "_BumpScale", new[] { "法线强度", "Normal Strength" } },
            { "_NormalEncoding", new[] { "法线编码", "Normal Encoding" } },
            { "_RenderStateMode", new[] { "渲染状态模式", "Render State Mode" } },
            { "_SrcBlend", new[] { "RGB 源混合", "RGB Source Blend" } },
            { "_DstBlend", new[] { "RGB 目标混合", "RGB Destination Blend" } },
            { "_AlphaSrcBlend", new[] { "Alpha 源混合", "Alpha Source Blend" } },
            { "_AlphaDstBlend", new[] { "Alpha 目标混合", "Alpha Destination Blend" } },
            { "_ZWrite", new[] { "写入深度", "Depth Write" } },
            { "_ZTest", new[] { "深度测试", "Depth Test" } },
            { "_PackedMap", new[] { "打包贴图", "Packed Map" } },
            { "_UsePackedMap", new[] { "使用打包贴图", "Use Packed Map" } },
            { "_Metallic", new[] { "金属度", "Metallic" } },
            { "_Roughness", new[] { "粗糙度", "Roughness" } },
            { "_Reflectivity", new[] { "反射率", "Reflectivity" } },
            { "_OcclusionStrength", new[] { "遮蔽强度", "Occlusion Strength" } },
            { "_DiffRampMap", new[] { "漫反射色带", "Diffuse Ramp" } },
            { "_UseDiffRamp", new[] { "使用漫反射色带", "Use Diffuse Ramp" } },
            { "_RampRow", new[] { "色带纵坐标", "Ramp Row" } },
            { "_ReceiveShadows", new[] { "接收实时阴影", "Receive Shadows" } },
            { "_DirectIntensity", new[] { "直接光强度", "Direct Intensity" } },
            { "_IndirectIntensity", new[] { "环境光强度", "Indirect Intensity" } },
            { "_NativeIllumination", new[] { "角色 CP 光照", "Character CP lighting" } },
            { "_ShadowColorBrightness", new[] { "暗部底色亮度", "Shadow albedo brightness" } },
            { "_ShadowColorSaturation", new[] { "暗部底色饱和度", "Shadow albedo saturation" } },
            { "_NativeAlphaPremultiply", new[] { "原生 Alpha 预乘", "Native Alpha Premultiply" } },
            { "_SDFLightmap", new[] { "面部 SDF", "Face SDF" } },
            { "_SDFMask", new[] { "面部 CMM", "Face CMM" } },
            { "_SDFRimColor", new[] { "皮肤边缘底色色彩", "Skin Rim Albedo Color" } },
            { "_SkinRimOffScale", new[] { "身体边缘底色强度", "Body Rim Albedo Scale" } },
            { "_FaceRimOffScale", new[] { "面部边缘底色强度", "Face Rim Albedo Scale" } },
            { "_UseEmotionMap", new[] { "表情图集", "Emotion atlas" } },
            { "_EmotionMap", new[] { "表情图集 2×2", "Emotion Atlas 2×2" } },
            { "_EmotionIndex", new[] { "表情图集索引", "Emotion Atlas Index" } },
            { "_EmotionBlend", new[] { "表情混合", "Emotion Blend" } },
            { "_UseNativeHighlight", new[] { "面部高光", "Face highlight" } },
            { "_HighlightMapVector", new[] { "高光 UV 偏移", "Highlight UV offset" } },
            { "_FaceLipMap", new[] { "面部高光 RGB", "Face highlight RGB" } },
            { "_FaceLipStrength", new[] { "高光强度", "Highlight strength" } },
            { "_SpecRampMap", new[] { "高光色带", "Specular Ramp" } },
            { "_UseSpecRamp", new[] { "使用高光色带", "Use Specular Ramp" } },
            { "_SpecRampIridescentMode", new[] { "RS 视角色彩", "RS View Color" } },
            { "_SpecularStrength", new[] { "高光强度", "Specular Strength" } },
            { "_ClothRsStrength", new[] { "服装 RS 强度", "Cloth RS Strength" } },
            { "_ClearCoat", new[] { "涂层", "Clear coat" } },
            { "_ClearCoatMask", new[] { "涂层遮罩", "Clear coat mask" } },
            { "_ClearCoatColor", new[] { "涂层颜色", "Coat color" } },
            { "_ClearCoatMetallic", new[] { "涂层金属度", "Coat metallic" } },
            { "_ClearCoatSmoothness", new[] { "涂层光滑度", "Coat smoothness" } },
            { "_ClearCoatNormalMode", new[] { "涂层法线", "Coat normal" } },
            { "_SilkStockings", new[] { "丝织物分支", "Silk branch" } },
            { "_SilkStockingsDryColor", new[] { "干燥底色乘数", "Dry tint" } },
            { "_SilkStockingsWetColor", new[] { "湿润底色乘数", "Wet tint" } },
            { "_SilkStockingsColor", new[] { "丝织物颜色 / 厚度", "Silk color / opacity" } },
            { "_SilkStockingsMinAffect", new[] { "最小颜色影响", "Minimum color affect" } },
            { "_SilkStockingsMaxAffect", new[] { "最大颜色影响", "Maximum color affect" } },
            { "_SilkStockingsAnisoDirection", new[] { "各向异性方向", "Anisotropy direction" } },
            { "_SilkStockingsSpecularInt", new[] { "丝光强度", "Silk specular intensity" } },
            { "_SilkStockingsSpecularFalloff", new[] { "厚度高光衰减", "Opacity specular falloff" } },
            { "_SilkStockingsSpecularMinAtMinWetness", new[] { "干燥高光乘数", "Dry specular scale" } },
            { "_SilkStockingsSpecularValue", new[] { "视向高光位移", "View specular shift" } },
            { "_SilkStockingsAdvance", new[] { "高级遮罩", "Advanced mask" } },
            { "_SilkStockingsMask", new[] { "丝织物遮罩", "Silk mask" } },
            { "_FurDirMapEnable", new[] { "流向强度", "Direction flow" } },
            { "_FurSharpen", new[] { "覆盖阈值锐化", "Cutoff sharpening" } },
            { "_FurColorEnable", new[] { "分层染色", "Layer tint" } },
            { "_FurColor", new[] { "毛壳染色", "Layer color" } },
            { "_FurDyeEnable", new[] { "染色图", "Dye map" } },
            { "_FurDyeMap", new[] { "毛壳染色图", "Fur dye map" } },
            { "_FurDyeIntensity", new[] { "染色强度", "Dye intensity" } },
            { "_FurNoise", new[] { "层随机噪声", "Layer noise" } },
            { "_SpecBumpScale", new[] { "高光法线强度", "Specular Normal Scale" } },
            { "_UseBumpMap", new[] { "使用漫反射法线", "Use Diffuse Normal" } },
            { "_UseSpecBumpMap", new[] { "使用高光法线", "Use Specular Normal" } },
            { "_AnisotropyDirX", new[] { "各向异性轴 X", "Anisotropy axis X" } },
            { "_AnisotropyValue", new[] { "主高光位移", "Primary shift" } },
            { "_AnisotropyValue2", new[] { "次高光位移", "Secondary shift" } },
            { "_AnisotropyRange2", new[] { "次高光范围", "Secondary Lobe Range" } },
            { "_AnisotropyEdgeFade", new[] { "侧面高光衰减", "Anisotropy Edge Fade" } },
            { "_AnisotropyIntensity", new[] { "主高光强度", "Primary Lobe Intensity" } },
            { "_AnisotropyColor2", new[] { "次高光颜色", "Secondary Lobe Color" } },
            { "_StrokeOn", new[] { "启用 Stroke", "Enable Stroke" } },
            { "_StrokeScale", new[] { "Stroke 位移强度", "Stroke Shift Scale" } },
            { "_SpecularLine", new[] { "启用 Line", "Enable Line" } },
            { "_UseLineMap", new[] { "使用 Line 贴图", "Use Line Map" } },
            { "_LineAmount", new[] { "线条数量", "Line count" } },
            { "_LineValue", new[] { "线条位移", "Line shift" } },
            { "_LineRange", new[] { "线条范围", "Line range" } },
            { "_LineIntensity", new[] { "线条强度", "Line intensity" } },
            { "_LineSaturation", new[] { "线条饱和度", "Line saturation" } },
            { "_HairStrokeMap", new[] { "头发 Stroke 贴图", "Hair Stroke Map" } },
            { "_HairLineMap", new[] { "头发高光线条", "Hair Specular Line" } },
            { "_HairDrawUnderBrow", new[] { "选择性接收遮罩", "Selective receiver mask" } },
            { "_HairBrowMask", new[] { "眉眼接收遮罩", "Brow receiver mask" } },
            { "_HairBrowMaskThreshold", new[] { "遮罩阈值", "Mask threshold" } },
            { "_EyeNative", new[] { "虹膜几何", "Iris geometry" } },
            { "_EyeParallax", new[] { "眼睛视差", "Eye Parallax" } },
            { "_EyeMatcap", new[] { "眼睛 MatCap", "Eye MatCap" } },
            { "_EyeMatcapColor", new[] { "MatCap 混合色", "MatCap blend color" } },
            { "_EyeMatcapStrength", new[] { "眼睛 MatCap 强度", "Eye MatCap Strength" } },
            { "_EyeMatcapNormalScale", new[] { "眼睛 MatCap 法线比例", "Eye MatCap Normal Scale" } },
            { "_EyeHighlightColor", new[] { "眼睛高光颜色", "Eye Highlight Color" } },
            { "_EyeHighlightStrength", new[] { "眼睛高光强度", "Eye Highlight Strength" } },
            { "_EyeScatteringColor", new[] { "眼睛散射颜色", "Eye Scattering Color" } },
            { "_EyeScatteringStrength", new[] { "眼睛散射强度", "Eye Scattering Strength" } },
            { "_EmissionMap", new[] { "自发光贴图", "Emission Map" } },
            { "_EnableCharacterVFX", new[] { "服装特效", "Cloth effect" } },
            { "_VFXSpecialMainTex", new[] { "服装特效主图", "Cloth effect main" } },
            { "_VFXSpecialBlendTex", new[] { "服装特效混合图", "Cloth effect blend" } },
            { "_VFXMainUVSet", new[] { "主图 UV", "Main UV" } },
            { "_UseBlendUVSet", new[] { "独立混合 UV", "Independent blend UV" } },
            { "_VFXBlendUVSet", new[] { "混合图 UV", "Blend UV" } },
            { "_VFXSpecialParam", new[] { "UV 滚动速度", "UV velocity" } },
            { "_VFXAlphaAffectTotalMat", new[] { "调制材质透明度", "Modulate material opacity" } },
            { "_EmissionColor", new[] { "自发光颜色", "Emission Color" } },
            { "_EmissionStrength", new[] { "自发光强度", "Emission Strength" } },
            { "_OutlineMask", new[] { "轮廓遮罩", "Outline Mask" } },
            { "_OutlineStrength", new[] { "轮廓强度", "Outline Strength" } },
            { "_OutlineWidth", new[] { "轮廓宽度", "Outline Width" } },
            { "_OutlineOffsetZ", new[] { "轮廓深度偏移", "Outline Z Offset" } },
            { "_OutlineAverageNormal", new[] { "轮廓平滑法线", "Outline Smooth Normal" } },
            { "_OutlineMaskEnable", new[] { "启用轮廓遮罩", "Use Outline Mask" } },
            { "_OutlineColorBrightness", new[] { "轮廓亮度", "Outline Brightness" } },
            { "_OutlineColorSaturation", new[] { "轮廓饱和度", "Outline Saturation" } },
            { "_OutlineColor", new[] { "轮廓颜色乘数", "Outline Color Multiplier" } },
            { "_ExternalSelfShadow", new[] { "外部自阴影", "External Self Shadow" } },
            { "_ExternalScreenRim", new[] { "外部屏幕边缘光", "External Screen Rim" } },
            { "_ExternalHairShadow", new[] { "外部头发投影", "External Hair Shadow" } },
            { "_ExternalGI", new[] { "外部间接光", "External GI" } },
            { "_Surface", new[] { "表面模式", "Surface" } },
            { "_AlphaClip", new[] { "透明裁剪", "Alpha Clip" } },
            { "_Cutoff", new[] { "裁剪阈值", "Cutoff" } },
            { "_Cull", new[] { "剔除模式", "Culling" } },
            { "_DebugMode", new[] { "调试视图", "Debug View" } },
            { "_SkinShadowLUT", new[] { "皮肤颜色 LUT", "Skin color LUT" } },
            { "_SkinLutStrength", new[] { "LUT 权重", "LUT weight" } },
            { "_SpecRampStrength", new[] { "高光色带权重", "Specular ramp weight" } },
            { "_OverlayNative", new[] { "原生合成", "Native composition" } },
            { "_UseGrayAsAlpha", new[] { "灰度作为 Alpha", "Gray as alpha" } },
            { "_OverlayDisableDrawUnderHair", new[] { "眼部变体", "Eye variant" } },
            { "_OverlayStencilRef", new[] { "接收器模板", "Receiver stencil" } },
            { "_EnablePreDepthPass", new[] { "预写入深度", "Pre-depth" } },
            { "_ShadowAngleRange", new[] { "光照视角偏移", "View-light offset" } },
            { "_EnableSceneDepthClip", new[] { "场景深度裁剪", "Scene depth clip" } },
            { "_SceneDepthClipThreshold", new[] { "深度裁剪阈值", "Depth clip threshold" } },
            { "_EnableVFXColorAdjustment", new[] { "VFX 调色", "VFX color adjustment" } },
            { "_ColorAdjustmentColorBlend", new[] { "调色混合色", "Adjustment blend color" } },
            { "_ColorAdjustmentBrightness", new[] { "调色亮度", "Adjustment brightness" } },
            { "_ColorAdjustmentSaturation", new[] { "调色饱和度", "Adjustment saturation" } },
            { "_ColorAdjustmentContrast", new[] { "调色对比度", "Adjustment contrast" } },
            { "_ColorAdjustmentRimWidth", new[] { "调色边缘宽度", "Adjustment rim width" } },
            { "_ColorAdjustmentRimIntensity", new[] { "调色边缘强度", "Adjustment rim intensity" } },
            { "_ColorAdjustmentRimColor", new[] { "调色边缘颜色", "Adjustment rim color" } },
        };

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] materialProperties)
        {
            editor = materialEditor;
            properties.Clear();
            foreach (MaterialProperty property in materialProperties) properties[property.name] = property;
            bool oldWide = EditorGUIUtility.wideMode, oldMixed = EditorGUI.showMixedValue;
            int oldIndent = EditorGUI.indentLevel;
            float oldLabel = EditorGUIUtility.labelWidth, oldField = EditorGUIUtility.fieldWidth;
            EditorGUIUtility.wideMode = true;
            EditorGUIUtility.labelWidth = Mathf.Clamp(EditorGUIUtility.currentViewWidth * .43f, 130, 200);
            EditorGUIUtility.fieldWidth = 60;
            sectionIndex = 0;
            try
            {
                Header();
                page = GUILayout.Toolbar(page, English
                    ? new[] { "Material", "Textures", "Pipeline & Debug" }
                    : new[] { "材质属性", "贴图中控", "管线与调试" });
                EditorGUILayout.Space(5);
                if (page == 1) { textureControl.Draw(editor, properties, English); return; }
                EditorGUI.BeginChangeCheck();
                if (page == 0) DrawMaterialPage(); else DrawPipelinePage();
                if (EditorGUI.EndChangeCheck()) ValidateTargets(false);
            }
            finally
            {
                EditorGUIUtility.wideMode = oldWide;
                EditorGUIUtility.labelWidth = oldLabel;
                EditorGUIUtility.fieldWidth = oldField;
                EditorGUI.indentLevel = oldIndent;
                EditorGUI.showMixedValue = oldMixed;
            }
        }

        private void DrawMaterialPage()
        {
            Section(0, "材质与表面", "Material & Surface", true, () =>
            {
                Popup("_MaterialType", new[] { "身体", "服装", "面部", "头发", "眼部 / 眉毛", "眼影 / 影卡" },
                    new[] { "Body", "Cloth", "Face", "Hair", "Eye / Brow", "Overlay" });
                Texture("_BaseMap", "_BaseColor");
                EditorGUI.BeginChangeCheck();
                Property("_Surface"); Property("_AlphaClip");
                if (EditorGUI.EndChangeCheck()) ValidateTargets(true);
                if (Enabled("_AlphaClip")) Property("_Cutoff");
                Property("_Cull"); Property("_NativeAlphaPremultiply");
            });
            if (IsType(0) || IsType(1) || IsType(2) || IsType(3)) Section(1, "法线与材质数据", "Normal & Material Data", true, () =>
            {
                if (IsType(0) || IsType(1) || IsType(3))
                { Texture("_BumpMap", "_BumpScale"); Property("_NormalEncoding"); }
                if (IsType(1) || IsType(3))
                { Texture("_PackedMap", "_UsePackedMap"); }
                Property("_Metallic"); Property("_Reflectivity"); Property("_Roughness"); Property("_OcclusionStrength");
            });
            if (!IsOnlyType(5)) Section(2, "光照与色带", "Lighting & Ramps", true, () =>
            {
                Property("_NativeIllumination");
                Property("_ShadowColorBrightness"); Property("_ShadowColorSaturation");
                Texture("_DiffRampMap", "_UseDiffRamp");
                if (Enabled("_UseDiffRamp")) Property("_RampRow");
                if (IsType(0) || IsType(2) || (IsType(4) && !Enabled("_EyeNative"))) Texture("_SkinShadowLUT", "_SkinLutStrength");
                if (IsType(1) || IsType(3))
                {
                    Texture("_SpecRampMap", "_UseSpecRamp");
                    if (Enabled("_UseSpecRamp"))
                    {
                        Property("_SpecRampStrength");
                        if (IsType(1)) Property("_SpecRampIridescentMode");
                    }
                }
            }, T("角色 CP 光照依赖发布组件、骨骼参考帧与同帧 Feature 输入，请通过 Game 相机预览。",
                "Character CP lighting requires publishers, reference frames and current-frame Feature inputs. Preview through the Game camera."));
            if (IsType(0) || IsType(2)) Section(3, "皮肤与面部", "Skin & Face", true, () =>
            {
                Property("_SpecularStrength"); Property("_SDFRimColor"); Property("_SkinRimOffScale");
                if (IsType(2))
                {
                    Property("_FaceRimOffScale"); Texture("_SDFMask"); Texture("_SDFLightmap");
                    Property("_UseEmotionMap");
                    if (Enabled("_UseEmotionMap")) { Texture("_EmotionMap"); Property("_EmotionIndex"); Property("_EmotionBlend"); }
                    Property("_UseNativeHighlight");
                    if (Enabled("_UseNativeHighlight")) { Texture("_FaceLipMap", "_FaceLipStrength"); Property("_HighlightMapVector"); }
                }
            });
            if (IsType(1)) Section(10, "服装高光", "Cloth Specular", true, () =>
            {
                Property("_SpecularStrength"); Property("_ClothRsStrength");
                Property("_ClearCoat");
                if (!Enabled("_ClearCoat")) return;
                Texture("_ClearCoatMask"); Property("_ClearCoatColor");
                Property("_ClearCoatMetallic"); Property("_ClearCoatSmoothness"); Property("_ClearCoatNormalMode");
            });
            if (IsType(1)) Section(16, "丝织物", "Silk", true, () =>
            {
                Property("_SilkStockings");
                if (!Enabled("_SilkStockings")) return;
                Property("_SilkStockingsDryColor"); Property("_SilkStockingsColor");
                Property("_SilkStockingsMinAffect"); Property("_SilkStockingsMaxAffect");
                Property("_SilkStockingsSpecularInt"); Property("_SilkStockingsSpecularMinAtMinWetness");
                Property("_SilkStockingsSpecularValue"); Property("_SilkStockingsSpecularFalloff");
                Property("_SilkStockingsAdvance");
                if (Enabled("_SilkStockingsAdvance")) Texture("_SilkStockingsMask");
                else Property("_SilkStockingsAnisoDirection");
            }, T("原 _SILK_STOCKINGS 分支；厚度来自 Base.A 与颜色 Alpha，切线针对法线图重新正交化。当前预览使用干燥状态；雨雪表面生产者尚未绑定。",
                "Source _SILK_STOCKINGS branch. Opacity comes from Base.A and color alpha; tangent is re-orthogonalized against the mapped normal. The preview uses the dry state; rain/snow surface producers remain unbound."));
            if (IsType(1)) Section(18, "毛壳", "Fur Shells", false, () =>
            {
                Property("_UseCharacterFur");
                if (!Enabled("_UseCharacterFur")) return;
                Texture("_FurDirMap"); Property("_FurDirMapEnable"); Texture("_FurMap");
                Property("_FurLengthIntensity"); Property("_FurGravityStrength"); Property("_FurFlowBaseStrength");
                Property("_FurCutoffStart"); Property("_FurCutoffEnd"); Property("_FurSharpen"); Property("_FurEdgeFade");
                Property("_FurAO"); Property("_FurTTIntensity");
                Property("_FurNoise");
                Property("_FurColorEnable");
                if (Enabled("_FurColorEnable")) Property("_FurColor");
                Property("_FurDyeEnable");
                using (new EditorGUI.DisabledScope(!Enabled("_FurDyeEnable")))
                    Texture("_FurDyeMap", "_FurDyeIntensity");
            }, T("使用蒙皮网格 UV1.x 上已保存的毛壳层号。底面保留普通服装分支。",
                "Uses the authored shell level in skinned mesh UV1.x. The opaque root remains on the ordinary Cloth path."));
            if (IsType(3))
            {
                Section(4, "头发高光", "Hair Specular", true, () =>
                {
                    Property("_SpecularStrength");
                    Property("_UseBumpMap"); Property("_UseSpecBumpMap"); Property("_SpecBumpScale");
                    Property("_AnisotropyDirX"); Property("_AnisotropyValue"); Property("_AnisotropyIntensity");
                    Property("_AnisotropyValue2"); Property("_AnisotropyRange2"); Property("_AnisotropyColor2"); Property("_AnisotropyEdgeFade");
                });
                Section(14, "Stroke 位移", "Stroke Shift", false, () =>
                {
                    Property("_StrokeOn");
                    using (new EditorGUI.DisabledScope(!Enabled("_StrokeOn"))) Texture("_HairStrokeMap", "_StrokeScale");
                });
                Section(15, "Line 高光线条", "Specular Lines", false, () =>
                {
                    Property("_SpecularLine");
                    using (new EditorGUI.DisabledScope(!Enabled("_SpecularLine")))
                    {
                        Texture("_HairLineMap", "_UseLineMap"); Property("_LineAmount"); Property("_LineValue");
                        Property("_LineRange"); Property("_LineIntensity"); Property("_LineSaturation");
                    }
                }, T("Stroke 与 Line 是独立分支。Line 还会调制漫反射；绑定贴图不会自动开启关键词。",
                    "Stroke and Line are independent. Line also modulates diffuse; texture assignment does not enable keywords."));
                Section(17, "眉眼接收", "Brow Receiver", false, () =>
                {
                    Property("_HairDrawUnderBrow");
                    using (new EditorGUI.DisabledScope(!Enabled("_HairDrawUnderBrow")))
                        Texture("_HairBrowMask", "_HairBrowMaskThreshold");
                }, T("原 Hair PreGB 的 R 通道与阈值裁剪片段接入 Unity Receiver 及 Overlay 接收深度。需要对应 Feature；不改变 Forward 颜色，也不代表原完整 Stencil / 多渲染目标已复现。",
                    "Source Hair PreGB R/threshold clip fragment adapted to Unity Receiver and Overlay receiver depth. Requires the corresponding Features; Forward color is unchanged. Full source stencil/MRT parity is not established."));
            }
            if (IsType(4)) Section(5, "虹膜与眼睛", "Iris & Eye", true, () =>
            {
                Property("_EyeNative");
                using (new EditorGUI.DisabledScope(!Enabled("_EyeNative")))
                {
                    Property("_EyeParallax"); Texture("_EyeMatcap", "_EyeMatcapStrength"); Property("_EyeMatcapColor");
                    Property("_EyeMatcapNormalScale"); Property("_EyeHighlightColor"); Property("_EyeHighlightStrength");
                    Property("_EyeScatteringColor"); Property("_EyeScatteringStrength");
                }
            }, T("眉毛与虹膜共用 Eye 家族。眉毛关闭虹膜几何，不需要眼部视差与 MatCap。",
                "Brows and irises share the Eye family. Brows disable iris geometry, parallax and MatCap."));
            if (IsType(5)) Section(9, "眼影与影卡", "Eye & Hair Overlay", true, () =>
            {
                Property("_OverlayNative"); Property("_UseGrayAsAlpha"); Property("_OverlayDisableDrawUnderHair"); Property("_OverlayStencilRef");
                Property("_EnablePreDepthPass"); Property("_ShadowAngleRange"); Property("_EnableSceneDepthClip");
                if (Enabled("_EnableSceneDepthClip")) Property("_SceneDepthClipThreshold");
                Property("_EnableVFXColorAdjustment");
                if (Enabled("_EnableVFXColorAdjustment")) Property("_ColorAdjustmentColorBlend");
            }, T("需要 Receiver、Overlay 组件及 Feature。Stencil 4/20 对应角色/虹膜；普通 Pass 的启停遵循原材质合同。",
                "Requires Receiver / Overlay components and Features. Stencil 4/20 targets character/iris; preserve source disabled-pass state."));
            if (!IsOnlyType(5)) Section(11, "自发光", "Emission", false, () =>
            {
                Texture("_EmissionMap", "_EmissionColor"); Property("_EmissionStrength");
                if (!IsType(1)) return;
                Property("_EnableCharacterVFX");
                if (!Enabled("_EnableCharacterVFX")) return;
                Texture("_VFXSpecialMainTex", "_VFXColor"); Texture("_VFXSpecialBlendTex", "_VFXBlendTint");
                Property("_VFXMainUVSet"); Property("_UseBlendUVSet");
                using (new EditorGUI.DisabledScope(!Enabled("_UseBlendUVSet"))) Property("_VFXBlendUVSet");
                Property("_VFXSpecialParam"); Property("_VFXSpecialBlendTexRForDisturb");
                Property("_UseVFXMainTexAsAlpha"); Property("_VFXAlphaAffectTotalMat");
                Property("_VFXColorIntensity"); Property("_VFXColorAlpha"); Property("_SpecialDissolveScheduleOffset");
                Property("_VFXFresnelColor"); Property("_VFXFresnelBias"); Property("_VFXFresnelFlip"); Property("_VFXFresnelPower");
                Property("_VFXFresnelAffectOpacity"); Property("_VFXFresnelUseNormalMap");
            });
            if (!IsOnlyType(5)) Section(19, "材质末端调色", "Final Material Color", false, () =>
            {
                Property("_EnableVFXColorAdjustment");
                using (new EditorGUI.DisabledScope(!Enabled("_EnableVFXColorAdjustment")))
                {
                    Property("_ColorAdjustmentBrightness"); Property("_ColorAdjustmentSaturation"); Property("_ColorAdjustmentContrast");
                    Property("_ColorAdjustmentColorBlend"); Property("_ColorAdjustmentRimColor");
                    Property("_ColorAdjustmentRimWidth"); Property("_ColorAdjustmentRimIntensity");
                }
            }, T("光照完成后、曝光前的原生调色与边缘加色。混合色 Alpha 为零仍保留边缘加色；不改变表面透明度。",
                "Source color adjustment and rim addition after lighting, before exposure. Zero blend alpha retains the rim; surface opacity is unchanged."));
        }

        private void DrawPipelinePage()
        {
            Section(13, "轮廓 Pass", "Outline Pass", false, () =>
            {
                Texture("_OutlineMask", "_OutlineMaskEnable"); Property("_OutlineStrength"); Property("_OutlineWidth"); Property("_OutlineOffsetZ");
                Property("_OutlineAverageNormal"); Property("_OutlineColorBrightness"); Property("_OutlineColorSaturation"); Property("_OutlineColor");
            });
            Section(7, "外部渲染输入", "External Render Inputs", false, () =>
            {
                Property("_ExternalSelfShadow"); Property("_ExternalScreenRim"); Property("_ExternalHairShadow"); Property("_ExternalGI");
                if (GUILayout.Button(new GUIContent(T("Feature 接入文档", "Feature integration"),
                    T("脚边 AO、景深、角色阴影、Rim 遮挡及 Overlay 由相机与 Feature 生成。", "Contact AO, DoF, shadows, Rim occlusion and Overlay are produced by camera Features.")), EditorStyles.miniButton))
                    EndfieldTextureRegistry.OpenDocument("FeatureIntegration.md");
            }, T("这四个权重只消费显式发布的外部纹理，不是已集成原生 Feature 的总开关。",
                "These weights consume explicitly published external textures; they are not master switches for native Features."));
            Section(16, "URP 灯光", "URP Lighting", false, () =>
            {
                Property("_DirectIntensity"); Property("_IndirectIntensity"); Property("_ReceiveShadows");
            }, T("用于未发布原生 CP 时的 URP 光照，以及显式开启的额外光源。不会替换原生 CP 主光或专用角色阴影。",
                "Used without native CP lighting and by explicitly enabled URP extra lights. Does not replace native CP main light or character shadows."));
            Section(8, "渲染状态与调试", "Render State & Debug", true, () =>
            {
                DrawDebug();
                EditorGUI.BeginChangeCheck(); Property("_RenderStateMode");
                if (EditorGUI.EndChangeCheck() && properties.TryGetValue("_RenderStateMode", out MaterialProperty changed)
                    && !changed.hasMixedValue && changed.floatValue < .5f) ValidateTargets(true);
                if (Enabled("_RenderStateMode"))
                { Property("_SrcBlend"); Property("_DstBlend"); Property("_AlphaSrcBlend"); Property("_AlphaDstBlend"); Property("_ZWrite"); Property("_ZTest"); }
                editor.EnableInstancingField(); editor.RenderQueueField();
                if (GUILayout.Button(new GUIContent(T("应用表面预设", "Apply surface preset"),
                    T("主动重建混合、深度和队列。普通属性编辑保留导入的渲染状态及禁用 Pass。", "Deliberately rebuild blend, depth and queue. Ordinary edits preserve imported state and disabled passes.")), EditorStyles.miniButton))
                { editor.RegisterPropertyChangeUndo("Endfield rendering state"); ValidateTargets(true); }
            });
        }

        private void DrawDebug() => Popup("_DebugMode", new[] {
            "关闭", "基础色", "法线", "P 贴图 RGB", "漫反射与间接光", "高光", "面部 SDF", "材质 AO", "外部输入",
            "URP 阴影", "粗糙度", "皮肤 LUT", "头发各向异性", "面部 CMM", "高光色带诊断", "原生辐射度",
            "原生光照等级", "原生门控", "原生漫反射色", "原生探针", "Rim 深度方向", "Rim 深度门控", "Rim 深度值"
        }, new[] {
            "Off", "Albedo", "Normal", "Packed RGB", "Diffuse + indirect", "Specular", "Face SDF", "Material AO", "External inputs",
            "URP shadow", "Roughness", "Skin LUT", "Hair anisotropy", "Face CMM", "Specular ramp diagnostic", "Native radiance",
            "Native light grade", "Native gates", "Native diffuse color", "Native probe", "Rim depth orientation", "Rim depth gate", "Rim depth values"
        });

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
                    // Only an explicit surface action may reset imported render state.
                    if (queue) EndfieldMaterialUtility.Validate(material, true);
                    SynchronizeNativeKeywords(material);
                }
        }
        private static void SynchronizeNativeKeywords(Material material)
        {
            foreach (var pair in new[] { new[] { "_StrokeOn", "_STROKE_ON" }, new[] { "_SpecularLine", "_SPECULAR_LINE" },
                new[] { "_UseEmotionMap", "_EMOTION_MAP" }, new[] { "_UseNativeHighlight", "_HIGHLIGHT_MAP" },
                new[] { "_SilkStockings", "_SILK_STOCKINGS" }, new[] { "_ClearCoat", "_CLEARCOAT" },
                new[] { "_UseCharacterFur", "_CHARACTER_FUR" },
                new[] { "_FurDyeEnable", "_CHARACTER_FUR_DYE" },
                new[] { "_EnableCharacterVFX", "_CHARACTER_VFX_SPECIAL" } })
                if (material.HasProperty(pair[0]))
                {
                    if (material.GetFloat(pair[0]) > .5f) material.EnableKeyword(pair[1]);
                    else material.DisableKeyword(pair[1]);
                }
            if (material.HasProperty("_UseCharacterFur") && material.GetFloat("_UseCharacterFur") <= .5f)
                material.DisableKeyword("_CHARACTER_FUR_DYE");
        }

        private bool IsOnlyType(int value) => properties.TryGetValue("_MaterialType", out MaterialProperty type)
            && !type.hasMixedValue && Mathf.RoundToInt(type.floatValue) == value;
        private bool IsType(int value) => properties.TryGetValue("_MaterialType", out MaterialProperty type)
            && (type.hasMixedValue || Mathf.RoundToInt(type.floatValue) == value);
        private bool Enabled(string name) => properties.TryGetValue(name, out MaterialProperty p) && (p.hasMixedValue || p.floatValue > .5f);

        private void Header()
        {
            Rect rect = EditorGUILayout.GetControlRect(false, 32);
            EditorGUI.DrawRect(rect, EditorGUIUtility.isProSkin ? new Color(.12f, .14f, .17f) : new Color(.86f, .88f, .90f));
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 3, rect.height), new Color(.24f, .54f, .88f));
            GUI.Label(new Rect(rect.x + 11, rect.y + 7, rect.width - 80, 20), T("HoShader 终末地 URP", "HoShader Endfield URP"), EditorStyles.boldLabel);
            if (GUI.Button(new Rect(rect.xMax - 62, rect.y + 7, 56, 19), English ? "EN / 中" : "中 / EN", EditorStyles.miniButton))
                EditorPrefs.SetBool(LanguageKey, !English);
        }

        private void Section(int group, string zh, string en, bool defaultOpen, Action draw, string tooltip = null)
        {
            string key = "HoShader.ZMDGUI." + group;
            bool open = SessionState.GetBool(key, defaultOpen);
            EditorGUILayout.Space(3);
            Rect rect = EditorGUILayout.GetControlRect(false, 24);
            bool alternate = sectionIndex++ % 2 != 0;
            Color background = EditorGUIUtility.isProSkin
                ? (alternate ? new Color(.245f, .255f, .27f) : new Color(.205f, .215f, .23f))
                : (alternate ? new Color(.83f, .85f, .87f) : new Color(.89f, .90f, .92f));
            EditorGUI.DrawRect(rect, background);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 1, rect.width, 1), new Color(0, 0, 0, .1f));
            Rect fold = new Rect(rect.x + 5, rect.y + 3, rect.width - 27, 18);
            open = EditorGUI.Foldout(fold, open, new GUIContent(T(zh, en), tooltip), true, EditorStyles.foldoutHeader);
            if (!string.IsNullOrEmpty(tooltip)) GUI.Label(new Rect(rect.xMax - 21, rect.y + 3, 18, 18), EndfieldInspectorUI.Info(tooltip));
            SessionState.SetBool(key, open);
            if (!open) return;
            rowIndex = 0;
            using (new EditorGUILayout.VerticalScope(EndfieldInspectorUI.SectionBody)) draw();
        }

        private GUIContent Label(MaterialProperty property)
        {
            string text = Labels.TryGetValue(property.name, out string[] pair) ? pair[English ? 1 : 0] : property.displayName;
            string hint = Hint(property.name);
            return new GUIContent(text, string.IsNullOrEmpty(hint) ? property.name : hint + "\n\n" + property.name);
        }
        private string Hint(string name)
        {
            if (properties.TryGetValue(name, out MaterialProperty p) && p.propertyType == ShaderPropertyType.Texture)
                try
                {
                    var slot = EndfieldTextureRegistry.Read().slots.FirstOrDefault(s => s.property == name && s.shader == "HoShader/Endfield/URP/Character");
                    if (slot != null) return slot.Channels(English) + "\n" + slot.Sampling(English) + "\n" + slot.Notes(English);
                }
                catch (Exception) { /* The Texture Control tab reports registry errors; keep material editing available. */ }
            switch (name)
            {
                case "_NativeIllumination": return T("需要角色 CP 发布组件、参考坐标与当前相机 Feature 输入。材质数值不能代替输入发布。", "Requires CP publishers, reference axes and current-camera Feature inputs; material values do not publish those inputs.");
                case "_Reflectivity": return T("未启用 P 贴图时使用；启用后读取 P.G。", "Used without the packed map; otherwise reflectivity comes from P.G.");
                case "_Metallic": return T("服装 P.R 为金属度；头发 P.R 为切线框架混合。未启用 P 时使用此数值。", "Cloth P.R is metal; hair P.R blends tangent frames. Without P, this scalar supplies the value.");
                case "_ShadowColorBrightness": case "_ShadowColorSaturation": return T("原生光照中生成暗部底色；皮肤启用 LUT 时按 LUT 权重混合。", "Builds native shadow albedo; skin blends it with its LUT according to LUT weight.");
                case "_NormalEncoding": return T("原始数据选 SourcePacked，按材质族解码通道；保持原图的线性／sRGB属性。艾尔黛拉毛发法线即为sRGB。使用Default原始四通道，Unity NormalMap导入会重排通道并破坏头发BA。", "SourcePacked decodes channels by material family. Preserve the source Linear/sRGB flag: Ardelia fur normals are sRGB. Keep Default four-channel data; Unity NormalMap import swizzles channels and destroys hair BA.");
                case "_EyeNative": return T("虹膜启用伪球面几何与视差；同属 Eye 的眉毛应关闭。", "Irises use sphere geometry and parallax; Eye-family brows disable this.");
                case "_AnisotropyValue": case "_AnisotropyValue2": return T("原始 0–1 参数，公式内映射至 −1–1 位移。", "Source 0–1 value, remapped to a −1–1 shift in the shader.");
                case "_StrokeOn": return T("同步 _STROKE_ON 关键词，贴图存在不会自动启用。", "Synchronizes _STROKE_ON; texture presence never enables it.");
                case "_SpecularLine": return T("同步 _SPECULAR_LINE 关键词，同时影响高光与漫反射。", "Synchronizes _SPECULAR_LINE; affects specular and diffuse.");
                case "_HairDrawUnderBrow": return T("依据原 _DRAW_UNDER_BROW 关键词设置。只裁剪头发的 Receiver 与 Overlay 接收深度；贴图存在不自动启用，HairT 原分支关闭时保持关闭。", "Set from the source _DRAW_UNDER_BROW keyword. Clips only hair Receiver and Overlay receiver depth; assigning a texture never enables it. Keep HairT disabled when its source branch is off.");
                case "_HairBrowMaskThreshold": return T("保留原遮罩 R≥此阈值的片段，采样为线性 Clamp 与原生 mip bias；不改变 Forward 头发颜色。", "Retain source mask fragments with R at least this threshold. Uses linear clamp and native mip bias; Forward hair color is unchanged.");
                case "_UseEmotionMap": return T("同步 _EMOTION_MAP 关键词；使用原 2×2 图集与索引。", "Synchronizes _EMOTION_MAP; uses the source 2×2 atlas and index.");
                case "_UseNativeHighlight": return T("同步 _HIGHLIGHT_MAP；高光图消费完整 RGB 与参考坐标偏移。", "Synchronizes _HIGHLIGHT_MAP; the highlight consumes full RGB and reference-frame UV offset.");
                case "_SilkStockings": return T("同步 _SILK_STOCKINGS。角色原材质的关键词是是否启用的依据。", "Synchronizes _SILK_STOCKINGS. The source material keyword determines enablement.");
                case "_SpecRampIridescentMode": return T("原模式值：0 使用服装 NDF 查询；1 使用 N·V 的平方，并将 RS 色彩送入环境反射。仅在高光色带启用时生效；源值不额外钳制。", "Source mode: 0 queries the cloth NDF; 1 queries squared N·V and colors the environment reflection with RS. Requires Specular Ramp; the source scalar is not additionally clamped.");
                case "_SilkStockingsColor": return T("RGB 为丝织物色；Alpha 与 Base.A 共同控制视角颜色覆盖，不是表面透明度。", "RGB is the silk tint. Alpha and Base.A control view-dependent color coverage, not surface transparency.");
                case "_SilkStockingsSpecularValue": return T("对原服装半向量加 View×此值后归一化，仅影响丝光各向异性瓣。", "Normalize the cloth half-vector plus View times this value; affects only the anisotropic silk lobe.");
                case "_FurDirMapEnable": return T("只缩放方向图 RG 的流向偏移。B 密度与顶点 A 长度始终参与，不会随此值关闭。", "Scales only direction-map RG flow. Density B and vertex length A remain active at zero.");
                case "_FurSharpen": return T("将各层覆盖阈值向其平方根混合，再执行原 ±.25 平滑区间。秋栗源值为 0。", "Blends each layer's cutoff toward its square root before the source ±.25 smooth interval. Akekuri's source value is zero.");
                case "_FurColorEnable": case "_FurColor": return T("基础色乘按层深增长的染色，最外层权重为强度的一半；先于暗部底色计算。Alpha 不参与。秋栗原分支关闭。", "Multiplies base color by a layer-dependent tint before shadow albedo. At the tip, the weight is half the strength; color alpha is unused. Disabled in Akekuri's source material.");
                case "_FurDyeEnable": return T("同步原 _CHARACTER_FUR_DYE 编译变体。绑定贴图不会自动开启；仅毛壳消费。秋栗原分支关闭。", "Selects the original _CHARACTER_FUR_DYE compile-time variant for Fur. Texture assignment never enables it. Disabled in the captured Akekuri material.");
                case "_FurNoise": return T("原 _FurNoise 同时控制每层流向扰动与主光 TT 调制。复用毛噪声图 R，不是 AO；秋栗为 0，艾尔黛拉为 1，不按贴图存在自动开启。", "Source _FurNoise drives both layer-flow jitter and main-light TT modulation, reusing FurMap R rather than AO. Akekuri is 0 and Ardelia is 1; assigning a texture never enables it.");
                case "_VFXMainUVSet": case "_VFXBlendUVSet": case "_UseBlendUVSet": return T("UV0 是 Base ST 变换后的坐标；关闭独立混合 UV 时复用主图坐标。已核对网格 UV0/UV1；源屏幕/投影 UV 还需专用坐标输入。", "UV0 is already Base-ST transformed. Blend reuses main UV unless independent selection is enabled. Mesh UV0/UV1 are audited; source screen/projection coordinates still need their producer.");
                case "_VFXSpecialParam": return T("XY 为主图、ZW 为混合图的每秒位移，滚动在各自 ST 前。原 _VFXParams0.w 可由独立角色 MPB 或相机 API 提供；缺省使用 Unity 预览时间。", "XY main and ZW blend velocity apply before their STs. Independent actor MPB/camera API supplies source _VFXParams0.w; the default is Unity preview time.");
                case "_VFXAlphaAffectTotalMat": return T("独立于特效颜色叠加的原整体透明度乘子。捕获艾尔黛拉关闭；关闭不代表不渲染特效颜色。", "The source whole-material opacity multiplier is independent of additive VFX color. Captured Ardelia disables it while retaining color addition.");
                case "_FurDyeMap": case "_FurDyeIntensity": return T("从 Base ST 逆变换恢复 UV0 后应用染色图自己的 ST，以原全局 mip bias 和线性 Repeat 采样 RGB，按原屏幕式融合；不裁切强度、不消费贴图 A、不改变原 Alpha。保留源 sRGB 和完整 mip。", "Recover UV0 from Base ST, apply the dye map's own ST, and sample RGB with source mip bias and linear repeat. Original screen-style blending; no intensity clamp, dye-alpha use or surface-alpha change. Preserve source sRGB and all mips.");
                case "_OverlayDisableDrawUnderHair": return T("眼部变体跳过 Hair 元数据测试，遵循原程序分支。", "The eye variant skips the hair metadata test, matching the source branch.");
                case "_RenderStateMode": return T("Explicit 保留原混合、深度、队列与禁用 Pass；切换 SurfacePreset 会应用表面预设。", "Explicit preserves source blend, depth, queue and disabled passes. Switching to SurfacePreset applies conventional surface state.");
                case "_ExternalSelfShadow": case "_ExternalScreenRim": case "_ExternalHairShadow": case "_ExternalGI":
                    return T("仅在发布者声明当前相机纹理有效时参与计算；不是原生 Feature 的开关。", "Consumed only when a publisher marks the current-camera texture valid; not a native Feature switch.");
                default: return string.Empty;
            }
        }
        private void Property(string name)
        {
            if (!properties.TryGetValue(name, out MaterialProperty p)) return;
            GUIContent label = Label(p);
            float height = editor.GetPropertyHeight(p, label.text);
            editor.ShaderProperty(EndfieldInspectorUI.Row(ref rowIndex, height), p, label);
        }
        private void Popup(string name, string[] zh, string[] en)
        {
            if (!properties.TryGetValue(name, out MaterialProperty p)) return;
            bool mixed = EditorGUI.showMixedValue;
            EditorGUI.showMixedValue = p.hasMixedValue;
            EditorGUI.BeginChangeCheck();
            int value = EditorGUI.Popup(EndfieldInspectorUI.Row(ref rowIndex), Label(p), Mathf.RoundToInt(p.floatValue),
                Array.ConvertAll(English ? en : zh, s => new GUIContent(s)));
            if (EditorGUI.EndChangeCheck()) p.floatValue = value;
            EditorGUI.showMixedValue = mixed;
        }
        private void Texture(string name, string companion = null)
        {
            if (!properties.TryGetValue(name, out MaterialProperty map)) return;
            MaterialProperty extra = null;
            if (companion != null) properties.TryGetValue(companion, out extra);
            bool hasST = (map.propertyFlags & ShaderPropertyFlags.NoScaleOffset) == 0;
            string key = "HoShader.ZMDGUI.TextureST." + name;
            bool open = hasST && SessionState.GetBool(key, false);
            using (new EditorGUILayout.HorizontalScope())
            {
                editor.TexturePropertySingleLine(Label(map), map, extra);
                if (hasST)
                {
                    bool next = GUILayout.Toggle(open, new GUIContent("T", T("展开 / 收起平铺与偏移", "Show / hide tiling and offset")),
                        EditorStyles.miniButton, GUILayout.Width(20), GUILayout.Height(18));
                    if (next != open) SessionState.SetBool(key, open = next);
                }
            }
            if (open) using (new EditorGUI.IndentLevelScope(1)) editor.TextureScaleOffsetProperty(map);
        }
    }

    internal static class EndfieldInspectorUI
    {
        private static GUIStyle sectionBody;
        internal static GUIStyle SectionBody => sectionBody ?? (sectionBody = new GUIStyle { padding = new RectOffset(8, 4, 4, 5) });
        internal static GUIContent Info(string tooltip) => new GUIContent(EditorGUIUtility.IconContent("console.infoicon.sml").image, tooltip);
        internal static Rect Row(ref int index, float height = 20)
        {
            Rect rect = EditorGUILayout.GetControlRect(true, Mathf.Max(EditorGUIUtility.singleLineHeight, height));
            if (index++ % 2 != 0) EditorGUI.DrawRect(new Rect(rect.x - 2, rect.y - 1, rect.width + 4, rect.height + 2),
                EditorGUIUtility.isProSkin ? new Color(1, 1, 1, .025f) : new Color(0, 0, 0, .025f));
            return rect;
        }
    }
}
