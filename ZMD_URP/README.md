# HoShader Endfield URP

终末地角色材质与专用渲染扩展 UPM 包：`com.hoshader.zmd-urp`。
目标环境为 Unity `6000.3.15f1` / URP `17.3.0`，当前接入角色为女管理员与赛希。
模型、贴图、动画、MC1 SDK、抓帧和测试输出均为本机资源，不随包分发。

截至 **2026-11-16**，正式链保持一套 `HoShader/Endfield/URP/Character` 材质；
查看器交互由独立的 [ZMD_viewer](../ZMD_viewer/README.md) 提供。
v13 已通过 Build、Viewer 控制与采样画面、既有渲染和五组 MC1 回归。
完整范围及未执行项以[当前验收](../ZMD_viewer/Documentation~/Validation.md)为准，
不将本轮整合通过扩大为全部角色或原游戏整帧逐像素还原。

## 安装与职责

在 Package Manager 选择 **Add package from disk**，打开本目录的 `package.json`。
预览设施另装 `ZMD_viewer/package.json`；它依赖本包，不提供第二套角色材质。

本包负责 Body / Cloth / Face / Hair / Eye / Overlay、原始输入合同和 Renderer Feature。
材质面板包含中英切换、交替底色折叠栏、紧凑属性行及 17 个固定 slot 的贴图中控。
贴图用途/通道说明默认置于悬浮提示，详情与 ST 按需展开；批量替换是次级工具。
无用历史适配参数与近似消费者已删除，不再提供旧资产兼容栏。
槽位、通道、采样设置和原始别名以[贴图注册表](Documentation~/TextureRegistry.md)为准；
只绑定贴图不会自动启用原材质 keyword。

## 当前正式能力

| 内容 | 当前实现 | 保留边界 |
| --- | --- | --- |
| 角色表面与光照 | 原始材质输入、CP / Overview 局部灯、六组骨架参考帧、独立 mip bias；赛希 Silk 干燥分支 | 两个角色已接入的 variant；live IV、天气、全部状态与同帧游戏视觉未闭合 |
| 眼影与影卡 | 三个 Overlay、原乘法/gray alpha/stencil、影卡 PreDepth | 当前单 actor receiver 与私有 DS 适配 |
| 角色阴影与 Rim 遮挡 | 活动蒙皮 caster、role atlas、两个原 punctual records、HairT 独立接收 | 保留捕获静态投影，不是通用动态投影更新 |
| 脚边 AO | 十个随骨胶囊、原 SH/AB 核心 | 只接收于 MenuFloor 平面 |
| 景深 | 原 107–117 十一阶段、透明衣摆补深度 | 每帧 temporal reset；尺寸和 far-focus 适配显式保留 |
| 展示舞台与显示 | 原 MenuFloor / MenuWall / GridFar、独立地板投影、正式 Display | 外球/完整舞台、原 Bloom/352、环境 winner 与 live exposure 未闭合 |
| 展示特效（局部） | 观察域内 67 / 67 材质、71 份原纹理、五组变体；独立 Effect 与 DoF 后色彩 pass、曲线和组件迁移工厂 | 不代表每份材质在当前帧均有像素贡献；挂接、时钟、后处理与完整序列未闭合 |

接入与支持域见[正式链指南](Documentation~/FeatureIntegration.md)；
公式、来源、证据层次和开放项见[技术审核总档案](Documentation~/MaterialTechnicalArchive.md)。

## 唯一预览工程

工程在仓库根 `Tests~/ZMD_viewer/UnityProject`，位于两个 UPM 根以外。
正式场景为 `Assets/EndfieldPreview/EndministratorPreview.unity`。
工程保存的 Windows API 为 D3D11；既有普通启动和 Player 验收均有无 API 覆盖的记录。
历史报告中的旧工程路径保留执行时身份，不应据此重建工程副本。

从 `D:\Unity_Fork\HoShader` 打开唯一工程；下列调试入口显式添加 `-force-d3d11`，
不能单独作为普通无 API 覆盖启动的验收：

```powershell
& .\ZMD_URP\Tools~\Preview.ps1 -Action Open
```

配置、构建、动作目录、UI 控制及完整复验命令见[查看器指南](../ZMD_viewer/Documentation~/Guide.md)
和[当前验收](../ZMD_viewer/Documentation~/Validation.md)。
启动批处理验证前先保存并关闭编辑器；不要把 `Open` 与验证命令连续执行。
`Configure` 和 `MaterialChecks` 使用固定报告目录，重跑前须另存旧报告与图像。
旧 `Build` 入口属于显式受限的研究初始化，不是当前正式场景入口。

## 文档与维护

| 入口 | 内容 |
| --- | --- |
| [文档导航](Documentation~/README.md) | 当前指南、技术分类与历史归档 |
| [贴图注册表](Documentation~/TextureRegistry.md) | 固定 slot、RGBA 语义、原格式/采样和资源库存 |
| [贴图处理流程](Documentation~/TextureWorkflow.md) | 原 payload、压缩/解压、导入、消费与生成文档 |
| [技术审核总档案](Documentation~/MaterialTechnicalArchive.md) | 稳定技术 ID、实现、验证边界和扩充检查单 |
| [来源与许可](../ZMD_viewer/Documentation~/Guide.md#来源与许可) | 原游戏、社区研究与本地 SDK 的各自边界 |
| [历史归档](Documentation~/Archive/README.md) | 保留原输入、失败、hash 和当时结论的阶段报告 |

女管理员的 24 条动作由 3 条基准与 21 条用户 FBX 派生组成；
赛希另有 24 条当前 build 原生 VFS 身体动作。动作、角色切换及独立 Player 的实际验收
以查看器[当前验收](../ZMD_viewer/Documentation~/Validation.md)为准。
MC1 五组通过本轮初始化与坐标适配检查，未证明所有动作的原游戏全时物理等价。
Inspector 报告明确 `onGuiExecuted=false`，Importer 故障注入尚未实跑。
新角色须按[扩充检查单](Documentation~/TechnicalAudit/06-ExpansionChecklist.md)建立自己的证据，
不能复制女管资源和常量后直接宣称支持。
