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
                { "panel.components", new TextEntry("材质组分", "Material Components") },
                { "panel.surface", new TextEntry("表面", "Surface") },
                { "panel.transparency", new TextEntry("透明", "Transparency") },
                { "panel.optics", new TextEntry("宝石光学", "Gem Optics") },
                { "panel.lighting", new TextEntry("光照", "Lighting") },
                { "panel.lightingReflection", new TextEntry("光照与反射", "Lighting & Reflection") },
                { "panel.rendering", new TextEntry("渲染设置", "Rendering Settings") },

                { "section.surface", new TextEntry("表面", "Surface") },
                { "section.surfacePreprocess", new TextEntry("表面预处理", "Surface Preprocess") },
                { "section.normals", new TextEntry("法线", "Normals") },
                { "section.edgeCurve", new TextEntry("边缘曲线调节", "Edge Curve") },
                { "section.thicknessCurve", new TextEntry("厚度曲线调节", "Thickness Curve") },
                { "section.internalAppearance", new TextEntry("光隙外观", "Field Appearance") },
                { "section.internalStructure", new TextEntry("光隙结构", "Field Structure") },
                { "section.internalDetail", new TextEntry("光隙细节", "Field Detail") },
                { "section.internalPath", new TextEntry("光路", "Ray Path") },
                { "section.advanced", new TextEntry("高级", "Advanced") },
                { "section.output", new TextEntry("输出", "Output") },
                { "section.fiberOutput", new TextEntry("絮状输出", "Inclusion Output") },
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
                { "component.environment", new TextEntry("环境光", "Environment Light") },
                { "component.directLight", new TextEntry("直接光与阴影", "Direct Light & Shadow") },
                { "component.internalCracks", new TextEntry("内部裂痕与发光", "Internal Cracks & Emission") },

                { "description.internalField", new TextEntry("体积步进生成内部光隙和边缘发光。它是高成本组分，关闭编译后才会移除步进代码；预设禁用只会把输出强度归零。", "Volume stepping generates internal fields and edge emission. This is an expensive component; disabling compilation removes the stepping code, while a preset only zeros its output strength.") },
                { "description.matcap", new TextEntry("使用 MatCap 纹理补充稳定的视角高光。只读取本组分纹理和强度，不参与折射或内部步进。", "Adds stable view-dependent highlights from a MatCap texture. It only reads this component's texture and strength.") },
                { "description.inclusions", new TextEntry("在宝石内部生成可流动的絮状杂质。编译开关关闭时移除体积采样，预设禁用仍保留已编译变体。", "Generates flowing inclusions inside the gem. Disabling compilation removes volume sampling; a preset keeps the compiled variant.") },
                { "description.fire", new TextEntry("公共颜色和总强度统一控制三层火彩。闪烁单独显示但仍复用火彩编译开关；只有折射火彩使用额外编译开关。", "Shared color and total strength control the three fire layers. Sparkle is shown separately but uses the fire compilation switch.") },
                { "description.caustics", new TextEntry("沿视线在对象空间内部步进，累计多频扭曲噪声形成体积焦散，并以自发光方式叠加。不依赖光隙、杂质或火彩。", "Ray-marches through object space and accumulates warped multi-frequency noise into volumetric caustics added as emission. It does not depend on the field, inclusions, or fire.") },
                { "description.refraction", new TextEntry("从 GrabPass 背景采样并按法线偏移。标题开关控制折射代码是否编译；色散与模糊使用各自独立的同行编译开关。", "Samples the GrabPass background with a normal-based offset. Dispersion and blur have independent inline compilation switches.") },
                { "description.facetNormal", new TextEntry("在对象空间生成逐面程序化法线，增加切面细节；不改变几何、视差或透明度。", "Generates procedural facet normals in object space without changing geometry, parallax, or transparency.") },
                { "description.doubleSided", new TextEntry("始终先绘制完整正面并抓取结果，再用真实背面切面的有色材质响应执行柔光。背面复用正面的颜色、法线和全部已编译组分，不做加法增益，也不改变正面透明度。", "Renders the front first, then blends a lit response from the real back-facing facets. The back face reuses front-facing components without additive gain or front-face alpha changes.") },
                { "description.outline", new TextEntry("沿轮廓扩张绘制透明描边。宽度由描边遮罩控制，并可受主色、灯光颜色、明暗和阴影影响；关闭编译后会移除描边 Pass。", "Expands the silhouette with a transparent outline. Width is controlled by its mask and can respond to the main color, light color, contrast, and shadows; disabling compilation removes the pass.") },
                { "description.bodyLighting", new TextEntry("用 BIRP 主光和环境底光建立正背面共用的主体明暗，并调制基础透射。高光与阴影保持独立，避免主体颜色始终只有均匀主色。", "Uses the BIRP main light and ambient floor to establish shared front/back shading and modulate base transmission.") },
                { "description.fillLight1", new TextEntry("以 BIRP 主光与球谐天光的反方向为基准，绕摄像机 Z 轴旋转生成暗侧补光。视角旋转覆盖完整一圈，显现阈值和边界锐度只控制形状。", "Rotates a dark-side fill around the camera Z axis from the BIRP light basis. Rotation covers a full turn; threshold and sharpness only shape it.") },
                { "description.fillLight2", new TextEntry("使用与补光1相同的补光模型，但拥有独立的强度、颜色、视角旋转、阈值和锐度参数。默认视角旋转与补光1不同。", "Uses the same fill model as Fill Light 1 with independent strength, color, rotation, threshold, and sharpness. Its default rotation is different.") },
                { "description.reflection", new TextEntry("使用环境反射近似补充轮廓亮度。反射退化为简单环境采样，不依赖 SSAO。", "Adds contour brightness from an environment reflection approximation without relying on SSAO.") },
                { "description.highlight", new TextEntry("根据主光和菲涅尔生成表面高光，是低成本的基础亮度组分。", "Generates a low-cost surface highlight from the main light and Fresnel.") },
                { "description.environment", new TextEntry("读取 BIRP 球谐环境光，给宝石提供不依赖主光方向的基础亮度。", "Reads BIRP spherical harmonics to provide base brightness independent of the main light direction.") },
                { "description.directLight", new TextEntry("使用 BIRP 主光、衰减和阴影信息生成直接照明。阴影参数只影响本组分。", "Uses BIRP main-light, attenuation, and shadow data for direct lighting. Shadow parameters only affect this component.") },
                { "description.internalCracks", new TextEntry("体积步进生成内部裂痕和边缘发光。关闭编译后才会移除步进代码；预设禁用只把输出强度归零。", "Volume stepping generates internal cracks and edge emission. Disabling compilation removes the stepping code; a preset only zeros its output strength.") },

                { "preset.default", new TextEntry("默认", "Default") },
                { "preset.disable", new TextEntry("禁用", "Disable") },
                { "preset.enableOnly", new TextEntry("仅启用此组分", "Enable Only This Component") },
                { "preset.enableOnlyUnavailable", new TextEntry("仅启用此组分（先开启编译）", "Enable Only This Component (Compile It First)") },
                { "preset.restoreAll", new TextEntry("恢复全部默认", "Restore All Defaults") },
                { "preset.disableOptional", new TextEntry("关闭所有可选组分", "Disable Optional Components") },
                { "preset.global", new TextEntry("全局预设", "Global Presets") },
                { "preset.globalUnavailable", new TextEntry("全局预设（未找到材质）", "Global Presets (No Materials Found)") },
                { "preset.global.ice", new TextEntry("冰", "Ice") },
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
                { "tooltip.showTextureTransform", new TextEntry("显示平铺与偏移", "Show tiling and offset") },
                { "tooltip.hideTextureTransform", new TextEntry("隐藏平铺与偏移", "Hide tiling and offset") },
                { "tooltip.compileComponent", new TextEntry("编译此组分", "Compile this component") },
                { "tooltip.showComponentInfo", new TextEntry("显示本组分说明", "Show component description") },
                { "tooltip.hideComponentInfo", new TextEntry("隐藏本组分说明", "Hide component description") },
                { "tooltip.resetSection", new TextEntry("重置本组参数", "Reset section parameters") },
                { "tooltip.compileProperty", new TextEntry("勾选后编译", "Compile when enabled") },

                { "label.texture", new TextEntry("贴图", "Texture") },
                { "label.offset", new TextEntry("偏移", "Offset") },
                { "label.power", new TextEntry("指数", "Power") },
                { "label.contrast", new TextEntry("对比", "Contrast") },
                { "label.strengthMaskR", new TextEntry("强度遮罩 (R)", "Strength Mask (R)") },
                { "label.color", new TextEntry("颜色", "Color") },
                { "label.strength", new TextEntry("强度", "Strength") },
                { "label.scale", new TextEntry("缩放", "Scale") },
                { "label.parallax", new TextEntry("视差", "Parallax") },
                { "label.fresnel", new TextEntry("菲涅尔", "Fresnel") },
                { "label.sharpness", new TextEntry("锐度", "Sharpness") },
                { "label.colorVariation", new TextEntry("颜色变化", "Color Variation") },
                { "property.enableShadowCaster", new TextEntry("投射", "Cast Shadows") },
                { "property.shadow", new TextEntry("阴影", "Shadow") },
                { "property.shadowBorder", new TextEntry("阴影边界", "Shadow Border") },
                { "property.shadowBlur", new TextEntry("阴影模糊", "Shadow Blur") },
                { "property.shadowOffset", new TextEntry("阴影偏移", "Shadow Offset") },
                { "property.environmentStrength", new TextEntry("环境强度", "Environment Strength") },
                { "property.directLightStrength", new TextEntry("直接光强度", "Direct Light Strength") },
                { "property.ramp", new TextEntry("渐变", "Ramp") },

                { "property.parallaxHeight", new TextEntry("视差高度", "Parallax Height") },
                { "property.sphericalNormalBlend", new TextEntry("球形混合", "Spherical Blend") },
                { "property.refractionDistortion", new TextEntry("屏幕偏移", "Screen Offset") },
                { "property.refractionFresnelPower", new TextEntry("菲涅尔范围", "Fresnel Range") },
                { "property.baseTintStrength", new TextEntry("基础染色", "Base Tint") },
                { "property.refractionTint", new TextEntry("折射染色", "Refraction Tint") },
                { "property.refractionContrast", new TextEntry("折射对比", "Refraction Contrast") },
                { "property.chromaticAberration", new TextEntry("色散强度", "Dispersion Strength") },
                { "property.refractionBlur", new TextEntry("模糊强度", "Blur Strength") },
                { "property.refractionBlurRadius", new TextEntry("模糊半径 (像素)", "Blur Radius (Pixels)") },
                { "property.dispersion", new TextEntry("色散", "Dispersion") },
                { "property.blur", new TextEntry("模糊", "Blur") },
                { "property.backfaceStrength", new TextEntry("强度", "Strength") },
                { "property.backfaceContrast", new TextEntry("对比", "Contrast") },
                { "property.backfacePreview", new TextEntry("预览输入", "Preview Input") },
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
                { "property.glowContrast", new TextEntry("对比", "Contrast") },
                { "property.matcapBlendMode", new TextEntry("叠加模式", "Blend Mode") },
                { "property.inclusionBrightness", new TextEntry("亮度", "Brightness") },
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
                { "property.fireStrengthMask", new TextEntry("总强度遮罩 (R)", "Total Strength Mask (R)") },
                { "property.fireEmissionRamp", new TextEntry("颜色渐变", "Color Ramp") },
                { "property.fireEmissionColor", new TextEntry("HDR 颜色", "HDR Color") },
                { "property.fireSaturation", new TextEntry("饱和度", "Saturation") },
                { "property.fireHueOffset", new TextEntry("色相偏移", "Hue Offset") },
                { "property.fireThreshold", new TextEntry("显现阈值", "Visibility Threshold") },
                { "property.fireFresnelWeight", new TextEntry("边缘权重", "Edge Weight") },
                { "property.fireDispersion", new TextEntry("色散", "Dispersion") },
                { "property.fireBounces", new TextEntry("折返次数", "Bounce Count") },
                { "property.fireFacetScale", new TextEntry("法线频率", "Normal Frequency") },
                { "property.fireEnvironmentStrength", new TextEntry("环境强度", "Environment Strength") },
                { "property.fireInternalSceneStrength", new TextEntry("屏幕透射", "Screen Transmission") },
                { "property.fireInternalThreshold", new TextEntry("亮度阈值", "Luminance Threshold") },
                { "property.fireInternalSoftness", new TextEntry("过渡柔和度", "Transition Softness") },
                { "property.fireSparkleAngularSize", new TextEntry("显现范围", "Visibility Range") },
                { "property.fireSparkleScale", new TextEntry("多边形尺度", "Polygon Scale") },
                { "property.fireSparkleDensity", new TextEntry("多边形密度", "Polygon Density") },
                { "property.fireSparklePolygonInset", new TextEntry("多边形间隙", "Polygon Gap") },
                { "property.fireSparklePolygonSoftness", new TextEntry("边缘柔和度", "Edge Softness") },
                { "property.fireSparkleColorVariation", new TextEntry("颜色变化", "Color Variation") },
                { "property.fireScintillation", new TextEntry("变化", "Variation") },
                { "property.fireSparkleSpeed", new TextEntry("速度", "Speed") },
                { "property.bodyLightingStrength", new TextEntry("明暗强度", "Light Contrast") },
                { "property.shadowReceiveStrength", new TextEntry("接收强度", "Receive Strength") },
                { "property.shadowCasterCutoff", new TextEntry("投射裁剪阈值", "Caster Cutoff") },
                { "property.fillLightViewRotation", new TextEntry("视角旋转 (圈)", "View Rotation (Turns)") },
                { "property.fillLightThreshold", new TextEntry("显现阈值", "Visibility Threshold") },
                { "property.fillLightSharpness", new TextEntry("边界锐度", "Boundary Sharpness") },
                { "property.reflectionFresnel", new TextEntry("菲涅尔", "Fresnel") },
                { "property.reflectionRoughness", new TextEntry("粗糙度", "Roughness") },
                { "property.highlightSharpness", new TextEntry("锐度", "Sharpness") }
            };

        private static readonly Dictionary<string, string> PropertyKeys =
            new Dictionary<string, string>
            {
                { "_EdgeMaskOffset", "label.offset" }, { "_EdgeMaskPower", "label.power" }, { "_EdgeMaskContrast", "label.contrast" },
                { "_ThicknessMaskOffset", "label.offset" }, { "_ThicknessMaskPower", "label.power" }, { "_ThicknessMaskContrast", "label.contrast" },
                { "_ParallaxHeightTex", "property.parallaxHeight" }, { "_NormalMap", "label.texture" }, { "_SphericalNormalBlend", "property.sphericalNormalBlend" },
                { "_FacetNormalStrengthMask", "label.strengthMaskR" }, { "_RefractionDistortion", "property.refractionDistortion" },
                { "_RefractionFresnelPower", "property.refractionFresnelPower" }, { "_BaseTintStrength", "property.baseTintStrength" },
                { "_RefractionTint", "property.refractionTint" }, { "_RefractionContrast", "property.refractionContrast" },
                { "_ChromaticAberration", "property.chromaticAberration" }, { "_RefractionBlur", "property.refractionBlur" },
                { "_RefractionBlurRadius", "property.refractionBlurRadius" }, { "_BackfaceStrength", "property.backfaceStrength" },
                { "_OutlineMaskTex", "property.outlineMask" }, { "_OutlineWidth", "property.outlineWidth" }, { "_OutlineColor", "property.outlineColor" },
                { "_OutlineAngleCorrection", "property.outlineAngleCorrection" }, { "_OutlineVertexColorMode", "property.outlineVertexColorMode" },
                { "_OutlineMainColorMix", "property.outlineMainColorMix" },
                { "_OutlineLightColorMix", "property.outlineLightColorMix" }, { "_OutlineLightStrength", "property.outlineLightStrength" },
                { "_OutlineShadowReceive", "property.outlineShadowReceive" },
                { "_BackfaceContrast", "property.backfaceContrast" }, { "_BackfacePreview", "property.backfacePreview" },
                { "_CrackStrengthMask", "label.strengthMaskR" }, { "_CrackEmissionStrength", "property.crackEmissionStrength" },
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
                { "_MatCapTex", "label.texture" }, { "_MatCapColor", "label.color" }, { "_MatCapStrengthMask", "label.strengthMaskR" },
                { "_MatCapFresnel", "label.fresnel" }, { "_MatCapBlendMode", "property.matcapBlendMode" },
                { "_InclusionStrengthMask", "label.strengthMaskR" }, { "_FiberBrightness", "property.inclusionBrightness" },
                { "_FiberFresnel", "property.fiberFresnel" }, { "_FiberSpace", "property.fiberSpace" }, { "_FiberOffset", "property.fiberOffset" },
                { "_FiberMode", "property.fiberMode" }, { "_FiberScale", "property.fiberDensity" }, { "_FiberDepth", "property.fiberDepth" },
                { "_FiberSharpness", "property.fiberSharpness" }, { "_FiberMainColor", "property.fiberMainColor" },
                { "_FiberSecondaryColor", "property.fiberSecondaryColor" }, { "_FiberColorVariation", "property.fiberColorVariation" },
                { "_CausticsStrengthMask", "label.strengthMaskR" }, { "_CausticsStrength", "label.strength" }, { "_CausticsRamp", "property.causticsRamp" },
                { "_CausticsColor", "property.causticsColor" }, { "_CausticsScale", "property.causticsDensity" }, { "_CausticsSharpness", "property.causticsSharpness" },
                { "_CausticsThreshold", "property.causticsThreshold" }, { "_CausticsFlowSpeed", "property.causticsFlowSpeed" },
                { "_FireStrengthMask", "property.fireStrengthMask" }, { "_FireEmissionRamp", "property.fireEmissionRamp" }, { "_FireEmissionColor", "property.fireEmissionColor" },
                { "_FireSaturation", "property.fireSaturation" }, { "_FireHueOffset", "property.fireHueOffset" }, { "_FireThreshold", "property.fireThreshold" },
                { "_FireFresnelWeight", "property.fireFresnelWeight" }, { "_FireDispersion", "property.fireDispersion" }, { "_FireBounces", "property.fireBounces" },
                { "_FireFacetStrength", "label.strength" }, { "_FireSharpness", "label.sharpness" }, { "_FireFacetColorVariation", "label.colorVariation" },
                { "_FireInternalStrength", "label.strength" }, { "_FireHighlightStrength", "label.strength" }, { "_FireHighlightSharpness", "label.sharpness" },
                { "_FireLightStrength", "label.strength" }, { "_FireSparkleStrength", "label.strength" },
                { "_FireFacetScale", "property.fireFacetScale" }, { "_FireEnvironmentStrength", "property.fireEnvironmentStrength" },
                { "_FireInternalSceneStrength", "property.fireInternalSceneStrength" }, { "_FireInternalThreshold", "property.fireInternalThreshold" },
                { "_FireInternalSoftness", "property.fireInternalSoftness" }, { "_FireSparkleAngularSize", "property.fireSparkleAngularSize" },
                { "_FireSparkleScale", "property.fireSparkleScale" }, { "_FireSparkleDensity", "property.fireSparkleDensity" },
                { "_FireSparklePolygonInset", "property.fireSparklePolygonInset" }, { "_FireSparklePolygonSoftness", "property.fireSparklePolygonSoftness" },
                { "_FireSparkleColorVariation", "property.fireSparkleColorVariation" }, { "_FireScintillation", "property.fireScintillation" },
                { "_FireSparkleSpeed", "property.fireSparkleSpeed" }, { "_BodyLightingStrength", "property.bodyLightingStrength" },
                { "_ShadowReceiveStrength", "property.shadowReceiveStrength" }, { "_EnableShadowCaster", "property.enableShadowCaster" }, { "_ShadowCasterCutoff", "property.shadowCasterCutoff" },
                { "_EnvironmentStrength", "property.environmentStrength" }, { "_DirectLightStrength", "property.directLightStrength" },
                { "_ShadowStrength", "property.shadow" }, { "_ShadowCastStrength", "property.shadow" }, { "_ShadowBorder", "property.shadowBorder" },
                { "_ShadowBlur", "property.shadowBlur" }, { "_ShadowReceiveOffset", "property.shadowOffset" }, { "_ShadowCasterOffset", "property.shadowOffset" },
                { "_ShadowRamp", "property.ramp" }, { "_ShadowRampStrength", "label.strength" },
                { "_FillLightStrength", "label.strength" }, { "_FillLightColor", "label.color" },
                { "_FillLightViewRotation", "property.fillLightViewRotation" }, { "_FillLightThreshold", "property.fillLightThreshold" },
                { "_FillLightSharpness", "property.fillLightSharpness" }, { "_FillLight2Strength", "label.strength" }, { "_FillLight2Color", "label.color" }, { "_FillLight2ViewRotation", "property.fillLightViewRotation" },
                { "_FillLight2Threshold", "property.fillLightThreshold" }, { "_FillLight2Sharpness", "property.fillLightSharpness" },
                { "_ReflectionStrengthMask", "label.strengthMaskR" }, { "_ReflectionStrength", "label.strength" },
                { "_ReflectionFresnel", "property.reflectionFresnel" }, { "_ReflectionRoughness", "property.reflectionRoughness" }, { "_ReflectionTint", "label.color" },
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
