# 两级 LUT 原型与验证记录

后续已按用户反馈修订资源归属、Y 轴与 UI；当前实现见 [阴影模块修订](06-阴影模块与预制色表.md)。本文保留前一阶段记录。

日期：2026-10-01。这是已实现部分的记录，不替代完整皮肤材质计划。

研究计划先以 `335f71f` 提交；本轮继续落地两级 LUT 的第一阶段。

## 实现结果

- 曲线资产保存 AnimationCurve 和 255×1 线性 RHalf 纹理子资产，支持共享引用、独立副本、Undo/Redo、保存与重导入。运行时不重新烘焙。
- 材质面板内置曲线编辑、Linear / Soft / Three Bands 预设和灰度预览，包内默认曲线只读。
- 内置自有 256×64 RGBAHalf 皮肤响应图，X 为曲线阴影等级，Y 为艺术响应权重。没有拷贝 Poiyomi LUT 或代码。
- 主光和逐像素附加光各自组合 Ndiff·L、接收阴影和 AO，再串联两级 LUT。AO 推影与 GI AO 独立；高光与间接光分项累计。
- 原生 URP ForwardOnly / DepthNormalsOnly、阴影、基础法线、GI/反射探针与分项 debug 接入。
- 新增纯基本几何体对照场景生成菜单；它在项目 Assets 中创建独立目录，不更改用户当前 URP 配置。

左至右为 Linear、Soft、Three Bands 曲线。使用相同肤色、光照、二维色表和表面参数，关闭投影阴影以单独对比曲线。本图来自独立 Windows 播放器实际渲染，不是设计示意图。

![两级 LUT 播放器对照](assets/lut-comparison.png)

## 验证证据

环境：Unity 6000.3.15f1、标准 URP 17.3.0，无 Ho/lilToon 扩展。独立 Windows x64 开发播放器使用 D3D11。

| 检查 | 结果 |
| --- | --- |
| 255×1 格式、端点、单调约束 | PASS |
| 编辑后烘焙、Undo、Redo | PASS |
| 保存/重导入的像素和子资产引用 | PASS |
| Forward / Forward+ / Deferred 的 GPU 渲染 | PASS |
| 曲线重映射、AO 推影与 GI AO 独立 | PASS |
| 原生接收阴影及接收强度控制 | PASS |
| 附加方向光、关灯无直接 LUT 发光 | PASS |
| Shader 编译和实际材质面板绑定 | PASS |
| 20 个非纹理属性的固定 CBUFFER 声明 | PASS；这是声明契约检查，不是完整性能测量 |
| Windows 播放器构建和 LUT 依赖载入 | PASS |
| D3D11 播放器实际渲染 | PASS；像素检查识别到 115,743 个皮肤色像素，并人工查看输出 |

本机原始日志：`_Release/skin-lut-validation.log`、`skin-lut-build.log`、`skin-lut-player.log`；它们不入 Git。图像和播放器位于本地验证工程 `TestResults/SkinLut`，本篇保留一张可长期 review 的输出。

验证源随包保留在 `Tests~`，Unity 不自动导入它们；复制到一次性工程后可复现。测试工具创建自己的 URP 设置，不应在正式工程中直接运行。

## 实现中固定的细节

LUT 的尺寸与 texel-center 采样参数显式记录在材质的固定常量缓冲中，不依赖新烘焙子资产的隐式尺寸更新时间。缺失 LUT 时有解析回退，避免丢图导致整脸无明暗。

一次性批处理截图需要实际 URP 渲染帧预热、同步 Shader 编译和明确的渲染目标；测试工具不依赖 Game View 或系统帧缓冲。颜色断言和图像检查帮助发现“构建成功但出图错误”的情况。

共享曲线编辑的影响范围在面板明示。默认曲线不能直接在材质面板编辑，先创建项目内副本；材质引用的是可随构建保存的纹理，不是编辑器临时对象。

## 尚未完成

当前高光仍为标准 URP 单瓣，双瓣高光、Thinness 透射、毛孔、Wetness、MotionVectors、APV 和专用扩展适配尚未落地。当前 Y 轴是简单艺术响应，不是物理曲率/扩散半径。

这些基本几何体检查不证明真实人物观感、移动/XR 支持、Lightmap/APV 的全部配置或 GPU 性能预算。下一阶段应继续用人物模型推进高光和透射，而不是把本原型直接作为成品发布。
