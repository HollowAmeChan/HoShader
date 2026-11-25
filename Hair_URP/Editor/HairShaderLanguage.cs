using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HoShader.HairURP.Editor
{
    internal static class HairShaderLanguage
    {
        private const string Preference = "HoShader.GUI.Language.English";

        private static readonly GUIContent[][] Surface = Options("不透明", "Opaque", "裁切", "Cutout", "半透明", "Transparent");
        private static readonly GUIContent[][] Pbr = Options("独立贴图", "Independent", "打包贴图", "Packed");
        private static readonly GUIContent[][] Ao = Options("关闭", "Off", "烘焙", "Baked", "实时", "Realtime", "混合", "Mixed");
        private static readonly GUIContent[][] MatCap = Options("叠加", "Add", "相乘", "Multiply");
        private static readonly GUIContent[][] Cull = Options("关闭", "Off", "正面", "Front", "背面", "Back");

        private static readonly Dictionary<string, (GUIContent Chinese, GUIContent English)> Labels = new()
        {
            ["_SurfaceMode"] = Label("表面模式", "Surface Mode"),
            ["_BaseMap"] = Label("主色贴图", "Base Map"),
            ["_BaseColor"] = Label("主色", "Base Color"),
            ["_Cutoff"] = Label("裁切阈值", "Alpha Cutoff"),
            ["_Opacity"] = Label("不透明度", "Opacity", "乘以主色贴图的 Alpha。", "Scales alpha from the Base Map."),
            ["_TransparentShadows"] = Label("投射裁切阴影", "Cast Cutout Shadows",
                "投射阴影时按裁切阈值处理半透明覆盖。", "Applies the alpha cutoff to transparent coverage when casting shadows."),
            ["_TransparentHoCoverage"] = Label("Ho 前层覆盖", "Ho Front Coverage",
                "按裁切阈值写入半透明发片的前层 Ho 数据。", "Uses the alpha cutoff to capture the front layer of transparent cards in Ho buffers."),
            ["_UseHoOIT"] = Label("Ho OIT", "Ho OIT",
                "相机的 Ho OIT 通道启用时使用顺序无关透明。", "Uses order-independent transparency when the camera's Ho OIT pass is active."),
            ["_CardLineMap"] = Label("发片内线遮罩", "Card Line Mask",
                "R 通道线性权重用于裁切和半透明发片的覆盖内线条。", "Linear inner-line weight in R for cutout and transparent hair cards."),
            ["_CardLineStrength"] = Label("强度", "Strength"),
            ["_CardLineColor"] = Label("颜色", "Color"),
            ["_BumpMap"] = Label("法线贴图", "Normal Map"),
            ["_BumpScale"] = Label("法线强度", "Normal Strength"),
            ["_HairInputMode"] = Label("贴图输入", "PBR Input"),
            ["_HairFlowMap"] = Label("发丝方向图", "Flow Map",
                "线性数据。RG 编码网格 U／V 方向，中灰使用发丝轴。", "Linear data. RG encodes a signed strand direction in mesh UV space. Midgray uses Strand Axis."),
            ["_HairShiftMap"] = Label("高光偏移图", "Shift Map",
                "R 通道是线性偏移，0.5 为中性。", "Linear data. R controls the local highlight shift. 0.5 is neutral."),
            ["_HairSecondaryMask"] = Label("次瓣遮罩", "Secondary Mask",
                "R 通道线性权重控制次瓣高光强度。", "Linear data. R controls the secondary highlight strength."),
            ["_HairPackedMap"] = Label("发丝打包贴图", "Packed Strand Map",
                "线性数据。RG 为网格 U／V 方向，B 为偏移（0.5 为中性），A 为次瓣遮罩。",
                "Linear data. RG encodes flow in mesh UV space, B encodes shift (0.5 is neutral), and A masks the secondary highlight."),
            ["_StrandAxis"] = Label("发丝轴", "Strand Axis"),
            ["_HairFlowStrength"] = Label("方向图影响", "Direction Map Influence"),
            ["_HairShiftStrength"] = Label("偏移图强度", "Shift Map Amount"),
            ["_SpecularNormalStrength"] = Label("高光法线细节", "Detail Normal Influence"),
            ["_PrimaryHighlightColor"] = Label("颜色", "Color"),
            ["_PrimaryHighlightStrength"] = Label("强度", "Strength"),
            ["_PrimaryHighlightWidth"] = Label("宽度", "Width"),
            ["_PrimaryHighlightShift"] = Label("偏移", "Shift"),
            ["_SecondaryHighlightColor"] = Label("颜色", "Color"),
            ["_SecondaryHighlightStrength"] = Label("强度", "Strength"),
            ["_SecondaryHighlightWidth"] = Label("宽度", "Width"),
            ["_SecondaryHighlightShift"] = Label("偏移", "Shift"),
            ["_ShadowRamp"] = Label("阴影渐变图", "Shadow Ramp",
                "线性 RGBA。RGB 染色，A 控制亮区权重。", "Linear RGBA. RGB tints the shadow, alpha controls the lit response."),
            ["_ShadowFloor"] = Label("阴影亮度", "Shadow Intensity"),
            ["_ReceiveShadowStrength"] = Label("阴影接收强度", "Shadow Reception"),
            ["_MainLightStrength"] = Label("主光强度", "Main Light Strength"),
            ["_AdditionalLightStrength"] = Label("附加光强度", "Additional Light Strength"),
            ["_EnvironmentStrength"] = Label("环境光强度", "Ambient Light Strength"),
            ["_AOInput"] = Label("AO 来源", "AO Source",
                "实时使用可用的 Ho 相机 AO，混合模式相乘烘焙与实时可见度。", "Realtime reads Ho camera AO when available. Mixed multiplies baked and realtime visibility."),
            ["_AOMap"] = Label("烘焙 AO", "Baked AO",
                "R 通道线性可见度，白色保持原亮度。", "Linear visibility in R. White preserves the material color."),
            ["_AODarkColor"] = Label("压暗颜色", "Darkening Color"),
            ["_AODarkStrength"] = Label("压暗强度", "Darkening Strength"),
            ["_MatCapMap"] = Label("MatCap 贴图", "MatCap",
                "以视空间法线采样，Alpha 控制叠加强度。", "Sampled with the view-space normal. Alpha scales the effect."),
            ["_MatCapColor"] = Label("颜色", "Color"),
            ["_MatCapStrength"] = Label("强度", "Strength"),
            ["_MatCapBlend"] = Label("混合模式", "Blend Mode"),
            ["_RimColor"] = Label("颜色", "Color"),
            ["_RimStrength"] = Label("强度", "Strength"),
            ["_RimWidth"] = Label("宽度", "Width"),
            ["_RimSoftness"] = Label("柔化", "Softness"),
            ["_RimDirectionStrength"] = Label("光向影响", "Light Direction Influence"),
            ["_HoRimStrength"] = Label("Ho 边缘光接收", "Ho Rim Reception"),
            ["_HoSemanticWeight"] = Label("语义权重", "Semantic Weight"),
            ["_HoSemanticMask"] = Label("语义遮罩", "Semantic Mask",
                "使用网格 UV0 的 R 通道线性权重，控制 Ho 角色效果的覆盖。", "Linear coverage weight in R for Ho character effects, using mesh UV0."),
            ["_OutlineWidth"] = Label("宽度（像素）", "Outline Width (px)",
                "设为 0 关闭倒壳描边。", "Set the width to zero to disable the outline."),
            ["_OutlineColor"] = Label("颜色", "Color"),
            ["_OutlineBaseColorWeight"] = Label("主色影响", "Base Color Influence"),
            ["_OutlineMask"] = Label("宽度与深度遮罩", "Outline Mask",
                "线性数据。R 控制宽度，G 控制深度偏移，使用主色贴图的平铺与偏移。",
                "Linear data. R scales width and G scales depth bias. Uses the Base Map texture transform."),
            ["_OutlineMaskStrength"] = Label("遮罩影响", "Mask Influence"),
            ["_OutlineDepthBias"] = Label("深度偏移", "Depth Bias"),
            ["_OutlineUseSmoothNormals"] = Label("平滑法线（UV2）", "Smooth Normals (UV2)",
                "从 TEXCOORD2 读取有符号切线空间法线 XY，用于描边扩张。",
                "Reads signed tangent-space normal XY from TEXCOORD2 for outline expansion."),
            ["_Cull"] = Label("面剔除", "Cull")
        };

        internal static bool IsEnglish => EditorPrefs.GetBool(Preference, false);
        internal static void SetEnglish(bool english) => EditorPrefs.SetBool(Preference, english);
        internal static GUIContent[] SurfaceOptions(bool english) => Surface[english ? 1 : 0];
        internal static GUIContent[] PbrOptions(bool english) => Pbr[english ? 1 : 0];
        internal static GUIContent[] AoOptions(bool english) => Ao[english ? 1 : 0];
        internal static GUIContent[] MatCapOptions(bool english) => MatCap[english ? 1 : 0];
        internal static GUIContent[] CullOptions(bool english) => Cull[english ? 1 : 0];

        internal static GUIContent Property(MaterialProperty property, bool english)
        {
            if (Labels.TryGetValue(property.name, out var text))
                return english ? text.English : text.Chinese;
            return new GUIContent(property.displayName);
        }

        private static (GUIContent Chinese, GUIContent English) Label(
            string chinese, string english, string chineseTooltip = null, string englishTooltip = null)
        {
            return (new GUIContent(chinese, chineseTooltip), new GUIContent(english, englishTooltip));
        }

        private static GUIContent[][] Options(params string[] labels)
        {
            var chinese = new GUIContent[labels.Length / 2];
            var english = new GUIContent[chinese.Length];
            for (int i = 0; i < chinese.Length; i++)
            {
                chinese[i] = new GUIContent(labels[2 * i]);
                english[i] = new GUIContent(labels[2 * i + 1]);
            }
            return new[] { chinese, english };
        }
    }
}
