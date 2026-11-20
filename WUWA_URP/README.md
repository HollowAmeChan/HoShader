# HoShader Wuthering Waves URP

鸣潮角色渲染还原 UPM 包：`com.hoshader.wuwa-urp`。
目标环境：标准 Unity `6000.3` / 官方 URP `17.3.0`；
本机首个验证版本规划为 `6000.3.15f1`。

**2026-11-20 状态：目录与包骨架阶段。** 当前没有角色 Shader、Renderer Feature、
材质导入器或已验收角色；尚未在 Unity 中实跑。本阶段提供包清单、目录和证据合同，
用于接入后续 WWMI 帧与静态资源。

## 安装

在 Unity Package Manager 选择 **Install package from disk**，打开本目录的 `package.json`。
包只声明官方 URP 依赖；不要求 HoUrp、lilToon 或 ZMD 包。
安装骨架后不会自动创建材质、Renderer 或场景。

## 工作区

| 位置 | 用途 |
| --- | --- |
| `WUWA_URP/Runtime` | 后续 Shader、HLSL、运行时配置与可选 Renderer Feature |
| `WUWA_URP/Editor` | 后续材质面板、资产合同检查与导入工具 |
| [文档导航](Documentation~/README.md) | 架构、证据合同与工具调研 |
| [预览工程说明](../Tests~/WUWA_URP/README.md) | 包外唯一验证工程与清单模板 |
| `D:\WUWA_unpack` | 本地解包、WWMI 原始帧、工具与分析 |

模型、贴图、动画、游戏 shader 转储和截图保留在本地工作区或忽略的测试工程。
包内仅放自有实现、文档和经确认可分发的依赖/资源。
现有 HoShader 包的完成状态不代表鸣潮功能已实现。
