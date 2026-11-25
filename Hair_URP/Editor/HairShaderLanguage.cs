using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HoShader.HairURP.Editor
{
    internal static class HairShaderLanguage
    {
        private const string Preference = "HoShader.GUI.Language.English";

        private static readonly GUIContent[][] Surface = Options("不透明", "Opaque", "裁切", "Cutout", "透明", "Transparent");
        private static readonly GUIContent[][] Pbr = Options("独立贴图", "Independent", "打包贴图", "Packed");
        private static readonly GUIContent[][] Ao = Options("关闭", "Off", "烘焙", "Baked", "实时", "Realtime", "混合", "Mixed");
        private static readonly GUIContent[][] MatCap = Options("相加", "Add", "相乘", "Multiply");
        private static readonly GUIContent[][] OutlineSpace = Options("屏幕像素", "Screen Pixels", "物体空间（每单位 0.01）", "Object (0.01 units)");
        private static readonly GUIContent[][] OutlineCorrection = Options("网格法线", "Mesh Normal", "顶点 R 宽度", "Vertex R Width", "顶点 RGB 方向 / A 宽度", "Vertex RGB Direction / A Width", "GeometryData 方向 / 宽度", "GeometryData Direction / Width");
        private static readonly GUIContent[][] Cull = Options("双面", "Off", "剔除正面", "Front", "剔除背面", "Back");

        private static readonly Dictionary<string, (GUIContent Chinese, GUIContent English)> Labels = new()
        {
            ["_SurfaceMode"] = Label("表面模式", "Surface Mode"),
            ["_BaseMap"] = Label("主色贴图", "Base Map"),
            ["_BaseColor"] = Label("主颜色", "Base Color"),
            ["_Cutoff"] = Label("裁切阈值", "Alpha Cutoff"),
            ["_Opacity"] = Label("不透明度", "Opacity", "乘以主色贴图的 Alpha。", "Scales alpha from the Base Map."),
            ["_TransparentShadows"] = Label("投射裁切阴影", "Cast Cutout Shadows",
                "投射阴影时按裁切阈值处理半透明覆盖。", "Applies the alpha cutoff to transparent coverage when casting shadows."),
            ["_TransparentHoCoverage"] = Label("透明 Ho 前层覆盖", "Transparent Ho Front Coverage",
                "按裁切阈值写入透明发片的 Ho 几何和对象覆盖。", "Uses the alpha cutoff to write transparent card coverage to the Ho Geometry and Object Buffers."),
            ["_UseHoOIT"] = Label("Ho OIT", "Ho OIT",
                "相机的 Ho OIT 通道启用时使用顺序无关透明。", "Uses order-independent transparency when the camera's Ho OIT pass is active."),
            ["_CardLineMap"] = Label("发片内线遮罩", "Card Line Mask",
                "R 通道线性权重用于裁切和半透明发片的覆盖内线条。", "Linear inner-line weight in R for cutout and transparent hair cards."),
            ["_CardLineStrength"] = Label("强度", "Strength"),
            ["_CardLineColor"] = Label("颜色", "Color"),
            ["_BumpMap"] = Label("法线贴图", "Normal Map"),
            ["_BumpScale"] = Label("法线强度", "Normal Strength"),
            ["_HairInputMode"] = Label("PBR 输入模式", "PBR Input Mode"),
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
            ["_ShadowRamp"] = Label("阴影 Ramp（RGBA）", "Shadow Ramp (RGBA)",
                "线性 RGBA。RGB 染色，A 控制亮区权重。", "Linear RGBA. RGB tints the shadow, alpha controls the lit response."),
            ["_ShadowFloor"] = Label("阴影底色亮度", "Shadow Floor"),
            ["_ReceiveShadowStrength"] = Label("阴影接收强度", "Shadow Reception Strength"),
            ["_MainLightStrength"] = Label("主光强度", "Main Light Strength"),
            ["_AdditionalLightStrength"] = Label("附加光强度", "Additional Light Strength"),
            ["_EnvironmentStrength"] = Label("环境漫反射强度", "Environment Diffuse Strength",
                "缩放球谐环境漫反射。", "Scales spherical-harmonic diffuse lighting."),
            ["_AOInput"] = Label("AO 来源", "AO Source",
                "实时使用可用的 Ho 相机 AO，混合模式相乘烘焙与实时可见度。", "Realtime reads Ho camera AO when available. Mixed multiplies baked and realtime visibility."),
            ["_AOMap"] = Label("烘焙 AO（R）", "Baked AO (R)",
                "R 通道线性可见度，白色保持原亮度。", "Linear visibility in R. White preserves the material color."),
            ["_AODarkColor"] = Label("AO 暗色", "AO Darkening Color"),
            ["_AODarkStrength"] = Label("AO 暗化强度", "AO Darkening Strength"),
            ["_MatCapMap"] = Label("MatCap 贴图", "MatCap Map",
                "以视空间法线采样，Alpha 控制叠加强度。", "Sampled with the view-space normal. Alpha scales the effect."),
            ["_MatCapColor"] = Label("MatCap 颜色", "MatCap Color"),
            ["_MatCapStrength"] = Label("MatCap 强度", "MatCap Strength"),
            ["_MatCapBlend"] = Label("MatCap 混合", "MatCap Blend"),
            ["_RimColor"] = Label("边缘光颜色", "Rim Color"),
            ["_RimStrength"] = Label("边缘光强度", "Rim Strength"),
            ["_RimWidth"] = Label("边缘光宽度", "Rim Width"),
            ["_RimSoftness"] = Label("边缘光柔化", "Rim Softness"),
            ["_RimDirectionStrength"] = Label("灯光方向影响", "Light Direction Influence"),
            ["_HoRimStrength"] = Label("Ho 边缘光强度", "Ho Rim Strength",
                "缩放由 Ho 相机接收的边缘光。", "Scales rim lighting received from the Ho camera."),
            ["_HoSemanticWeight"] = Label("语义权重", "Semantic Weight"),
            ["_HoSemanticMask"] = Label("语义遮罩 R", "Semantic Mask (R)",
                "使用网格 UV0 的 R 通道线性权重，控制 Ho 角色效果的覆盖。", "Linear coverage weight in R for Ho character effects, using mesh UV0."),
            ["_OutlineWidth"] = Label("描边宽度", "Outline Width",
                "设为 0 关闭。像素模式为 px；物体模式每单位 0.01 物体单位。", "Zero disables the outline. Pixels in screen mode; 0.01 object units per saved unit in object mode."),
            ["_OutlineWidthMode"] = Label("描边宽度空间", "Outline Width Space"),
            ["_OutlineFixWidth"] = Label("描边近距离补偿", "Outline Near Distance Compensation"),
            ["_OutlineWidthMask"] = Label("物体描边宽度遮罩 R", "Outline Object Width Mask (R)"),
            ["_OutlineVertexR2Width"] = Label("描边顶点修正", "Outline Vertex Correction"),
            ["_OutlineDeleteMesh"] = Label("裁掉零宽描边", "Discard Zero Width Outline"),
            ["_OutlineZBias"] = Label("物体描边视线偏移", "Outline Object View Bias"),
            ["_OutlineZBiasMask"] = Label("物体描边偏移遮罩 R", "Outline Object Bias Mask (R)"),
            ["_StencilRef"] = Label("表面模板参考值", "Surface Stencil Ref"),
            ["_StencilReadMask"] = Label("表面模板读取掩码", "Surface Stencil Read Mask"),
            ["_StencilWriteMask"] = Label("表面模板写入掩码", "Surface Stencil Write Mask"),
            ["_StencilComp"] = Label("表面模板比较", "Surface Stencil Comparison"),
            ["_StencilPass"] = Label("表面模板通过操作", "Surface Stencil Pass"),
            ["_StencilFail"] = Label("表面模板失败操作", "Surface Stencil Fail"),
            ["_StencilZFail"] = Label("表面模板深度失败操作", "Surface Stencil Depth Fail"),
            ["_OutlineStencilRef"] = Label("描边模板参考值", "Outline Stencil Ref"),
            ["_OutlineStencilReadMask"] = Label("描边模板读取掩码", "Outline Stencil Read Mask"),
            ["_OutlineStencilWriteMask"] = Label("描边模板写入掩码", "Outline Stencil Write Mask"),
            ["_OutlineStencilComp"] = Label("描边模板比较", "Outline Stencil Comparison"),
            ["_OutlineStencilPass"] = Label("描边模板通过操作", "Outline Stencil Pass"),
            ["_OutlineStencilFail"] = Label("描边模板失败操作", "Outline Stencil Fail"),
            ["_OutlineStencilZFail"] = Label("描边模板深度失败操作", "Outline Stencil Depth Fail"),
            ["_OutlineColor"] = Label("描边颜色", "Outline Color"),
            ["_OutlineColorMap"] = Label("描边颜色贴图（RGB）", "Outline Color Map (RGB)"),
            ["_OutlineCoverageMap"] = Label("描边覆盖贴图（R）", "Outline Coverage Map (R)",
                "线性 R，使用独立平铺与偏移。绑定时替代表面覆盖，仍乘描边颜色 A；未绑定时使用表面覆盖。", "Linear R with its own transform. Replaces surface coverage when assigned, then multiplies Outline Color alpha; otherwise uses surface coverage."),
            ["_OutlineCutoff"] = Label("描边裁切阈值", "Outline Alpha Cutoff",
                "透明壳至少裁掉低于 0.001 的覆盖；也用于独立覆盖图的裁切壳。", "Transparent shells use a minimum 0.001 cutoff; also controls cutout shells with an assigned coverage map."),
            ["_OutlineBaseColorWeight"] = Label("主色影响", "Base Color Influence"),
            ["_OutlineMask"] = Label("描边宽度／深度遮罩 RG", "Outline Width / Depth Mask (RG)",
                "线性数据。R 控制宽度，G 控制深度偏移，使用主色贴图的平铺与偏移。",
                "Linear data. R scales width and G scales depth bias. Uses the Base Map texture transform."),
            ["_OutlineMaskStrength"] = Label("描边遮罩影响", "Outline Mask Influence"),
            ["_OutlineDepthBias"] = Label("描边深度偏移（m）", "Outline Depth Bias (m)",
                "沿视空间深度偏移，正值远离相机。", "Offsets view-space depth. Positive values move away from the camera."),
            ["_OutlineUseSmoothNormals"] = Label("描边平滑法线（UV2）", "Outline Smooth Normals (UV2)",
                "从 TEXCOORD2 读取有符号切线空间法线 XY，用于描边扩张。",
                "Reads signed tangent-space normal XY from TEXCOORD2 for outline expansion."),
            ["_Cull"] = Label("剔除", "Cull")
        };

        internal static bool IsEnglish => EditorPrefs.GetBool(Preference, false);
        internal static void SetEnglish(bool english) => EditorPrefs.SetBool(Preference, english);
        internal static GUIContent[] SurfaceOptions(bool english) => Surface[english ? 1 : 0];
        internal static GUIContent[] PbrOptions(bool english) => Pbr[english ? 1 : 0];
        internal static GUIContent[] AoOptions(bool english) => Ao[english ? 1 : 0];
        internal static GUIContent[] MatCapOptions(bool english) => MatCap[english ? 1 : 0];
        internal static GUIContent[] OutlineSpaceOptions(bool english) => OutlineSpace[english ? 1 : 0];
        internal static GUIContent[] OutlineCorrectionOptions(bool english) => OutlineCorrection[english ? 1 : 0];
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
