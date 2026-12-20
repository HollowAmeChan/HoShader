# HoShader

Ho 渲染的材质包、管线扩展和演唱会器材库在同一个公开仓库维护。各模块按需安装，同批版本在同一个发布页下载。

## 功能

- **[HoUrpExtension](HoUrpExtension/README.md)** 提供 HoURP 的表面缓冲、遮蔽、阴影、光追、透明与图层后处理。适用于 Windows、Unity 6.3、HoURP 17.3、DX12。参阅[架构与验证](docs/HoUrpExtension/README.md)。

- **[HoLive](HoLive/README.md)** 提供演唱会灯具、音响模型、吊架、应援区、节目画面和 JSON 编排。依赖 HoUrpExtension、Effect URP 和 Environment URP。参阅[器材图册](HoLive/Documentation~/Equipment.md)和[布景样例](HoLive/Samples~/Automation/README.md)。

- **[HoShader LWGUI](LWGUI/FORK.md)**：仓库内维护的 LWGUI 1.41.0 分支，独立 UPM 发布；统一材质 Inspector 的默认框架与后续定制入口。

- **[Gem BIRP](Gem_BIRP/README.md)**：Built-in 管线宝石材质，提供 Composite / Transparent 两种 Shader，支持折射、色散火彩、内部裂痕、杂质、厚度与视差。
- **[Effect BIRP](Effect_BIRP/README.md) / [Effect URP](Effect_URP/README.md)**：五层投射与混合、三段光影、MatCap、边缘光和模板描边；两版材质属性兼容。
- **[Environment URP](Environment_URP/README.md)** 提供环境表面与天空材质，支持逐灯阴影、网格描边、烘焙光照与 Ho 渲染接入。
- **[Hair URP](Hair_URP/README.md)** 提供不透明、裁切和半透明头发材质，包含双瓣发丝高光、阴影 Ramp、前发描边和 Ho 渲染集成。
- **[Cloth URP](Cloth_URP/README.md)** 提供服装与布料的常驻 PBR、逐灯 GGX／丝向高光、Tension、像素描边，以及透明与 Ho 数据通道；独立包首版已完成隔离验证。
- **[Skin URP](Skin_URP/README.md)** 提供风格化不透明皮肤、脸部 SDF、阴影 Ramp、单瓣高光及 Ho 渲染接入。
- **[Skin URP Commercial](Skin_URP_Commercial/README.md)（开发中）**：两级 LUT 皮肤响应、阴影 / AO 输入、双瓣高光与环境反射，附曲线编辑、预设和对照场景。
- **[Fur URP](Fur_URP/README.md)（开发中）**：程序化短绒毛、贴图与形态控制、材质面板、Bounds 扩展及对照场景。
- **材质编辑工具**：模块化参数面板、组分开关、预设与分项调试。

研发说明见 [文档入口](docs/README.md)。

## Ho 渲染体系相关仓库

| 仓库 | 用途 |
| --- | --- |
| [HoUrp17.3.0](https://github.com/HollowAmeChan/HoUrp17.3.0) | URP 渲染基座 |
| [HoUrpConfig17.0.3](https://github.com/HollowAmeChan/HoUrpConfig17.0.3) | URP Shader 配置 |
| [HoUnityTools](https://github.com/HollowAmeChan/HoUnityTools) | 角色、动画与创作工具 |

## 日期版本与安装包

推送默认分支后自动发布日期版本（`YYYYMMDD-HHMMSS`）与 Unity 安装包；在 GitHub Releases 下载 `.tgz`，通过 Package Manager 从 tarball 安装。版本对齐、手动发布与安装说明见 [发布说明](.github/RELEASING.md)。
