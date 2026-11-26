# HoShader

独立材质与 Shader 实验合集，涵盖不同渲染管线，可作为 Ho 渲染体系的可选补充。各材质模块以独立 Unity 包提供，按需选用。

## 功能

- **[HoShader LWGUI](LWGUI/FORK.md)**：仓库内维护的 LWGUI 1.41.0 分支，独立 UPM 发布；统一材质 Inspector 的默认框架与后续定制入口。

- **[Gem BIRP](Gem_BIRP/README.md)**：Built-in 管线宝石材质，提供 Composite / Transparent 两种 Shader，支持折射、色散火彩、内部裂痕、杂质、厚度与视差。
- **[Effect BIRP](Effect_BIRP/README.md) / [Effect URP](Effect_URP/README.md)**：五层投射与混合、三段光影、MatCap、边缘光和模板描边；两版材质属性兼容。
- **[Environment URP](Environment_URP/README.md)** 提供环境表面与天空材质，支持逐灯阴影、网格描边、烘焙光照与 Ho 渲染接入。
- **[Hair URP](Hair_URP/README.md)** 提供不透明、裁切和半透明头发材质，包含双瓣发丝高光、阴影 Ramp、前发描边和 Ho 渲染集成。
- **[Cloth URP](Cloth_URP/README.md)** 提供服装与布料的常驻 PBR、逐灯 GGX／丝向高光、Tension、像素描边，以及透明与 Ho 数据通道；独立包首版已完成隔离验证。
- **[Skin URP](Skin_URP/README.md)** 提供风格化不透明皮肤、脸部 SDF、阴影 Ramp、单瓣高光及 Ho 渲染接入。
- **[Skin URP Commercial](Skin_URP_Commercial/README.md)（开发中）**：两级 LUT 皮肤响应、阴影 / AO 输入、双瓣高光与环境反射，附曲线编辑、预设和对照场景。
- **[Fur URP](Fur_URP/README.md)（开发中）**：程序化短绒毛、贴图与形态控制、材质面板、Bounds 扩展及对照场景。
- **[ZMD URP](ZMD_URP/README.md)**：终末地角色材质与配套渲染能力；贴图合同和技术状态见 [文档导航](ZMD_URP/Documentation~/README.md)。
- **[ZMD Viewer](ZMD_viewer/README.md)**：独立角色查看器包，提供预览交互、动作目录和本地资产接入。
- **[ZMD Texture Research](HoZmdTextureResearch/README.md)**：独立布料研究 Shader、Fabric Lab 对照场景、程序化素材与可复核的服装贴图分析流程。
- **[WUWA URP](WUWA_URP/README.md)（骨架阶段）**：面向标准 Unity 6.3 / URP 17.3 的鸣潮角色渲染还原，已建立目录与研究流程。
- **[ZZZ URP](ZZZ_URP/README.md)（骨架阶段）**：面向标准 Unity 6.3 / URP 17.3 的绝区零角色渲染还原，解包与 ZZMI 证据分析在独立工作区推进。
- **材质编辑工具**：模块化参数面板、组分开关、预设与分项调试。

研发说明见 [文档入口](docs/README.md)。

## Ho 渲染体系相关仓库

| 仓库 | 用途 |
| --- | --- |
| [HoTools](https://github.com/HollowAmeChan/HoTools) | Blender 角色、模型、贴图、动画与自动化工具 |
| [HoUrp17.3.0](https://github.com/HollowAmeChan/HoUrp17.3.0) | URP 渲染基座 |
| [HoUrpConfig17.0.3](https://github.com/HollowAmeChan/HoUrpConfig17.0.3) | URP Shader 配置 |
| [lilToon](https://github.com/HollowAmeChan/lilToon) | 角色 / NPR 着色器 |
| [lilToon-URP-Extensions](https://github.com/HollowAmeChan/lilToon-URP-Extensions) | 光照、阴影、反射与后处理扩展 |
| [lilToon-UnityGLTF-Extensions](https://github.com/HollowAmeChan/lilToon-UnityGLTF-Extensions) | glTF 材质契约导入 |
| [HoUnityTools](https://github.com/HollowAmeChan/HoUnityTools) | 角色、动画与创作工具 |

[HoGLTF](https://github.com/HollowAmeChan/HoGLTF) 已从 Ho 渲染体系退役，不再列为当前工作流的组成部分；原仓库仅作为历史参考。

## 日期版本与安装包

推送默认分支后自动发布日期版本（`YYYYMMDD-HHMMSS`）与 Unity 安装包；在 GitHub Releases 下载 `.tgz`，通过 Package Manager 从 tarball 安装。版本对齐、手动发布与安装说明见 [发布说明](.github/RELEASING.md)。
