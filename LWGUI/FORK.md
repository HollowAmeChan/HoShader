# HoShader LWGUI

**[使用与接入](Documentation~/index.md)** · [材质选型](https://github.com/HollowAmeChan/HoShader/blob/main/Documentation~/materials.md) · [发行包](https://github.com/HollowAmeChan/HoShader/releases)

本包为 HoShader 维护的 LWGUI，包 ID `com.jasonma.lwgui`，当前兼容版本 `1.41.6`。提供材质分组、双语搜索与切换、组分复制、贴图和 ST、分量编辑、条件显示、表面选择与 HDR ShadowRamp 曲线。

在 Package Manager 通过 **Install package from tarball** 安装对应发行包，也可从磁盘选择本目录的 [package.json](package.json)。项目保留一个 LWGUI 来源。发行编号见 [version_info.json](version_info.json)，材质程序集按包的 SemVer 选择 Inspector。

## 来源与兼容

基于 Jason Ma 的 LWGUI 1.41.0，保留包 ID、程序集、命名空间、现有资源与 Unity GUID。上游原版用法可查阅 [中文说明](README_CN.md)和[英文说明](README.md)。HoShader 的适配范围以[本分支手册](Documentation~/index.md)为准。

[LICENSE](LICENSE) 保留版权与授权。[UPSTREAM.json](UPSTREAM.json) 记录基线提交、原文件校验值、排除项和修改清单。合并上游更新时核对本地差异与 `modifiedUpstreamFiles`，保留已使用的属性标识和资源 GUID。
