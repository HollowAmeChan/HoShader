# HoShader Zenless Zone Zero URP

绝区零角色渲染还原 UPM 包：`com.hoshader.zzz-urp`。
目标环境：标准 Unity `6000.3` / 官方 URP `17.3.0`；首个本地验证版本沿用
HoShader 的 Unity `6000.3.15f1` 基线。

**2026-11-20 状态：包骨架和首个角色静态输入已验收。** 从当前安装版导出“照”
（内部资源名 `XiaoZhao`）的模型、18 个材质纹理、Avatar/骨架及一段 UI 动作；
通过 Blender 4.5.8 数值与动作采样验证，并与已有 ZZMI 帧中的四张 Diffuse 做逐像素对应。
可追溯来源、CAB 选择、构建和验收报告均保存在 `D:\ZZZ_unpack`。

本包尚无角色 Shader、Renderer Feature 或材质导入器，Unity 包也尚未实跑；当前成果是
后续材质还原使用的已验收静态输入，不代表原游戏材质或画面已在 URP 中复现。详细数据见
`D:\ZZZ_unpack\docs\ExtractionProgress.md` 和
`D:\ZZZ_unpack\work\blender-validation\XiaoZhao-native-run-05-final\blender-validation.json`。

## 安装

在 Unity Package Manager 选择 **Install package from disk**，打开本目录的
`package.json`。包只声明官方 URP 依赖，不要求 HoUrp、lilToon、WUWA 或 ZMD 包。
安装骨架不会自动创建材质、Renderer 或场景。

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
