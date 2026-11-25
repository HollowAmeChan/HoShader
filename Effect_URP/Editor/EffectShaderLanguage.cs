using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;

namespace HoShader.EffectURP.Editor
{
    internal static class EffectShaderLanguage
    {
        private const string Preference = "HoShader.GUI.Language.English";
        private static readonly Dictionary<string, string[]> Texts = new Dictionary<string, string[]>
        {
            { "header.effect", new[] { "特效 · 分层 Toon", "Effect · Layered Toon" } },
            { "header.presets", new[] { "预设", "Presets" } },
            { "panel.surface", new[] { "表面", "Surface" } },
            { "panel.colors", new[] { "主色", "Main Colours" } },
            { "section.layerHSV", new[] { "HSV", "HSV" } },
            { "panel.lighting", new[] { "光影", "Lighting" } },
            { "panel.rendering", new[] { "渲染", "Rendering" } },
            { "section.surface", new[] { "基本设置", "Basic" } },
            { "section.surface.semantic", new[] { "表面语义", "Surface Semantics" } },
            { "section.mapping", new[] { "采样", "Sampling" } },
            { "section.mask", new[] { "遮罩", "Mask" } },
            { "section.blending", new[] { "混合", "Blending" } },
            { "section.lighting", new[] { "照明", "Illumination" } },
            { "section.shadow", new[] { "三段阴影", "Three Shadow Layers" } },
            { "section.shadow.bright", new[] { "亮面", "Lit" } },
            { "section.shadow.first", new[] { "一阶", "First Band" } },
            { "section.shadow.second", new[] { "二阶", "Second Band" } },
            { "section.shadow.third", new[] { "三阶", "Third Band" } },
            { "section.ao", new[] { "阴影 AO", "Shadow AO" } },
            { "section.matcap", new[] { "MatCap", "MatCap" } },
            { "section.rim", new[] { "边缘光", "Rim Light" } },
            { "section.rim.shape", new[] { "形状", "Shape" } },
            { "section.rim.direction", new[] { "方向", "Direction" } },
            { "section.effects.lighting", new[] { "光影", "Lighting" } },
            { "section.outline", new[] { "描边", "Outline" } },
            { "section.outline.width", new[] { "宽度与深度", "Width & Depth" } },
            { "section.outline.lighting", new[] { "光影", "Lighting" } },
            { "section.stencil", new[] { "模板", "Stencil" } },
            { "section.stencil.presets", new[] { "模板描边预设", "Stencil Outline Presets" } },
            { "section.stencil.body", new[] { "本体", "Surface" } },
            { "section.stencil.outline", new[] { "描边", "Outline" } },
            { "section.advanced", new[] { "高级", "Advanced" } },
            { "preset.default", new[] { "默认", "Default" } },
            { "preset.disable", new[] { "禁用", "Disable" } },
            { "preset.enableOnly", new[] { "仅启用此组件", "Enable Only This" } },
            { "preset.enableOnlyUnavailable", new[] { "仅启用此组件（需先编译）", "Enable Only (Compile First)" } },
            { "preset.global", new[] { "全局预设", "Global Preset" } },
            { "preset.globalUnavailable", new[] { "暂无预设", "No Presets" } },
            { "tooltip.showTextureTransform", new[] { "显示平铺与偏移", "Show Tiling & Offset" } },
            { "tooltip.hideTextureTransform", new[] { "隐藏平铺与偏移", "Hide Tiling & Offset" } },
            { "tooltip.colorHex", new[] { "RGB Hex：支持 RRGGBB、#RRGGBB 和 RGB。回车或失焦提交，保留透明度和 HDR 强度。", "RGB Hex: RRGGBB, #RRGGBB or RGB. Commit with Enter or focus loss; preserve alpha and HDR intensity." } },
            { "tooltip.compileComponent", new[] { "编译组件", "Compile Component" } },
            { "tooltip.enableComponent", new[] { "启用组件", "Enable Component" } },
            { "tooltip.compileProperty", new[] { "编译功能", "Compile Feature" } },
            { "tooltip.resetSection", new[] { "恢复默认", "Reset to Defaults" } },
            { "tooltip.stencil.inner", new[] { "显示本体并写入模板，默认关闭描边；手动启用后排除本体区域，避免内部壳面露出。队列 2000。", "Draw the surface and write stencil; outline defaults off. When enabled, exclude the surface region to suppress internal hulls. Queue 2000." } },
            { "tooltip.stencil.outer", new[] { "仅绘制描边，排除内侧模板区域；队列 2001。", "Draw only the outline, excluding the inner stencil region; queue 2001." } },
            { "tooltip.stencil.reset", new[] { "恢复预设涉及的模板、渲染模式、队列和描边参数，保留其他材质配置。", "Reset stencil, render mode, queue and outline parameters changed by these presets; preserve other material settings." } }
        };
        private static readonly Dictionary<string, string[]> Properties = new Dictionary<string, string[]>
        {
            { "_UseMatCap", new[] { "MatCap", "MatCap" } },
            { "_MatCapTex", new[] { "颜色", "Colour" } },
            { "_MatCapColor", new[] { "颜色", "Colour" } },
            { "_MatCapBlend", new[] { "强度", "Strength" } },
            { "_MatCapBlendMask", new[] { "遮罩", "Mask" } },
            { "_MatCapMaskUVMode", new[] { "遮罩 UV", "Mask UV" } },
            { "_MatCapBlendMode", new[] { "混合模式", "Blend Mode" } },
            { "_MatCapMainStrength", new[] { "主色混合", "Main Colour" } },
            { "_MatCapBlendUV1", new[] { "UV1 混合", "UV1 Blend" } },
            { "_MatCapZRotCancel", new[] { "抵消滚转", "Cancel Roll" } },
            { "_MatCapPerspective", new[] { "透视修正", "Perspective" } },
            { "_MatCapVRParallaxStrength", new[] { "VR 视差", "VR Parallax" } },
            { "_MatCapLod", new[] { "模糊", "Blur" } },
            { "_MatCapEnableLighting", new[] { "光照强度", "Lighting" } },
            { "_MatCapShadowMask", new[] { "阴影遮蔽", "Shadow Masking" } },
            { "_MatCapBackfaceMask", new[] { "屏蔽背面", "Mask Backfaces" } },
            { "_MatCapApplyTransparency", new[] { "跟随透明度", "Apply Transparency" } },
            { "_UseRim", new[] { "边缘光", "Rim Light" } },
            { "_RimColor", new[] { "颜色", "Colour" } },
            { "_RimColorTex", new[] { "颜色", "Colour" } },
            { "_RimBlend", new[] { "强度", "Strength" } },
            { "_RimBlendMask", new[] { "遮罩", "Mask" } },
            { "_RimUVMode", new[] { "UV", "UV" } },
            { "_RimBlendMode", new[] { "混合模式", "Blend Mode" } },
            { "_RimMainStrength", new[] { "主色混合", "Main Colour" } },
            { "_RimBorder", new[] { "分界", "Border" } },
            { "_RimBlur", new[] { "柔化", "Softness" } },
            { "_RimFresnelPower", new[] { "菲涅尔", "Fresnel" } },
            { "_RimEnableLighting", new[] { "光照强度", "Lighting" } },
            { "_RimShadowMask", new[] { "阴影遮蔽", "Shadow Masking" } },
            { "_RimBackfaceMask", new[] { "屏蔽背面", "Mask Backfaces" } },
            { "_RimVRParallaxStrength", new[] { "VR 视差", "VR Parallax" } },
            { "_RimApplyTransparency", new[] { "跟随透明度", "Apply Transparency" } },
            { "_RimDirStrength", new[] { "方向性", "Directionality" } },
            { "_RimDirRange", new[] { "受光范围", "Lit Range" } },
            { "_RimIndirRange", new[] { "背光范围", "Unlit Range" } },
            { "_RimIndirColor", new[] { "背光颜色", "Unlit Colour" } },
            { "_RimIndirBorder", new[] { "背光分界", "Unlit Border" } },
            { "_RimIndirBlur", new[] { "背光柔化", "Unlit Softness" } },
            { "_RenderMode", new[] { "渲染模式", "Render Mode" } },
            { "_QueueOffset", new[] { "队列偏移", "Queue Offset" } },
            { "_SurfaceEnabled", new[] { "显示本体", "Show Surface" } },
            { "_CastShadows", new[] { "投射阴影", "Cast Shadows" } },
            { "_Cutoff", new[] { "裁切阈值", "Cutoff" } },
            { "_ShadowClip", new[] { "裁切投影", "Clip Shadows" } },
            { "_Cull", new[] { "剔除", "Cull" } },
            { "_ShadowCull", new[] { "投影剔除", "Shadow Cull" } },
            { "_SrcBlend", new[] { "源因子", "Source Factor" } },
            { "_DstBlend", new[] { "目标因子", "Destination Factor" } },
            { "_BlendOp", new[] { "混合运算", "Blend Operation" } },
            { "_ZWrite", new[] { "写入深度", "Depth Write" } },
            { "_ZTest", new[] { "深度测试", "Depth Test" } },
            { "_OffsetFactor", new[] { "斜率偏移", "Slope Bias" } },
            { "_OffsetUnits", new[] { "深度偏移", "Depth Bias" } },
            { "_ColorMask", new[] { "颜色通道", "Colour Channels" } },
            { "_AlphaToMask", new[] { "Alpha 抗锯齿", "Alpha to Coverage" } },
            { "_Opacity", new[] { "透明度", "Opacity" } },
            { "_HoSemanticWeight", new[] { "语义权重", "Semantic Weight" } },
            { "_HoSemanticMaskOn", new[] { "使用语义遮罩", "Use Semantic Mask" } },
            { "_HoSemanticWeightTex", new[] { "语义遮罩（R 通道，UV0）", "Semantic Mask (R, UV0)" } },
            { "_MainBlendBase", new[] { "混合底色", "Blend Base" } },
            { "_Lighting", new[] { "光照强度", "Lighting" } },
            { "_LightMin", new[] { "最低亮度", "Minimum Brightness" } },
            { "_LightMax", new[] { "最高亮度", "Maximum Brightness" } },
            { "_AmbientStrength", new[] { "环境光", "Ambient Light" } },
            { "_AdditionalLightStrength", new[] { "附加光", "Additional Lights" } },
            { "_UseShadow", new[] { "启用阴影", "Enable Shadows" } },
            { "_ShadowStrength", new[] { "强度", "Strength" } },
            { "_ShadowBlend", new[] { "混合模式", "Blend Mode" } },
            { "_ShadowBorder", new[] { "分界", "Border" } },
            { "_Shadow2Border", new[] { "分界", "Border" } },
            { "_Shadow3Border", new[] { "分界", "Border" } },
            { "_ShadowBlur", new[] { "柔化", "Softness" } },
            { "_Shadow2Blur", new[] { "柔化", "Softness" } },
            { "_Shadow3Blur", new[] { "柔化", "Softness" } },
            { "_ShadowColor", new[] { "颜色", "Colour" } },
            { "_Shadow2Color", new[] { "颜色", "Colour" } },
            { "_BrightColor", new[] { "颜色", "Colour" } },
            { "_BrightColorTex", new[] { "颜色", "Colour" } },
            { "_Shadow3Color", new[] { "颜色", "Colour" } },
            { "_Shadow3ColorTex", new[] { "颜色", "Colour" } },
            { "_ShadowColorTex", new[] { "颜色", "Colour" } },
            { "_Shadow2ColorTex", new[] { "颜色", "Colour" } },
            { "_ShadowMask", new[] { "强度遮罩", "Strength Mask" } },
            { "_ShadowBorderMask", new[] { "分界遮罩", "Border Mask" } },
            { "_ShadowBorderMaskStrength", new[] { "偏移强度", "Offset Strength" } },
            { "_AOMap", new[] { "AO", "AO" } },
            { "_AOStrength", new[] { "AO 分区", "AO Shading" } },
            { "_AODarken", new[] { "AO 压暗", "AO Darkening" } },
            { "_ReceiveShadow", new[] { "接收阴影", "Receive Shadows" } },
            { "_Shadow2Receive", new[] { "接收阴影", "Receive Shadows" } },
            { "_Shadow3Receive", new[] { "接收阴影", "Receive Shadows" } },
            { "_LightingUV", new[] { "UV", "UV" } },
            { "_EnableOutline", new[] { "启用描边", "Enable Outline" } },
            { "_OutlineColor", new[] { "颜色", "Colour" } },
            { "_OutlineTex", new[] { "颜色", "Colour" } },
            { "_OutlineWidth", new[] { "宽度（米）", "Width (m)" } },
            { "_OutlineWidthMask", new[] { "宽度", "Width" } },
            { "_OutlineVertexColorMode", new[] { "方向 / 厚度修正", "Direction / Thickness Correction" } },
            { "_OutlineVertexWidth", new[] { "宽度通道", "Width Channel" } },
            { "_OutlineDeleteZero", new[] { "删除零宽顶点", "Delete Zero-Width Vertices" } },
            { "_OutlineFixedWidth", new[] { "固定屏幕宽度", "Fixed Screen Width" } },
            { "_OutlineZBias", new[] { "深度偏移", "Depth Offset" } },
            { "_OutlineZBiasMask", new[] { "深度偏移", "Depth Offset" } },
            { "_OutlineUV", new[] { "UV", "UV" } },
            { "_OutlineLighting", new[] { "光照强度", "Lighting" } },
            { "_OutlineShadow", new[] { "阴影强度", "Shadow Strength" } },
            { "_OutlineCull", new[] { "剔除", "Cull" } },
            { "_OutlineZWrite", new[] { "写入深度", "Depth Write" } },
            { "_OutlineZTest", new[] { "深度测试", "Depth Test" } },
        };
        private static readonly Dictionary<string, string[]> LayerProperties = new Dictionary<string, string[]>
        {
            { "Tex", new[] { "颜色", "Colour" } },
            { "Color", new[] { "颜色", "Colour" } },
            { "ColorB", new[] { "亮端颜色", "Light Colour" } },
            { "UseHSV", new[] { "启用", "Enable" } },
            { "Hue", new[] { "色相", "Hue" } },
            { "Saturation", new[] { "饱和度", "Saturation" } },
            { "Value", new[] { "明度", "Value" } },
            { "HueSpeed", new[] { "流动速度", "Hue Speed" } },
            { "ColorMode", new[] { "着色", "Colour Source" } },
            { "Ramp", new[] { "渐变", "Ramp" } },
            { "Mapping", new[] { "方式", "Mode" } },
            { "Space", new[] { "空间", "Space" } },
            { "UV", new[] { "平铺与偏移", "Tiling & Offset" } },
            { "Scroll", new[] { "流动", "Scroll" } },
            { "Rotation", new[] { "旋转", "Rotation" } },
            { "RotationSpeed", new[] { "自转速度 / 度每秒", "Spin Speed / deg/s" } },
            { "Orbit", new[] { "公转", "Orbit" } },
            { "MatCapBlendUV1", new[] { "UV1 混合", "UV1 Blend" } },
            { "MatCapZRotCancel", new[] { "抵消滚转", "Cancel Roll" } },
            { "MatCapPerspective", new[] { "透视修正", "Perspective" } },
            { "MatCapVRParallaxStrength", new[] { "VR 视差", "VR Parallax" } },
            { "MatCapClamp", new[] { "限制贴图范围", "Clip Outside Texture" } },
            { "Pivot", new[] { "旋转中心", "Pivot" } },
            { "Aspect", new[] { "宽高比校正", "Aspect Correction" } },
            { "Position", new[] { "位置", "Position" } },
            { "Euler", new[] { "方向", "Orientation" } },
            { "Scale", new[] { "尺寸", "Size" } },
            { "Sharpness", new[] { "混合锐度", "Blend Sharpness" } },
            { "Axis", new[] { "投射面", "Plane" } },
            { "DecalDepth", new[] { "深度", "Depth" } },
            { "DecalFront", new[] { "剔除背面", "Cull Backfaces" } },
            { "Mask", new[] { "贴图", "Texture" } },
            { "MaskMapping", new[] { "坐标", "Coordinates" } },
            { "MaskUV", new[] { "平铺与偏移", "Tiling & Offset" } },
            { "MaskChannel", new[] { "通道", "Channel" } },
            { "MaskInvert", new[] { "反转", "Invert" } },
            { "Weight", new[] { "强度", "Strength" } },
            { "Blend", new[] { "混合模式", "Blend Mode" } },
            { "AlphaMode", new[] { "透明度混合", "Alpha Blend" } },
            { "Enabled", new[] { "启用", "Enable" } },
        };
        private static readonly Dictionary<string, string[]> Tooltips = new Dictionary<string, string[]>
        {
            { "_MatCapBlendMask", new[] { "RGB 通道分别控制 MatCap 混合，右侧滑条控制整体强度。", "RGB channels mask MatCap blending; the slider controls overall strength." } },
            { "_MatCapBlendUV1", new[] { "分别将 X、Y 采样坐标混向 UV1，范围 0～1。", "Blend each sampling axis towards UV1, from 0 to 1." } },
            { "_MatCapZRotCancel", new[] { "抵消相机绕视线轴的旋转，使 MatCap 朝上方向保持稳定。", "Cancel camera roll to keep the MatCap up direction stable." } },
            { "_MatCapPerspective", new[] { "根据表面到相机的视线修正 MatCap；关闭时使用相机朝向。", "Correct MatCap using the surface-to-camera view direction; otherwise use camera orientation." } },
            { "_MatCapLod", new[] { "使用贴图的 mip 层级实现模糊，需要为 MatCap 贴图启用 Mip Maps。", "Blur using texture mip levels. Enable mipmaps on the MatCap texture." } },
            { "_MatCapShadowMask", new[] { "按本体的一阶阴影分区衰减 MatCap。", "Attenuate MatCap using the first surface shading band." } },
            { "_RimShadowMask", new[] { "按本体的一阶阴影分区衰减边缘光。", "Attenuate rim light using the first surface shading band." } },
            { "_RimFresnelPower", new[] { "控制视线与法线夹角的衰减，值越大，边缘光越集中。", "Larger values concentrate the rim closer to grazing angles." } },
            { "_RimDirStrength", new[] { "按主光方向区分受光与背光边缘；0 为无方向边缘光。", "Separate lit and unlit rims using the main light direction. Zero gives an undirected rim." } },
            { "_RimDirRange", new[] { "调整朝向主光的边缘光覆盖范围。", "Adjust coverage on the side facing the main light." } },
            { "_RimIndirRange", new[] { "调整背向主光的边缘光覆盖范围。", "Adjust coverage on the side facing away from the main light." } },
            { "_Cutoff", new[] { "低于此透明度的部分会被裁切。", "Pixels below this opacity are clipped." } },
            { "_ShadowClip", new[] { "在透明模式下，按裁切阈值决定是否投射阴影。", "Clip transparent shadow casts using the cutoff threshold." } },
            { "_ColorMask", new[] { "颜色写入位掩码：R=8、G=4、B=2、A=1；15 表示全部通道。", "Colour write bitmask: R=8, G=4, B=2, A=1; 15 writes every channel." } },
            { "_AlphaToMask", new[] { "使用 Alpha-to-Coverage 平滑镂空边缘，需要开启 MSAA。", "Use alpha-to-coverage to smooth cutout edges. Requires MSAA." } },
            { "_ShadowMask", new[] { "R 通道控制阴影着色强度。", "The red channel controls shadow shading strength." } },
            { "_ShadowBorderMask", new[] { "R 通道偏移阴影分界，0.5 为中性。", "The red channel offsets shadow borders; 0.5 is neutral." } },
            { "_AOMap", new[] { "R 通道为 AO。右侧强度控制 AO 对明暗分区的影响。", "Red-channel AO. The strength controls its effect on the shading bands." } },
            { "_AOStrength", new[] { "控制 AO 对明暗分区的影响。", "Controls how AO affects the shading bands." } },
            { "_AODarken", new[] { "在明暗分区之外，额外用 AO 压暗颜色。", "Apply additional AO darkening after the shading bands." } },
            { "_ReceiveShadow", new[] { "实时阴影对一阶明暗分区的影响。", "Realtime shadow influence on the first shading band." } },
            { "_Shadow2Receive", new[] { "实时阴影对二阶明暗分区的影响。", "Realtime shadow influence on the second shading band." } },
            { "_Shadow3Receive", new[] { "实时阴影对三阶明暗分区的影响。", "Realtime shadow influence on the third shading band." } },
            { "_BrightColorTex", new[] { "亮面颜色与贴图相乘，默认白色。", "Multiply lit colour by its texture. Defaults to white." } },
            { "_ShadowColorTex", new[] { "颜色与贴图相乘，颜色 Alpha 控制该阶强度。", "Multiply colour by its texture. Colour alpha controls this layer's strength." } },
            { "_Shadow2ColorTex", new[] { "颜色与贴图相乘，颜色 Alpha 控制该阶强度。", "Multiply colour by its texture. Colour alpha controls this layer's strength." } },
            { "_Shadow3ColorTex", new[] { "颜色与贴图相乘，颜色 Alpha 控制该阶强度，默认为 0。", "Multiply colour by its texture. Colour alpha controls this layer's strength and defaults to 0." } },
            { "_OutlineWidthMask", new[] { "R 通道乘以右侧宽度，单位为米。滑条到 0.2，数值框可输入更大值。", "The red channel scales width in metres. Slider up to 0.2; the number field accepts larger values." } },
            { "_OutlineWidth", new[] { "沿描边方向挤出的宽度，单位为米。滑条到 0.2，数值框可输入更大值。", "Extrusion width in metres. Slider up to 0.2; the number field accepts larger values." } },
            { "_OutlineVertexWidth", new[] { "所选顶点色通道乘以描边宽度。", "Multiply outline width by the selected vertex colour channel." } },
            { "_OutlineVertexColorMode", new[] { "RGB / RGBA 使用 lilToon / HoUnityTools 顶点色编码；GD 使用 Ho-GeometryData 发布的方向与厚度，不读取网格顶点色。GD 或 RGBA 的 A 直接乘以宽度。GD 数据不可用时回退到网格法线与原宽度。", "RGB / RGBA use lilToon / HoUnityTools vertex colours. GD reads direction and thickness published by Ho-GeometryData, without using mesh colours. GD and RGBA multiply width by alpha directly. Missing GD data falls back to mesh normals and unmodified width." } },
            { "_OutlineDeleteZero", new[] { "删除与零宽度顶点相连的三角形。", "Discard triangles touching a zero-width vertex." } },
            { "_OutlineFixedWidth", new[] { "按相机距离补偿挤出宽度，使屏幕宽度近似固定。", "Compensate extrusion for camera distance to approximate a constant screen width." } },
            { "_OutlineZBiasMask", new[] { "R 通道乘以右侧偏移。单位为米，正值远离相机。", "The red channel scales the depth offset in metres. Positive values move away from the camera." } },
            { "_OutlineZBias", new[] { "单位为米，正值远离相机。", "Measured in metres. Positive values move away from the camera." } },
            { "_OutlineLighting", new[] { "接收灯光颜色和环境光，不控制三段阴影。", "Receive light colour and ambient light. Shading bands are controlled separately." } },
            { "_OutlineShadow", new[] { "叠加本体的三段阴影、AO 和实时阴影。", "Apply the surface shading bands, AO and realtime shadows." } },
        };
        private static readonly Dictionary<string, string[]> StencilProperties = new Dictionary<string, string[]>
        {
            { "Ref", new[] { "参考值", "Reference" } },
            { "ReadMask", new[] { "读取掩码", "Read Mask" } },
            { "WriteMask", new[] { "写入掩码", "Write Mask" } },
            { "Comp", new[] { "比较", "Compare" } },
            { "Pass", new[] { "通过", "Pass" } },
            { "Fail", new[] { "未通过", "Fail" } },
            { "ZFail", new[] { "深度失败", "Depth Fail" } }
        };
        public static bool IsEnglish => EditorPrefs.GetBool(Preference, false);
        public static void SetEnglish(bool english) { EditorPrefs.SetBool(Preference, english); }
        public static string Get(string key)
        {
            string[] text;
            return Texts.TryGetValue(key, out text) ? text[IsEnglish ? 1 : 0] : key;
        }
        private static string LayerSuffix(string name)
        {
            if(name.StartsWith("_Main"))return name.Substring(5);
            if(name.Length>7 && name.StartsWith("_Layer") && name[6]>='2' && name[6]<='5')return name.Substring(7);
            return null;
        }
        public static string GetProperty(string name, string fallback)
        {
            string[] text;
            if(Properties.TryGetValue(name, out text))return text[IsEnglish ? 1 : 0];
            string suffix=LayerSuffix(name);
            if(suffix!=null && LayerProperties.TryGetValue(suffix,out text))return text[IsEnglish ? 1 : 0];
            string stencil=name.StartsWith("_OutlineStencil")?name.Substring(15):
                name.StartsWith("_Stencil")?name.Substring(8):null;
            if(stencil!=null && StencilProperties.TryGetValue(stencil,out text))return text[IsEnglish ? 1 : 0];
            if(!IsEnglish)return fallback;
            string label=name.TrimStart('_');
            label=Regex.Replace(label,"([A-Z]+)([A-Z][a-z])","$1 $2");
            label=Regex.Replace(label,"([a-z0-9])([A-Z])","$1 $2");
            return label.Replace("Tex","Texture").Replace("Color","Colour");
        }
        public static string GetPropertyTooltip(string name)
        {
            string[] text;
            if(Tooltips.TryGetValue(name,out text))return text[IsEnglish ? 1 : 0];
            if(name=="_MatCapVRParallaxStrength"||name=="_RimVRParallaxStrength")
                return IsEnglish ? "0 uses the eye centre; 1 uses each eye. No effect in mono rendering." : "0 使用双眼中心视线，1 使用各眼视线；单眼渲染时不生效。";
            if(name=="_MatCapApplyTransparency"||name=="_RimApplyTransparency")
                return IsEnglish ? "Also scale effect strength by surface alpha in transparent modes." : "在透明模式下，额外按表面透明度衰减效果强度。";
            string suffix=LayerSuffix(name);
            if(suffix=="RotationSpeed")return IsEnglish ? "MatCap stamp spin in degrees per second, around its own centre. Independent of orbit." : "MatCap 图案绕自身中心的每秒旋转角度，与公转独立。";
            if(suffix=="MatCapClamp")return IsEnglish ? "Keep one stamp by masking transformed UVs outside 0 to 1. Disable to repeat." : "屏蔽变换后 0～1 范围外的采样，保持单个图案；关闭后允许重复。";
            if(suffix=="MatCapBlendUV1")return IsEnglish ? "Blend each normal-derived coordinate with the mesh's second UV set independently." : "将法线坐标的 X、Y 分别混入网格的第二套 UV。";
            if(suffix=="MatCapZRotCancel")return IsEnglish ? "Use world up to cancel camera roll." : "使用世界上方向抵消相机滚转。";
            if(suffix=="MatCapPerspective")return IsEnglish ? "Use the per-pixel view direction for perspective cameras; orthographic cameras use camera direction." : "透视相机使用逐像素视线校正，正交相机使用相机方向。";
            if(suffix=="MatCapVRParallaxStrength")return IsEnglish ? "0 uses the eye centre; 1 uses each eye. No effect in mono rendering." : "0 使用双眼中心视线，1 使用各眼视线；单眼渲染时不生效。";
            if(suffix=="UseHSV")return IsEnglish ? "Adjust this layer after sampling and tinting, before blending; preserve alpha." : "调整本层采样与着色后的颜色，再参与层间混合；透明度不变。";
            if(suffix=="Hue")return IsEnglish ? "Hue offset from 0 to 1 for one full rotation; animatable." : "0～1 为一圈色相偏移，可独立打动画。";
            if(suffix=="Saturation")return IsEnglish ? "Saturation multiplier; 1 is unchanged. Preserve this layer's HDR peak." : "饱和度倍率，1 为原值，0 为灰度；保留本层 HDR 峰值。";
            if(suffix=="Value")return IsEnglish ? "HDR value multiplier. The number field accepts values above 2." : "明度倍率，保留 HDR 范围；数值框可输入大于 2 的值。";
            if(suffix=="HueSpeed")return IsEnglish ? "Hue cycles per second; 0 is static, negative reverses. Independent for this layer." : "本层每秒色相循环圈数，0 静止，负值反向；与本层色相偏移叠加。";
            if(suffix=="Rotation" || suffix=="Euler")
                return IsEnglish ? "Rotation in degrees." : "角度单位为度。";
            if(suffix=="Scroll")
                return IsEnglish ? "UV offset per second." : "每秒的 UV 偏移量。";
            if(suffix=="Mask")
                return IsEnglish ? "Linear blend mask; choose its UVs and channel below." : "线性混合遮罩，坐标和通道在下方设置。";
            if(suffix=="DecalDepth")
                return IsEnglish ? "Projection depth in the selected object or world space." : "在所选物体或世界空间中的投射深度。";
            if(suffix=="AlphaMode")
                return IsEnglish ? "Keep the existing alpha, composite over it, or multiply it." : "保持原透明度、叠加透明度，或将两者相乘。";
            if(name=="_Lighting")
                return IsEnglish ? "Light colour and ambient light influence; shading bands are controlled separately." : "控制灯光颜色和环境光的影响，三段阴影单独设置。";
            return string.Empty;
        }
    }
}
