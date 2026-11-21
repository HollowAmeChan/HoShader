# HoShader Zenless Zone Zero URP

绝区零角色渲染还原 UPM 包：`com.hoshader.zzz-urp`。
目标环境：标准 Unity `6000.3` / 官方 URP `17.3.0`；首个本地验证版本沿用
HoShader 的 Unity `6000.3.15f1` 基线。

**2026-11-21 状态：暂停 Viewer 交互开发，逐项还原材质；首批 Standard 局部输入已通过数值验收。**

材质逐项还原已开始：首批实现安装版 Standard 的 UV 选择、原生 RG 法线/TBN、Diffuse Bias 和 M/A 五区/通道解码。
这些局部运算通过独立 GPU 数值验证，最终受光公式仍为候选；不等同于旧抓帧像素一致。
详见[Standard 输入验收](Documentation~/StandardSurfaceInputs.md)。需要跨 pass 生产者的内容先记录在
[Deferred 接口合同](Documentation~/DeferredFeatureContract.md)，本轮不添加 Renderer Feature。

第二批已实现并验证 overlay、七段 diffuse 权重、局部高光、MatCap 运算和 Face/Eye 解码，
Eye 顶点 LUT 已接入实际材质，同时恢复了原生顶点色。新增 20,480 组 GPU 样本、Eye 实际 pass
和 185 组局部材质输出对照通过；完整受光合成仍在推进，见[第二批合同](Documentation~/LocalMaterialKernels.md)。

第三批已补齐 Standard 显式输入颜色入口、Face 角度/受光和普通描边几何，累计 45,056 组 GPU
样本通过。外部输入缺失时入口明确返回诊断状态；当前场景的原生灯光生产者尚未闭合，
完整消费者与 Eye 最终受光继续推进，见[第三批合同](Documentation~/MaterialComposition.md)。
`ZZZCharacter.shader` 实现 `_MainTex`、分段主光响应、ambient SH、URP 主光阴影以及
ShadowCaster/DepthOnly/DepthNormals Pass。独立 Unity `6000.3.15f1` / 官方 URP `17.3.0`
固定工程已通过 Editor 导入/动画检查和既有 Play Mode 交互检查，Renderer Feature 数为 0。
Windows Player 动画/画面验收由 `Viewer.ps1 -Action AuditPlayer` 先重建当前源码后单独执行。
Body 2 / Face 的源多材质分区已从原生索引范围恢复，8/8 材质槽成功映射。

这些实现是受来源证据约束的 URP 预览公式，不是原生 `NapAvatarStandard` 的完整 Shader 移植，
不宣称与未知版本的原游戏画面像素等价。动作、模型、贴图、捕获帧、截图及机器报告仍在本机
`D:\ZZZ_unpack`，没有把原始游戏资源放入 UPM。详见[材质输入与验收合同](Documentation~/XiaoZhaoSurfaceContract.md)、
[Feature 专项研究队列](Documentation~/FeatureResearchBacklog.md)和[独立验证工程](../Tests~/ZZZ_URP/README.md)。

## 安装

在 Unity Package Manager 选择 **Install package from disk**，打开本目录的
`package.json`。包只声明官方 URP 依赖，不要求 HoUrp、lilToon、WUWA 或 ZMD 包。
安装不会导入游戏资源，也不会自动创建场景。`Tests~/ZZZ_URP` 中的可复跑构建器和审计脚本
使用 `D:\ZZZ_unpack` 的本地导出资源 staging；正式包不包含这些资产。

## 专用 Viewer 工程

唯一 Unity Viewer 工程为 `Tests~/ZZZ_URP/UnityProject`。首次打开会将本地 `XiaoZhao` 导出资源
staging 到忽略目录，构建场景并运行验收；之后直接打开该工程并进入 Play Mode 使用 Viewer。
也可双击 `D:\ZZZ_unpack\open_zzz_viewer.bat`。复建、检查及 Editor/Player 自动验收入口见
[Viewer 工具说明](Tools~/README.md)与[独立工程说明](../Tests~/ZZZ_URP/README.md)。

## 目录与入口

| 位置 | 用途 |
| --- | --- |
| `Runtime/Shaders/Character` | 后续按实际材质/pass 证据建立的 Shader 入口 |
| `Runtime/Rendering` | 必要时接入公开 URP Renderer Feature / RenderGraph |
| `Editor` | 后续材质面板、显式导入和证据检查工具 |
| [文档导航](Documentation~/README.md) | 架构、材料输入合同和研究状态 |
| [独立验证工程](../Tests~/ZZZ_URP/README.md) | 包外本地预览工程与清单模板 |
| `D:\ZZZ_unpack` | 本地解包、ZZMI 原始帧索引、工具和分析 |

游戏模型、贴图、动画、shader 转储、截图和外部研究仓库保留在本地工作区或忽略的
验证工程。包内仅加入自有实现、文档及已确认可分发的内容。
