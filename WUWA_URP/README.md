# HoShader Wuthering Waves URP

鸣潮角色渲染还原 UPM 包：`com.hoshader.wuwa-urp`。
目标环境：标准 Unity `6000.3` / 官方 URP `17.3.0`；
本机实际验证版本为 `6000.3.15f1`。

**2026-11-21 状态：锁暝原生 dry 材质分支已接入 Forward Viewer，独立屏幕特性仍关闭。**
锁暝主模型、准确版纹理与原生动画已实际提取并在 Blender 验证；
七个基础材质的 12 个 VS/PS 已与 WWMI 哈希精确匹配。
Unity 工程已实际启动并解析官方 URP。包内提供按捕获 PS/preshader 恢复的 Body、Hair/Bangs、Face、Eye 表面函数，以及 draw197 toon-12 的可移植角色合成。
Shadow atlas、screen AO、SSR、曝光、湿润/FX 和完整整帧后处理仍保留接口或待取证。

## 安装

在 Unity Package Manager 选择 **Install package from disk**，打开本目录的 `package.json`。
包只声明官方 URP 依赖；不要求 HoUrp、lilToon 或 ZMD 包。
安装后不会自动创建材质、Renderer 或场景；本地验证工程在包外单独维护。

## 当前材质范围

`HoShader/WutheringWaves/URP/Diagnostics/SurfaceInputs` 提供底色、类型遮罩、
原始法线打包图、区域索引、顶点色与四组 UV 的输入检查。
`_ViewMode` 0–8 对应上述原始输入，9 是 Body 法线解码，10 是 Body 区域选择结果。
后两项只适用于对应 Body 输入合同，不能套到 Hair/Face 的不同图槽上。

`HoShader/WutheringWaves/URP/Character/ForwardRecovered` 按 Hair/Bangs、Face、Body、Eye
分支消费原生材质合同，并使用 draw197 toon-12 的可移植角色合成；
`Includes/WuwaSurfaceDecode.hlsl` 保留底层输入诊断和 hash 记录。
原始 PS 输出七个 MRT；屏幕空间和后处理阶段仍按技术文档单独推进。

## 本机 Viewer

双击 `D:\WUWA_unpack\open_wuwa_viewer.bat`，打开包外唯一工程和
`Assets/WuwaPreview/Scenes/SuomingViewer.unity`，进入 Play 使用。
Viewer 提供 21 条动作、播放/暂停/逐帧/时间轴、环绕/平移/缩放、
全身/半身/脸部镜头以及按材质选择的输入诊断。
正式 Viewer 场景还包含从 `UL_UIMap_Character/BP_UIShowRoom` 取证的天空球、
银河穹顶和地面几何；环境和完整流水线边界见 [渲染流水线](Documentation~/Pipeline.md)。
完整说明在 `D:\WUWA_unpack\docs\Viewer.md`。

## 工作区

| 位置 | 用途 |
| --- | --- |
| `WUWA_URP/Runtime` | 后续 Shader、HLSL、运行时配置与可选 Renderer Feature |
| `WUWA_URP/Editor` | 后续材质面板、资产合同检查与导入工具 |
| [文档导航](Documentation~/README.md) | 当前状态和长期入口 |
| [渲染流水线](Documentation~/Pipeline.md) | MRT、draw197 和后续屏幕阶段 |
| [材质处理](Documentation~/Materials.md) | Body/Hair/Face/Eye 分支 |
| [还原路线](Documentation~/Roadmap.md) | P0–P6 推进与验收门 |
| [预览工程说明](../Tests~/WUWA_URP/README.md) | 包外唯一验证工程与清单模板 |
| `D:\WUWA_unpack` | 本地解包、WWMI 原始帧、工具与分析 |

模型、贴图、动画、游戏 shader 转储和截图保留在本地工作区或忽略的测试工程。
包内仅放自有实现、文档和经确认可分发的依赖/资源。
现有 HoShader 包的完成状态不代表鸣潮功能已实现。
