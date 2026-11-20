# HoShader Zenless Zone Zero URP

绝区零角色渲染还原 UPM 包：`com.hoshader.zzz-urp`。
目标环境：标准 Unity `6000.3` / 官方 URP `17.3.0`；首个本地验证版本沿用
HoShader 的 Unity `6000.3.15f1` 基线。

**2026-11-20 状态：包骨架与证据合同准备。** 当前没有角色 Shader、Renderer Feature、
材质导入器或已验收角色，尚未在 Unity 中实跑。已存在的 ZZMI 抓帧将先在独立逆向
工作区清点，再与同版本的静态模型、贴图、材质和动画建立关联。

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
