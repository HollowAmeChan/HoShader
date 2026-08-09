using System.Collections.Generic;
using UnityEditor;

namespace HoShader.Editor
{
    /// <summary>
    /// HoShader editor localization catalog. Keys are stable editor identifiers;
    /// display text is never used as a lookup key.
    /// </summary>
    internal static class HoShaderLanguage
    {
        private const string LanguagePreferenceKey = "HoShader.GUI.Language.English";

        private struct TextEntry
        {
            public readonly string Chinese;
            public readonly string English;

            public TextEntry(string chinese, string english)
            {
                Chinese = chinese;
                English = english;
            }
        }

        private static readonly Dictionary<string, TextEntry> Texts =
            new Dictionary<string, TextEntry>
            {
                { "header.transparent", new TextEntry("水晶宝石 · 透明", "Crystal Gem · Transparent") },
                { "header.presets", new TextEntry("预设", "Presets") },
                { "panel.surface", new TextEntry("表面", "Surface") },
                { "panel.transparency", new TextEntry("透明", "Transparency") },
                { "panel.optics", new TextEntry("宝石光学", "Gem Optics") },
                { "panel.lighting", new TextEntry("光照", "Lighting") },
                { "panel.rendering", new TextEntry("渲染设置", "Rendering Settings") },

                { "section.surface", new TextEntry("表面", "Surface") },
                { "section.internalAppearance", new TextEntry("光隙外观", "Field Appearance") },
                { "section.internalStructure", new TextEntry("光隙结构", "Field Structure") },
                { "section.internalDetail", new TextEntry("光隙细节", "Field Detail") },
                { "section.internalPath", new TextEntry("光路", "Ray Path") },
                { "section.advanced", new TextEntry("高级", "Advanced") },
                { "section.output", new TextEntry("输出", "Output") },
                { "section.fiberFlow", new TextEntry("絮状流动", "Inclusion Flow") },
                { "section.fiberSampling", new TextEntry("絮状采样", "Inclusion Sampling") },
                { "section.fiberShape", new TextEntry("絮状形态", "Inclusion Shape") },
                { "section.fiberColor", new TextEntry("絮状颜色", "Inclusion Color") },
                { "section.fireCommon", new TextEntry("总控", "Common") },
                { "section.fireFacet", new TextEntry("切面", "Facet") },
                { "section.fireHighlight", new TextEntry("高光", "Highlight") },
                { "section.fireSparkle", new TextEntry("闪烁", "Sparkle") },
                { "section.shadows", new TextEntry("阴影", "Shadows") },
                { "section.causticsShape", new TextEntry("形态与流动", "Shape & Flow") },
                { "section.fireRefraction", new TextEntry("折射", "Refraction") },

                { "component.internalField", new TextEntry("内部光隙", "Internal Field") },
                { "component.matcap", new TextEntry("MatCap", "MatCap") },
                { "component.flake", new TextEntry("切面闪烁", "Facet Flake") },
                { "component.inclusions", new TextEntry("絮状杂质", "Inclusions") },
                { "component.fire", new TextEntry("火彩", "Fire") },
                { "component.caustics", new TextEntry("内部焦散", "Internal Caustics") },
                { "component.refraction", new TextEntry("屏幕折射", "Screen Refraction") },
                { "component.facetNormal", new TextEntry("次级法线", "Secondary Normal") },
                { "component.doubleSided", new TextEntry("双面", "Double-Sided") },
                { "component.outline", new TextEntry("描边", "Outline") },
                { "component.bodyLighting", new TextEntry("主体光照", "Body Lighting") },
                { "component.fillLight1", new TextEntry("补光1", "Fill Light 1") },
                { "component.fillLight2", new TextEntry("补光2", "Fill Light 2") },
                { "component.reflection", new TextEntry("反射", "Reflection") },
                { "component.highlight", new TextEntry("高光", "Highlight") },

                { "preset.default", new TextEntry("默认", "Default") },
                { "preset.global.ice00", new TextEntry("冰0", "Ice 0") },
                { "preset.global.ice01", new TextEntry("冰1", "Ice 1") },
                { "preset.disable", new TextEntry("禁用", "Disable") },
                { "preset.enableOnly", new TextEntry("仅启用此组分", "Enable Only This Component") },
                { "preset.enableOnlyUnavailable", new TextEntry("仅启用此组分（先开启编译）", "Enable Only This Component (Compile It First)") },
                { "preset.global", new TextEntry("全局预设", "Global Presets") },
                { "preset.globalUnavailable", new TextEntry("全局预设（未找到材质）", "Global Presets (No Materials Found)") },
                { "preset.global.opal00", new TextEntry("欧泊 0", "Opal 0") },
                { "preset.global.opal01", new TextEntry("欧泊 1", "Opal 1") },
                { "preset.global.pinkDiamond", new TextEntry("粉钻", "Pink Diamond") },
                { "preset.global.amethyst00", new TextEntry("紫水晶 0", "Amethyst 0") },
                { "preset.global.amethyst01", new TextEntry("紫水晶 1", "Amethyst 1") },
                { "preset.global.amethyst02", new TextEntry("紫水晶 2", "Amethyst 2") },
                { "preset.global.ruby00", new TextEntry("红宝石 0", "Ruby 0") },
                { "preset.global.ruby01", new TextEntry("红宝石 1", "Ruby 1") },
                { "preset.global.ruby02", new TextEntry("红宝石 2", "Ruby 2") },
                { "preset.global.emerald00", new TextEntry("绿宝石 0", "Emerald 0") },
                { "preset.global.emerald01", new TextEntry("绿宝石 1", "Emerald 1") },
                { "preset.global.emerald02", new TextEntry("绿宝石 2", "Emerald 2") },
                { "preset.global.sapphire00", new TextEntry("蓝宝石 0", "Sapphire 0") },
                { "preset.global.sapphire01", new TextEntry("蓝宝石 1", "Sapphire 1") },
                { "preset.global.sapphire02", new TextEntry("蓝宝石 2", "Sapphire 2") },
                { "preset.global.diamond", new TextEntry("钻石", "Diamond") },
                { "preset.global.diamondMatCapSoft", new TextEntry("钻石 · 柔和 MatCap", "Diamond · Soft MatCap") },
                { "preset.global.diamondMatCapFaceted", new TextEntry("钻石 · 切面 MatCap", "Diamond · Faceted MatCap") },
                { "tooltip.showTextureTransform", new TextEntry("显示平铺与偏移", "Show tiling and offset") },
                { "tooltip.hideTextureTransform", new TextEntry("隐藏平铺与偏移", "Hide tiling and offset") },
                { "tooltip.compileComponent", new TextEntry("编译此组分", "Compile this component") },
                { "tooltip.resetSection", new TextEntry("重置本组参数", "Reset section parameters") },
                { "tooltip.compileProperty", new TextEntry("勾选后编译", "Compile when enabled") },

                { "enum.world", new TextEntry("世界", "World") },
                { "enum.local", new TextEntry("局部", "Local") },
                { "enum.localOneToOne", new TextEntry("局部一比一", "Local One-to-One") },
                { "enum.add", new TextEntry("相加", "Add") },
                { "enum.multiply", new TextEntry("相乘", "Multiply") },
                { "enum.screen", new TextEntry("滤色", "Screen") },
                { "enum.none", new TextEntry("无", "None") },
                { "enum.vertexR", new TextEntry("顶点 R", "Vertex R") },
                { "enum.vertexRGBA", new TextEntry("顶点 RGBA", "Vertex RGBA") },
                { "enum.marble", new TextEntry("大理石", "Marble") },
                { "enum.veins", new TextEntry("脉络", "Veins") },

                { "label.texture", new TextEntry("贴图", "Texture") },
                { "label.strengthMaskR", new TextEntry("强度遮罩 (R)", "Strength Mask (R)") },
                { "label.color", new TextEntry("颜色", "Color") },
                { "label.strength", new TextEntry("强度", "Strength") },
                { "label.sharpness", new TextEntry("锐度", "Sharpness") },
                { "label.colorVariation", new TextEntry("颜色变化", "Color Variation") },
                { "property.enableShadowCaster", new TextEntry("投射", "Cast Shadows") },

                { "property.mainTexture", new TextEntry("主贴图", "Main Texture") },
                { "property.opacityMask", new TextEntry("可见性遮罩 (R)", "Visibility Mask (R)") },
                { "property.normalStrength", new TextEntry("法线强度", "Normal Strength") },
                { "property.facetNormalDensity", new TextEntry("晶胞密度", "Cell Density") },
                { "property.facetNormalDepth", new TextEntry("细节深度", "Detail Depth") },
                { "property.facetNormalEdgeSoftness", new TextEntry("边界柔和度", "Boundary Softness") },
                { "property.facetNormalRandomness", new TextEntry("方向随机度", "Direction Randomness") },
                { "property.facetNormalSeed", new TextEntry("随机种子", "Random Seed") },
                { "property.normalMap", new TextEntry("法线贴图", "Normal Map") },
                { "property.sphericalNormalBlend", new TextEntry("球形法线混合", "Spherical Normal Blend") },
                { "property.refractionDistortion", new TextEntry("屏幕偏移", "Screen Offset") },
                { "property.refractionFresnelPower", new TextEntry("菲涅尔范围", "Fresnel Range") },
                { "property.baseTintStrength", new TextEntry("主色染色", "Main Color Tint") },
                { "property.ior", new TextEntry("折射率", "Index of Refraction") },
                { "property.refractionTint", new TextEntry("折射染色", "Refraction Tint") },
                { "property.refractionContrast", new TextEntry("折射画面对比", "Refracted Image Contrast") },
                { "property.chromaticAberration", new TextEntry("色散强度", "Dispersion Strength") },
                { "property.refractionBlur", new TextEntry("模糊强度", "Blur Strength") },
                { "property.refractionBlurRadius", new TextEntry("模糊半径 (像素)", "Blur Radius (Pixels)") },
                { "property.dispersion", new TextEntry("色散", "Dispersion") },
                { "property.blur", new TextEntry("模糊", "Blur") },
                { "property.backfaceStrength", new TextEntry("强度", "Strength") },
                { "property.backfaceContrast", new TextEntry("背面明暗分离", "Backface Tonal Separation") },
                { "property.backfacePreview", new TextEntry("预览背面输入", "Preview Backface Input") },
                { "property.outlineWidth", new TextEntry("宽度", "Width") },
                { "property.outlineMask", new TextEntry("厚度遮罩 (R)", "Thickness Mask (R)") },
                { "property.outlineVertexColorMode", new TextEntry("顶点色用途", "Vertex Color Usage") },
                { "property.outlineColor", new TextEntry("颜色与透明度", "Color & Opacity") },
                { "property.outlineAngleCorrection", new TextEntry("视角厚度修正", "View Thickness Correction") },
                { "property.outlineMainColorMix", new TextEntry("主色影响", "Main Color Influence") },
                { "property.outlineLightColorMix", new TextEntry("灯光颜色影响", "Light Color Influence") },
                { "property.outlineLightStrength", new TextEntry("灯光明暗影响", "Light Contrast Influence") },
                { "property.outlineShadowReceive", new TextEntry("阴影影响", "Shadow Influence") },
                { "property.crackEmissionStrength", new TextEntry("自发光强度", "Emission Strength") },
                { "property.internalStrength", new TextEntry("光隙强度", "Field Strength") },
                { "property.crackMainNoise", new TextEntry("主噪声 (R)", "Main Noise (R)") },
                { "property.volumeNoiseScale", new TextEntry("结构密度", "Structure Density") },
                { "property.volumeMainPower", new TextEntry("结构对比", "Structure Contrast") },
                { "property.volumeMainMultiply", new TextEntry("结构强度", "Structure Strength") },
                { "property.crackDetailNoise", new TextEntry("细节噪声 (R)", "Detail Noise (R)") },
                { "property.volumeSecondaryStrength", new TextEntry("细节强度", "Detail Strength") },
                { "property.volumeSpace", new TextEntry("采样空间", "Sampling Space") },
                { "property.volumeOffset", new TextEntry("空间偏移 XYZ", "Space Offset XYZ") },
                { "property.volumeStretch", new TextEntry("结构拉伸 XYZ", "Structure Stretch XYZ") },
                { "property.stepLength", new TextEntry("结构深度", "Structure Depth") },
                { "property.fieldStepFade", new TextEntry("深度衰减", "Depth Fade") },
                { "property.fieldShapePower", new TextEntry("结构形状", "Structure Shape") },
                { "property.internalRayBend", new TextEntry("光路弯曲", "Ray Bend") },
                { "property.useSurfaceNoise", new TextEntry("启用噪声", "Enable Noise") },
                { "property.surfaceNoise", new TextEntry("噪声", "Noise") },
                { "property.surfaceNoiseScale", new TextEntry("缩放", "Scale") },
                { "property.surfaceNoiseStrength", new TextEntry("强度", "Strength") },
                { "property.surfaceNoiseParallax", new TextEntry("视差", "Parallax") },
                { "property.glowColor0", new TextEntry("暗部颜色", "Shadow Color") },
                { "property.glowColor1", new TextEntry("中间颜色", "Mid Color") },
                { "property.glowColor2", new TextEntry("亮部颜色", "Highlight Color") },
                { "property.glowThreshold1", new TextEntry("中间起点", "Midpoint") },
                { "property.glowThreshold2", new TextEntry("亮部起点", "Highlight Start") },
                { "property.glowVolumePower", new TextEntry("辉光形状", "Glow Shape") },
                { "property.glowContrast", new TextEntry("辉光对比", "Glow Contrast") },
                { "property.matcapBlendMode", new TextEntry("叠加模式", "Blend Mode") },
                { "property.flakeStrength", new TextEntry("强度", "Strength") },
                { "property.flakeSizeFront", new TextEntry("正面尺度", "Front Scale") },
                { "property.flakeSizeBack", new TextEntry("背面尺度", "Back Scale") },
                { "property.flakeShear", new TextEntry("剪切", "Shear") },
                { "property.flakeBrighten", new TextEntry("提亮", "Brighten") },
                { "property.flakeDarken", new TextEntry("压暗", "Darken") },
                { "property.flakeTwinkle", new TextEntry("闪烁扰动", "Twinkle") },
                { "property.flakeNormalBlend", new TextEntry("法线混合", "Normal Blend") },
                { "property.inclusionBrightness", new TextEntry("亮度", "Brightness") },
                { "property.flowSpeed", new TextEntry("流动速度", "Flow Speed") },
                { "property.flowStrength", new TextEntry("流动强度", "Flow Strength") },
                { "property.flowPhase", new TextEntry("流动相位", "Flow Phase") },
                { "property.fiberFresnel", new TextEntry("边缘混合", "Edge Blend") },
                { "property.fiberSpace", new TextEntry("空间", "Space") },
                { "property.fiberOffset", new TextEntry("偏移 XYZ", "Offset XYZ") },
                { "property.fiberMode", new TextEntry("模式", "Mode") },
                { "property.fiberDensity", new TextEntry("密度", "Density") },
                { "property.fiberDepth", new TextEntry("深度", "Depth") },
                { "property.fiberSharpness", new TextEntry("锐度", "Sharpness") },
                { "property.fiberMainColor", new TextEntry("主色", "Main Color") },
                { "property.fiberSecondaryColor", new TextEntry("变化色", "Variation Color") },
                { "property.fiberColorVariation", new TextEntry("颜色变化", "Color Variation") },
                { "property.causticsRamp", new TextEntry("渐变", "Ramp") },
                { "property.causticsColor", new TextEntry("颜色", "Color") },
                { "property.causticsDensity", new TextEntry("密度", "Density") },
                { "property.causticsSharpness", new TextEntry("锐度", "Sharpness") },
                { "property.causticsThreshold", new TextEntry("阈值", "Threshold") },
                { "property.causticsFlowSpeed", new TextEntry("流速", "Flow Speed") },
                { "property.causticsLightInfluence", new TextEntry("主光方向影响", "Key Light Influence") },
                { "property.fireStrengthMask", new TextEntry("总强度遮罩 (R)", "Total Strength Mask (R)") },
                { "property.fireEmissionRamp", new TextEntry("颜色渐变", "Color Ramp") },
                { "property.fireEmissionColor", new TextEntry("HDR 颜色", "HDR Color") },
                { "property.fireSaturation", new TextEntry("饱和度", "Saturation") },
                { "property.fireHueOffset", new TextEntry("色相偏移", "Hue Offset") },
                { "property.fireThreshold", new TextEntry("显现阈值", "Visibility Threshold") },
                { "property.fireDispersion", new TextEntry("色散", "Dispersion") },
                { "property.fireBounces", new TextEntry("折返次数", "Bounce Count") },
                { "property.fireFacetScale", new TextEntry("法线频率", "Normal Frequency") },
                { "property.fireEnvironmentStrength", new TextEntry("环境强度", "Environment Strength") },
                { "property.fireInternalSceneStrength", new TextEntry("屏幕透射", "Screen Transmission") },
                { "property.fireInternalThreshold", new TextEntry("亮度阈值", "Luminance Threshold") },
                { "property.fireInternalSoftness", new TextEntry("过渡柔和度", "Transition Softness") },
                { "property.fireHighlightThreshold", new TextEntry("高光显现阈值", "Highlight Threshold") },
                { "property.fireSparkleAngularSize", new TextEntry("显现范围", "Visibility Range") },
                { "property.fireSparkleScale", new TextEntry("多边形尺度", "Polygon Scale") },
                { "property.fireSparkleDensity", new TextEntry("多边形密度", "Polygon Density") },
                { "property.fireSparklePolygonInset", new TextEntry("多边形间隙", "Polygon Gap") },
                { "property.fireSparklePolygonSoftness", new TextEntry("边缘柔和度", "Edge Softness") },
                { "property.fireSparkleColorVariation", new TextEntry("颜色变化", "Color Variation") },
                { "property.fireScintillation", new TextEntry("变化", "Variation") },
                { "property.fireSparkleSpeed", new TextEntry("速度", "Speed") },
                { "property.bodyLightingStrength", new TextEntry("明暗强度", "Light Contrast") },
                { "property.bodyAmbientStrength", new TextEntry("环境底光", "Ambient Fill") },
                { "property.shadowReceiveStrength", new TextEntry("接收强度", "Receive Strength") },
                { "property.shadowCasterCutoff", new TextEntry("投射裁剪阈值", "Caster Cutoff") },
                { "property.fillLightViewRotation", new TextEntry("视角旋转 (圈)", "View Rotation (Turns)") },
                { "property.fillLightThreshold", new TextEntry("显现阈值", "Visibility Threshold") },
                { "property.fillLightSharpness", new TextEntry("边界锐度", "Boundary Sharpness") },
                { "property.reflectionRoughness", new TextEntry("粗糙度", "Roughness") },
                { "property.smoothness", new TextEntry("平滑度", "Smoothness") },
                { "property.highlightSharpness", new TextEntry("锐度", "Sharpness") }
            };

