# HoShader 设计文档

## 专职 UPM 平台与 Cloth 迁移

- [联合契约与执行入口](material-platform/README.md)：UI 契约、专职包边界、Cloth 范围、BREAK_URP 迁移及 lilToon 退役。


本目录保存研发计划与研究结论，不代表当前包已经实现的功能。包的安装、实现状态与发布说明仍以各包文档为准。

## ZMD 材质与查看器

- [Shader 文档导航](../ZMD_URP/Documentation~/README.md)：当前集成指南、固定贴图表、纹理流程与材质技术档案。
- [Viewer 使用入口](../ZMD_viewer/README.md)：预览工程、交互、角色和动作接入、验证记录。
- [Shader 历史归档](../ZMD_URP/Documentation~/Archive/README.md) / [Viewer 历史归档](../ZMD_viewer/Documentation~/Archive/README.md)：旧目标、单次审计与失败过程；不作为当前状态入口。

2026-11-19 的工程清理在唯一 Viewer 工程中保留了 `Player` 构建、场景层级维护报告和
正式角色资产。六个退役的 ZMD_URP Unity 试验工程已压缩到
`Tests~/Archive~/ZmdProjects-20261119.zip`，清理范围和校验回执在
`Tests~/Maintenance/2026-11-19/`；这些本地路径均不随 UPM 发布。

## 独立 URP 头发材质研究

- [Hair URP 开发基线](../Hair_URP/README.md) · [执行与验收](../Hair_URP/Documentation~/ExecutionPlan.md) · [实施方案](../Hair_URP/Documentation~/ImplementationPlan.md)
- [研究边界与终末地 Rim 线索](hair-urp/01-研究边界与终末地Rim线索.md) · [前发与刘海描边](../Hair_URP/Documentation~/FringeOutline.md)

## 独立 URP 绒毛与动物体毛

研究日期：2026-10-04。`Fur_URP` 已实现绒毛基础原型；通用毛发三模式与资产驱动类别仍在规划中。

- [绒毛基础原型](../Fur_URP/Documentation~/Fuzz_URP.md)：Shader、简单贴图、程序化形态、材质面板、对照场景与当前限制。

- [Fur 技术规划](../Fur_URP/Documentation~/Fur_URP_Plan.md)：Shell/Fin/Strand 候选、毛流与光照输入、标准 URP 17.3 接入难点，以及分阶段验证计划。
- [参考实现研究](../Fur_URP/Documentation~/Reference_Implementations.md)：UnityFurURP 的 Shell/Fin/毛束与惯性、本机 lilToon/Poiyomi 的几何，以及魔改版共享面板。
- [类型与共享 UI](../Fur_URP/Documentation~/Shader_and_UI_Architecture.md)：轻资产绒毛/通用毛发与独立资产驱动类型；通用毛发三模式及简单贴图输入。
- [Shell/Fin 混合与默认插片图片](../Fur_URP/Documentation~/Shell_Fin_Hybrid_Assets.md)：自动生成侧立毛片，内部 Shell/边缘 Fin 过渡与默认 Fin 图片与 Shader 参数控制。
- [DCC 与离线毛发研究](../Fur_URP/Documentation~/DCC_and_Offline_Fur.md)：Maya/XGen、Blender/Cycles、Yeti、Ornatrix；groom 插值与成束、纤维/毛群散射、深阴影、采样和高质量动态。

## 独立 URP 皮肤材质

研究日期：2026-10-01。

- [产品定位与组分计划](skin-urp/01-皮肤材质计划.md)：做什么、组分如何协作、首版范围。
- [参考实现研究](skin-urp/02-参考实现研究.md)：原版/魔改 lilToon、Poiyomi Pro 9.3.49 和标准 URP 的观察及取舍。
- [实现组织与验收](skin-urp/03-实现组织与验收.md)：代码组织、纹理契约、管线接入、开发阶段和验证矩阵。
- [两级 LUT 与阴影输入](skin-urp/04-两级LUT与阴影输入.md)：曲线编辑器生成的 `255×1` 重映射图、内置 2D 皮肤响应图，以及接收阴影/AO 的位置。用户后续讨论已将它确定为首版方向。

当前阴影模块以 [材质子资源、简化 UI 与预制色表](skin-urp/06-阴影模块与预制色表.md) 为准，已取代早期的独立曲线资产和柔化 Y 轴设计。

建议先读第一篇，再用第二篇核对技术依据，第三篇可直接作为后续实现的任务清单。

研究资料位于仓库根 `research~/poipro/`，已被 Git 忽略。Unity 忽略带 `~` 后缀的文件夹；本目录不属于 `Skin_URP_Commercial` UPM 包的运行时内容。

最初研究阶段保留了初始化骨架；用户授权开始实现后，两级 LUT 原型的结果见 [实现与验证记录](skin-urp/05-两级LUT原型与验证.md)。

下一阶段的已实现部分见 [双瓣高光与油脂](skin-urp/07-双瓣高光与油脂.md)。

厚度与透射的输入约定见 [代码输入接口与基础版边界](skin-urp/08-厚度接口与基础版边界.md)。基础版仍不估计几何厚度。

已实现的可选边缘效果见 [Rim 与 RimShade](skin-urp/09-Rim与RimShade.md)：独立编译开关、方向背光、乘法暗边和可选艺术薄度输入。

新增自然肤色的小幅变化见 [低饱和配色预设](skin-urp/10-低饱和配色预设.md)：六张固定 PNG 与同灯光冷暖对照。

阴影台阶的定位与修正见 [LUT 色带与精度](skin-urp/11-LUT色带与精度.md)：连续色表曲线、RGB16 图片与颜色空间处理。