        private static readonly Dictionary<string, string> PropertyKeys =
            new Dictionary<string, string>
            {
                { "_BaseColor", "label.color" }, { "_MainTex", "property.mainTexture" }, { "_OpacityMaskTex", "property.opacityMask" },
                { "_NormalStrength", "property.normalStrength" },
                { "_NormalMap", "property.normalMap" }, { "_SphericalNormalBlend", "property.sphericalNormalBlend" },
                { "_FacetNormalStrength", "label.strength" }, { "_FacetNormalScale", "property.facetNormalDensity" },
                { "_FacetNormalDepth", "property.facetNormalDepth" }, { "_FacetNormalEdgeSoftness", "property.facetNormalEdgeSoftness" },
                { "_FacetNormalRandomness", "property.facetNormalRandomness" }, { "_FacetNormalSeed", "property.facetNormalSeed" },
                { "_FacetNormalStrengthMask", "label.strengthMaskR" }, { "_RefractionDistortion", "property.refractionDistortion" },
                { "_RefractionFresnelPower", "property.refractionFresnelPower" }, { "_BaseTintStrength", "property.baseTintStrength" },
                { "_IOR", "property.ior" },
                { "_RefractionTint", "property.refractionTint" }, { "_RefractionContrast", "property.refractionContrast" },
                { "_ChromaticAberration", "property.chromaticAberration" }, { "_RefractionBlur", "property.refractionBlur" },
                { "_RefractionBlurRadius", "property.refractionBlurRadius" }, { "_BackfaceStrength", "property.backfaceStrength" },
                { "_OutlineMaskTex", "property.outlineMask" }, { "_OutlineWidth", "property.outlineWidth" }, { "_OutlineColor", "property.outlineColor" },
                { "_OutlineAngleCorrection", "property.outlineAngleCorrection" }, { "_OutlineVertexColorMode", "property.outlineVertexColorMode" },
                { "_OutlineMainColorMix", "property.outlineMainColorMix" },
                { "_OutlineLightColorMix", "property.outlineLightColorMix" }, { "_OutlineLightStrength", "property.outlineLightStrength" },
                { "_OutlineShadowReceive", "property.outlineShadowReceive" },
                { "_BackfaceContrast", "property.backfaceContrast" }, { "_BackfacePreview", "property.backfacePreview" },
                { "_CrackStrength", "property.internalStrength" }, { "_CrackStrengthMask", "label.strengthMaskR" }, { "_CrackEmissionStrength", "property.crackEmissionStrength" },
                { "_CrackMainTex", "property.crackMainNoise" }, { "_VolumeNoiseScale", "property.volumeNoiseScale" },
                { "_VolumeMainPower", "property.volumeMainPower" }, { "_VolumeMainMultiply", "property.volumeMainMultiply" },
                { "_CrackDetailTex", "property.crackDetailNoise" }, { "_VolumeSecondaryStrength", "property.volumeSecondaryStrength" },
                { "_VolumeSpace", "property.volumeSpace" }, { "_VolumeOffset", "property.volumeOffset" }, { "_VolumeStretch", "property.volumeStretch" }, { "_StepLength", "property.stepLength" },
                { "_FieldStepFade", "property.fieldStepFade" }, { "_FieldShapePower", "property.fieldShapePower" }, { "_InternalRayBend", "property.internalRayBend" },
                { "_UseSurfaceNoise", "property.useSurfaceNoise" }, { "_SurfaceNoise", "property.surfaceNoise" }, { "_SurfaceNoiseScale", "property.surfaceNoiseScale" },
                { "_SurfaceNoiseStrength", "property.surfaceNoiseStrength" }, { "_SurfaceNoiseParallax", "property.surfaceNoiseParallax" },
                { "_GlowColor0", "property.glowColor0" }, { "_GlowColor1", "property.glowColor1" }, { "_GlowColor2", "property.glowColor2" },
                { "_GlowThreshold1", "property.glowThreshold1" }, { "_GlowThreshold2", "property.glowThreshold2" },
                { "_GlowVolumePower", "property.glowVolumePower" }, { "_GlowContrast", "property.glowContrast" },
                { "_MatCapTex", "label.texture" }, { "_MatCapColor", "label.color" }, { "_MatCapStrength", "label.strength" }, { "_MatCapStrengthMask", "label.strengthMaskR" },
                { "_MatCapBlendMode", "property.matcapBlendMode" },
                { "_FlakeStrength", "property.flakeStrength" }, { "_FlakeSizeFront", "property.flakeSizeFront" },
                { "_FlakeSizeBack", "property.flakeSizeBack" }, { "_FlakeShear", "property.flakeShear" },
                { "_FlakeBrighten", "property.flakeBrighten" }, { "_FlakeDarken", "property.flakeDarken" },
                { "_FlakeTwinkle", "property.flakeTwinkle" }, { "_FlakeNormalBlend", "property.flakeNormalBlend" },
                { "_InclusionStrength", "label.strength" }, { "_InclusionStrengthMask", "label.strengthMaskR" }, { "_FiberBrightness", "property.inclusionBrightness" },
                { "_FiberFlowSpeed", "property.flowSpeed" }, { "_FiberFlowStrength", "property.flowStrength" }, { "_FiberFlowPhase", "property.flowPhase" },
                { "_FiberFresnel", "property.fiberFresnel" }, { "_FiberSpace", "property.fiberSpace" }, { "_FiberOffset", "property.fiberOffset" },
                { "_FiberMode", "property.fiberMode" }, { "_FiberScale", "property.fiberDensity" }, { "_FiberDepth", "property.fiberDepth" },
                { "_FiberSharpness", "property.fiberSharpness" }, { "_FiberMainColor", "property.fiberMainColor" },
                { "_FiberSecondaryColor", "property.fiberSecondaryColor" }, { "_FiberColorVariation", "property.fiberColorVariation" },
                { "_CausticsStrengthMask", "label.strengthMaskR" }, { "_CausticsStrength", "label.strength" }, { "_CausticsRamp", "property.causticsRamp" },
                { "_CausticsColor", "property.causticsColor" }, { "_CausticsScale", "property.causticsDensity" }, { "_CausticsSharpness", "property.causticsSharpness" },
                { "_CausticsThreshold", "property.causticsThreshold" }, { "_CausticsFlowSpeed", "property.causticsFlowSpeed" }, { "_CausticsLightInfluence", "property.causticsLightInfluence" },
                { "_FireEmissionStrength", "label.strength" }, { "_FireStrengthMask", "property.fireStrengthMask" }, { "_FireEmissionRamp", "property.fireEmissionRamp" }, { "_FireEmissionColor", "property.fireEmissionColor" },
                { "_FireSaturation", "property.fireSaturation" }, { "_FireHueOffset", "property.fireHueOffset" }, { "_FireThreshold", "property.fireThreshold" },
                { "_FireDispersion", "property.fireDispersion" }, { "_FireBounces", "property.fireBounces" },
                { "_FireFacetStrength", "label.strength" }, { "_FireSharpness", "label.sharpness" }, { "_FireFacetColorVariation", "label.colorVariation" },
                { "_FireInternalStrength", "label.strength" }, { "_FireHighlightStrength", "label.strength" }, { "_FireHighlightSharpness", "label.sharpness" },
                { "_FireLightStrength", "label.strength" }, { "_FireSparkleStrength", "label.strength" },
                { "_FireFacetScale", "property.fireFacetScale" }, { "_FireEnvironmentStrength", "property.fireEnvironmentStrength" },
                { "_FireInternalSceneStrength", "property.fireInternalSceneStrength" }, { "_FireInternalThreshold", "property.fireInternalThreshold" },
                { "_FireInternalSoftness", "property.fireInternalSoftness" }, { "_FireSparkleAngularSize", "property.fireSparkleAngularSize" },
                { "_FireSparkleScale", "property.fireSparkleScale" }, { "_FireSparkleDensity", "property.fireSparkleDensity" },
                { "_FireSparklePolygonInset", "property.fireSparklePolygonInset" }, { "_FireSparklePolygonSoftness", "property.fireSparklePolygonSoftness" },
                { "_FireSparkleColorVariation", "property.fireSparkleColorVariation" }, { "_FireScintillation", "property.fireScintillation" },
                { "_FireSparkleSpeed", "property.fireSparkleSpeed" }, { "_FireHighlightThreshold", "property.fireHighlightThreshold" },
                { "_BodyLightingStrength", "property.bodyLightingStrength" }, { "_BodyAmbientStrength", "property.bodyAmbientStrength" },
                { "_ShadowReceiveStrength", "property.shadowReceiveStrength" }, { "_EnableShadowCaster", "property.enableShadowCaster" }, { "_ShadowCasterCutoff", "property.shadowCasterCutoff" },
                { "_FillLightStrength", "label.strength" }, { "_FillLightColor", "label.color" },
                { "_FillLightViewRotation", "property.fillLightViewRotation" }, { "_FillLightThreshold", "property.fillLightThreshold" },
                { "_FillLightSharpness", "property.fillLightSharpness" }, { "_FillLight2Strength", "label.strength" }, { "_FillLight2Color", "label.color" }, { "_FillLight2ViewRotation", "property.fillLightViewRotation" },
                { "_FillLight2Threshold", "property.fillLightThreshold" }, { "_FillLight2Sharpness", "property.fillLightSharpness" },
                { "_ReflectionStrengthMask", "label.strengthMaskR" }, { "_ReflectionStrength", "label.strength" },
                { "_Smoothness", "property.smoothness" }, { "_ReflectionRoughness", "property.reflectionRoughness" }, { "_ReflectionTint", "label.color" },
                { "_HighlightStrengthMask", "label.strengthMaskR" }, { "_HighlightStrength", "label.strength" }, { "_HighlightSharpness", "property.highlightSharpness" }, { "_HighlightColor", "label.color" }
            };

        public static bool IsEnglish
        {
            get { return EditorPrefs.GetBool(LanguagePreferenceKey, false); }
        }

        public static void SetEnglish(bool value)
        {
            EditorPrefs.SetBool(LanguagePreferenceKey, value);
        }

        public static string Get(string key)
        {
            TextEntry entry;
            if (!Texts.TryGetValue(key, out entry))
            {
                return key ?? string.Empty;
            }

            return IsEnglish ? entry.English : entry.Chinese;
        }

        public static string GetProperty(string propertyName, string fallback)
        {
            string key;
            return PropertyKeys.TryGetValue(propertyName, out key) ? Get(key) : fallback;
        }
    }
}
